using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Preview;

/// <summary>Turns one immutable block into one Avalonia control tree.</summary>
public static class PreviewFactory
{
    private const double TextWidth = 720;
    private static readonly Thickness PreviewBlockMargin = new(0, 0, 0, 14);
    private static readonly Dictionary<string, CodeToken[][]> CodeHighlightCache = new(StringComparer.Ordinal);
    private const int MaxCachedCodeBlocks = 256;
    // Code blocks keep the deep navy surface from the Clear Air design in both themes,
    // so their text, token colours and chrome use a dedicated light-on-dark palette
    // instead of the light-theme ink brushes.
    private static readonly IBrush CodeInk = new SolidColorBrush(Color.Parse("#DCEAFE"));
    private static readonly IBrush CodeMuted = new SolidColorBrush(Color.Parse("#8CA5C8"));
    private static readonly IBrush CodeKeyword = new SolidColorBrush(Color.Parse("#8DB6FF"));
    private static readonly IBrush CodeString = new SolidColorBrush(Color.Parse("#8FE4C3"));
    private static readonly IBrush CodeNumber = new SolidColorBrush(Color.Parse("#F2C47E"));
    private static readonly IBrush CodeBorder = new SolidColorBrush(Color.Parse("#18314F"));

    public static Control Create(MarkdownBlock block, PreviewContext context)
    {
        var control = block.Kind switch
        {
            BlockKind.Heading => CreateHeading(block, context),
            BlockKind.Paragraph => CreateParagraph(block, context),
            BlockKind.ListItem => CreateListItem(block, context),
            BlockKind.CodeBlock => CreateCodeBlock(block, context),
            BlockKind.Table => CreateTable(block, context),
            BlockKind.ThematicBreak => CreateRule(block, context),
            BlockKind.HtmlBlock => CreateHtmlBlock(block, context),
            BlockKind.Image => CreateImage(block, context),
            BlockKind.FrontMatter => CreateFrontMatter(block, context),
            BlockKind.FootnoteDefinition => CreateFootnoteDefinition(block, context),
            BlockKind.DefinitionTerm => CreateDefinitionTerm(block, context),
            BlockKind.DefinitionItem => CreateDefinitionItem(block, context),
            BlockKind.MathBlock => CreateMathBlock(block, context),
            BlockKind.MermaidBlock => CreateMermaidBlock(block, context),
            _ => CreateParagraph(block, context)
        };

        if (block.FootnoteContinuation || block.DefinitionContinuation)
        {
            control = new Border
            {
                Child = control,
                Padding = new Thickness(24, 0, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MaxWidth = TextWidth + 24
            };
        }

        return control;
    }

    private static Control CreateParagraph(MarkdownBlock block, PreviewContext context)
    {
        var text = NewText(block.Inlines, context, fontSize: 16, lineHeight: 28);
        text.Foreground = block.QuoteDepth > 0 ? context.Palette.InkSecondary : context.Palette.Ink;
        text.Margin = block.QuoteDepth > 0 ? new Thickness(0, 0, 0, 8) : new Thickness(0);

        var panel = new StackPanel { Spacing = 0 };
        panel.Children.Add(text);
        if (block.HasInlineHtml)
        {
            panel.Children.Add(Hint(context.HtmlHint, context));
        }

        var content = new Border
        {
            Child = panel,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = block.QuoteDepth > 0 ? default : PreviewBlockMargin
        };
        return ApplyContext(content, block, context);
    }

    private static Control CreateHeading(MarkdownBlock block, PreviewContext context)
    {
        var size = block.Level switch
        {
            1 => 30d,
            2 => 24d,
            3 => 20d,
            4 => 17.5d,
            5 => 15.5d,
            _ => 14.5d
        };

        var text = NewText(block.Inlines, context, size, size * 1.2);
        text.FontWeight = FontWeight.Bold;
        text.FontFamily = context.Palette.UiFont;
        text.LetterSpacing = -0.6;
        text.Foreground = context.Palette.Ink;
        text.Margin = new Thickness(0, block.Level == 1 ? 10 : 18, 0, 10);

        var content = new Border
        {
            Child = text,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 2)
        };
        return ApplyContext(content, block, context);
    }

    private static Control CreateListItem(MarkdownBlock block, PreviewContext context)
    {
        var text = NewText(block.Inlines, context, 16, 28);
        text.Foreground = block.QuoteDepth > 0 ? context.Palette.InkSecondary : context.Palette.Ink;

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("26,*")
        };

