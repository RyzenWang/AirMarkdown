using AirMarkdown.Core.Files;
using Xunit;

namespace AirMarkdown.Core.Tests;

public sealed class PastedImageTests
{
    private static string TempPath(params string[] parts) =>
        Path.Combine([Path.GetTempPath(), .. parts]);

    [Fact]
    public void AssetsGoNextToTheDocument()
    {
        var documentDirectory = TempPath("notes");
        var document = Path.Combine(documentDirectory, "daily.md");
        var elsewhere = TempPath("elsewhere");

        var folder = PastedImage.AssetsFolderFor(document, elsewhere);

        Assert.Equal(Path.Combine(documentDirectory, PastedImage.AssetsFolderName), folder);
    }

    [Fact]
    public void UntitledDocumentFallsBackToTheOpenFolder()
    {
        var folder = TempPath("notes");

        var assets = PastedImage.AssetsFolderFor(null, folder);

        Assert.Equal(Path.Combine(folder, PastedImage.AssetsFolderName), assets);
    }

    [Fact]
    public void NoDocumentAndNoFolderHasNoTarget()
    {
        Assert.Null(PastedImage.AssetsFolderFor(null, null));
        Assert.Null(PastedImage.AssetsFolderFor("", ""));
    }

    [Fact]
    public void FileNameUsesLocalTimeAndAnOptionalSequence()
    {
        var moment = new DateTime(2026, 12, 1, 22, 7, 9, DateTimeKind.Local);

        Assert.Equal("pasted-20261201-220709.png", PastedImage.BuildFileName(moment));
        Assert.Equal("pasted-20261201-220709-2.png", PastedImage.BuildFileName(moment, 2));
    }

    [Fact]
    public void DestinationIsRelativeWithForwardSlashes()
    {
        var documentDirectory = TempPath("notes");
        var image = Path.Combine(documentDirectory, "assets", "pasted-1.png");

        Assert.Equal("assets/pasted-1.png", PastedImage.ToMarkdownDestination(documentDirectory, image));
    }

    [Fact]
    public void DestinationWithSpacesIsAngleBracketed()
    {
        var documentDirectory = TempPath("my notes");
        var image = Path.Combine(documentDirectory, "assets", "a b.png");

        Assert.Equal("<assets/a b.png>", PastedImage.ToMarkdownDestination(documentDirectory, image));
    }
}
