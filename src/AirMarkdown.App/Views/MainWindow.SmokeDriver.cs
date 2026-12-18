using Avalonia.Threading;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private DispatcherTimer? _smokeTimer;
    private bool _smokeDirtyInjected;

    /// <summary>
    /// Opt-in automation used by tools/smoke-lifecycle.ps1 on CI runners without an
    /// interactive desktop. The external script owns the real process close; this driver
    /// only performs the in-app gesture (open the palette, or pick Discard in the dialog).
    /// </summary>
    private void StartSmokeDriverIfRequested()
    {
        var scenario = Environment.GetEnvironmentVariable("AIRMARKDOWN_SMOKE_SCENARIO");
        if (scenario is not ("palette-open" or "discard-close"))
        {
            return;
        }

        _smokeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _smokeTimer.Tick += (_, _) => OnSmokeDriverTick(scenario);
        _smokeTimer.Start();
    }

    private void OnSmokeDriverTick(string scenario)
    {
        if (_path is null)
        {
            return;
        }

        if (scenario == "palette-open")
        {
            if (_commandPalette is not null)
            {
                return;
            }

            OpenCommandPalette();
            WriteSmokeMarker("palette-opened");
            _smokeTimer?.Stop();
            return;
        }

        if (!_smokeDirtyInjected)
        {
            _editor.Document.Insert(0, "smoke dirty marker\n");
            _smokeDirtyInjected = true;
            return;
        }

        var dialog = OwnedWindows.OfType<UnsavedChangesDialog>().FirstOrDefault();
        if (dialog is null)
        {
            return;
        }

        WriteSmokeMarker("discarded");
        dialog.ChooseForTest(UnsavedChoice.Discard);
        _smokeTimer?.Stop();
    }

    private static void WriteSmokeMarker(string value)
    {
        var marker = Environment.GetEnvironmentVariable("AIRMARKDOWN_SMOKE_MARKER");
        if (string.IsNullOrWhiteSpace(marker))
        {
            return;
        }

        try
        {
            File.WriteAllText(marker, value);
        }
        catch
        {
            // The external smoke script checks process exit and file contents as well.
        }
    }
}
