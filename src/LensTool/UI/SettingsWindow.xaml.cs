using System.Windows;
using System.Windows.Controls;
using LensTool.Ocr;
using LensTool.Settings;
using LensTool.Translation;
using Microsoft.Win32;

namespace LensTool.UI;

/// <summary>
/// Settings dialog. Produces a new <see cref="AppSettings"/> in <see cref="Result"/>;
/// API keys and autostart are written directly because they do not live in the settings file.
/// </summary>
public partial class SettingsWindow : Window
{
    private sealed record Choice(string Name, string? Code);

    private static readonly Choice[] TargetLanguages =
    [
        new("Русский", "RU"), new("English", "EN-US"), new("Deutsch", "DE"), new("Français", "FR"),
        new("Español", "ES"), new("Italiano", "IT"), new("Polski", "PL"), new("Українська", "UK"),
        new("Português", "PT-BR"), new("中文", "ZH"), new("日本語", "JA"),
    ];

    private readonly AppSettings _original;
    private readonly Autostart _autostart;
    private readonly string _exePath;

    public SettingsWindow(AppSettings settings, Autostart autostart, string exePath)
    {
        InitializeComponent();
        _original = settings;
        _autostart = autostart;
        _exePath = exePath;

        TranslateHotkeyBox.Gesture = settings.TranslateHotkey;
        SearchHotkeyBox.Gesture = settings.ImageSearchHotkey;

        TargetLanguageBox.ItemsSource = TargetLanguages;
        TargetLanguageBox.SelectedValue = TargetLanguages.FirstOrDefault(l => SameLanguage(l.Code!, settings.TargetLanguage))?.Code ?? "RU";

        GoogleCheck.IsChecked = IsEngineOn(settings, "Google");
        DeepLCheck.IsChecked = IsEngineOn(settings, "DeepL");
        OfflineCheck.IsChecked = IsEngineOn(settings, "Offline");
        GoogleKeyStatus.Text = KeyStatus(GoogleCloudTranslator.ApiKeyVariable);
        DeepLKeyStatus.Text = KeyStatus(DeepLTranslator.ApiKeyVariable);

        var ocrChoices = new List<Choice> { new("Авто (языки Windows)", null) };
        ocrChoices.AddRange(WindowsOcrEngine.AvailableLanguages.Select(tag => new Choice(tag, tag)));
        OcrLanguageBox.ItemsSource = ocrChoices;
        OcrLanguageBox.SelectedIndex = Math.Max(0, ocrChoices.FindIndex(c => c.Code == settings.OcrLanguage));

        AutostartCheck.IsChecked = autostart.IsEnabled(exePath);
        SaveCapturesCheck.IsChecked = settings.SaveCaptures;
        CaptureFolderBox.Text = settings.CaptureFolder;

        Loaded += (_, _) => BringToFront();
    }

    /// <summary>
    /// A tray app is a background process, so Windows may open its window behind the active one.
    /// A short Topmost pulse puts it on top even when activation itself is refused.
    /// </summary>
    private void BringToFront()
    {
        Topmost = true;
        Activate();
        Interop.NativeMethods.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        Topmost = false;
        TranslateHotkeyBox.Focus();
    }

    /// <summary>New settings after "Сохранить"; null when the dialog was cancelled.</summary>
    public AppSettings? Result { get; private set; }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Папка для снимков", InitialDirectory = CaptureFolderBox.Text };
        if (dialog.ShowDialog(this) == true)
            CaptureFolderBox.Text = dialog.FolderName;
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        string? error = Validate();
        if (error is not null)
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            SaveKey(GoogleCloudTranslator.ApiKeyVariable, GoogleKeyBox.Password);
            SaveKey(DeepLTranslator.ApiKeyVariable, DeepLKeyBox.Password);
            if (AutostartCheck.IsChecked != _autostart.IsEnabled(_exePath))
                _autostart.Set(AutostartCheck.IsChecked == true, _exePath);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            ErrorText.Text = "Не удалось сохранить ключ или автозапуск: " + ex.Message;
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        string target = (string)TargetLanguageBox.SelectedValue;
        Result = _original with
        {
            TranslateHotkey = TranslateHotkeyBox.Gesture!,
            ImageSearchHotkey = SearchHotkeyBox.Gesture!,
            TargetLanguage = target,
            // Text already in the target language goes to English, or to Russian when the target is English.
            FallbackTargetLanguage = SameLanguage(target, "EN") ? "RU" : "EN-US",
            TranslationEngines = AppSettings.KnownEngines.Where(engine => EngineCheck(engine).IsChecked == true).ToList(),
            OcrLanguage = ((Choice)OcrLanguageBox.SelectedItem).Code,
            SaveCaptures = SaveCapturesCheck.IsChecked == true,
            CaptureFolder = CaptureFolderBox.Text.Trim(),
        };
        DialogResult = true;
    }

    private string? Validate()
    {
        if (!SettingsStore.IsUsable(TranslateHotkeyBox.Gesture) || !SettingsStore.IsUsable(SearchHotkeyBox.Gesture))
            return "Горячая клавиша должна содержать Ctrl, Alt или Win и обычную клавишу.";
        if (TranslateHotkeyBox.Gesture == SearchHotkeyBox.Gesture)
            return "У перевода и поиска должны быть разные горячие клавиши.";
        if (AppSettings.KnownEngines.All(engine => EngineCheck(engine).IsChecked != true))
            return "Включите хотя бы один движок перевода.";
        if (SaveCapturesCheck.IsChecked == true && string.IsNullOrWhiteSpace(CaptureFolderBox.Text))
            return "Укажите папку для снимков.";
        return null;
    }

    private CheckBox EngineCheck(string engine) => engine switch
    {
        "Google" => GoogleCheck,
        "DeepL" => DeepLCheck,
        _ => OfflineCheck,
    };

    /// <summary>Stores a non-empty key in the user's environment and in this process (empty = keep the old key).</summary>
    private static void SaveKey(string variable, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;
        Environment.SetEnvironmentVariable(variable, value.Trim(), EnvironmentVariableTarget.User);
        Environment.SetEnvironmentVariable(variable, value.Trim());
        AppLog.Info($"Ключ {variable} обновлён");
    }

    private static string KeyStatus(string variable) => ApiKeys.Read(variable) is null ? "ключа нет" : "ключ задан";

    private static bool IsEngineOn(AppSettings settings, string engine) =>
        settings.TranslationEngines.Contains(engine, StringComparer.OrdinalIgnoreCase);

    private static bool SameLanguage(string a, string b) => TranslationService.SameLanguage(a, b);
}