        Control marker;
        if (block.IsTask)
        {
            var checkbox = new CheckBox
            {
                IsChecked = block.TaskChecked,
                IsEnabled = !context.ReadOnly,
                Focusable = true,
                Cursor = new Cursor(StandardCursorType.Hand),
                Margin = new Thickness(0, 3, 0, 0),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            AutomationProperties.SetName(checkbox, context.TaskToggleHint);
            HoverTip.Attach(checkbox, context.TaskToggleHint);
            checkbox.Click += (_, _) => context.OnToggleTask(block);
            marker = checkbox;
        }
        else
        {
            marker = new TextBlock
            {
                Text = block.Marker ?? string.Empty,
                FontFamily = context.Palette.MonoFont,
                FontSize = 13,
                Foreground = context.Palette.InkTertiary,
                Margin = new Thickness(0, 5, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
        }

        grid.Children.Add(marker);
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var content = new Border
        {
            Child = grid,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, block.IsLoose ? 8 : 3)
        };

        if (block.ListDepth > 1)
        {
            content = new Border
            {
                Child = content,
                Padding = new Thickness((block.ListDepth - 1) * 24, 0, 0, 0)
            };
        }

        return ApplyContext(content, block, context);
    }

    private static Control CreateCodeBlock(MarkdownBlock block, PreviewContext context)
    {
        var palette = context.Palette;
        var codeText = new SelectableTextBlock
        {
            FontFamily = palette.MonoFont,
            FontSize = 13,
            LineHeight = 21,
            Foreground = CodeInk,
            TextWrapping = context.WrapCodeBlocks ? TextWrapping.Wrap : TextWrapping.NoWrap
        };

        var highlighted = HighlightLines(block);
        for (var lineIndex = 0; lineIndex < highlighted.Length; lineIndex++)
        {
            foreach (var token in highlighted[lineIndex])
            {
                var run = new Run(token.Text)
                {
                    Foreground = TokenBrush(token.Kind)
                };
                if (token.Kind == CodeTokenKind.Comment)
                {
                    run.FontStyle = FontStyle.Italic;
                }
                else if (token.Kind is CodeTokenKind.Keyword or CodeTokenKind.Tag)
                {
                    run.FontWeight = FontWeight.SemiBold;
                }

                codeText.Inlines!.Add(run);
            }

            if (lineIndex < highlighted.Length - 1)
            {
                codeText.Inlines!.Add(new LineBreak());
            }
        }

        if (codeText.Inlines is null || codeText.Inlines.Count == 0)
        {
            codeText.Text = " ";
        }

        var language = string.IsNullOrWhiteSpace(block.Info) ? string.Empty : block.Info.ToUpperInvariant();
        var headerText = new TextBlock
        {
            Text = language,
            FontFamily = palette.MonoFont,
            FontSize = 11,
            Foreground = CodeMuted,
            LetterSpacing = 1.0,
            VerticalAlignment = VerticalAlignment.Center
        };

        var copyIcon = new global::Avalonia.Controls.Shapes.Path
        {
            Data = Services.ThemeResources.Geometry("IconCopy"),
            Stroke = CodeMuted,
            StrokeThickness = 1.7,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Width = 14,
            Height = 14,
            Stretch = Stretch.Uniform
        };

        var copyButton = new Button
        {
            Content = copyIcon,
            Width = 26,
            Height = 26,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            Opacity = 0,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        HoverTip.Attach(copyButton, context.CopyCodeHint);
        copyButton.Click += (_, _) => context.OnCopy(block.Text);

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Height = 28,
            Margin = new Thickness(14, 6, 8, 0)
        };
        header.Children.Add(headerText);
        Grid.SetColumn(copyButton, 1);
        header.Children.Add(copyButton);

        var scroll = new ScrollViewer
        {
            Content = codeText,
            HorizontalScrollBarVisibility = context.WrapCodeBlocks
                ? ScrollBarVisibility.Disabled
                : ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(14, 2, 14, 12)
        };

        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto")
        };
        grid.Children.Add(header);
        Grid.SetRow(scroll, 1);
        grid.Children.Add(scroll);

        var border = new Border
        {
            Child = grid,
            Background = palette.CodeBackground,
            BorderBrush = CodeBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            ClipToBounds = true,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 18)
        };

        border.PointerEntered += (_, _) => copyButton.Opacity = 1;
        border.PointerExited += (_, _) => copyButton.Opacity = 0;

