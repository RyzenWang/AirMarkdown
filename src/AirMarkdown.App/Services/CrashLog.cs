using System.Text;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Services;

/// <summary>
/// Writes unhandled exceptions to a local file for diagnosis. No network, no telemetry;
/// the file only lives in the user's settings directory.
/// </summary>
internal static class CrashLog
{
    private static readonly object Gate = new();

    public static string Path => System.IO.Path.Combine(AppPaths.SettingsDirectory, "error.log");

    public static void Write(string context, Exception? exception)
    {
        if (exception is null)
        {
            return;
        }

        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.SettingsDirectory);
                var text = new StringBuilder()
                    .Append(DateTimeOffset.Now.ToString("O"))
                    .Append(' ')
                    .Append(context)
                    .AppendLine()
                    .Append(exception)
                    .AppendLine()
                    .ToString();
                File.AppendAllText(Path, text, new UTF8Encoding(false));
            }
        }
        catch
        {
            // Logging a crash must not create another crash.
        }
    }
}
