using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Export;
using AirMarkdown.Core.Files;

namespace AirMarkdown.Core.Tests;

public sealed class LocalImageMirrorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AirMarkdownTests", Guid.NewGuid().ToString("N"));

    public LocalImageMirrorTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void ResolvesRawGitHubUrlToSiblingRepository()
    {
        var blog = Path.Combine(_root, "_blog");
        var imageDirectory = Path.Combine(_root, "AirGlance", "docs", "design");
        Directory.CreateDirectory(blog);
        Directory.CreateDirectory(imageDirectory);
        var image = Path.Combine(imageDirectory, "implemented-hover.webp");
        File.WriteAllBytes(image, [1, 2, 3]);

        var resolved = LocalImageMirror.TryResolve(
            "https://raw.githubusercontent.com/RyzenWang/AirGlance/main/docs/design/implemented-hover.webp",
            blog);

        Assert.Equal(Path.GetFullPath(image), resolved);
    }

    [Fact]
    public void ResolvesGitHubBlobUrlToSiblingRepository()
    {
        var blog = Path.Combine(_root, "_blog");
        var imageDirectory = Path.Combine(_root, "AirPDF", "docs");
        Directory.CreateDirectory(blog);
        Directory.CreateDirectory(imageDirectory);
        var image = Path.Combine(imageDirectory, "reading-light.png");
        File.WriteAllBytes(image, [1]);

        var resolved = LocalImageMirror.TryResolve(
            "https://github.com/RyzenWang/AirPDF/blob/main/docs/reading-light.png",
            blog);

        Assert.Equal(Path.GetFullPath(image), resolved);
    }

    [Fact]
    public void ReturnsNullWhenRepositoryIsNotLocal()
    {
        var blog = Path.Combine(_root, "_blog");
        Directory.CreateDirectory(blog);

        var resolved = LocalImageMirror.TryResolve(
            "https://raw.githubusercontent.com/RyzenWang/NoSuchRepo/main/docs/x.png",
            blog);

        Assert.Null(resolved);
    }

    [Fact]
    public void RejectsTraversalAndNonGitHubUrls()
    {
        var blog = Path.Combine(_root, "_blog");
        Directory.CreateDirectory(blog);

        Assert.Null(LocalImageMirror.TryResolve(
            "https://raw.githubusercontent.com/RyzenWang/AirGlance/main/../../secret.png",
            blog));
        Assert.Null(LocalImageMirror.TryResolve(
            "https://example.com/AirGlance/docs/x.png",
            blog));
        Assert.Null(LocalImageMirror.TryResolve("relative.png", blog));
    }

    [Fact]
    public void HtmlExportEmbedsMirroredGitHubImage()
    {
        var blog = Path.Combine(_root, "_blog");
        var imageDirectory = Path.Combine(_root, "AirGlance", "docs", "design");
        Directory.CreateDirectory(blog);
        Directory.CreateDirectory(imageDirectory);
        File.WriteAllBytes(Path.Combine(imageDirectory, "pixel.png"), Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAFgwJ/lK3Z3wAAAABJRU5ErkJggg=="));

        var document = new MarkdownParser().Parse(
            "![pixel](https://raw.githubusercontent.com/RyzenWang/AirGlance/main/docs/design/pixel.png)\n");
        var result = HtmlExporter.Export(
            document,
            new HtmlExportOptions("post", "en", blog, blog));

        Assert.Contains("src=\"data:image/png;base64,", result.Html);
        Assert.DoesNotContain("src=\"https://raw.githubusercontent.com", result.Html);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // Best effort.
        }
    }
}