        return ApplyContext(border, block, context);
    }

    private static Control CreateMathBlock(MarkdownBlock block, PreviewContext context)
    {
        var graphic = PreviewGraphics.Math(block.Text, displayMath: true, context.Palette);
        if (!graphic.IsReady)
        {
            return CreateRenderFailure(block, context, context.MathRenderFailedHint, graphic.Error);
        }

        var image = CreateRenderedImage(graphic, context.MathLabel, TextWidth);
        var content = new Border
        {
            Child = image,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(8, 8),
            Margin = new Thickness(0, 4, 0, 18)
        };
        return ApplyContext(content, block, context);
    }

    private static Control CreateMermaidBlock(MarkdownBlock block, PreviewContext context)
    {
        var graphic = PreviewGraphics.Mermaid(block.Text, context.Palette);
        if (!graphic.IsReady)
        {
            return CreateRenderFailure(block, context, context.MermaidRenderFailedHint, graphic.Error);
        }

        var image = CreateRenderedImage(graphic, context.MermaidLabel, TextWidth - 24);
        var content = new Border
        {
            Child = image,
            Background = context.Palette.Surface,
            BorderBrush = context.Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12),
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 18)
        };
        return ApplyContext(content, block, context);
    }

    private static Control CreateRenderFailure(
        MarkdownBlock block,
        PreviewContext context,
        string hint,
        string? error)
    {
        var palette = context.Palette;
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = hint,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = palette.Caution,
            TextWrapping = TextWrapping.Wrap
        });

        var source = block.Text.Length <= 1200 ? block.Text : block.Text[..1200] + "…";
        panel.Children.Add(new SelectableTextBlock
        {
            Text = source,
            FontFamily = palette.MonoFont,
            FontSize = 13,
            LineHeight = 21,
            Foreground = palette.InkSecondary,
            TextWrapping = TextWrapping.Wrap
        });

        if (!string.IsNullOrWhiteSpace(error))
        {
            panel.Children.Add(new TextBlock
            {
                Text = error,
                FontSize = 11,
                Foreground = palette.InkTertiary,
                TextWrapping = TextWrapping.Wrap
            });
        }

        return ApplyContext(
            new Border
            {
                Child = panel,
                Background = palette.SurfaceAlt,
                BorderBrush = palette.Caution,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12),
                MaxWidth = TextWidth,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 0, 18)
            },
            block,
            context);
    }

    private static Image CreateRenderedImage(
        PreviewGraphic graphic,
        string automationName,
        double maxWidth,
        bool releaseOnDetach = true)
    {
        using var stream = new MemoryStream(graphic.Png!);
        var bitmap = new Bitmap(stream);
        var width = Math.Min(graphic.Width, Math.Max(1, maxWidth));
        var height = graphic.Height * width / Math.Max(1, graphic.Width);
        var image = new Image
        {
            Source = bitmap,
            Width = width,
            Height = height,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(image, automationName);

        if (releaseOnDetach)
        {
            var released = 0;
            image.DetachedFromVisualTree += (_, _) =>
            {
                if (Interlocked.Exchange(ref released, 1) != 0)
                {
                    return;
                }

                image.Source = null;
                bitmap.Dispose();
            };
        }

        return image;
    }

    private static Control CreateTable(MarkdownBlock block, PreviewContext context)
    {
        var palette = context.Palette;
        var columns = Math.Max(1, block.Rows.Count == 0 ? 1 : block.Rows.Max(row => row.Cells.Count));
        var grid = new Grid();
        for (var column = 0; column < columns; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto) { MinWidth = 80 });
        }

        for (var rowIndex = 0; rowIndex < block.Rows.Count; rowIndex++)
        {
            var row = block.Rows[rowIndex];
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (var column = 0; column < columns; column++)
            {
                var cellModel = column < row.Cells.Count
                    ? row.Cells[column]
                    : new TableCellModel(string.Empty, [], TableColumnAlignment.None);

                var cellText = NewText(cellModel.Inlines, context, 14, 22);
                cellText.FontWeight = row.IsHeader ? FontWeight.SemiBold : FontWeight.Normal;
                cellText.HorizontalAlignment = Alignment(cellModel.Alignment);
                cellText.TextAlignment = cellModel.Alignment switch
                {
                    TableColumnAlignment.Center => TextAlignment.Center,
                    TableColumnAlignment.Right => TextAlignment.Right,
                    _ => TextAlignment.Left
                };

                var cell = new Border
                {
                    Child = cellText,
                    Padding = new Thickness(10, 7),
                    Background = row.IsHeader ? palette.SurfaceAlt : Brushes.Transparent,
                    BorderBrush = palette.Border,
                    BorderThickness = new Thickness(0, 0, column == columns - 1 ? 0 : 1, 1)
                };
                Grid.SetColumn(cell, column);
                Grid.SetRow(cell, rowIndex);
                grid.Children.Add(cell);
            }
        }

        var tableBorder = new Border
        {
            Child = grid,
            BorderBrush = palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true
        };

        var scroll = new ScrollViewer
        {
            Content = tableBorder,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 18)
        };

        return ApplyContext(scroll, block, context);
    }

    private static CodeToken[][] HighlightLines(MarkdownBlock block)
    {
        var key = block.Hash;
        if (!string.IsNullOrEmpty(key))
        {
            lock (CodeHighlightCache)
            {
                if (CodeHighlightCache.TryGetValue(key, out var cached))
                {
                    return cached;
                }
            }
        }

        var lines = block.Text.ReplaceLineEndings("\n").Split('\n');
        var result = new CodeToken[lines.Length][];
        for (var i = 0; i < lines.Length; i++)
        {
            result[i] = [.. CodeHighlighter.Highlight(lines[i], block.Info)];
        }

        if (!string.IsNullOrEmpty(key))
        {
            lock (CodeHighlightCache)
            {
                if (CodeHighlightCache.Count >= MaxCachedCodeBlocks)
                {
                    CodeHighlightCache.Clear();
                }

                CodeHighlightCache[key] = result;
            }
        }

        return result;
    }

    private static Control CreateRule(MarkdownBlock block, PreviewContext context)
    {
        var rule = new Border
        {
            Height = 1,
            Background = context.Palette.Border,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 18, 0, 22)
        };
        return ApplyContext(rule, block, context);
    }

    private static Control CreateHtmlBlock(MarkdownBlock block, PreviewContext context)
    {
        var text = new SelectableTextBlock
        {
            Text = block.Text,
            FontFamily = context.Palette.MonoFont,
            FontSize = 13,
            LineHeight = 20,
            Foreground = context.Palette.InkSecondary,
            TextWrapping = TextWrapping.Wrap
        };

        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(text);
        panel.Children.Add(Hint(context.HtmlHint, context));

        var content = new Border
        {
            Child = panel,
            Background = context.Palette.SurfaceAlt,
            BorderBrush = context.Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10),
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 18)
        };
        return ApplyContext(content, block, context);
    }

    private static Control CreateFrontMatter(MarkdownBlock block, PreviewContext context)
    {
        var palette = context.Palette;
        var lineCount = block.Text.Split('\n').Length;
        var headerText = new TextBlock
        {
            Text = "▸ " + context.FrontMatterSummary(lineCount),
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 1.2,
            Foreground = palette.InkTertiary
        };

        var text = new SelectableTextBlock
        {
            Text = block.Text,
            FontFamily = palette.MonoFont,
            FontSize = 12.5,
            LineHeight = 19,
            Foreground = palette.InkSecondary,
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false,
            Margin = new Thickness(0, 6, 0, 0)
        };

        var toggle = new Button
        {
            Content = headerText,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Focusable = false,
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        toggle.Click += (_, _) =>
        {
            text.IsVisible = !text.IsVisible;
            headerText.Text = (text.IsVisible ? "▾ " : "▸ ") + context.FrontMatterSummary(lineCount);
        };

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(toggle);
        if (!context.ReadOnly)
        {
            var edit = new Button
            {
                Content = new TextBlock
                {
                    Text = context.EditLabel,
                    FontSize = 11
                },
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(6, 0),
                Focusable = false,
                Cursor = new Cursor(StandardCursorType.Hand),
                VerticalAlignment = VerticalAlignment.Center
            };
            edit.Click += (_, _) => context.OnEditFrontMatter(block);
            Grid.SetColumn(edit, 1);
            header.Children.Add(edit);
        }

        var panel = new StackPanel();
        panel.Children.Add(header);
        panel.Children.Add(text);

        return new Border
        {
            Child = panel,
            Background = palette.SurfaceAlt,
            BorderBrush = palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10),
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 18)
        };
    }

    private static Control CreateFootnoteDefinition(MarkdownBlock block, PreviewContext context)
    {
        var palette = context.Palette;
        var number = new TextBlock
        {
            Text = (block.FootnoteNumber > 0 ? block.FootnoteNumber : 1).ToString() + ".",
            FontFamily = palette.MonoFont,
            FontSize = 12,
            Foreground = palette.InkTertiary,
            Width = 24,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 3, 0, 0)
        };

        var runs = new List<InlineRun>(block.Inlines);
        if (block.FootnoteNumber > 0)
        {
            // A backlink mirrors the export and lets the reader jump back to the reference.
            runs.Add(new InlineRun
            {
                Kind = InlineKind.Text,
                Text = " ↩",
                Url = "#fnref" + block.FootnoteNumber
            });
        }

        var text = NewText(runs, context, 14, 22);
        text.Foreground = palette.InkSecondary;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("24,*") };
        grid.Children.Add(number);
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var panel = new StackPanel { Spacing = 2 };
        if (block.FootnoteStart)
        {
            panel.Children.Add(new TextBlock
            {
                Text = context.FootnotesLabel,
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                LetterSpacing = 1.2,
                Foreground = palette.InkTertiary,
                Margin = new Thickness(0, 14, 0, 4)
            });
        }

        panel.Children.Add(grid);

        return new Border
        {
            Child = panel,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 4),
            BorderBrush = palette.Border,
            BorderThickness = block.FootnoteStart ? new Thickness(0, 1, 0, 0) : new Thickness(0)
        };
    }

    private static Control CreateDefinitionTerm(MarkdownBlock block, PreviewContext context)
    {
        var text = NewText(block.Inlines, context, 16, 26);
        text.FontWeight = FontWeight.SemiBold;
        text.Foreground = context.Palette.Ink;

        return new Border
        {
            Child = text,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 6, 0, 2)
        };
    }

    private static Control CreateDefinitionItem(MarkdownBlock block, PreviewContext context)
    {
        var text = NewText(block.Inlines, context, 15.5, 26);
        text.Foreground = context.Palette.InkSecondary;

        return new Border
        {
            Child = text,
            Padding = new Thickness(24, 0, 0, 0),
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 2)
        };
    }

    private const double ImageStageHeight = 380;

    private static Control CreateImage(MarkdownBlock block, PreviewContext context)
    {
        var url = block.ImageUrl;
        var alt = string.IsNullOrWhiteSpace(block.ImageAlt) ? "image" : block.ImageAlt;
        var palette = context.Palette;
        var percentWidth = block.ImageWidthPercent > 0 ? TextWidth * block.ImageWidthPercent / 100d : 0;
        var requestedWidth = block.ImageWidth > 0 ? block.ImageWidth : percentWidth;
        var displayWidth = requestedWidth > 0 ? Math.Clamp(requestedWidth, 16, TextWidth) : TextWidth;
        var stageHeight = block.ImageHeight > 0 ? Math.Clamp(block.ImageHeight, 16, ImageStageHeight * 2) : ImageStageHeight;

        var mirrored = LocalImageMirror.TryResolve(url, context.DocumentDirectory);
        if (mirrored is null && IsRemote(url))
        {
            return CreateRemoteImage(block, context);
        }

        var path = mirrored ?? ResolveImagePath(url, context.DocumentDirectory);
        if (path is null || !File.Exists(path))
        {
            return ApplyContext(
                Placeholder(context.MissingImageHint, url ?? string.Empty, palette),
                block,
                context);
        }

        var image = new Image
        {
            Stretch = Stretch.Uniform,
            MaxWidth = displayWidth,
            Width = requestedWidth > 0 ? displayWidth : double.NaN,
            Height = stageHeight,
            MaxHeight = stageHeight,
            HorizontalAlignment = Alignment(block.ImageAlignment),
            Opacity = 0
        };

        var loading = Placeholder(string.Empty, alt, palette);
        loading.Height = stageHeight;
        var host = new Grid { Height = stageHeight };
        host.Children.Add(loading);
        host.Children.Add(image);
        AttachImageLink(host, block.ImageLink, context);
        AttachImageZoom(host, image, context, allowSingleClick: string.IsNullOrWhiteSpace(block.ImageLink));

        var panel = new StackPanel { Spacing = 6 };
        panel.Children.Add(host);
        var caption = string.IsNullOrWhiteSpace(block.ImageTitle) ? block.ImageAlt : block.ImageTitle;
        if (!string.IsNullOrWhiteSpace(caption))
        {
            panel.Children.Add(new TextBlock
            {
                Text = caption,
                FontSize = 12,
                Foreground = palette.InkTertiary,
                TextWrapping = TextWrapping.Wrap
            });
        }

        _ = LoadLocalImageAsync(context, path, image, loading);
        var content = new Border
        {
            Child = panel,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 20)
        };
        return ApplyContext(content, block, context);
    }

    private static async Task LoadLocalImageAsync(
        PreviewContext context,
        string path,
        Image image,
        Control loading)
    {
        var released = false;
        BitmapLease? lease = null;
        image.DetachedFromVisualTree += (_, _) =>
        {
            released = true;
            image.Source = null;
            lease?.Dispose();
            lease = null;
        };

        BitmapLease? acquired;
        try
        {
            acquired = await context.LocalImages.AcquireAsync(path).ConfigureAwait(false);
        }
        catch
        {
            acquired = null;
        }

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (released || acquired is null)
            {
                acquired?.Dispose();
                return;
            }

            lease = acquired;
            image.Source = acquired.Bitmap;
            image.Opacity = 1;
            loading.IsVisible = false;
        });
    }

    private static Control CreateRemoteImage(MarkdownBlock block, PreviewContext context)
    {
        var url = block.ImageUrl ?? string.Empty;
        if (!context.RemoteImages.Enabled)
        {
            return ApplyContext(
                Placeholder(context.RemoteImageHint, url, context.Palette),
                block,
                context);
        }

        var palette = context.Palette;
        var placeholder = CreatePlaceholder(
            context.LoadingRemoteImageHint,
            url,
            palette,
            out var placeholderTitle);
        placeholder.Height = ImageStageHeight;
        var image = new Image
        {
            Stretch = Stretch.Uniform,
            MaxWidth = TextWidth,
            Height = ImageStageHeight,
            MaxHeight = ImageStageHeight,
            HorizontalAlignment = HorizontalAlignment.Left,
            Opacity = 0
        };

        var host = new Grid { Height = ImageStageHeight };
        host.Children.Add(placeholder);
        host.Children.Add(image);
        AttachImageLink(host, block.ImageLink, context);
        AttachImageZoom(host, image, context, allowSingleClick: string.IsNullOrWhiteSpace(block.ImageLink));

        var panel = new StackPanel { Spacing = 6 };
        panel.Children.Add(host);
        var caption = string.IsNullOrWhiteSpace(block.ImageTitle) ? block.ImageAlt : block.ImageTitle;
        if (!string.IsNullOrWhiteSpace(caption))
        {
            panel.Children.Add(new TextBlock
            {
                Text = caption,
                FontSize = 12,
                Foreground = palette.InkTertiary,
                TextWrapping = TextWrapping.Wrap
            });
        }

        var content = new Border
        {
            Child = panel,
            MaxWidth = TextWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 20)
        };

        _ = LoadRemoteImageAsync(context, url, image, placeholder, placeholderTitle);
        return ApplyContext(content, block, context);
    }

    private static async Task LoadRemoteImageAsync(
        PreviewContext context,
        string url,
        Image image,
        Control placeholder,
        TextBlock placeholderTitle)
    {
        var released = false;
        BitmapLease? lease = null;
        image.DetachedFromVisualTree += (_, _) =>
        {
            released = true;
            image.Source = null;
            lease?.Dispose();
            lease = null;
        };

        BitmapLease? acquired;
        try
        {
            acquired = await context.RemoteImages.AcquireAsync(url).ConfigureAwait(false);
        }
        catch
        {
            acquired = null;
        }

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (released)
            {
                acquired?.Dispose();
                return;
            }

            if (acquired is null)
            {
                placeholderTitle.Text = context.RemoteImageFailedHint;
                return;
            }

            lease = acquired;
            image.Source = acquired.Bitmap;
            image.Opacity = 1;
            placeholder.IsVisible = false;
        });
    }

    private static Control Placeholder(string title, string detail, PreviewPalette palette) =>
        CreatePlaceholder(title, detail, palette, out _);

    private static Border CreatePlaceholder(
        string title,
        string detail,
        PreviewPalette palette,
        out TextBlock titleText)
    {
        var stack = new StackPanel
        {
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        stack.Children.Add(new TextBlock
        {
            Text = "▧",
            FontSize = 22,
            Foreground = palette.InkTertiary,
            HorizontalAlignment = HorizontalAlignment.Center
        });

        titleText = new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = palette.InkSecondary,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        if (!string.IsNullOrWhiteSpace(title))
        {
            stack.Children.Add(titleText);
        }

        if (!string.IsNullOrWhiteSpace(detail))
        {
            stack.Children.Add(new TextBlock
            {
                Text = detail,
                FontSize = 12,
                Foreground = palette.InkTertiary,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 560,
                TextAlignment = TextAlignment.Center
            });
        }

        return new Border
        {
            Child = stack,
            MinHeight = 110,
            Padding = new Thickness(20, 18),
            Background = palette.SurfaceAlt,
            BorderBrush = palette.BorderStrong,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12)
        };
    }

    private static Control ApplyContext(Control content, MarkdownBlock block, PreviewContext context)
    {
        if (block.Alert != AlertKind.None)
        {
            return WrapAlert(content, block, context);
        }

        if (block.QuoteDepth > 0)
        {
            for (var depth = 0; depth < Math.Min(block.QuoteDepth, 6); depth++)
            {
                content = new Border
                {
                    Child = content,
                    BorderBrush = context.Palette.BorderStrong,
                    BorderThickness = new Thickness(2, 0, 0, 0),
                    Padding = new Thickness(16, 0, 0, 0),
                    Margin = new Thickness(0, 0, 0, 0)
                };
            }
        }

        if (block.ListDepth > 0 && block.Kind != BlockKind.ListItem)
        {
            content = new Border
            {
                Child = content,
                Padding = new Thickness(block.ListDepth * 24, 0, 0, 0)
            };
        }

        return content;
    }

    /// <summary>
    /// GitHub style alert: one tinted box per block so consecutive blocks join seamlessly,
    /// with the label drawn on the first block only.
    /// </summary>
    private static Control WrapAlert(Control content, MarkdownBlock block, PreviewContext context)
    {
        var palette = context.Palette;
        var accent = AlertAccent(block.Alert, palette);
        content.Margin = default;

        var stack = new StackPanel { Spacing = 0 };
        if (block.AlertStart)
        {
            stack.Children.Add(new TextBlock
            {
                Text = context.AlertLabel(block.Alert),
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                LetterSpacing = 1.2,
                Foreground = accent,
                Margin = new Thickness(0, 0, 0, 4)
            });
        }

        stack.Children.Add(content);

        return new Border
        {
            Child = stack,
            BorderBrush = accent,
            BorderThickness = new Thickness(3, 0, 0, 0),
            Background = palette.SurfaceAlt,
            Padding = new Thickness(16, block.AlertStart ? 10 : 2, 14, block.AlertEnd ? 10 : 2),
            Margin = new Thickness(0, 0, 0, block.AlertEnd ? 14 : 0),
            MaxWidth = TextWidth + 33,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
    }

    private static IBrush AlertAccent(AlertKind kind, PreviewPalette palette) => kind switch
    {
        AlertKind.Note => palette.Teal,
        AlertKind.Tip => palette.Teal,
        AlertKind.Important => palette.Coral,
        AlertKind.Warning => palette.Caution,
        AlertKind.Caution => palette.Coral,
        _ => palette.Teal
    };

    private static LinkedTextBlock NewText(
        IReadOnlyList<InlineRun> runs,
        PreviewContext context,
        double fontSize,
        double lineHeight)
    {
        var text = new LinkedTextBlock(
            context.Palette,
            runs,
            context.OnLink,
            run => run.Kind == InlineKind.Math
                ? CreateInlineMath(run, context)
                : CreateInlineImage(run, context))
        {
            FontFamily = context.Palette.UiFont,
            FontSize = fontSize,
            LineHeight = lineHeight,
            Foreground = context.Palette.Ink,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = TextWidth
        };
        ReleaseInlineImagesOnDetach(text);
        return text;
    }

    private static void ReleaseInlineImagesOnDetach(LinkedTextBlock text)
    {
        var released = 0;
        text.DetachedFromVisualTree += (_, _) =>
        {
            if (Interlocked.Exchange(ref released, 1) != 0 || text.Inlines is null)
            {
                return;
            }

            foreach (var container in text.Inlines.OfType<InlineUIContainer>())
            {
                if (container.Child is Image { Source: Bitmap bitmap } image)
                {
                    image.Source = null;
                    bitmap.Dispose();
                }
            }
        };
    }

    private static TextBlock Hint(string text, PreviewContext context) => new()
    {
        Text = text,
        FontSize = 12,
        Foreground = context.Palette.InkTertiary,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 4, 0, 0)
    };

    private static HorizontalAlignment Alignment(TableColumnAlignment alignment) => alignment switch
    {
        TableColumnAlignment.Right => HorizontalAlignment.Right,
        TableColumnAlignment.Center => HorizontalAlignment.Center,
        _ => HorizontalAlignment.Left
    };

    private static IBrush TokenBrush(CodeTokenKind kind) => kind switch
    {
        CodeTokenKind.Keyword or CodeTokenKind.Tag => CodeKeyword,
        CodeTokenKind.String or CodeTokenKind.Code => CodeString,
        CodeTokenKind.Number or CodeTokenKind.Attribute => CodeNumber,
        CodeTokenKind.Comment => CodeMuted,
        CodeTokenKind.Operator or CodeTokenKind.Punctuation => CodeMuted,
        CodeTokenKind.Heading => CodeInk,
        CodeTokenKind.Link => CodeKeyword,
        CodeTokenKind.Emphasis => CodeInk,
        _ => CodeInk
    };

    private static Control? CreateInlineImage(InlineRun run, PreviewContext context)
    {
        var path = ResolveImagePath(run.Url, context.DocumentDirectory);
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            using var stream = File.OpenRead(path);
            // Decode at the display width: inline images are small, and a full size photo
            // decoded on every preview rebuild would be wasteful.
            var width = run.ImageWidthPercent > 0
                ? Math.Clamp(240 * run.ImageWidthPercent / 100d, 8, 320)
                : run.ImageWidth > 0
                    ? Math.Clamp(run.ImageWidth, 8, 320)
                    : 240;
            var height = run.ImageHeight > 0 ? Math.Clamp(run.ImageHeight, 8, 160) : 24;
            var bitmap = Bitmap.DecodeToWidth(stream, (int)width, BitmapInterpolationMode.MediumQuality);
            var image = new Image
            {
                Source = bitmap,
                MaxHeight = height,
                MaxWidth = width,
                Width = run.ImageWidth > 0 || run.ImageWidthPercent > 0 ? width : double.NaN,
                Height = run.ImageHeight > 0 ? height : double.NaN,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(2, 0, 2, 0)
            };

            if (!string.IsNullOrWhiteSpace(run.LinkUrl))
            {
                AttachImageLink(image, run.LinkUrl, context);
            }

            return image;
        }
        catch
        {
            return null;
        }
    }

    private static Control? CreateInlineMath(InlineRun run, PreviewContext context)
    {
        var graphic = PreviewGraphics.Math(run.Text, run.DisplayMath, context.Palette);
        if (!graphic.IsReady)
        {
            return null;
        }

        var image = CreateRenderedImage(graphic, context.MathLabel, TextWidth, releaseOnDetach: false);
        image.HorizontalAlignment = HorizontalAlignment.Left;
        image.Margin = new Thickness(2, 0, 2, 0);
        AttachImageLink(image, run.Url, context);
        return image;
    }

    private static void AttachImageLink(Control control, string? link, PreviewContext context)
    {
        if (string.IsNullOrWhiteSpace(link))
        {
            return;
        }

        control.Cursor = new Cursor(StandardCursorType.Hand);
        control.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton == MouseButton.Left)
            {
                context.OnLink(link);
            }
        };
        HoverTip.Attach(control, link);
    }

    private static void AttachImageZoom(Control control, Image image, PreviewContext context, bool allowSingleClick)
    {
        if (context.OnImageZoom is null)
        {
            return;
        }

        if (allowSingleClick)
        {
            control.PointerReleased += (_, e) =>
            {
                if (e.InitialPressMouseButton == MouseButton.Left && image.Source is { } source)
                {
                    context.OnImageZoom(source);
                }
            };
            control.Cursor = new Cursor(StandardCursorType.Hand);
        }
        else
        {
            control.DoubleTapped += (_, _) =>
            {
                if (image.Source is { } source)
                {
                    context.OnImageZoom(source);
                }
            };
        }
    }

    private static bool IsRemote(string? url) =>
        string.IsNullOrWhiteSpace(url) ||
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
        url.StartsWith("//", StringComparison.Ordinal) ||
        (url.Contains("://", StringComparison.Ordinal) &&
         !url.StartsWith("file://", StringComparison.OrdinalIgnoreCase));

    private static string? ResolveImagePath(string? url, string? documentDirectory)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        try
        {
            var raw = url.Trim();
            if (raw.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                return Uri.TryCreate(raw, UriKind.Absolute, out var fileUri) ? fileUri.LocalPath : null;
            }

            var decoded = Uri.UnescapeDataString(raw.Replace('\\', '/'));
            if (Path.IsPathRooted(decoded))
            {
                return Path.GetFullPath(decoded);
            }

            if (string.IsNullOrWhiteSpace(documentDirectory))
            {
                return null;
            }

            return Path.GetFullPath(Path.Combine(documentDirectory, decoded));
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>The ListBox item wrapper; one block, one control tree.</summary>
public sealed class PreviewBlockView : ContentControl
{
    internal static int ConstructedForProfile;

    public PreviewBlockView(MarkdownBlock block, PreviewContext context)
    {
        ConstructedForProfile++;
        Content = PreviewFactory.Create(block, context);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
    }
}
