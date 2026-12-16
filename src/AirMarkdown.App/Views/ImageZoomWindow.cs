using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace AirMarkdown.App.Views;

/// <summary>A lightweight click-to-zoom view for images in the preview.</summary>
public sealed class ImageZoomWindow : Window
{
    public ImageZoomWindow(IImage source)
    {
        Width = 960;
        Height = 720;
        MinWidth = 480;
        MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Title = "AirMarkdown";
        Background = new SolidColorBrush(Color.Parse("#0B1220"));

        var image = new Image
        {
            Source = source,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(28)
        };
        Content = image;

        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        DoubleTapped += (_, _) => Close();
    }

    public static Task ShowAsync(Window owner, IImage source)
    {
        var window = new ImageZoomWindow(source);
        return window.ShowDialog(owner);
    }
}
