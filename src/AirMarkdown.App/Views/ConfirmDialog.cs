using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Views;

/// <summary>A destructive confirmation with a Delete / Cancel pair.</summary>
public sealed class ConfirmDialog : Window
{
    private ConfirmDialog(AppServices services, string titleKey, string message)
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

        var body = new SelectableTextBlock
        {
            Text = message,
            FontSize = 14,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 0)
        };
        stack.Children.Add(body);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 20, 0, 0)
        };
        var cancel = new Button { Content = Text("L.Cancel"), MinWidth = 84 };
        cancel.Classes.Add("ghost");
        cancel.Click += (_, _) => Close(false);
        var remove = new Button { Content = Text("L.Delete"), MinWidth = 84 };
        remove.Classes.Add("primary");
        remove.Click += (_, _) => Close(true);
        buttons.Children.Add(cancel);
        buttons.Children.Add(remove);
        stack.Children.Add(buttons);

        Content = stack;
        Opened += (_, _) => cancel.Focus();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close(false);
            }
        };
    }

    public static Task<bool> ShowAsync(Window owner, AppServices services, string titleKey, string message)
    {
        var dialog = new ConfirmDialog(services, titleKey, message);
        return dialog.ShowDialog<bool>(owner);
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}
