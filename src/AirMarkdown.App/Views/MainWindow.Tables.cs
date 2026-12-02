using AirMarkdown.Core.Documents;

namespace AirMarkdown.App.Views;

public partial class MainWindow
{
    private sealed record TableSource(List<List<string>> Rows, List<TableColumnAlignment> Alignments);

    private MarkdownBlock? TableAtCaret()
    {
        var caret = _editor.CaretOffset;
        return _document.Blocks.LastOrDefault(block =>
            block.Kind == BlockKind.Table &&
            block.Start >= 0 &&
            caret >= block.Start &&
            caret <= block.Start + block.Length);
    }

    private TableSource? ReadTable(MarkdownBlock block)
    {
        var text = _editor.Document.GetText(block.Start, block.Length).ReplaceLineEndings("\n");
        var lines = text.Split('\n').Where(line => line.Trim().Length > 0).ToList();
        if (lines.Count < 2)
        {
            return null;
        }

        var rows = lines.Select(SplitTableRow).ToList();
        var columnCount = Math.Max(rows[0].Count, rows[1].Count);
        foreach (var row in rows)
        {
            while (row.Count < columnCount)
            {
                row.Add(string.Empty);
            }
        }

        var alignments = rows[1].Select(ParseAlignment).ToList();
        return new TableSource(rows, alignments);
    }

    private void WriteTable(MarkdownBlock block, TableSource table)
    {
        var lines = new List<string>(table.Rows.Count + 1)
        {
            FormatTableRow(table.Rows[0])
        };
        lines.Add("| " + string.Join(" | ", table.Alignments.Select(AlignmentMarker)) + " |");
        for (var i = 2; i < table.Rows.Count; i++)
        {
            lines.Add(FormatTableRow(table.Rows[i]));
        }

        var relativeCaret = Math.Clamp(_editor.CaretOffset - block.Start, 0, block.Length);
        var replacement = string.Join('\n', lines);
        _editor.Document.Replace(block.Start, block.Length, replacement);
        _editor.CaretOffset = Math.Clamp(block.Start + relativeCaret, block.Start, block.Start + replacement.Length);
        _editor.Focus();
    }

    private int TableRowIndex(MarkdownBlock block)
    {
        var caret = Math.Max(block.Start, Math.Min(_editor.CaretOffset, block.Start + block.Length));
        var startLine = _editor.Document.GetLineByOffset(block.Start);
        var caretLine = _editor.Document.GetLineByOffset(caret);
        return caretLine.LineNumber - startLine.LineNumber;
    }

    private int TableColumnIndex(MarkdownBlock block)
    {
        var caret = Math.Max(block.Start, Math.Min(_editor.CaretOffset, block.Start + block.Length));
        var line = _editor.Document.GetLineByOffset(caret);
        var lineText = _editor.Document.GetText(line);
        var offset = caret - line.Offset;
        var pipes = 0;
        for (var i = 0; i < Math.Min(offset, lineText.Length); i++)
        {
            if (lineText[i] == '|')
            {
                pipes++;
            }
        }

        var table = ReadTable(block);
        var columns = Math.Max(1, table?.Alignments.Count ?? 1);
        return Math.Clamp(pipes - 1, 0, columns - 1);
    }

    private void AddTableRow()
    {
        if (TableAtCaret() is not { } table || ReadTable(table) is not { } source)
        {
            return;
        }

        var row = TableRowIndex(table);
        var insertAt = row < 2 ? 2 : Math.Min(source.Rows.Count, row + 1);
        source.Rows.Insert(insertAt, Enumerable.Repeat(string.Empty, source.Alignments.Count).ToList());
        WriteTable(table, source);
    }

    private void RemoveTableRow()
    {
        if (TableAtCaret() is not { } table || ReadTable(table) is not { } source)
        {
            return;
        }

        var row = TableRowIndex(table);
        if (row >= 2 && row < source.Rows.Count)
        {
            source.Rows.RemoveAt(row);
            WriteTable(table, source);
        }
    }

    private void AddTableColumn()
    {
        if (TableAtCaret() is not { } table || ReadTable(table) is not { } source)
        {
            return;
        }

        var column = TableColumnIndex(table);
        foreach (var row in source.Rows)
        {
            row.Insert(Math.Min(column, row.Count), string.Empty);
        }

        source.Alignments.Insert(Math.Min(column, source.Alignments.Count), TableColumnAlignment.None);
        WriteTable(table, source);
    }

    private void RemoveTableColumn()
    {
        if (TableAtCaret() is not { } table || ReadTable(table) is not { } source ||
            source.Alignments.Count <= 1)
        {
            return;
        }

        var column = TableColumnIndex(table);
        foreach (var row in source.Rows)
        {
            if (column < row.Count)
            {
                row.RemoveAt(column);
            }
        }

        source.Alignments.RemoveAt(Math.Min(column, source.Alignments.Count - 1));
        WriteTable(table, source);
    }

    private void CycleTableAlignment()
    {
        if (TableAtCaret() is not { } table || ReadTable(table) is not { } source)
        {
            return;
        }

        var column = TableColumnIndex(table);
        source.Alignments[column] = source.Alignments[column] switch
        {
            TableColumnAlignment.None => TableColumnAlignment.Left,
            TableColumnAlignment.Left => TableColumnAlignment.Center,
            TableColumnAlignment.Center => TableColumnAlignment.Right,
            _ => TableColumnAlignment.None
        };
        WriteTable(table, source);
    }

    private static List<string> SplitTableRow(string line)
    {
        var trimmed = line.Trim();
        if (trimmed.StartsWith('|'))
        {
            trimmed = trimmed[1..];
        }

        if (trimmed.EndsWith('|'))
        {
            trimmed = trimmed[..^1];
        }

        return trimmed.Split('|').Select(cell => cell.Trim()).ToList();
    }

    private static string FormatTableRow(IReadOnlyList<string> cells) =>
        "| " + string.Join(" | ", cells) + " |";

    private static TableColumnAlignment ParseAlignment(string cell)
    {
        var marker = cell.Trim();
        var left = marker.StartsWith(':');
        var right = marker.EndsWith(':');
        return (left, right) switch
        {
            (true, true) => TableColumnAlignment.Center,
            (true, false) => TableColumnAlignment.Left,
            (false, true) => TableColumnAlignment.Right,
            _ => TableColumnAlignment.None
        };
    }

    private static string AlignmentMarker(TableColumnAlignment alignment) => alignment switch
    {
        TableColumnAlignment.Left => ":---",
        TableColumnAlignment.Center => ":---:",
        TableColumnAlignment.Right => "---:",
        _ => "---"
    };
}
