using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private Canvas _contextCanvas = null!;
    private Border _contextBar = null!;

    private void BuildContextToolbar()
    {
        _contextCanvas = new Canvas
        {
            ClipToBounds = false,
            ZIndex = 30
        };
        _contextBar = new Border
        {
            Height = 32,
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(3, 0),
            IsVisible = false
        };
        ThemeResources.SetDynamic(_contextBar, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(_contextBar, Border.BorderBrushProperty, "BorderStrong");

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 1,
            VerticalAlignment = VerticalAlignment.Center
        };
        var buttons = new[]
        {
            FormatButton("B", "L.FormatBold", () => WrapSelection("**", "**"), bold: true),
            FormatIconButton("IconItalic", "L.FormatItalic", () => WrapSelection("*", "*")),
            FormatButton("S", "L.FormatStrikethrough", () => WrapSelection("~~", "~~"), strike: true),
            FormatButton("</>", "L.FormatCode", () => WrapSelection("`", "`")),
            FormatIconButton("IconLink", "L.FormatLink", InsertLink)
        };
        foreach (var button in buttons)
        {
            // Keep the editor selection intact while the floating bar is clicked.
            button.Focusable = false;
            panel.Children.Add(button);
        }

        _contextBar.Child = panel;
        _contextCanvas.Children.Add(_contextBar);
    }

    private void UpdateContextToolbar()
    {
        if (_contextBar is null || _contextCanvas is null)
        {
            return;
        }

        var shouldShow = _services.Settings.ShowContextToolbar &&
                         _editor.SelectionLength > 0 &&
                         !_editor.IsReadOnly &&
                         _viewMode != ViewPreview &&
                         !_focusMode;
        if (!shouldShow)
        {
            _contextBar.IsVisible = false;
            return;
        }

        var origin = _editor.TextArea.TranslatePoint(new Point(0, 0), _contextCanvas);
        if (origin is null)
        {
            _contextBar.IsVisible = false;
            return;
        }

        var caret = _editor.TextArea.Caret.CalculateCaretRectangle();
        var width = 160d;
        var maxX = Math.Max(4, _contextCanvas.Bounds.Width - width - 8);
        var x = Math.Clamp(origin.Value.X + caret.X - width / 2, 4, maxX);
        var y = origin.Value.Y + caret.Y - 38;
        if (y < 2)
        {
            y = origin.Value.Y + caret.Y + caret.Height + 8;
        }

        Canvas.SetLeft(_contextBar, x);
        Canvas.SetTop(_contextBar, y);
        _contextBar.IsVisible = true;
    }

    private void OnSlashTyped()
    {
        if (_editor.IsReadOnly || _editor.SelectionLength > 0)
        {
            return;
        }

        var line = _editor.Document.GetLineByOffset(Math.Clamp(_editor.CaretOffset, 0, _editor.Document.TextLength));
        var beforeCaret = _editor.Document.GetText(line.Offset, _editor.CaretOffset - line.Offset);
        if (!string.Equals(beforeCaret.TrimStart(), "/", StringComparison.Ordinal))
        {
            return;
        }

        _editor.Document.Remove(_editor.CaretOffset - 1, 1);
        _editor.CaretOffset = Math.Max(line.Offset, _editor.CaretOffset);
        Dispatcher.UIThread.Post(ShowSlashMenu, DispatcherPriority.Background);
    }

    private void ShowSlashMenu()
    {
        if (_formatBar is null)
        {
            return;
        }

        var loc = _services.Localization;
        ShowMenu(_formatBar, new List<MenuEntry>
        {
            new(loc.T("L.FormatHeading1"), () => ApplyHeading(1), "Ctrl+1"),
            new(loc.T("L.FormatHeading2"), () => ApplyHeading(2), "Ctrl+2"),
            new(loc.T("L.FormatHeading3"), () => ApplyHeading(3), "Ctrl+3"),
            new(loc.T("L.FormatBulletList"), () => ToggleLinePrefix("- "), "Ctrl+Shift+8"),
            new(loc.T("L.FormatOrderedList"), ToggleOrderedList, "Ctrl+Shift+7"),
            new(loc.T("L.FormatTask"), ToggleTaskList, "Ctrl+Shift+X"),
            new(loc.T("L.FormatQuote"), () => ToggleLinePrefix("> "), "Ctrl+Shift+Q"),
            new(loc.T("L.FormatTable"), InsertTable, "Ctrl+Shift+M"),
            new(loc.T("L.FormatImage"), () => _ = PickAndInsertImageAsync(), "Ctrl+Shift+I"),
            new(loc.T("L.InsertCodeBlock"), InsertCodeBlock, "Ctrl+Shift+K")
        });
    }
}
