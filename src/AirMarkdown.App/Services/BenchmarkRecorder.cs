using System.Diagnostics;
using System.Globalization;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Services;

/// <summary>
/// Records the numbers <c>tools/bench.ps1</c> reports. Startup is measured from the
/// process start time so it includes runtime startup, not just the part after Main.
/// </summary>
public sealed class BenchmarkRecorder
{
    private readonly DateTime _processStartedAt;
    private readonly object _gate = new();
    private double? _windowShownMs;
    private double? _firstScreenMs;
    private double? _parseMs;
    private int _blocks;
    private bool _finished;

    public BenchmarkRecorder()
    {
        _processStartedAt = GetProcessStartTime();
    }

    public BenchmarkMode Mode { get; set; }

    public Action<int>? Shutdown { get; set; }

    public void MarkWindowShown()
    {
        lock (_gate)
        {
            _windowShownMs ??= Elapsed();
        }
    }

    public void MarkFirstScreen(double parseMilliseconds, int blocks)
    {
        lock (_gate)
        {
            if (_finished)
            {
                return;
            }

            Profile.Mark($"first-screen previews={Preview.PreviewBlockView.ConstructedForProfile}");

            _firstScreenMs ??= Elapsed();
            _parseMs = parseMilliseconds;
            _blocks = blocks;

            if (Mode is BenchmarkMode.Startup or BenchmarkMode.Render)
            {
                FinishLocked(0);
            }
        }
    }

    public void Fail(string message)
    {
        lock (_gate)
        {
            if (_finished)
            {
                return;
            }

            _finished = true;
            Console.Out.WriteLine("error=" + message.ReplaceLineEndings(" "));
            Console.Out.Flush();
            Shutdown?.Invoke(1);
        }
    }

    private void FinishLocked(int exitCode)
    {
        _finished = true;
        var process = Process.GetCurrentProcess();
        var peak = process.PeakWorkingSet64 / (1024.0 * 1024.0);
        Console.Out.WriteLine($"first_window_ms={Format(_windowShownMs)}");
        Console.Out.WriteLine($"first_screen_ms={Format(_firstScreenMs)}");
        Console.Out.WriteLine($"parse_ms={Format(_parseMs)}");
        Console.Out.WriteLine($"blocks={_blocks.ToString(CultureInfo.InvariantCulture)}");
        Console.Out.WriteLine($"peak_ws_mb={peak.ToString("0.0", CultureInfo.InvariantCulture)}");
        Console.Out.Flush();
        Shutdown?.Invoke(exitCode);
    }

    private double Elapsed() => (DateTime.Now - _processStartedAt).TotalMilliseconds;

    private static string Format(double? value) =>
        value is null ? "0" : value.Value.ToString("0.0", CultureInfo.InvariantCulture);

    private static DateTime GetProcessStartTime()
    {
        try
        {
            return Process.GetCurrentProcess().StartTime;
        }
        catch
        {
            return DateTime.Now;
        }
    }
}

/// <summary>Bench modes that do not need a window: open and parse only.</summary>
internal static class BenchRunner
{
    public static int RunOpen(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                Console.Out.WriteLine("error=file not found");
                return 1;
            }

            var loadWatch = Stopwatch.StartNew();
            var loaded = DocumentFile.Load(path);
            loadWatch.Stop();

            var parser = new MarkdownParser();
            var parseWatch = Stopwatch.StartNew();
            var document = parser.Parse(loaded.Text);
            parseWatch.Stop();

            var process = Process.GetCurrentProcess();
            Console.Out.WriteLine($"open_ms={loadWatch.Elapsed.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture)}");
            Console.Out.WriteLine($"parse_ms={document.ParseMilliseconds.ToString("0.0", CultureInfo.InvariantCulture)}");
            Console.Out.WriteLine($"bytes={loaded.Length.ToString(CultureInfo.InvariantCulture)}");
            Console.Out.WriteLine($"blocks={document.Blocks.Count.ToString(CultureInfo.InvariantCulture)}");
            Console.Out.WriteLine($"peak_ws_mb={(process.PeakWorkingSet64 / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture)}");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Out.WriteLine("error=" + exception.Message.ReplaceLineEndings(" "));
            return 1;
        }
    }

    public static int RunRender(string? path) => RunOpen(path);
}
