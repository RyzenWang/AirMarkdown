using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private FolderEntry? _fileDragEntry;
    private IPointer? _fileDragPointer;
    private Point _fileDragStart;
    private bool _fileDragging;
    private ListBoxItem? _fileDropHighlight;

    private void OnFileListPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is not Visual source ||
            !e.GetCurrentPoint(_fileList).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var toggle = source is Border border && border.Classes.Contains("folderToggle")
            ? border
            : source.GetVisualAncestors().OfType<Border>()
                .FirstOrDefault(candidate => candidate.Classes.Contains("folderToggle"));
        if (toggle?.Tag is string folderPath)
        {
            e.Handled = true;
            ToggleFolderExpansion(folderPath);
            return;
        }

        if (source.GetVisualAncestors().OfType<Button>().Any())
        {
            return;
        }

        var entry = FolderEntryAt(e.GetPosition(_fileList));
        if (entry is null || entry.IsDirectory)
        {
            return;
        }

        _fileDragEntry = entry;
        _fileDragPointer = e.Pointer;
        _fileDragStart = e.GetPosition(_fileList);
        _fileDragging = false;
    }

    private void OnFileListPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_fileDragEntry is null || _fileList is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(_fileList).Properties.IsLeftButtonPressed)
        {
            ResetFileDrag();
            return;
        }

        var position = e.GetPosition(_fileList);
        if (!_fileDragging)
        {
            if (Math.Abs(position.X - _fileDragStart.X) < 6 &&
                Math.Abs(position.Y - _fileDragStart.Y) < 6)
            {
                return;
            }

            _fileDragging = true;
            e.Pointer.Capture(_fileList);
        }

        e.Handled = true;
        SetFileDropTarget(FolderEntryAt(position));
    }

    private void OnFileListPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_fileDragEntry is null)
        {
            return;
        }

        var dragging = _fileDragging;
        var source = _fileDragEntry;
        var target = dragging ? FolderEntryAt(e.GetPosition(_fileList)) : null;
        ResetFileDrag();
        if (!dragging)
        {
            return;
        }

        e.Handled = true;
        if (target is { IsDirectory: true } && !ReferenceEquals(target, source))
        {
            _ = MoveFileAsync(source, target);
        }
    }

    private void ResetFileDrag()
    {
        ClearFileDropHighlight();
        if (_fileDragging && _fileDragPointer is not null)
        {
            _fileDragPointer.Capture(null);
        }

        _fileDragging = false;
        _fileDragEntry = null;
        _fileDragPointer = null;
    }

    private void SetFileDropTarget(FolderEntry? entry)
    {
        ClearFileDropHighlight();
        if (!_fileDragging || entry is null || !entry.IsDirectory ||
            ReferenceEquals(entry, _fileDragEntry))
        {
            return;
        }

        var index = _visibleFolderEntries.IndexOf(entry);
        if (index < 0 || _fileList.ContainerFromIndex(index) is not ListBoxItem container)
        {
            return;
        }

        container.Classes.Add("dropTarget");
        _fileDropHighlight = container;
    }

    private void ClearFileDropHighlight()
    {
        if (_fileDropHighlight is not null)
        {
            _fileDropHighlight.Classes.Remove("dropTarget");
            _fileDropHighlight = null;
        }
    }

    private FolderEntry? FolderEntryAt(Point point)
    {
        if (_fileList is null)
        {
            return null;
        }

        for (var index = 0; index < _visibleFolderEntries.Count; index++)
        {
            if (_fileList.ContainerFromIndex(index) is not ListBoxItem container)
            {
                continue;
            }

            var origin = container.TranslatePoint(new Point(0, 0), _fileList);
            if (origin is null)
            {
                continue;
            }

            var bounds = new Rect(origin.Value, container.Bounds.Size);
            if (bounds.Contains(point))
            {
                return _visibleFolderEntries[index];
            }
        }

        return null;
    }
}
