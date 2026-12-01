using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace AirMarkdown.App.Services;

/// <summary>
/// A WinExe has no console of its own. Benchmarks and --version write to the inherited
/// stdout handle when there is one (pipe or console), and otherwise attach to the
/// console of the process that started us.
/// </summary>
internal static class ConsoleBridge
{
    private const uint AttachParentProcess = 0xFFFFFFFF;
    private const int StdOutputHandle = -11;

    public static void AttachToParent()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var handle = GetStdHandle(StdOutputHandle);
            if (handle == IntPtr.Zero || handle == new IntPtr(-1))
            {
                if (!AttachConsole(AttachParentProcess))
                {
                    return;
                }

                handle = GetStdHandle(StdOutputHandle);
            }

            if (handle == IntPtr.Zero || handle == new IntPtr(-1))
            {
                return;
            }

            var stream = new FileStream(
                new SafeFileHandle(handle, ownsHandle: false),
                FileAccess.Write,
                bufferSize: 4096,
                isAsync: false);
            var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
            Console.SetOut(writer);
        }
        catch
        {
            // No usable stdout. Bench output is simply not visible.
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int nStdHandle);
}

internal static class StartupTrace
{
    private static readonly bool Enabled =
        Environment.GetEnvironmentVariable("AIRMARKDOWN_STARTUP_TRACE") == "1";

    private static readonly DateTime Start = GetStart();

    public static void Mark(string stage)
    {
        if (!Enabled)
        {
            return;
        }

        var elapsed = (DateTime.Now - Start).TotalMilliseconds;
        Console.Error.WriteLine($"{stage}={elapsed:0.0}");
    }

    private static DateTime GetStart()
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
