using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    /// <summary>
    /// Ctrl+V. An image on the clipboard is written next to the document and linked; anything
    /// else is inserted as text. The editor's own paste is not used because deciding between
    /// the two needs an async clipboard read, which a key handler cannot wait for.
    /// </summary>
    private async Task PasteAsync()
    {
        if (_editor.IsReadOnly || _tooLarge)
        {
            return;
        }

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            return;
        }

        try
        {
            if (await TryPasteImageAsync(clipboard))
            {
                return;
            }

            var text = await clipboard.TryGetTextAsync();
            if (!string.IsNullOrEmpty(text))
            {
                if (HtmlPasteConverter.LooksLikeHtml(text))
                {
                    text = HtmlPasteConverter.Convert(text);
                }

                InsertPastedText(text);
            }
        }
        catch (Exception exception)
        {
            CrashLog.Write("paste", exception);
            SetStatusMessage(_services.Localization.T("L.PasteFailed"), success: false);
        }
    }

    private async Task<bool> TryPasteImageAsync(IClipboard clipboard)
    {
        using var bitmap = await clipboard.TryGetBitmapAsync();
        if (bitmap is null)
        {
            return false;
        }

        var assets = PastedImage.AssetsFolderFor(_path, _folder);
        if (assets is null)
        {
            // The user meant to paste an image; consuming the paste without a word would be worse.
            SetStatusMessage(_services.Localization.T("L.PasteNeedsSave"), success: false);
            return true;
        }

        var documentDirectory = _path is not null
            ? Path.GetDirectoryName(Path.GetFullPath(_path))
            : _folder;
        if (string.IsNullOrEmpty(documentDirectory))
        {
            SetStatusMessage(_services.Localization.T("L.PasteNeedsSave"), success: false);
            return true;
        }

        Directory.CreateDirectory(assets);
        var imagePath = NextPastedImagePath(assets);
        bitmap.Save(imagePath, new PngBitmapEncoderOptions());

        var destination = PastedImage.ToMarkdownDestination(documentDirectory, imagePath);
        var alt = _services.Localization.T("L.PastedImageAlt");
        InsertPastedText($"![{alt}]({destination})");
        SetStatusMessage(_services.Localization.T("L.ImagePasted"), success: true);
        return true;
    }

    /// <summary>Two pastes inside the same second must not overwrite each other.</summary>
    private static string NextPastedImagePath(string assetsFolder)
    {
        var now = DateTime.Now;
        var path = Path.Combine(assetsFolder, PastedImage.BuildFileName(now));
        for (var sequence = 2; File.Exists(path) && sequence < 100; sequence++)
        {
            path = Path.Combine(assetsFolder, PastedImage.BuildFileName(now, sequence));
        }

        return path;
    }

    /// <summary>Image files dragged onto the window become links instead of documents.</summary>
    internal static bool IsImagePath(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension is ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp" or ".svg" or ".bmp";
    }

    /// <summary>Inserts a link to an existing image next to the document (drag and drop).</summary>
    internal void InsertImageFile(string imagePath)
    {
        if (_editor.IsReadOnly)
        {
            return;
        }

        if (_path is null)
        {
            SetStatusMessage(_services.Localization.T("L.PasteNeedsSave"), success: false);
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(_path));
        if (string.IsNullOrEmpty(directory))
        {
            SetStatusMessage(_services.Localization.T("L.PasteNeedsSave"), success: false);
            return;
        }

        var destination = PastedImage.ToMarkdownDestination(directory, imagePath);
        var alt = Path.GetFileNameWithoutExtension(imagePath);
        InsertPastedText($"![{alt}]({destination})");
        SetStatusMessage(_services.Localization.T("L.ImageInserted"), success: true);
    }

    private void InsertPastedText(string text)
    {
        var normalized = text.ReplaceLineEndings("\n");
        var start = _editor.SelectionStart;
        _editor.Document.Replace(start, _editor.SelectionLength, normalized);
        _editor.CaretOffset = start + normalized.Length;
        _editor.Focus();
    }
}
