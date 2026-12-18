using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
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

        if (TryHandleOverriddenShortcut(e))
        {
            e.Handled = true;
            return;
        }

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control) ||
                   (OperatingSystem.IsMacOS() && e.KeyModifiers.HasFlag(KeyModifiers.Meta));
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            switch (e.Key)
            {
                case Key.Enter:
                    e.Handled = true;
                    AddTableRow();
                    return;
                case Key.Back:
                    e.Handled = true;
                    RemoveTableRow();
                    return;
                case Key.Right:
                    e.Handled = true;
                    AddTableColumn();
                    return;
                case Key.Left:
                    e.Handled = true;
                    RemoveTableColumn();
                    return;
                case Key.A:
                    e.Handled = true;
                    CycleTableAlignment();
                    return;
                case Key.Up:
                    e.Handled = true;
                    _ = OpenParentFolderAsync();
                    return;
            }
        }

        if (ctrl)
        {
            switch (e.Key)
            {
                case Key.D1 or Key.NumPad1 or Key.D2 or Key.NumPad2 or Key.D3 or Key.NumPad3
                     or Key.D4 or Key.NumPad4 or Key.D5 or Key.NumPad5 or Key.D6 or Key.NumPad6 when !shift:
                    e.Handled = true;
                    ApplyHeading(HeadingLevel(e.Key));
                    return;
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
                case Key.P when shift:
                    e.Handled = true;
                    OpenCommandPalette();
                    return;
                case Key.P:
                    e.Handled = true;
                    _ = PrintAsync();
                    return;
                case Key.W:
                    e.Handled = true;
                    if (_activeTab is not null)
                    {
                        _ = CloseTabAsync(_activeTab);
                    }

                    return;
                case Key.F when shift:
                    e.Handled = true;
                    OpenFolderSearch();
                    return;
                case Key.F:
                    e.Handled = true;
                    OpenSearch(replace: false);
                    return;
                case Key.H when shift:
                    e.Handled = true;
                    InsertHorizontalRule();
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
                case Key.I when shift:
                    e.Handled = true;
                    _ = PickAndInsertImageAsync();
                    return;
                case Key.I:
                    e.Handled = true;
                    WrapSelection("*", "*");
                    return;
                case Key.Q when shift:
                    e.Handled = true;
                    ToggleLinePrefix("> ");
                    return;
                case Key.X when shift:
                    e.Handled = true;
                    ToggleTaskList();
                    return;
                case Key.C when shift:
                    e.Handled = true;
                    WrapSelection("`", "`");
                    return;
                case Key.M when shift:
                    e.Handled = true;
                    InsertTable();
                    return;
                case Key.D7 when shift:
                    e.Handled = true;
                    ToggleOrderedList();
                    return;
                case Key.D8 when shift:
                    e.Handled = true;
                    ToggleLinePrefix("- ");
                    return;
                case Key.A when shift:
                    e.Handled = true;
                    CopyHeadingAnchor();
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
                FindNextInEditor(backwards: shift);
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
                else if (_findBar is { IsVisible: true })
                {
                    e.Handled = true;
                    CloseFindBar();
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

        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && !_editor.IsReadOnly && TryContinueList())
        {
            e.Handled = true;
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
        OpenFindBar(replace);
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

    private const string TocMarker = "<!-- toc -->";

    /// <summary>
    /// Inserts a nested bullet list of links to every heading, or rewrites the existing one.
    /// The list is wrapped in a hidden <c>&lt;!-- toc --&gt;</c> marker so the update can find it;
    /// anchors match the ids the HTML export writes.
    /// </summary>
    /// <summary>
    /// Rewrites a generated table of contents after headings change, keeping the caret stable.
    /// Runs after a parse; the follow-up parse sees an up-to-date list and stops.
    /// </summary>
    private void AutoUpdateTableOfContents()
    {
        if (_updatingTableOfContents || _editor.IsReadOnly || _document.Outline.Count == 0)
        {
            return;
        }

        var markerOffset = GetEditorTextSnapshot().IndexOf(TocMarker, StringComparison.Ordinal);
        if (markerOffset < 0)
        {
            return;
        }

        var document = _editor.Document;
        var startLine = document.GetLineByOffset(markerOffset);
        var endLine = startLine;
        while (endLine.NextLine is { } next &&
               document.GetText(next).TrimStart().StartsWith("- [", StringComparison.Ordinal))
        {
            endLine = next;
        }

        var generated = BuildTableOfContents().TrimEnd('\n');
        var length = endLine.EndOffset - startLine.Offset;
        if (document.GetText(startLine.Offset, length).ReplaceLineEndings("\n") == generated)
        {
            return;
        }

        var caret = _editor.CaretOffset;
        _updatingTableOfContents = true;
        try
        {
            document.Replace(startLine.Offset, length, generated);
            if (!_loadingDocument)
            {
                _editor.CaretOffset = caret > endLine.EndOffset
                    ? caret + generated.Length - length
                    : caret >= startLine.Offset
                        ? startLine.Offset
                        : caret;
            }
        }
        finally
        {
            _updatingTableOfContents = false;
        }
    }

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

        var block = BuildTableOfContents();
        var document = _editor.Document;
        var markerOffset = GetEditorTextSnapshot().IndexOf(TocMarker, StringComparison.Ordinal);
        if (markerOffset >= 0)
        {
            var startLine = document.GetLineByOffset(markerOffset);
            var endLine = startLine;
            while (endLine.NextLine is { } next &&
                   document.GetText(next).TrimStart().StartsWith("- [", StringComparison.Ordinal))
            {
                endLine = next;
            }

            document.Replace(startLine.Offset, endLine.EndOffset - startLine.Offset, block.TrimEnd('\n'));
            SetStatusMessage(_services.Localization.T("L.TocUpdated"), success: true);
            _editor.Focus();
            return;
        }

        var caret = _editor.CaretOffset;
        var line = document.GetLineByOffset(caret);
        var prefix = line.Offset == caret ? "\n" : "\n\n";
        var insertion = prefix + block + "\n";
        document.Insert(caret, insertion);
        _editor.CaretOffset = caret + insertion.Length;
        _editor.Focus();
    }

    private string BuildTableOfContents()
    {
        var outline = _document.Outline;
        var minimumLevel = outline.Min(item => item.Level);
        var builder = new StringBuilder(TocMarker).Append('\n');
        foreach (var item in outline)
        {
            var indent = new string(' ', Math.Max(0, item.Level - minimumLevel) * 2);
            var label = item.Text.Replace("[", "\\[").Replace("]", "\\]");
            builder.Append(indent)
                .Append("- [").Append(label).Append("](#").Append(item.Anchor ?? string.Empty).Append(')')
                .Append('\n');
        }

        return builder.ToString();
    }

    /// <summary>Ctrl+Shift+A: copies the anchor of the heading that owns the caret.</summary>
    private void CopyHeadingAnchor()
    {
        var anchor = CurrentHeadingAnchor();
        if (anchor is null)
        {
            SetStatusMessage(_services.Localization.T("L.NoHeadingForAnchor"), success: false);
            return;
        }

        _ = CopyAnchorAsync(anchor);
    }

    private string? CurrentHeadingAnchor()
    {
        var caret = _editor.CaretOffset;
        var heading = _document.Blocks
            .LastOrDefault(block => block.Kind == BlockKind.Heading &&
                                    !string.IsNullOrEmpty(block.Anchor) &&
                                    block.Start <= caret);
        return heading?.Anchor is null ? null : "#" + heading.Anchor;
    }

    private async Task CopyAnchorAsync(string anchor)
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(anchor);
                SetStatusMessage(_services.Localization.Format("L.AnchorCopied", anchor), success: true);
            }
        }
        catch
        {
            // Clipboard access is best effort.
        }
    }

    private static int HeadingLevel(Key key) => key switch
    {
        Key.D1 or Key.NumPad1 => 1,
        Key.D2 or Key.NumPad2 => 2,
        Key.D3 or Key.NumPad3 => 3,
        Key.D4 or Key.NumPad4 => 4,
        Key.D5 or Key.NumPad5 => 5,
        _ => 6
    };

    /// <summary>Ctrl+1…6: adds or replaces the ATX heading prefix on every selected line.</summary>
    private void ApplyHeading(int level)
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var document = _editor.Document;
        var (first, last) = SelectedLineNumbers();
        var prefix = new string('#', level) + " ";

        using (document.RunUpdate())
        {
            for (var number = last; number >= first; number--)
            {
                var line = document.GetLineByNumber(number);
                var text = document.GetText(line);
                var indent = text.Length - text.TrimStart().Length;
                var body = text[indent..];
                if (body.Length == 0)
                {
                    continue;
                }

                var hashes = 0;
                while (hashes < body.Length && body[hashes] == '#')
                {
                    hashes++;
                }

                if (hashes is >= 1 and <= 6 && hashes < body.Length && body[hashes] == ' ')
                {
                    document.Replace(line.Offset + indent, hashes + 1, prefix);
                }
                else
                {
                    document.Insert(line.Offset + indent, prefix);
                }
            }
        }

        _editor.Focus();
    }

    /// <summary>Removes the ATX heading marker from every selected line.</summary>
    private void ClearHeading()
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var document = _editor.Document;
        var (first, last) = SelectedLineNumbers();
        using (document.RunUpdate())
        {
            for (var number = last; number >= first; number--)
            {
                var line = document.GetLineByNumber(number);
                var text = document.GetText(line);
                var indent = text.Length - text.TrimStart().Length;
                var body = text[indent..];
                var hashes = 0;
                while (hashes < body.Length && body[hashes] == '#')
                {
                    hashes++;
                }

                if (hashes is >= 1 and <= 6 && hashes < body.Length && body[hashes] == ' ')
                {
                    document.Remove(line.Offset + indent, hashes + 1);
                }
            }
        }

        _editor.Focus();
    }

    /// <summary>Adds or removes one line prefix (bullet, quote) across the selection.</summary>
    private void ToggleLinePrefix(string prefix)
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var document = _editor.Document;
        var (first, last) = SelectedLineNumbers();
        var allPrefixed = true;
        for (var number = first; number <= last; number++)
        {
            var text = document.GetText(document.GetLineByNumber(number));
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            if (!text.TrimStart().StartsWith(prefix, StringComparison.Ordinal))
            {
                allPrefixed = false;
                break;
            }
        }

        using (document.RunUpdate())
        {
            for (var number = last; number >= first; number--)
            {
                var line = document.GetLineByNumber(number);
                var text = document.GetText(line);
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                var indent = text.Length - text.TrimStart().Length;
                if (allPrefixed)
                {
                    if (text.Length >= indent + prefix.Length)
                    {
                        document.Remove(line.Offset + indent, prefix.Length);
                    }
                }
                else
                {
                    document.Insert(line.Offset + indent, prefix);
                }
            }
        }

        _editor.Focus();
    }

    private void ToggleOrderedList()
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var document = _editor.Document;
        var (first, last) = SelectedLineNumbers();
        var ordered = new Regex(@"^\d+\.\s+");
        var allOrdered = true;
        for (var number = first; number <= last; number++)
        {
            var text = document.GetText(document.GetLineByNumber(number)).TrimStart();
            if (text.Length > 0 && !ordered.IsMatch(text))
            {
                allOrdered = false;
                break;
            }
        }

        using (document.RunUpdate())
        {
            for (var number = last; number >= first; number--)
            {
                var line = document.GetLineByNumber(number);
                var text = document.GetText(line);
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                var indent = text.Length - text.TrimStart().Length;
                var body = text[indent..];
                var match = ordered.Match(body);
                if (allOrdered && match.Success)
                {
                    document.Remove(line.Offset + indent, match.Length);
                }
            }
        }

        if (!allOrdered)
        {
            using (document.RunUpdate())
            {
                var index = 1;
                for (var number = first; number <= last; number++)
                {
                    var line = document.GetLineByNumber(number);
                    var text = document.GetText(line);
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        continue;
                    }

                    var indent = text.Length - text.TrimStart().Length;
                    document.Insert(line.Offset + indent, index.ToString() + ". ");
                    index++;
                }
            }
        }

        _editor.Focus();
    }

    private void ToggleTaskList()
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var document = _editor.Document;
        var (first, last) = SelectedLineNumbers();
        var task = new Regex(@"^[-*+]\s+\[[ xX]\]\s+");
        var allTasks = true;
        for (var number = first; number <= last; number++)
        {
            var text = document.GetText(document.GetLineByNumber(number)).TrimStart();
            if (text.Length > 0 && !task.IsMatch(text))
            {
                allTasks = false;
                break;
            }
        }

        using (document.RunUpdate())
        {
            for (var number = last; number >= first; number--)
            {
                var line = document.GetLineByNumber(number);
                var text = document.GetText(line);
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                var indent = text.Length - text.TrimStart().Length;
                var match = task.Match(text[indent..]);
                if (allTasks && match.Success)
                {
                    document.Remove(line.Offset + indent, match.Length);
                }
            }
        }

        if (!allTasks)
        {
            using (document.RunUpdate())
            {
                for (var number = last; number >= first; number--)
                {
                    var line = document.GetLineByNumber(number);
                    var text = document.GetText(line);
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        continue;
                    }

                    var indent = text.Length - text.TrimStart().Length;
                    document.Insert(line.Offset + indent, "- [ ] ");
                }
            }
        }

        _editor.Focus();
    }

    private void InsertHorizontalRule()
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var caret = _editor.CaretOffset;
        var document = _editor.Document;
        var prefix = caret > 0 && document.GetCharAt(caret - 1) != '\n' ? "\n\n" : "\n";
        var insertion = prefix + "---\n\n";
        document.Insert(caret, insertion);
        _editor.CaretOffset = caret + insertion.Length;
        _editor.Focus();
    }

    private void InsertTable()
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        var chinese = _services.Localization.Language == "zh-CN";
        var table = chinese
            ? "| 列 1 | 列 2 |\n| --- | --- |\n|  |  |\n"
            : "| Column 1 | Column 2 |\n| --- | --- |\n|  |  |\n";
        var caret = _editor.CaretOffset;
        var prefix = caret > 0 && _editor.Document.GetCharAt(caret - 1) != '\n' ? "\n\n" : "\n";
        var insertion = prefix + table + "\n";
        _editor.Document.Insert(caret, insertion);
        _editor.CaretOffset = caret + insertion.Length;
        _editor.Focus();
    }

    private async Task PickAndInsertImageAsync()
    {
        if (_editor.IsReadOnly || _isPickingFile)
        {
            return;
        }

        _isPickingFile = true;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = _services.Localization.T("L.InsertImage"),
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("Images")
                    {
                        Patterns = ["*.png", "*.jpg", "*.jpeg", "*.gif", "*.webp", "*.svg", "*.bmp"]
                    }
                ]
            });

            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            {
                InsertImageFile(path);
            }
        }
        catch (Exception exception)
        {
            SetStatusMessage(exception.Message, success: false);
        }
        finally
        {
            _isPickingFile = false;
        }
    }

    /// <summary>Enter inside a list item continues the list, or ends it on an empty item.</summary>
    private bool TryContinueList()
    {
        var document = _editor.Document;
        var caret = _editor.CaretOffset;
        var line = document.GetLineByOffset(caret);
        if (caret != line.EndOffset)
        {
            return false;
        }

        var text = document.GetText(line);
        var match = Regex.Match(text, @"^(\s*)([-*+]|\d+\.)(\s+)(\[[ xX]\]\s+)?");
        if (!match.Success)
        {
            return false;
        }

        var indent = match.Groups[1].Value;
        var marker = match.Groups[2].Value;
        var task = match.Groups[4].Value;
        var content = text[(match.Index + match.Length)..];
        if (string.IsNullOrWhiteSpace(content))
        {
            document.Remove(line.Offset, text.Length);
            return true;
        }

        var nextMarker = char.IsDigit(marker[0])
            ? (int.Parse(marker[..^1]) + 1).ToString() + ". "
            : marker + " ";
        var insertion = "\n" + indent + nextMarker + (task.Length > 0 ? "[ ] " : string.Empty);
        document.Insert(caret, insertion);
        _editor.CaretOffset = caret + insertion.Length;
        return true;
    }

    private (int First, int Last) SelectedLineNumbers()
    {
        var document = _editor.Document;
        var start = _editor.SelectionStart;
        var end = start + _editor.SelectionLength;
        var first = document.GetLineByOffset(start).LineNumber;
        var last = document.GetLineByOffset(end).LineNumber;
        return (first, last);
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
