using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DisplayPlus.Core.Profiles;

/// <summary>Reads and writes settings.json. Never throws away a file it can't read.</summary>
public static class SettingsStore
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,

        // Keep shortcuts like "Ctrl+Alt+1" readable instead of \u002B escapes. It's a local file.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>%APPDATA%\Display+\settings.json</summary>
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Display+", "settings.json");

    /// <summary>
    /// Loads settings. A missing file gives fresh defaults with <paramref name="isNew"/> set. A broken
    /// file is kept next to it as settings.json.bad and defaults are used, so nothing is lost.
    /// </summary>
    public static AppSettings Load(string path, out bool isNew)
    {
        isNew = !File.Exists(path);
        if (isNew)
        {
            return new AppSettings();
        }

        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions) ?? new AppSettings();
            settings.Displays = new Dictionary<string, DisplayMemory>(settings.Displays, StringComparer.OrdinalIgnoreCase);
            return settings;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            File.Copy(path, path + ".bad", overwrite: true);
            return new AppSettings();
        }
    }

    public static AppSettings Load(string path) => Load(path, out _);

    /// <summary>Writes to a temp file first, so a crash mid-save can't leave half a file.</summary>
    public static void Save(AppSettings settings, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(temp, path, overwrite: true);
    }

    public static string Serialize(AppSettings settings) => JsonSerializer.Serialize(settings, JsonOptions);

    public static AppSettings Deserialize(string json) =>
        JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
}
