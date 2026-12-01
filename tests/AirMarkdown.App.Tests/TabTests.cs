using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using AirMarkdown.App.Services;
using AirMarkdown.App.Views;

namespace AirMarkdown.App.Tests;

public sealed class TabTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AirMarkdownTests", Guid.NewGuid().ToString("N"));

    public TabTests() => Directory.CreateDirectory(_root);

    private (MainWindow Window, AppServices Services) CreateWindow()
    {
        var services = new AppServices(Path.Combine(_root, "settings"), Path.Combine(_root, "drafts"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, services);
    }

    private string WriteFile(string name, string text)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, text);
        return path;
    }

    [AvaloniaFact]
    public async Task OpeningASecondFileAddsATab()
    {
        var first = WriteFile("one.md", "# One\n");
        var second = WriteFile("two.md", "# Two\n");
        var (window, services) = CreateWindow();

        await window.OpenFileForTestAsync(first);
        Assert.Equal(1, window.TabCountForTest);

        await window.OpenFileForTestAsync(second);
        Assert.Equal(2, window.TabCountForTest);
        Assert.Equal(1, window.ActiveTabIndexForTest);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task OpeningTheSameFileTwiceSwitchesInsteadOfDuplicating()
    {
        var first = WriteFile("one.md", "# One\n");
        var second = WriteFile("two.md", "# Two\n");
        var (window, services) = CreateWindow();

        await window.OpenFileForTestAsync(first);
        await window.OpenFileForTestAsync(second);
        await window.OpenFileForTestAsync(first);

        Assert.Equal(2, window.TabCountForTest);
        Assert.Equal(0, window.ActiveTabIndexForTest);
        Assert.Equal("# One\n", window.EditorForTest.Text);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task SwitchingTabsRestoresTheOtherBuffer()
    {
        var first = WriteFile("one.md", "# One\n");
        var second = WriteFile("two.md", "# Two\n");
        var (window, services) = CreateWindow();

        await window.OpenFileForTestAsync(first);
        window.EditorForTest.Text = "# One edited\n";
        Dispatcher.UIThread.RunJobs();

        await window.OpenFileForTestAsync(second);
        Assert.Equal("# Two\n", window.EditorForTest.Text);

        await window.OpenFileForTestAsync(first);
        Assert.Equal("# One edited\n", window.EditorForTest.Text);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task ClosingTheLastTabLeavesAnEmptyOne()
    {
        var only = WriteFile("one.md", "# One\n");
        var (window, services) = CreateWindow();

        await window.OpenFileForTestAsync(only);
        await window.CloseTabForTestAsync();

        Assert.Equal(1, window.TabCountForTest);
        Assert.Equal(string.Empty, window.EditorForTest.Text);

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
