using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;

namespace AirMarkdown.App.Services;

/// <summary>
/// Forwards a second launch's file path to the instance that already owns the window.
/// The scope is the settings directory, so a test or portable run can never forward
/// into, or be hijacked by, a normal session.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexPrefix = "AirMarkdown.Instance.";
    private const string PipePrefix = "AirMarkdown.Forward.";

    private readonly Mutex _mutex;
    private readonly string _pipeName;
    private readonly Action<string[]> _onPaths;
    private readonly CancellationTokenSource _cancellation = new();
    private bool _disposed;

    private SingleInstance(Mutex mutex, string pipeName, Action<string[]> onPaths)
    {
        _mutex = mutex;
        _pipeName = pipeName;
        _onPaths = onPaths;
    }

    public static SingleInstance? Acquire(string scope, Action<string[]> onPaths)
    {
        ArgumentNullException.ThrowIfNull(onPaths);
        var key = ScopeKey(scope);

        Mutex mutex;
        bool createdNew;
        try
        {
            mutex = new Mutex(initiallyOwned: true, MutexPrefix + key, out createdNew);
        }
        catch
        {
            return null;
        }

        if (!createdNew)
        {
            mutex.Dispose();
            return null;
        }

        var instance = new SingleInstance(mutex, PipePrefix + key, onPaths);
        instance.StartListening();
        return instance;
    }

    public static bool Forward(string scope, IReadOnlyList<string> paths, int timeoutMilliseconds = 2000)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipePrefix + ScopeKey(scope), PipeDirection.Out);
            client.Connect(timeoutMilliseconds);
            using var writer = new StreamWriter(client, new UTF8Encoding(false));
            foreach (var path in paths)
            {
                if (!string.IsNullOrWhiteSpace(path))
                {
                    writer.WriteLine(path);
                }
            }

            writer.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string ScopeKey(string scope)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(scope ?? string.Empty));
        return Convert.ToHexString(hash.AsSpan(0, 8));
    }

    private void StartListening() => _ = Task.Run(ListenAsync);

    private async Task ListenAsync()
    {
        var token = _cancellation.Token;
        while (!token.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(token).ConfigureAwait(false);

                var paths = new List<string>();
                using var reader = new StreamReader(server, Encoding.UTF8);
                while (await reader.ReadLineAsync(token).ConfigureAwait(false) is { } line)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        paths.Add(line);
                    }
                }

                if (paths.Count > 0)
                {
                    _onPaths([.. paths]);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch
            {
                // A dropped connection must not end the listener.
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cancellation.Cancel();
        _cancellation.Dispose();

        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Not owned by this thread.
        }

        _mutex.Dispose();
    }
}
