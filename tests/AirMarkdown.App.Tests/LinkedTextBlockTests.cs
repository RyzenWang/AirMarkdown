using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using AirMarkdown.App.Preview;
using AirMarkdown.Core.Documents;
using Xunit;

namespace AirMarkdown.App.Tests;

public sealed class LinkedTextBlockTests
{
    [AvaloniaFact]
    public void LeftClickOnLinkOpensIt()
    {
        string? opened = null;
        var block = new LinkedTextBlock(
            PreviewPalette.Create(),
            [new InlineRun { Kind = InlineKind.Link, Text = "click me", Url = "https://example.com" }],
            url => opened = url)
        {
            FontSize = 16
        };

        var window = new Window { Content = block, Width = 400, Height = 160 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var point = block.TranslatePoint(new Point(10, 10), window);
        Assert.NotNull(point);
        window.MouseDown(point!.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("https://example.com", opened);
        window.Close();
    }
}
