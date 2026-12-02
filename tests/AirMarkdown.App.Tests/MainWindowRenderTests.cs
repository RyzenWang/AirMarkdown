using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AirMarkdown.App.Services;
using AirMarkdown.App.Views;

namespace AirMarkdown.App.Tests;

public sealed class MainWindowRenderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AirMarkdownTests", Guid.NewGuid().ToString("N"));

    public MainWindowRenderTests() => Directory.CreateDirectory(_root);

    [AvaloniaFact]
    public async Task MainWindowRendersSampleDocument()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings"), Path.Combine(_root, "drafts"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(250);
        Dispatcher.UIThread.RunJobs();

        var editorField = typeof(MainWindow).GetField("_editor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var editor = (AvaloniaEdit.TextEditor)editorField.GetValue(window)!;
        editor.TextArea.TextView.EnsureVisualLines();
        var ruleInfo = string.Join("; ", editor.SyntaxHighlighting!.MainRuleSet.Rules.Select(rule =>
            rule.Regex.ToString() + "=" + rule.Regex.IsMatch("# AirMarkdown 测试文档")));
        var transformerInfo = string.Join(",", editor.TextArea.TextView.LineTransformers.Select(t => t.GetType().Name));
        var diagnostic = $"text={editor.Text.Length} bounds={editor.Bounds} areaBounds={editor.TextArea.Bounds} visualLines={editor.TextArea.TextView.VisualLines.Count} fg={editor.Foreground} areaFg={editor.TextArea.Foreground} bg={editor.Background} areaBg={editor.TextArea.Background} visible={editor.IsVisible} opacity={editor.Opacity} highlighting={editor.SyntaxHighlighting?.Name} headingColor={editor.SyntaxHighlighting?.GetNamedColor("Heading")?.Foreground} rules=[{ruleInfo}] transformers=[{transformerInfo}]";
        var repoRoot = FindRepoRoot();
        if (repoRoot is not null)
        {
            Directory.CreateDirectory(Path.Combine(repoRoot, "artifacts", "screenshots"));
            File.WriteAllText(Path.Combine(repoRoot, "artifacts", "screenshots", "editor-diag.txt"), diagnostic);
        }
        Console.WriteLine("EDITOR " + diagnostic);

        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        var output = Path.Combine(FindRepoRoot() ?? _root, "artifacts", "screenshots", "mainwindow.png");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        await using (var stream = File.Create(output))
        {
            frame.Save(stream, new PngBitmapEncoderOptions());
        }

        Assert.True(new FileInfo(output).Length > 1000);
        window.Close();
        services.Dispose();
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

    [AvaloniaFact]
    public async Task DarkThemeRenders()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-dark"), Path.Combine(_root, "drafts-dark"));
        services.SetTheme(ThemeService.DarkMode);
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(250);
        Dispatcher.UIThread.RunJobs();
        Capture(window, "mainwindow-dark.png");
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task EnglishLanguageRenders()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-en"), Path.Combine(_root, "drafts-en"));
        services.SetLanguage(LocalizationService.English);
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(250);
        Dispatcher.UIThread.RunJobs();
        Capture(window, "mainwindow-en.png");
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task SavingWritesBackToTheOpenedPath()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-save"), Path.Combine(_root, "drafts-save"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        window.EditorForTest.Text += "\n\nnew line";
        Assert.True(window.IsDirtyForTest);

        var saved = await window.SaveForTestAsync();

        Assert.True(saved);
        Assert.False(window.IsDirtyForTest);
        Assert.Contains("new line", File.ReadAllText(sample));

        File.AppendAllText(sample, "\nchanged outside");
        Assert.True(window.HasExternalChangeForTest());

        window.EditorForTest.Text += "\n\ndraft me";
        await window.SaveDraftForTestAsync();
        Assert.NotNull(services.Drafts.List().FirstOrDefault(draft =>
            string.Equals(draft.OriginalPath, sample, StringComparison.OrdinalIgnoreCase)));

        Assert.True(await window.SaveForTestAsync());
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task RichContentRenders()
    {
        var sample = TestSample.CreateRich(_root);
        var services = new AppServices(Path.Combine(_root, "settings-rich"), Path.Combine(_root, "drafts-rich"));
        services.RemoteImages.Enabled = false;
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(600);
        Dispatcher.UIThread.RunJobs();
        Capture(window, "mainwindow-rich.png");
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task RuntimeThemeSwitchRerenders()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-switch"), Path.Combine(_root, "drafts-switch"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(200);
        services.SetTheme(ThemeService.DarkMode);
        await Task.Delay(250);
        Dispatcher.UIThread.RunJobs();
        Capture(window, "mainwindow-dark-switched.png");
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task PreeditOverlayRendersAtTheCaret()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-ime"), Path.Combine(_root, "drafts-ime"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        window.EditorForTest.Focus();
        window.ShowPreeditForTest("zhong wen");
        await Task.Delay(150);
        Dispatcher.UIThread.RunJobs();
        Capture(window, "mainwindow-preedit.png");
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public void SettingsWindowRenders()
    {
        var services = new AppServices(Path.Combine(_root, "settings-window"), Path.Combine(_root, "drafts-window"));
        var window = new SettingsWindow(services);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var output = Path.Combine(FindRepoRoot() ?? _root, "artifacts", "screenshots", "settings.png");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using (var stream = File.Create(output))
        {
            frame.Save(stream, new PngBitmapEncoderOptions());
        }

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task DocsScreenshotRenders()
    {
        var repo = FindRepoRoot();
        Assert.NotNull(repo);
        var sample = Path.Combine(repo!, "tests", "Assets", "sample.md");
        var services = new AppServices(Path.Combine(_root, "settings-docs"), Path.Combine(_root, "drafts-docs"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        // A plain `dotnet test` must not modify tracked files, so the frame always goes to
        // the ignored artifacts folder. Refreshing the published docs image stays opt-in:
        // fonts and antialiasing differ between machines, and the docs image is a decision.
        var output = Path.Combine(repo!, "artifacts", "screenshots", "docs-mainwindow.png");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using (var stream = File.Create(output))
        {
            frame.Save(stream, new PngBitmapEncoderOptions());
        }

        Assert.True(new FileInfo(output).Length > 1000);

        if (Environment.GetEnvironmentVariable("AIRMARKDOWN_UPDATE_DOCS") is "1" or "true")
        {
            var docs = Path.Combine(repo!, "docs", "images", "mainwindow.png");
            Directory.CreateDirectory(Path.GetDirectoryName(docs)!);
            using (var docsStream = File.Create(docs))
            {
                frame.Save(docsStream, new PngBitmapEncoderOptions());
            }

            await SaveDarkDocsImageAsync(repo!, sample);
        }

        window.Close();
        services.Dispose();
    }

    /// <summary>
    /// Writes the dark theme image from the same sample so the README's two screenshots stay
    /// in sync when the docs images are refreshed.
    /// </summary>
    private async Task SaveDarkDocsImageAsync(string repo, string sample)
    {
        var services = new AppServices(Path.Combine(_root, "settings-docs-dark"), Path.Combine(_root, "drafts-docs-dark"));
        services.SetTheme(ThemeService.DarkMode);
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        var docs = Path.Combine(repo, "docs", "images", "mainwindow-dark.png");
        await using (var stream = File.Create(docs))
        {
            frame.Save(stream, new PngBitmapEncoderOptions());
        }

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task NarrowWindowRenders()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-narrow"), Path.Combine(_root, "drafts-narrow"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 720,
            Height = 560
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(200);
        Dispatcher.UIThread.RunJobs();
        Capture(window, "mainwindow-narrow.png");
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public void HelpAndAboutRender()
    {
        var services = new AppServices(Path.Combine(_root, "settings-help"), Path.Combine(_root, "drafts-help"));
        var help = new HelpWindow(services);
        help.Show();
        Dispatcher.UIThread.RunJobs();
        Capture(help, "help.png");
        help.Close();

        var about = new AboutWindow(services);
        about.Show();
        Dispatcher.UIThread.RunJobs();
        Capture(about, "about.png");
        about.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task ThemeButtonClickDoesNotCrash()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-theme-click"), Path.Combine(_root, "drafts-theme-click"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(200);
        Dispatcher.UIThread.RunJobs();

        for (var i = 0; i < 2; i++)
        {
            var button = window.ThemeButtonForTest;
            var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window);
            Assert.NotNull(point);
            window.MouseDown(point!.Value, Avalonia.Input.MouseButton.Left);
            window.MouseUp(point.Value, Avalonia.Input.MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(50);
        }

        Capture(window, "mainwindow-theme-click.png");
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task EditorScrollSyncsPreviewAndManualPreviewScrollWins()
    {
        var sample = TestSample.CreateLong(_root);
        var services = new AppServices(Path.Combine(_root, "settings-scroll"), Path.Combine(_root, "drafts-scroll"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1000,
            Height = 700
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();

        var editorScroll = window.EditorScrollViewerForTest;
        var previewScroll = window.PreviewScrollViewerForTest;
        Assert.NotNull(editorScroll);
        Assert.NotNull(previewScroll);

        editorScroll!.Offset = new Vector(0, 900);
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();
        var synced = previewScroll!.Offset.Y;
        Assert.True(synced > 0, "preview should follow the editor scroll");

        previewScroll.Offset = new Vector(0, Math.Max(0, synced - 250));
        window.MarkPreviewUserScrollForTest();
        await Task.Delay(100);
        var manual = previewScroll.Offset.Y;
        editorScroll.Offset = new Vector(0, 1200);
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();
        Assert.InRange(previewScroll.Offset.Y, manual - 1, manual + 1);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task RemoteImageLoadsOverHttp()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        using var bitmap = new SkiaSharp.SKBitmap(4, 4);
        using (var canvas = new SkiaSharp.SKCanvas(bitmap))
        {
            canvas.Clear(new SkiaSharp.SKColor(0x2E, 0x6F, 0x63));
        }

        using var encoded = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        var png = encoded.ToArray();
        _ = Task.Run(async () =>
        {
            try
            {
                using var client = await listener.AcceptTcpClientAsync();
                await using var stream = client.GetStream();
                var request = new byte[1024];
                await stream.ReadAtLeastAsync(request, 1, throwOnEndOfStream: false);
                var header = System.Text.Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 200 OK\r\nContent-Type: image/png\r\nContent-Length: {png.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(header);
                await stream.WriteAsync(png);
            }
            catch
            {
                // The test fails through the image assertion below.
            }
        });

        var path = Path.Combine(_root, "remote.md");
        File.WriteAllText(path, $"# Remote\n\n![remote](http://127.0.0.1:{port}/pixel.png)\n");
        var services = new AppServices(Path.Combine(_root, "settings-remote"), Path.Combine(_root, "drafts-remote"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 900,
            Height = 600
        };

        window.Show();
        await window.OpenFileForTestAsync(path);
        await Task.Delay(1500);
        Dispatcher.UIThread.RunJobs();
        var loaded = window.GetVisualDescendants()
            .OfType<Image>()
            .Any(image => image.Source is not null);
        Assert.True(loaded, "remote image should have been downloaded and decoded");
        Capture(window, "remote-image.png");

        window.Close();
        services.Dispose();
        listener.Stop();
    }

    [AvaloniaFact]
    public async Task ManualPreviewWheelIsNotOverriddenByEditorScroll()
    {
        var sample = TestSample.CreateLong(_root);
        var services = new AppServices(Path.Combine(_root, "settings-wheel"), Path.Combine(_root, "drafts-wheel"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1000,
            Height = 700
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();

        var editorScroll = window.EditorScrollViewerForTest;
        var previewScroll = window.PreviewScrollViewerForTest;
        Assert.NotNull(editorScroll);
        Assert.NotNull(previewScroll);

        editorScroll!.Offset = new Vector(0, 900);
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();
        Assert.True(previewScroll!.Offset.Y > 0);

        var point = previewScroll.TranslatePoint(new Point(100, 100), window);
        Assert.NotNull(point);
        window.MouseWheel(point!.Value, new Vector(0, 3), Avalonia.Input.RawInputModifiers.None);
        await Task.Delay(150);
        Dispatcher.UIThread.RunJobs();
        var manual = previewScroll.Offset.Y;

        editorScroll.Offset = new Vector(0, 1600);
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();
        Assert.InRange(previewScroll.Offset.Y, manual - 1, manual + 1);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task RecentPopupRendersAndListsFiles()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-recent"), Path.Combine(_root, "drafts-recent"));
        services.Settings.RecentFiles.Add(sample);
        services.SaveSettings();
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(200);
        Dispatcher.UIThread.RunJobs();
        window.RecentButtonForTest.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(250);
        Dispatcher.UIThread.RunJobs();
        Capture(window, "recent-popup.png");
        Assert.NotNull(window.RecentPopupForTest);
        var border = Assert.IsType<Border>(window.RecentPopupForTest!.Child);
        var content = Assert.IsType<StackPanel>(border.Child);
        var scroll = Assert.Single(content.Children.OfType<ScrollViewer>());
        var panel = Assert.IsType<StackPanel>(scroll.Content);
        var item = Assert.IsType<Button>(Assert.Single(panel.Children.OfType<Button>()));
        var row = Assert.IsType<Grid>(item.Content);
        var text = Assert.IsType<StackPanel>(row.Children.OfType<StackPanel>().Single());
        Assert.Contains(text.Children.OfType<TextBlock>(), block => block.Text == "sample.md");

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task DocumentTitleIsCenteredInWindow()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-center"), Path.Combine(_root, "drafts-center"));
        var window = new MainWindow(services, CommandLineOptions.Parse([])) { Width = 1200, Height = 800 };
        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(250);
        Dispatcher.UIThread.RunJobs();

        var field = typeof(MainWindow).GetField("_fileNameText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var name = (TextBlock)field.GetValue(window)!;
        var point = name.TranslatePoint(new Point(0, 0), window);
        Assert.NotNull(point);
        var center = point.Value.X + name.Bounds.Width / 2;
        Assert.InRange(center, window.Bounds.Width / 2 - 1, window.Bounds.Width / 2 + 1);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public void EmptyStateRenders()
    {
        var services = new AppServices(Path.Combine(_root, "settings-empty"), Path.Combine(_root, "drafts-empty"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        Capture(window, "mainwindow-empty.png");
        window.Close();
        services.Dispose();
    }

    private static void Capture(Avalonia.Controls.Window window, string fileName)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var output = Path.Combine(FindRepoRoot() ?? Path.GetTempPath(), "artifacts", "screenshots", fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using var stream = File.Create(output);
        frame.Save(stream, new PngBitmapEncoderOptions());
        Assert.True(new FileInfo(output).Length > 1000);
    }

    [AvaloniaFact]
    public async Task ExtensionBlocksRender()
    {
        var imagePath = Path.Combine(_root, "inline.png");
        using (var bitmap = new SkiaSharp.SKBitmap(80, 24))
        {
            using (var canvas = new SkiaSharp.SKCanvas(bitmap))
            {
                canvas.Clear(new SkiaSharp.SKColor(0x2E, 0x6F, 0x63));
            }

            using var data = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(imagePath, data.ToArray());
        }

        var path = Path.Combine(_root, "extensions.md");
        File.WriteAllText(path, """
            ---
            title: Extensions
            tags: [demo]
            ---

            # Alert

            > [!WARNING]
            > Watch out for this one.

            ## Footnotes

            Text with a note[^1] and another[^2].

            [^1]: The first note body.
            [^2]: The second note body.

            ## Definition list

            Term
            : Definition one.
            : Definition two.

            ## Inline image

            Before ![pixel](inline.png) after.

            ## Inline extras

            Text ==mark== ^sup^ ~sub~ ++ins++ :smile:.

            ![sized](inline.png){width=80 align=center}

            [![linked](inline.png)](https://example.com)
            """);

        var services = new AppServices(Path.Combine(_root, "settings-ext"), Path.Combine(_root, "drafts-ext"));
        var window = new MainWindow(services, CommandLineOptions.Parse([])) { Width = 1200, Height = 900 };
        window.Show();
        await window.OpenFileForTestAsync(path);
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();
        Capture(window, "extensions.png");
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task TableOfContentsInsertsLinks()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-toc"), Path.Combine(_root, "drafts-toc"));
        var window = new MainWindow(services, CommandLineOptions.Parse([])) { Width = 1200, Height = 800 };
        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();

        var insert = typeof(MainWindow).GetMethod(
            "InsertTableOfContents",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        insert.Invoke(window, null);

        var editorField = typeof(MainWindow).GetField(
            "_editor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var editor = (AvaloniaEdit.TextEditor)editorField.GetValue(window)!;

        Assert.Contains("- [", editor.Text);
        Assert.Contains("](#", editor.Text);
        Assert.Contains("](#airmarkdown", editor.Text);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task TaskCheckboxTogglesSource()
    {
        var path = Path.Combine(_root, "tasks.md");
        File.WriteAllText(path, "- [ ] first\n- [x] second\n");

        var services = new AppServices(Path.Combine(_root, "settings-task"), Path.Combine(_root, "drafts-task"));
        var window = new MainWindow(services, CommandLineOptions.Parse([])) { Width = 900, Height = 700 };
        window.Show();
        await window.OpenFileForTestAsync(path);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();

        var documentField = typeof(MainWindow).GetField(
            "_document",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var document = (AirMarkdown.Core.Documents.BlockDocument)documentField.GetValue(window)!;
        var taskBlock = document.Blocks.First(block => block.IsTask);

        var toggle = typeof(MainWindow).GetMethod(
            "ToggleTaskFromPreview",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        toggle.Invoke(window, [taskBlock]);

        var editorField = typeof(MainWindow).GetField(
            "_editor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var editor = (AvaloniaEdit.TextEditor)editorField.GetValue(window)!;

        Assert.StartsWith("- [x] first", editor.Text);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task ListEntryContinuesAndHeadingCommandApplies()
    {
        var path = Path.Combine(_root, "editor.md");
        File.WriteAllText(path, "- first\nsecond line\n");

        var services = new AppServices(Path.Combine(_root, "settings-editor"), Path.Combine(_root, "drafts-editor"));
        var window = new MainWindow(services, CommandLineOptions.Parse([])) { Width = 900, Height = 700 };
        window.Show();
        await window.OpenFileForTestAsync(path);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();

        var editorField = typeof(MainWindow).GetField(
            "_editor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var editor = (AvaloniaEdit.TextEditor)editorField.GetValue(window)!;

        editor.CaretOffset = editor.Document.GetLineByNumber(1).EndOffset;
        var continueList = typeof(MainWindow).GetMethod(
            "TryContinueList",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        Assert.Equal(true, continueList.Invoke(window, null));
        Assert.StartsWith("- first\n- \nsecond line", editor.Text);

        editor.SelectionStart = 0;
        editor.SelectionLength = "- first".Length;
        var applyHeading = typeof(MainWindow).GetMethod(
            "ApplyHeading",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        applyHeading.Invoke(window, [2]);
        Assert.StartsWith("## - first", editor.Text);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task HoverTipReplacesToolTipOnTheTabCloseButton()
    {
        var sample = TestSample.Create(_root);
        var services = new AppServices(Path.Combine(_root, "settings-tip"), Path.Combine(_root, "drafts-tip"));
        var window = new MainWindow(services, CommandLineOptions.Parse([])) { Width = 1200, Height = 800 };
        window.Show();
        await window.OpenFileForTestAsync(sample);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();

        var stripField = typeof(MainWindow).GetField(
            "_tabStrip",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var strip = (StackPanel)stripField.GetValue(window)!;
        var tabButton = (Control)strip.Children[0];
        var closeButton = tabButton.GetVisualDescendants().OfType<Button>().FirstOrDefault();
        Assert.NotNull(closeButton);

        // The native ToolTip is what crashed when the close button was hovered.
        Assert.Null(ToolTip.GetTip(closeButton));
        Assert.DoesNotContain(
            window.GetVisualDescendants().OfType<Control>(),
            control => ToolTip.GetTip(control) is not null);

        var bubbleField = typeof(MainWindow).GetField(
            "_tipBubble",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var textField = typeof(MainWindow).GetField(
            "_tipText",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var bubble = (Border)bubbleField.GetValue(window)!;
        var text = (TextBlock)textField.GetValue(window)!;

        HoverTip.ShowAt(closeButton, "Close", new Point(4, 4));
        Dispatcher.UIThread.RunJobs();
        Assert.True(bubble.IsVisible);
        Assert.Equal("Close", text.Text);

        HoverTip.Hide();
        Assert.False(bubble.IsVisible);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task TableCommandsEditRowsAndColumns()
    {
        var path = Path.Combine(_root, "table.md");
        File.WriteAllText(path, "| A | B |\n| --- | --- |\n| 1 | 2 |\n");

        var services = new AppServices(Path.Combine(_root, "settings-table"), Path.Combine(_root, "drafts-table"));
        var window = new MainWindow(services, CommandLineOptions.Parse([])) { Width = 900, Height = 700 };
        window.Show();
        await window.OpenFileForTestAsync(path);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();

        var editor = window.EditorForTest;
        editor.CaretOffset = editor.Text.IndexOf("| 1 |", StringComparison.Ordinal) + 2;

        var addRow = typeof(MainWindow).GetMethod(
            "AddTableRow",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var addColumn = typeof(MainWindow).GetMethod(
            "AddTableColumn",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var cycle = typeof(MainWindow).GetMethod(
            "CycleTableAlignment",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

        addRow.Invoke(window, null);
        Assert.Contains("|  |  |", editor.Text);

        editor.CaretOffset = editor.Text.IndexOf("| A |", StringComparison.Ordinal) + 2;
        addColumn.Invoke(window, null);
        Assert.Contains("|  | A | B |", editor.Text);

        cycle.Invoke(window, null);
        Assert.Contains("| :--- | --- | --- |", editor.Text);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task TableOfContentsAutoUpdates()
    {
        var path = Path.Combine(_root, "toc-auto.md");
        File.WriteAllText(path, "<!-- toc -->\n- [Old](#old)\n\n# One\n\n## Two\n");

        var services = new AppServices(Path.Combine(_root, "settings-toc-auto"), Path.Combine(_root, "drafts-toc-auto"));
        var window = new MainWindow(services, CommandLineOptions.Parse([])) { Width = 900, Height = 700 };
        window.Show();
        await window.OpenFileForTestAsync(path);
        await Task.Delay(800);
        Dispatcher.UIThread.RunJobs();

        var editorField = typeof(MainWindow).GetField(
            "_editor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var editor = (AvaloniaEdit.TextEditor)editorField.GetValue(window)!;

        Assert.DoesNotContain("[Old](#old)", editor.Text);
        Assert.Contains("- [One](#one)", editor.Text);
        Assert.Contains("  - [Two](#two)", editor.Text);

        editor.Document.Insert(editor.Document.TextLength, "\n\n# Three\n");
        await Task.Delay(800);
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("- [Three](#three)", editor.Text);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task TableOfContentsUpdatesAndHeadingAnchorIsFound()
    {
        var path = Path.Combine(_root, "toc.md");
        File.WriteAllText(path, "# One\n\n## Two\n");

        var services = new AppServices(Path.Combine(_root, "settings-toc2"), Path.Combine(_root, "drafts-toc2"));
        var window = new MainWindow(services, CommandLineOptions.Parse([])) { Width = 900, Height = 700 };
        window.Show();
        await window.OpenFileForTestAsync(path);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();

        var editorField = typeof(MainWindow).GetField(
            "_editor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var editor = (AvaloniaEdit.TextEditor)editorField.GetValue(window)!;

        var insert = typeof(MainWindow).GetMethod(
            "InsertTableOfContents",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        insert.Invoke(window, null);
        Assert.Contains("<!-- toc -->", editor.Text);
        Assert.Contains("- [One](#one)", editor.Text);
        Assert.Contains("  - [Two](#two)", editor.Text);

        editor.Document.Insert(editor.Document.TextLength, "\n\n# Three\n");
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();
        insert.Invoke(window, null);
        await Task.Delay(500);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(
            System.Text.RegularExpressions.Regex
                .Matches(editor.Text, "<!-- toc -->")
                .Cast<System.Text.RegularExpressions.Match>());
        Assert.Contains("- [Three](#three)", editor.Text);

        var oneIndex = editor.Text.IndexOf("# One", StringComparison.Ordinal);
        Assert.True(oneIndex >= 0);
        editor.CaretOffset = oneIndex + 2;
        var anchor = typeof(MainWindow).GetMethod(
            "CurrentHeadingAnchor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        Assert.Equal("#one", anchor.Invoke(window, null));

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task TaskCheckboxIsKeyboardFocusable()
    {
        var path = Path.Combine(_root, "task-focus.md");
        File.WriteAllText(path, "- [ ] focus me\n");

        var services = new AppServices(Path.Combine(_root, "settings-task2"), Path.Combine(_root, "drafts-task2"));
        var window = new MainWindow(services, CommandLineOptions.Parse([])) { Width = 900, Height = 700 };
        window.Show();
        await window.OpenFileForTestAsync(path);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();

        var checkboxes = window.GetVisualDescendants().OfType<CheckBox>().ToList();
        Assert.NotEmpty(checkboxes);
        Assert.Contains(checkboxes, box => box.Focusable);

        window.Close();
        services.Dispose();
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

internal static class TestSample
{
    public static string CreateLong(string root)
    {
        var path = Path.Combine(root, "long.md");
        var builder = new System.Text.StringBuilder();
        for (var i = 1; i <= 120; i++)
        {
            builder.Append("# Section ").Append(i).AppendLine().AppendLine();
            builder.Append("Paragraph ").Append(i)
                .Append(" with enough text to take a line or two. It exists so the editor and preview both scroll.")
                .AppendLine().AppendLine();
        }

        File.WriteAllText(path, builder.ToString());
        return path;
    }

    public static string Create(string root)
    {
        var path = Path.Combine(root, "sample.md");
        File.WriteAllText(path, """
            # AirMarkdown 测试文档

            这是第一段，含 **粗体**、*斜体*、~~删除线~~ 与 `行内代码`，以及一个[链接](https://example.com)。

            ## 列表

            - 第一项
            - 第二项
              - 嵌套项
            - [x] 已完成
            - [ ] 未完成

            > 引用第一段
            >
            > > 嵌套引用

            ```csharp
            public static class Hello
            {
                public static string Name => "world";
            }
            ```

            | 左对齐 | 居中 | 右对齐 |
            |:--|:--:|--:|
            | a | b | 1 |
            | c | d | 2 |

            ---

            <div>inline html</div>

            结束。
            """);
        return path;
    }

    public static string CreateRich(string root)
    {
        var imagePath = Path.Combine(root, "pixel.png");
        using (var bitmap = new SkiaSharp.SKBitmap(320, 160))
        {
            using (var canvas = new SkiaSharp.SKCanvas(bitmap))
            {
                canvas.Clear(new SkiaSharp.SKColor(0xE3, 0x56, 0x3B));
            }

            using var data = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(imagePath, data.ToArray());
        }

        var path = Path.Combine(root, "rich.md");
        File.WriteAllText(path, """
            # Rich content

            ![pixel](pixel.png)

            ![remote](https://example.com/x.png)

            ![missing](nope.png)

            <div>block html</div>

            ---

            tail
            """);
        return path;
    }
}
