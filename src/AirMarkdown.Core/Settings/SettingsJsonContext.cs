using System.Text.Json.Serialization;

namespace AirMarkdown.Core.Settings;

/// <summary>
/// Source-generated serialization keeps settings AOT-safe: no reflection-based JSON is
/// used anywhere in the application.
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(Files.DraftRecord))]
[JsonSerializable(typeof(Files.HistoryRecord))]
[JsonSerializable(typeof(SessionTabState))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext
{
}
