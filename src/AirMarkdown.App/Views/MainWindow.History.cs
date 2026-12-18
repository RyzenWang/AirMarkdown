using AirMarkdown.Core.Files;
using AvaloniaEdit.Document;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private void ShowLocalHistory()
    {
        if (_path is null)
        {
            return;
        }

        _ = HistoryWindow.ShowAsync(this, _services, _path, GetEditorTextSnapshot(), RestoreHistorySnapshot);
    }

    private void RestoreHistorySnapshot(HistoryRecord record)
    {
        CaptureActiveTab();
        var tab = AddTab();
        tab.Document = new TextDocument(record.Text);
        tab.Path = null;
        tab.Encoding = record.Encoding;
        tab.Newline = record.Newline;
        tab.Dirty = true;
        tab.ReadOnly = false;
        tab.TooLarge = false;
        AdoptTab(tab);
        _editor.CaretOffset = 0;
        _editor.ScrollToHome();
        _editor.IsModified = true;
        UpdateChrome();
        UpdateTabStrip();
        _ = ParseAndRenderAsync(immediate: true);
        SetStatusMessage(_services.Localization.T("L.SnapshotRestored"), success: true);
        _editor.Focus();
    }
}
