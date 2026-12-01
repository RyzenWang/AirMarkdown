using System.Diagnostics;
using System.Globalization;

namespace AirMarkdown.App.Services;

/// <summary>
/// Opt-in phase timing for startup work. Set <c>AIRMARKDOWN_PROFILE=1</c> and the app appends
/// "milliseconds phase" lines to <c>%TEMP%\airmarkdown-profile.log</c>; with the variable unset
/// every call is a single boolean test.
/// </summary>
internal static class Profile
{
    private static readonly bool Enabled =
        Environment.GetEnvironmentVariable("AIRMARKDOWN_PROFILE") == "1";

    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static readonly object Gate = new();
    private static readonly string LogPath = Path.Combine(Path.GetTempPath(), "airmarkdown-profile.log");

    public static void Mark(string phase)
    {
        if (!Enabled)
        {
            return;
        }

        var line = string.Create(
            CultureInfo.InvariantCulture,
            $"{Clock.Elapsed.TotalMilliseconds,8:0.0}  {phase}{Environment.NewLine}");

        lock (Gate)
        {
            try
            {
                File.AppendAllText(LogPath, line);
            }
            catch
            {
                // Profiling must never break the app.
            }
        }
    }
}
