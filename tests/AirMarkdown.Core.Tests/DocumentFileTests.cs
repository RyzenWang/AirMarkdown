using System.Text;
using AirMarkdown.Core.Files;
using Xunit;

namespace AirMarkdown.Core.Tests;

public sealed class DocumentFileTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AirMarkdownTests", Guid.NewGuid().ToString("N"));

    public DocumentFileTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void LoadDetectsUtf8BomAndCrlf()
    {
        var path = Path.Combine(_root, "a.md");
        File.WriteAllBytes(path, [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("hello\r\nworld")]);

        var document = DocumentFile.Load(path);

        Assert.Equal(TextEncodingKind.Utf8Bom, document.Encoding);
        Assert.Equal(NewlineText.CrLf, document.Newline);
        Assert.Equal("hello\r\nworld", document.Text);
        Assert.False(document.IsReadOnly);
    }

    [Fact]
    public void LoadDetectsUtf16LittleEndianWithoutBom()
    {
        var path = Path.Combine(_root, "b.md");
        File.WriteAllBytes(path, new UnicodeEncoding(bigEndian: false, byteOrderMark: false).GetBytes("hello world"));

        var document = DocumentFile.Load(path);

        Assert.Equal(TextEncodingKind.Utf16Le, document.Encoding);
        Assert.Equal("hello world", document.Text);
    }

    [Fact]
    public void SavePreservesUtf16AndCrlf()
    {
        var path = Path.Combine(_root, "c.md");
        File.WriteAllBytes(path, [0xFF, 0xFE, .. new UnicodeEncoding(false, false).GetBytes("one\r\ntwo")]);
        var loaded = DocumentFile.Load(path);

        var result = DocumentFile.Save(path, loaded.Text + "\nthree", loaded.Encoding, loaded.Newline);

        Assert.True(result.Success, result.Error);
        var bytes = File.ReadAllBytes(path);
        Assert.Equal(0xFF, bytes[0]);
        Assert.Equal(0xFE, bytes[1]);
        var text = new UnicodeEncoding(false, false).GetString(bytes, 2, bytes.Length - 2);
        Assert.Equal("one\r\ntwo\r\nthree", text);
    }

    [Fact]
    public void NewFileIsUtf8WithoutBom()
    {
        var path = Path.Combine(_root, "new.md");

        var result = DocumentFile.Save(path, "first\n", TextEncodingKind.Utf8, NewlineText.Lf);

        Assert.True(result.Success, result.Error);
        Assert.True(result.CreatedFile);
        var bytes = File.ReadAllBytes(path);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        Assert.Equal("first\n", Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void SaveReplacesExistingFileWithoutLeavingTempFiles()
    {
        var path = Path.Combine(_root, "d.md");
        File.WriteAllText(path, "old");
        var loaded = DocumentFile.Load(path);

        var result = DocumentFile.Save(path, "new", loaded.Encoding, loaded.Newline);

        Assert.True(result.Success, result.Error);
        Assert.Equal("new", File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
        Assert.Empty(Directory.GetFiles(_root, ".*.tmp"));
    }

    [Fact]
    public void ExternalModificationIsDetected()
    {
        var path = Path.Combine(_root, "e.md");
        File.WriteAllText(path, "one");
        var loaded = DocumentFile.Load(path);

        File.WriteAllText(path, "two two");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(2));

        Assert.True(loaded.HasChangedOnDisk());
    }

    [Fact]
    public void ReadOnlyAttributeIsReported()
    {
        var path = Path.Combine(_root, "f.md");
        File.WriteAllText(path, "read only");
        File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
        try
        {
            var loaded = DocumentFile.Load(path);
            Assert.True(loaded.IsReadOnly);
        }
        finally
        {
            File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
        }
    }

    [Fact]
    public void LargeFilesAreMarkedReadOnlyMode()
    {
        var path = Path.Combine(_root, "large.md");
        using (var stream = File.Create(path))
        {
            stream.SetLength(DocumentFile.EditableByteLimit + 1);
        }

        var loaded = DocumentFile.Load(path);

        Assert.True(loaded.IsTooLarge);
    }

    [Theory]
    [InlineData("a\r\nb", "\r\n")]
    [InlineData("a\nb", "\n")]
    [InlineData("a\nb\r\nc", "\n")]
    [InlineData("no newline", "\n")]
    public void NewlineDetectionPicksTheFirstLineEnding(string text, string expected)
    {
        Assert.Equal(expected, NewlineText.Detect(text));
    }

    [Fact]
    public void NormalizeAndApplyAreInverseForTheDetectedStyle()
    {
        const string text = "a\r\nb\rc\n";
        Assert.Equal("a\nb\nc\n", NewlineText.Normalize(text));
        Assert.Equal("a\r\nb\r\nc\r\n", NewlineText.Apply(text, NewlineText.CrLf));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // Test cleanup is best effort.
        }
    }
}
