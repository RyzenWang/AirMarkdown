namespace AirMarkdown.App.Services;

public enum BenchmarkMode
{
    None,
    Startup,
    Open,
    Render
}

/// <summary>
/// Parsed command line: one option set, one optional path, nothing cleverer. The first
/// file or folder wins; other path arguments are ignored as the specification says.
/// </summary>
public sealed class CommandLineOptions
{
    private CommandLineOptions()
    {
    }

    public bool ShowHelp { get; private init; }

    public bool ShowVersion { get; private init; }

    public bool IsHelpOnly => ShowHelp && TargetPath is null;

    public BenchmarkMode Benchmark { get; private init; }

    public string? TargetPath { get; private init; }

    public IReadOnlyList<string> UnknownOptions { get; private init; } = [];

    public bool NeedsConsole => Benchmark == BenchmarkMode.Open || ShowVersion;

    public static CommandLineOptions Parse(IReadOnlyList<string>? args)
    {
        var showHelp = false;
        var showVersion = false;
        var benchmark = BenchmarkMode.None;
        var unknown = new List<string>();
        var paths = new List<string>();
        var pathsOnly = false;

        if (args is not null)
        {
            foreach (var raw in args)
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                if (pathsOnly)
                {
                    paths.Add(raw);
                    continue;
                }

                switch (raw)
                {
                    case "--":
                        pathsOnly = true;
                        continue;
                    case "-h" or "--help" or "-?":
                        showHelp = true;
                        continue;
                    case "-v" or "--version":
                        showVersion = true;
                        continue;
                    case "--bench=startup":
                        benchmark = BenchmarkMode.Startup;
                        continue;
                    case "--bench=open":
                        benchmark = BenchmarkMode.Open;
                        continue;
                    case "--bench=render":
                        benchmark = BenchmarkMode.Render;
                        continue;
                }

                if (raw.StartsWith("--bench=", StringComparison.Ordinal))
                {
                    unknown.Add(raw);
                    continue;
                }

                if (raw.Length > 1 && raw[0] == '-')
                {
                    unknown.Add(raw);
                    continue;
                }

                paths.Add(raw);
            }
        }

        string? target = null;
        foreach (var path in paths)
        {
            if (File.Exists(path) || Directory.Exists(path))
            {
                target = path;
                break;
            }
        }

        // Keep an explicitly named but missing file so the window can explain it.
        target ??= paths.FirstOrDefault();

        return new CommandLineOptions
        {
            ShowHelp = showHelp,
            ShowVersion = showVersion,
            Benchmark = benchmark,
            TargetPath = target,
            UnknownOptions = unknown
        };
    }
}

/// <summary>Startup arguments available to the window without passing them through XAML.</summary>
public static class StartupOptions
{
    public static CommandLineOptions Current { get; set; } = CommandLineOptions.Parse([]);
}
