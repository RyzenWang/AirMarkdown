using Avalonia.Media;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private void OnPreviewImageZoom(IImage image)
    {
        _ = ImageZoomWindow.ShowAsync(this, image);
    }
}
