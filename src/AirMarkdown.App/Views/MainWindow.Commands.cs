using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;
using AvaloniaEdit.Document;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control) ||
                   (OperatingSystem.IsMacOS() && e.KeyModifiers.HasFlag(KeyModifiers.Meta));
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        if (ctrl)
        {
            switch (e.Key)
            {
                case Key.O when shift:
                    e.Handled = true;
                    _ = PickAndOpenFolderAsync();
                    return;
                case Key.O:
                    e.Handled = true;
                    _ = PickAndOpenFileAsync();
                    return;
                case Key.N:
                    e.Handled = true;
                    _ = NewTabAsync();
                    return;
                case Key.T when shift:
                    e.Handled = true;
                    InsertTableOfContents();
                    return;
                case Key.T:
                    e.Handled = true;
                    _ = NewTabAsync();
                    return;
                case Key.Tab:
                    e.Handled = true;
                    _ = CycleTabAsync(shift ? -1 : 1);
                    return;
                case Key.S when shift:
                    e.Handled = true;
                    _ = SaveAsync(saveAs: true);
                    return;
                case Key.S:
                    e.Handled = true;
                    _ = SaveAsync(saveAs: false);
                    return;
                case Key.W:
                    e.Handled = true;
                    if (_activeTab is not null)
                    {
                        _ = CloseTabAsync(_activeTab);
                    }

                    return;
                case Key.F:
                    e.Handled = true;
                    OpenSearch(replace: false);
                    return;
                case Key.H:
                    e.Handled = true;
                    OpenSearch(replace: true);
                    return;
                case Key.E:
                    e.Handled = true;
                    SetViewMode((_viewMode + 1) % 3);
                    return;
                case Key.B:
                    e.Handled = true;
                    WrapSelection("**", "**");
                    return;
                case Key.I:
                    e.Handled = true;
                    WrapSelection("*", "*");
                    return;
                case Key.K when shift:
                    e.Handled = true;
                    InsertCodeBlock();
                    return;
                case Key.K:
                    e.Handled = true;
                    InsertLink();
                    return;
                case Key.L when shift:
                    e.Handled = true;
                    ToggleLanguage();
                    return;
                case Key.OemPlus or Key.Add:
                    e.Handled = true;
                    ChangeFontSize(1);
                    return;
                case Key.OemMinus or Key.Subtract:
                    e.Handled = true;
                    ChangeFontSize(-1);
                    return;
                case Key.D0 or Key.NumPad0:
                    e.Handled = true;
                    ChangeFontSize(0);
                    return;
            }
        }

        switch (e.Key)
        {
            case Key.F3:
                e.Handled = true;
                _editor.SearchPanel.FindNext(shift ? -1 : 1);
                return;
            case Key.F5:
                e.Handled = true;
                _ = RefreshFolderAsync();
                return;
            case Key.F11:
                e.Handled = true;
                ToggleFocusMode();
                return;
            case Key.F1:
                e.Handled = true;
                _ = HelpWindow.ShowAsync(this, _services);
                return;
            case Key.Escape:
                if (_focusMode)
                {
                    e.Handled = true;
                    ToggleFocusMode();
                }
                else if (_editor.SearchPanel.IsOpened)
                {
                    e.Handled = true;
                    _editor.SearchPanel.Close();
                }

                return;
        }
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control && !_editor.IsReadOnly)
        {
            e.Handled = true;
            _ = PasteAsync();
            return;
        }

        if (e.Key != Key.Tab || _editor.IsReadOnly)
        {
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            return;
        }

        e.Handled = true;
        var outdent = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (_editor.SelectionLength > 0)
        {
            if (outdent)
            {
                OutdentLines();
            }
            else
            {
                IndentLines();
            }
        }
        else if (!outdent)
        {
            ReplaceSelection("    ", keepSelection: false, selectStart: _editor.SelectionStart + 4, selectLength: 0);
        }
    }

    private void OpenSearch(bool replace)
    {
        _editor.SearchPanel.Open();
        _editor.SearchPanel.IsReplaceMode = replace;
        _editor.SearchPanel.Reactivate();
    }

    private void ChangeFontSize(int delta)
    {
        var size = delta == 0 ? 13 : _services.Settings.EditorFontSize + delta;
        _services.Settings.EditorFontSize = Math.Clamp(size, 9, 36);
        ApplySettingsToEditor();
        _services.SaveSettings();
        SetStatusMessage($"{_services.Localization.T("L.FontSize")}  {_services.Settings.EditorFontSize:0}", success: true);
    }

    private void WrapSelection(string before, string after)
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var start = _editor.SelectionStart;
        var length = _editor.SelectionLength;
        var selected = _editor.SelectedText;
        var replacement = before + selected + after;
        _editor.Document.Replace(start, length, replacement);
        if (selected.Length > 0)
        {
            _editor.Select(start + before.Length, selected.Length);
        }
        else
        {
            _editor.CaretOffset = start + before.Length;
        }

        _editor.Focus();
    }

    private void InsertLink()
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var start = _editor.SelectionStart;
        var selected = _editor.SelectedText;
        var label = selected.Length > 0 ? selected : "text";
        var replacement = "[" + label + "](https://)";
        _editor.Document.Replace(start, _editor.SelectionLength, replacement);
        var urlStart = start + label.Length + 3;
        _editor.Select(urlStart, "https://".Length);
        _editor.Focus();
    }

    private void InsertCodeBlock()
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var start = _editor.SelectionStart;
        var selected = _editor.SelectedText;
        if (selected.Contains('\n'))
        {
            var replacement = "```\n" + selected + "\n```";
            _editor.Document.Replace(start, _editor.SelectionLength, replacement);
            _editor.Select(start + 4, selected.Length);
        }
        else
        {
            var replacement = "```\n\n```";
            _editor.Document.Replace(start, _editor.SelectionLength, replacement);
            _editor.CaretOffset = start + 4;
        }

        _editor.Focus();
    }

    /// <summary>
    /// Inserts a nested bullet list of links to every heading at the caret. Anchors match the
    /// ids the HTML export writes, so the same list works in the preview and in the export.
    /// </summary>
    private void InsertTableOfContents()
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var outline = _document.Outline;
        if (outline.Count == 0)
        {
            SetStatusMessage(_services.Localization.T("L.NoHeadingsForToc"), success: false);
            return;
        }

        var minimumLevel = outline.Min(item => item.Level);
        var builder = new StringBuilder();
        foreach (var item in outline)
        {
            var indent = new string(' ', Math.Max(0, item.Level - minimumLevel) * 2);
            var label = item.Text.Replace("[", "\\[").Replace("]", "\\]");
            builder.Append(indent)
                .Append("- [").Append(label).Append("](#").Append(item.Anchor ?? string.Empty).Append(')')
                .Append('\n');
        }

        var caret = _editor.CaretOffset;
        var line = _editor.Document.GetLineByOffset(caret);
        var prefix = line.Offset == caret ? "\n" : "\n\n";
        var insertion = prefix + builder + "\n";
        _editor.Document.Insert(caret, insertion);
        _editor.CaretOffset = caret + insertion.Length;
        _editor.Focus();
    }

    private void ReplaceSelection(string text, bool keepSelection, int selectStart, int selectLength)
    {
        var start = _editor.SelectionStart;
        _editor.Document.Replace(start, _editor.SelectionLength, text);
        if (keepSelection)
        {
            _editor.Select(selectStart, selectLength);
        }
        else
        {
            _editor.CaretOffset = selectStart + selectLength;
        }
    }

    private void IndentLines()
    {
        var document = _editor.Document;
        var selectionStart = _editor.SelectionStart;
        var selectionEnd = _editor.SelectionStart + _editor.SelectionLength;
        var firstLine = document.GetLineByOffset(selectionStart);
        var lastLine = document.GetLineByOffset(selectionEnd);
        if (selectionEnd == lastLine.Offset && lastLine.LineNumber > firstLine.LineNumber)
        {
            lastLine = document.GetLineByNumber(lastLine.LineNumber - 1);
        }

        document.BeginUpdate();
        try
        {
            for (var lineNumber = lastLine.LineNumber; lineNumber >= firstLine.LineNumber; lineNumber--)
            {
                var line = document.GetLineByNumber(lineNumber);
                document.Insert(line.Offset, "    ");
            }
        }
        finally
        {
            document.EndUpdate();
        }

        var newFirst = document.GetLineByNumber(firstLine.LineNumber);
        var newLast = document.GetLineByNumber(lastLine.LineNumber);
        _editor.Select(newFirst.Offset, newLast.EndOffset - newFirst.Offset);
        _editor.Focus();
    }

    private void OutdentLines()
    {
        var document = _editor.Document;
        var selectionStart = _editor.SelectionStart;
        var selectionEnd = _editor.SelectionStart + _editor.SelectionLength;
        var firstLine = document.GetLineByOffset(selectionStart);
        var lastLine = document.GetLineByOffset(selectionEnd);
        if (selectionEnd == lastLine.Offset && lastLine.LineNumber > firstLine.LineNumber)
        {
            lastLine = document.GetLineByNumber(lastLine.LineNumber - 1);
        }

        var firstOffset = firstLine.Offset;
        document.BeginUpdate();
        try
        {
            for (var lineNumber = lastLine.LineNumber; lineNumber >= firstLine.LineNumber; lineNumber--)
            {
                var line = document.GetLineByNumber(lineNumber);
                var text = document.GetText(line.Offset, line.Length);
                if (text.StartsWith('\t'))
                {
                    document.Remove(line.Offset, 1);
                }
                else
                {
                    var spaces = 0;
                    while (spaces < 4 && spaces < text.Length && text[spaces] == ' ')
                    {
                        spaces++;
                    }

                    if (spaces > 0)
                    {
                        document.Remove(line.Offset, spaces);
                    }
                }
            }
        }
        finally
        {
            document.EndUpdate();
        }

        var newFirst = document.GetLineByNumber(firstLine.LineNumber);
        var newLast = document.GetLineByNumber(lastLine.LineNumber);
        var end = Math.Max(newFirst.Offset, Math.Min(newLast.EndOffset, document.TextLength));
        _editor.Select(Math.Min(newFirst.Offset, end), Math.Max(0, end - newFirst.Offset));
        _editor.Focus();
    }

}
