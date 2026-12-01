using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Views;

public sealed class ExportDoneDialog : Window
{
    private ExportDoneDialog(AppServices services, string path, bool relativeImages, int linkedImages)
    {
        Title = services.Localization.T("L.ExportHtml");
        Width = 520;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = ThemeResources.Brush("Paper", Color.Parse("#F1EEE7"));

        var stack = new StackPanel { Spacing = 0, Margin = new Thickness(24) };
        var title = new TextBlock { FontSize = 18, FontWeight = FontWeight.SemiBold };
        LocalizationService.BindText(title, "L.ExportHtml");
        stack.Children.Add(title);

        var message = new SelectableTextBlock
        {
            Text = services.Localization.Format("L.ExportDone", path),
            FontSize = 14,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 0)
        };
        stack.Children.Add(message);

        if (relativeImages)
        {
            var note = new TextBlock
            {
                Text = services.Localization.T("L.ExportRelativeImages"),
                FontSize = 12,
                Foreground = ThemeResources.Brush("Caution", Color.Parse("#B26B1F")),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0)
            };
            stack.Children.Add(note);
        }

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 22, 0, 0)
        };
        var openFolder = new Button { Content = Text("L.OpenFolderLocation"), MinWidth = 140, Height = 40 };
        openFolder.Classes.Add("ghost");
        openFolder.Click += (_, _) => AppServices.OpenFolderInShell(path);
        var close = new Button { Content = Text("L.Close"), MinWidth = 84 };
        close.Classes.Add("primary");
        close.Click += (_, _) => Close();
        buttons.Children.Add(openFolder);
        buttons.Children.Add(close);
        stack.Children.Add(buttons);
        Content = stack;
        Opened += (_, _) => close.Focus();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
    }

    public static Task ShowAsync(Window owner, AppServices services, string path, bool relativeImages, int linkedImages)
    {
        var dialog = new ExportDoneDialog(services, path, relativeImages, linkedImages);
        return dialog.ShowDialog(owner);
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}
