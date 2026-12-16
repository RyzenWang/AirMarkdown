using Avalonia;
using AirMarkdown.Core.Settings;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private void PersistSession()
    {
        var settings = _services.Settings;
        var states = new List<SessionTabState>();
        foreach (var tab in _tabs)
        {
            if (string.IsNullOrEmpty(tab.Path) || !File.Exists(tab.Path))
            {
                continue;
            }

            var active = ReferenceEquals(tab, _activeTab);
            states.Add(new SessionTabState
            {
                Path = tab.Path,
                CaretOffset = active ? _editor.CaretOffset : tab.CaretOffset,
                ScrollOffset = active ? _editorScrollViewer?.Offset.Y ?? tab.ScrollOffset : tab.ScrollOffset
            });
        }

        settings.SessionTabs = states;
        settings.ActiveSessionFile = _path;
    }

    /// <summary>
    /// Reopens the tabs remembered at the last close. Returns false when there is no usable
    /// session and the caller should fall back to LastFile / LastFolder.
    /// </summary>
    private async Task<bool> RestoreSessionAsync()
    {
        var settings = _services.Settings;
        var states = settings.SessionTabs
            .Where(state => !string.IsNullOrWhiteSpace(state.Path) && File.Exists(state.Path))
            .ToList();
        if (states.Count == 0)
        {
            return false;
        }

        foreach (var state in states)
        {
            await OpenFileAsync(state.Path, checkUnsaved: false);
            if (_activeTab is null || _path is null ||
                !string.Equals(Path.GetFullPath(_path), Path.GetFullPath(state.Path), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var caret = Math.Clamp(state.CaretOffset, 0, _editor.Document.TextLength);
            _editor.CaretOffset = caret;
            _activeTab.CaretOffset = caret;
            if (_editorScrollViewer is not null)
            {
                _editorScrollViewer.Offset = new Vector(0, state.ScrollOffset);
            }
            _activeTab.ScrollOffset = state.ScrollOffset;
        }

        var activePath = settings.ActiveSessionFile;
        if (!string.IsNullOrEmpty(activePath))
        {
            var active = _tabs.FirstOrDefault(tab =>
                tab.Path is not null &&
                string.Equals(Path.GetFullPath(tab.Path), Path.GetFullPath(activePath), StringComparison.OrdinalIgnoreCase));
            if (active is not null)
            {
                await ActivateTabAsync(active);
            }
        }

        return _tabs.Any(tab => tab.Path is not null);
    }
}
