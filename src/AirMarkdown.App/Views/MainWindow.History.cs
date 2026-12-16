using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private void ShowLocalHistory()
    {
        if (_path is null)
        {
            return;
        }

        _ = HistoryWindow.ShowAsync(this, _services, _path, RestoreHistorySnapshot);
    }

    private void RestoreHistorySnapshot(HistoryRecord record)
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        _editor.Document.Replace(0, _editor.Document.TextLength, record.Text);
        _editor.CaretOffset = 0;
        _editor.ScrollToHome();
        _encoding = record.Encoding;
        _newline = record.Newline;
        UpdateChrome();
        SetStatusMessage(_services.Localization.T("L.SnapshotRestored"), success: true);
        _editor.Focus();
    }
}
