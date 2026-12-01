using System.Text;
using System.Text.Json;
using AirMarkdown.Core.Files;

namespace AirMarkdown.Core.Settings;

/// <summary>
/// Small JSON settings store. Reading never throws; a missing or broken file means
/// defaults. Writing keeps the previous file as .bak and replaces atomically.
/// </summary>
public sealed class SettingsStore
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private readonly object _gate = new();

    public SettingsStore(string? settingsDirectory = null)
    {
        SettingsDirectory = settingsDirectory ?? AppPaths.SettingsDirectory;
        SettingsPath = Path.Combine(SettingsDirectory, "settings.json");
        BackupPath = SettingsPath + ".bak";
    }

    public string SettingsDirectory { get; }

    public string SettingsPath { get; }

    public string BackupPath { get; }

    public AppSettings Load()
    {
        lock (_gate)
        {
            return Read(SettingsPath) ?? Read(BackupPath) ?? new AppSettings().Normalize();
        }
    }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = await ReadAsync(SettingsPath, cancellationToken).ConfigureAwait(false)
                           ?? await ReadAsync(BackupPath, cancellationToken).ConfigureAwait(false);
            return settings ?? new AppSettings().Normalize();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return new AppSettings().Normalize();
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (_gate)
        {
            try
            {
                settings.Normalize();
                Directory.CreateDirectory(SettingsDirectory);
                if (File.Exists(SettingsPath))
                {
                    try
                    {
                        File.Copy(SettingsPath, BackupPath, overwrite: true);
                    }
                    catch
                    {
                        // A missing backup only weakens recovery; keep writing.
                    }
                }

                var json = JsonSerializer.Serialize(settings, SettingsJsonContext.Default.AppSettings);
                AtomicFileWriter.WriteAllText(SettingsPath, json, Utf8NoBom, keepBackupOnFallback: true);
            }
            catch
            {
                // Preferences must never keep the editor from working.
            }
        }
    }

    public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default) =>
        Task.Run(() => Save(settings), cancellationToken);

    private static AppSettings? Read(string path)
    {
        try
        {
            return File.Exists(path) ? Deserialize(File.ReadAllText(path, Encoding.UTF8)) : null;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<AppSettings?> ReadAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var json = await File.ReadAllTextAsync(path, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
            return Deserialize(json);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static AppSettings? Deserialize(string json)
    {
        try
        {
            var settings = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings);
            return settings?.Normalize();
        }
        catch
        {
            return null;
        }
    }
}
