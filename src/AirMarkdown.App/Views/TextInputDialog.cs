using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Views;

/// <summary>A small one-line prompt used for new file names and renames.</summary>
public sealed class TextInputDialog : Window
{
    private readonly TextBox _input;
    private readonly TextBlock _error;

    private TextInputDialog(AppServices services, string titleKey, string initial)
    {
        Title = services.Localization.T(titleKey);
        Width = 440;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = ThemeResources.Brush("Paper", Color.Parse("#F1EEE7"));

        var stack = new StackPanel { Spacing = 0, Margin = new Thickness(24) };
        var title = new TextBlock { FontSize = 18, FontWeight = FontWeight.SemiBold };
        LocalizationService.BindText(title, titleKey);
        stack.Children.Add(title);

        _input = new TextBox
        {
            Text = initial,
            Margin = new Thickness(0, 14, 0, 0),
            Height = 36
        };
        _input.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                Submit();
            }
        };
        stack.Children.Add(_input);

        _error = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeResources.Brush("Caution", Color.Parse("#B26B1F")),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
            IsVisible = false
        };
        stack.Children.Add(_error);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 20, 0, 0)
        };
        var cancel = new Button { Content = Text("L.Cancel"), MinWidth = 84 };
        cancel.Classes.Add("ghost");
        cancel.Click += (_, _) => Close(null);
        var ok = new Button { Content = Text("L.Save"), MinWidth = 84 };
        ok.Classes.Add("primary");
        ok.Click += (_, _) => Submit();
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        stack.Children.Add(buttons);

        Content = stack;
        Opened += (_, _) =>
        {
            _input.Focus();
            _input.SelectAll();
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close(null);
            }
        };
    }

    public static Task<string?> ShowAsync(Window owner, AppServices services, string titleKey, string initial)
    {
        var dialog = new TextInputDialog(services, titleKey, initial);
        return dialog.ShowDialog<string?>(owner);
    }

    private void Submit()
    {
        var text = _input.Text?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            _error.Text = " ";
            _error.IsVisible = true;
            return;
        }

        Close(text);
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}
