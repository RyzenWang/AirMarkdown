using AirMarkdown.Core.Files;
using Xunit;

namespace AirMarkdown.Core.Tests;

public sealed class PastedImageTests
{
    [Fact]
    public void AssetsGoNextToTheDocument()
    {
        var folder = PastedImage.AssetsFolderFor(@"F:\notes\daily.md", @"F:\elsewhere");

        Assert.Equal(Path.Combine(@"F:\notes", PastedImage.AssetsFolderName), folder);
    }

    [Fact]
    public void UntitledDocumentFallsBackToTheOpenFolder()
    {
        var folder = PastedImage.AssetsFolderFor(null, @"F:\notes");

        Assert.Equal(Path.Combine(@"F:\notes", PastedImage.AssetsFolderName), folder);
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
        var documentDirectory = Path.Combine(Path.GetTempPath(), "notes");
        var image = Path.Combine(documentDirectory, "assets", "pasted-1.png");

        Assert.Equal("assets/pasted-1.png", PastedImage.ToMarkdownDestination(documentDirectory, image));
    }

    [Fact]
    public void DestinationWithSpacesIsAngleBracketed()
    {
        var documentDirectory = Path.Combine(Path.GetTempPath(), "my notes");
        var image = Path.Combine(documentDirectory, "assets", "a b.png");

        Assert.Equal("<assets/a b.png>", PastedImage.ToMarkdownDestination(documentDirectory, image));
    }
}
