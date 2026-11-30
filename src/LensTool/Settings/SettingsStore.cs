using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Input;

namespace LensTool.Settings;

/// <summary>Reads and writes <see cref="AppSettings"/> as JSON (%APPDATA%\LensTool\settings.json).</summary>
public static class SettingsStore
{
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LensTool", "settings.json");

    // Enums as names ("Control, Alt", "T"), so the file stays readable and editable by hand.
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Settings from the file; defaults when it is missing, and defaults plus a log entry when it is broken.</summary>
    public static AppSettings Load(string path)
    {
        if (!File.Exists(path))
            return new AppSettings();
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options);
            return Normalize(settings ?? new AppSettings());
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            AppLog.Error($"Не удалось прочитать настройки {path}, использую значения по умолчанию", ex);
            return new AppSettings();
        }
    }

    /// <summary>Writes through a temporary file, so a crash never leaves a half-written settings file.</summary>
    public static void Save(AppSettings settings, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Repairs values a hand-edited file may get wrong.</summary>
    public static AppSettings Normalize(AppSettings settings)
    {
        var defaults = new AppSettings();
        var engines = AppSettings.KnownEngines
            .Where(known => settings.TranslationEngines?.Contains(known, StringComparer.OrdinalIgnoreCase) == true)
            .ToList();

        return settings with
        {
            TranslateHotkey = IsUsable(settings.TranslateHotkey) ? settings.TranslateHotkey : defaults.TranslateHotkey,
            ImageSearchHotkey = IsUsable(settings.ImageSearchHotkey) ? settings.ImageSearchHotkey : defaults.ImageSearchHotkey,
            TranslationEngines = engines.Count > 0 ? engines : defaults.TranslationEngines,
            TargetLanguage = string.IsNullOrWhiteSpace(settings.TargetLanguage) ? defaults.TargetLanguage : settings.TargetLanguage,
            FallbackTargetLanguage = string.IsNullOrWhiteSpace(settings.FallbackTargetLanguage)
                ? defaults.FallbackTargetLanguage : settings.FallbackTargetLanguage,
            CaptureFolder = string.IsNullOrWhiteSpace(settings.CaptureFolder) ? defaults.CaptureFolder : settings.CaptureFolder,
            OcrLanguage = string.IsNullOrWhiteSpace(settings.OcrLanguage) ? null : settings.OcrLanguage,
        };
    }

    /// <summary>A global hotkey needs a real key and Ctrl, Alt or Win (Shift alone would break typing).</summary>
    public static bool IsUsable(HotkeyGesture? gesture) =>
        gesture is not null
        && gesture.Key != Key.None
        && (gesture.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0;
}
