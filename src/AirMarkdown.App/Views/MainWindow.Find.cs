using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;
using CoreTextSearch = AirMarkdown.Core.Documents.TextSearch;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private Border _findBar = null!;
    private TextBox _findBox = null!;
    private TextBox _replaceBox = null!;
    private TextBlock _findCountText = null!;
    private ToggleButton _findCaseToggle = null!;
    private ToggleButton _findWholeWordToggle = null!;
    private ToggleButton _findRegexToggle = null!;
    private ToggleButton _findSelectionToggle = null!;
    private Grid _findReplaceRow = null!;
    private int _findScopeStart;
    private int _findScopeEnd;

    private void OpenFindBar(bool replace)
    {
        if (_findBar is null)
        {
            return;
        }

        _findReplaceRow.IsVisible = replace;
        _findBar.IsVisible = true;
        if (_editor.SelectionLength is > 0 and <= 200 &&
            !_editor.SelectedText.Contains('\n'))
        {
            _findBox.Text = _editor.SelectedText;
        }

        _findBox.Focus();
        _findBox.SelectAll();
        UpdateFindCount();
    }

    private void CloseFindBar()
    {
        if (_findBar is null)
        {
            return;
        }

        _findBar.IsVisible = false;
        _editor.Focus();
    }

    private Border BuildFindBar()
    {
        var bar = new Border
        {
            Width = 432,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 8, 0),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 8, 10, 8),
            ZIndex = 20
        };
        ThemeResources.SetDynamic(bar, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(bar, Border.BorderBrushProperty, "BorderStrong");

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto") };

        var top = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto,Auto"),
            ColumnSpacing = 4
        };
        _findBox = new TextBox
        {
            Height = 30,
            FontSize = 12,
            Padding = new Thickness(8, 3),
            MinHeight = 30,
            CornerRadius = new CornerRadius(7)
        };
        LocalizationService.Bind(_findBox, TextBox.PlaceholderTextProperty, "L.FindPlaceholder");
        _findBox.TextChanged += (_, _) => UpdateFindCount();
        _findBox.KeyDown += OnFindBoxKeyDown;
        top.Children.Add(_findBox);

        _findCountText = new TextBlock
        {
            FontSize = 10,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 2, 0),
            MinWidth = 44,
            TextAlignment = TextAlignment.Right
        };
        Grid.SetColumn(_findCountText, 1);
        top.Children.Add(_findCountText);

        var previous = FindIconButton("↑", "L.FindPrevious", () => FindNextInEditor(backwards: true));
        Grid.SetColumn(previous, 2);
        top.Children.Add(previous);
        var next = FindIconButton("↓", "L.FindNext", () => FindNextInEditor(backwards: false));
        Grid.SetColumn(next, 3);
        top.Children.Add(next);
        var close = FindIconButton("×", "L.CloseSearch", CloseFindBar);
        Grid.SetColumn(close, 4);
        top.Children.Add(close);
        grid.Children.Add(top);

        var options = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Margin = new Thickness(0, 6, 0, 0)
        };
        _findCaseToggle = FindToggle("Aa", "L.FindMatchCase");
        _findWholeWordToggle = FindToggle("W", "L.FindWholeWord");
        _findRegexToggle = FindToggle(".*", "L.FindRegex");
        _findSelectionToggle = FindToggle("Sel", "L.FindSelectionOnly");
        foreach (var toggle in new[] { _findCaseToggle, _findWholeWordToggle, _findRegexToggle, _findSelectionToggle })
        {
            toggle.Click += (_, _) => OnFindOptionChanged();
            options.Children.Add(toggle);
        }

        Grid.SetRow(options, 1);
        grid.Children.Add(options);

        _findReplaceRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            ColumnSpacing = 4,
            Margin = new Thickness(0, 6, 0, 0)
        };
        _replaceBox = new TextBox
        {
            Height = 30,
            FontSize = 12,
            Padding = new Thickness(8, 3),
            MinHeight = 30,
            CornerRadius = new CornerRadius(7)
        };
        LocalizationService.Bind(_replaceBox, TextBox.PlaceholderTextProperty, "L.ReplacePlaceholder");
        _findReplaceRow.Children.Add(_replaceBox);

        var replaceOne = new Button
        {
            Content = Text("L.ReplaceOne"),
            FontSize = 11,
            Height = 29,
            Padding = new Thickness(8, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(7)
        };
        replaceOne.Click += (_, _) => ReplaceCurrentMatch();
        Grid.SetColumn(replaceOne, 1);
        _findReplaceRow.Children.Add(replaceOne);

        var replaceAll = new Button
        {
            Content = Text("L.ReplaceAll"),
            FontSize = 11,
            Height = 29,
            Padding = new Thickness(8, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(7)
        };
        replaceAll.Click += (_, _) => ReplaceAllMatches();
        Grid.SetColumn(replaceAll, 2);
        _findReplaceRow.Children.Add(replaceAll);
        Grid.SetRow(_findReplaceRow, 2);
        grid.Children.Add(_findReplaceRow);

        bar.Child = grid;
        bar.IsVisible = false;
        _findBar = bar;
        _findReplaceRow.IsVisible = false;
        return bar;
    }

    private Button FindIconButton(string label, string tooltipKey, Action action)
    {
        var button = new Button
        {
            Content = new TextBlock { Text = label, FontSize = 13 },
            Width = 26,
            Height = 26,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6)
        };
        HoverTip.Bind(button, tooltipKey);
        button.Click += (_, _) => action();
        return button;
    }

    private ToggleButton FindToggle(string label, string tooltipKey)
    {
        var toggle = new ToggleButton
        {
            Content = new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default)
            },
            Height = 23,
            MinWidth = 26,
            Padding = new Thickness(4, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        HoverTip.Bind(toggle, tooltipKey);
        return toggle;
    }

    private void OnFindBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            FindNextInEditor(backwards: e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseFindBar();
        }
    }

    private void OnFindOptionChanged()
    {
        if (_findSelectionToggle.IsChecked == true)
        {
            if (_editor.SelectionLength == 0)
            {
                _findSelectionToggle.IsChecked = false;
            }
            else
            {
                _findScopeStart = _editor.SelectionStart;
                _findScopeEnd = _editor.SelectionStart + _editor.SelectionLength;
            }
        }
        else
        {
            _findScopeStart = 0;
            _findScopeEnd = 0;
        }

        UpdateFindCount();
    }

    private TextSearchOptions CurrentFindOptions() => new(
        MatchCase: _findCaseToggle?.IsChecked == true,
        WholeWord: _findWholeWordToggle?.IsChecked == true,
        Regex: _findRegexToggle?.IsChecked == true);

    private (int Start, int Length) FindScope()
    {
        var total = _editor.Document.TextLength;
        if (_findSelectionToggle?.IsChecked == true && _findScopeEnd > _findScopeStart)
        {
            var start = Math.Clamp(_findScopeStart, 0, total);
            var end = Math.Clamp(_findScopeEnd, start, total);
            return (start, end - start);
        }

        return (0, total);
    }

    private void UpdateFindCount()
    {
        if (_findCountText is null || _findBox is null)
        {
            return;
        }

        var query = _findBox.Text ?? string.Empty;
        if (query.Length == 0)
        {
            _findCountText.Text = string.Empty;
            return;
        }

        var (start, length) = FindScope();
        var scope = start == 0 && length == _editor.Document.TextLength
            ? GetEditorTextSnapshot()
            : _editor.Document.GetText(start, length);
        var options = CurrentFindOptions();
        if (options.Regex && !IsValidRegex(query))
        {
            _findCountText.Text = _services.Localization.T("L.FindInvalid");
            return;
        }

        var count = CoreTextSearch.CountMatches(scope, query, options);
        _findCountText.Text = count == 0
            ? _services.Localization.T("L.FindNoMatches")
            : _services.Localization.Format("L.FindMatches", count);
    }

    private static bool IsValidRegex(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private void FindNextInEditor(bool backwards)
    {
        var query = _findBox.Text ?? string.Empty;
        if (query.Length == 0)
        {
            _findBox.Focus();
            return;
        }

        var options = CurrentFindOptions();
        if (options.Regex && !IsValidRegex(query))
        {
            _findCountText.Text = _services.Localization.T("L.FindInvalid");
            return;
        }

        var (scopeStart, scopeLength) = FindScope();
        var scopeEnd = scopeStart + scopeLength;
        var scope = _editor.Document.GetText(scopeStart, scopeLength);

        TextMatch match;
        var found = false;
        if (backwards)
        {
            var before = Math.Clamp(_editor.SelectionStart - scopeStart, 0, scope.Length);
            found = TryFindPrevious(scope, query, before, options, out match);
            if (!found)
            {
                found = TryFindPrevious(scope, query, scope.Length, options, out match);
            }
        }
        else
        {
            var from = Math.Clamp(_editor.SelectionStart + _editor.SelectionLength - scopeStart, 0, scope.Length);
            found = CoreTextSearch.TryFindNext(scope, query, from, options, backwards: false, out match);
            if (!found)
            {
                found = CoreTextSearch.TryFindNext(scope, query, 0, options, backwards: false, out match);
            }
        }

        if (!found)
        {
            _findCountText.Text = _services.Localization.T("L.FindNoMatches");
            return;
        }

        var absolute = scopeStart + match.Index;
        _editor.Select(absolute, match.Length);
        var line = _editor.Document.GetLineByOffset(Math.Clamp(absolute, 0, _editor.Document.TextLength));
        _editor.ScrollToLine(line.LineNumber);
        _editor.TextArea.Caret.BringCaretToView();
    }

    private static bool TryFindPrevious(
        string text,
        string query,
        int before,
        TextSearchOptions options,
        out TextMatch match)
    {
        match = default;
        var cursor = 0;
        var found = false;
        while (cursor <= text.Length)
        {
            if (!CoreTextSearch.TryFindNext(text, query, cursor, options, backwards: false, out var candidate))
            {
                break;
            }

            if (candidate.Index + candidate.Length > before)
            {
                break;
            }

            match = candidate;
            found = true;
            cursor = candidate.Index + Math.Max(1, candidate.Length);
        }

        return found;
    }

    private void ReplaceCurrentMatch()
    {
        var query = _findBox.Text ?? string.Empty;
        if (query.Length == 0)
        {
            return;
        }

        var options = CurrentFindOptions();
        if (options.Regex && !IsValidRegex(query))
        {
            return;
        }

        if (_editor.SelectionLength == 0)
        {
            FindNextInEditor(backwards: false);
            return;
        }

        var selected = _editor.SelectedText;
        var replacement = _replaceBox.Text ?? string.Empty;
        var matched = CoreTextSearch.TryFindNext(selected, query, 0, options, backwards: false, out var match) &&
                      match.Index == 0 &&
                      match.Length == selected.Length;
        if (!matched)
        {
            FindNextInEditor(backwards: false);
            return;
        }

        if (options.Regex)
        {
            try
            {
                replacement = new Regex(query, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250))
                    .Replace(selected, replacement, 1);
            }
            catch (ArgumentException)
            {
                return;
            }
        }

        var start = _editor.SelectionStart;
        _editor.Document.Replace(start, selected.Length, replacement);
        _editor.Select(start + replacement.Length, 0);
        FindNextInEditor(backwards: false);
        UpdateFindCount();
    }

    private void ReplaceAllMatches()
    {
        var query = _findBox.Text ?? string.Empty;
        if (query.Length == 0)
        {
            return;
        }

        var options = CurrentFindOptions();
        if (options.Regex && !IsValidRegex(query))
        {
            return;
        }

        var (start, length) = FindScope();
        if (length == 0)
        {
            return;
        }

        var scope = _editor.Document.GetText(start, length);
        var replacement = _replaceBox.Text ?? string.Empty;
        var replaced = CoreTextSearch.ReplaceAll(scope, query, replacement, options);
        if (string.Equals(scope, replaced, StringComparison.Ordinal))
        {
            return;
        }

        _editor.Document.Replace(start, length, replaced);
        UpdateFindCount();
    }
}
