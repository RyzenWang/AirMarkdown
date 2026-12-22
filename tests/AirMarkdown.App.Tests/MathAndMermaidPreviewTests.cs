using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AirMarkdown.App.Preview;
using AirMarkdown.App.Services;
using AirMarkdown.App.Views;
using AirMarkdown.Core.Documents;
using Xunit;

namespace AirMarkdown.App.Tests;

public sealed class MathAndMermaidPreviewTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "AirMarkdownTests",
        Guid.NewGuid().ToString("N"));

    public MathAndMermaidPreviewTests() => Directory.CreateDirectory(_root);

    [AvaloniaFact]
    public async Task MathAndMermaidRenderInPreviewAndRebuildForDarkTheme()
    {
        var path = Path.Combine(_root, "math-and-mermaid.md");
        File.WriteAllText(path, """
            # Math and Mermaid

            Inline formula $E = mc^2$ in a sentence.

            $$
            \frac{a}{b} + \sqrt{x^2 + y^2}
            $$

            ```mermaid
            graph TD
                A[Start] --> B{Choice}
                B -->|Yes| C[Done]
                B -->|No| D[Retry]
            ```
            """);

        PreviewGraphics.ClearForTest();
        var services = new AppServices(Path.Combine(_root, "settings"), Path.Combine(_root, "drafts"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 900
        };
        window.Show();
        await window.OpenFileForTestAsync(path);
        await Task.Delay(500);
        Dispatcher.UIThread.RunJobs();

        var blocks = window.PreviewListForTest.ItemsSource!.Cast<MarkdownBlock>().ToArray();
        Assert.Contains(blocks, block => block.Kind == BlockKind.MathBlock);
        Assert.Contains(blocks, block => block.Kind == BlockKind.MermaidBlock);

        var preview = window.PreviewListForTest;
        var selectable = preview.GetVisualDescendants().OfType<SelectableTextBlock>().ToArray();
        Assert.Contains(
            selectable,
            block => block.Inlines?.OfType<InlineUIContainer>().Any() == true);
        var inlineImages = selectable
            .SelectMany(block => block.Inlines?.OfType<InlineUIContainer>() ?? [])
            .Select(container => container.Child)
            .OfType<Image>()
            .ToArray();
        Assert.NotEmpty(inlineImages);
        Assert.All(inlineImages, image => Assert.NotNull(image.Source));
        Assert.True(
            preview.GetVisualDescendants().OfType<Image>().Count(image => image.Source is not null) >= 2,
            "Expected rendered block math and Mermaid images in the preview.");
        Assert.True(PreviewGraphics.CountForTest >= 3);
        Capture(window, "math-mermaid-preview.png");

        services.SetTheme(ThemeService.DarkMode);
        await Task.Delay(150);
        Dispatcher.UIThread.RunJobs();
        await Task.Delay(250);
        Dispatcher.UIThread.RunJobs();

        Assert.True(
            preview.GetVisualDescendants().OfType<Image>().Count(image => image.Source is not null) >= 2,
            "Expected rendered math and Mermaid images after rebuilding for the dark theme.");
        Capture(window, "math-mermaid-preview-dark.png");

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task InvalidMermaidShowsSourceInsteadOfThrowing()
    {
        var path = Path.Combine(_root, "invalid-mermaid.md");
        File.WriteAllText(path, """
            # Broken diagram

            ```mermaid
            not a diagram
            ```
            """);
        var services = new AppServices(Path.Combine(_root, "settings-invalid"), Path.Combine(_root, "drafts-invalid"));
        services.SetLanguage(LocalizationService.English);
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1000,
            Height = 700
        };
        window.Show();
        await window.OpenFileForTestAsync(path);
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();

        var text = string.Join(
            "\n",
            window.PreviewListForTest.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text));
        Assert.Contains("not a diagram", text);
        Assert.Contains("Could not render", text);

        window.Close();
        services.Dispose();
    }

    private static void Capture(Window window, string fileName)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var output = Path.Combine(
            FindRepoRoot() ?? Path.GetTempPath(),
            "artifacts",
            "screenshots",
            fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using var stream = File.Create(output);
        frame.Save(stream, new PngBitmapEncoderOptions());
        Assert.True(new FileInfo(output).Length > 1000);
    }

    private static string? FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "AirMarkdown.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // Best effort, matching the other render tests.
        }
    }
}
