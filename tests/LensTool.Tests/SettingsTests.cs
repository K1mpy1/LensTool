using System.IO;
using System.Windows.Input;
using LensTool.Settings;
using LensTool.UI;
using Microsoft.Win32;

namespace LensTool.Tests;

public class SettingsStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"lenstool-settings-{Guid.NewGuid():N}", "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(Path.GetDirectoryName(_path)))
            Directory.Delete(Path.GetDirectoryName(_path)!, recursive: true);
    }

    [Fact]
    public void MissingFileGivesDefaults()
    {
        var settings = SettingsStore.Load(_path);

        Assert.Equal(new AppSettings().TranslateHotkey, settings.TranslateHotkey);
        Assert.Equal(["Offline"], settings.TranslationEngines);
    }

    [Fact]
    public void SavedSettingsRoundTrip()
    {
        var original = new AppSettings
        {
            TranslateHotkey = new HotkeyGesture(ModifierKeys.Control | ModifierKeys.Shift, Key.F1),
            ImageSearchHotkey = new HotkeyGesture(ModifierKeys.Windows, Key.Q),
            TranslationEngines = ["DeepL", "Offline"],
            TargetLanguage = "DE",
            OcrLanguage = "en-US",
            SaveCaptures = true,
            CaptureFolder = @"D:\Shots",
        };

        SettingsStore.Save(original, _path);
        var loaded = SettingsStore.Load(_path);

        Assert.Equal(original.TranslateHotkey, loaded.TranslateHotkey);
        Assert.Equal(original.ImageSearchHotkey, loaded.ImageSearchHotkey);
        Assert.Equal(original.TranslationEngines, loaded.TranslationEngines);
        Assert.Equal("DE", loaded.TargetLanguage);
        Assert.Equal("en-US", loaded.OcrLanguage);
        Assert.True(loaded.SaveCaptures);
        Assert.Equal(@"D:\Shots", loaded.CaptureFolder);
        Assert.Contains("\"Control, Shift\"", File.ReadAllText(_path)); // enums are stored by name
        Assert.False(File.Exists(_path + ".tmp"));
    }

    [Fact]
    public void BrokenFileGivesDefaults()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, "{ not json");

        Assert.Equal(new AppSettings().TargetLanguage, SettingsStore.Load(_path).TargetLanguage);
    }

    [Fact]
    public void HandEditedValuesAreRepaired()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, """
            {
              "TranslateHotkey": { "Modifiers": "Shift", "Key": "T" },
              "TranslationEngines": ["offline", "Bing", "google"],
              "TargetLanguage": "",
              "OcrLanguage": " "
            }
            """);

        var settings = SettingsStore.Load(_path);

        Assert.Equal(new AppSettings().TranslateHotkey, settings.TranslateHotkey); // Shift alone is not allowed
        Assert.Equal(["Google", "Offline"], settings.TranslationEngines);          // known names, canonical order
        Assert.Equal("RU", settings.TargetLanguage);
        Assert.Null(settings.OcrLanguage);
    }

    [Theory]
    [InlineData(Key.T, ModifierKeys.Control | ModifierKeys.Alt, true)]
    [InlineData(Key.Q, ModifierKeys.Windows, true)]
    [InlineData(Key.T, ModifierKeys.Shift, false)]
    [InlineData(Key.T, ModifierKeys.None, false)]
    [InlineData(Key.LeftCtrl, ModifierKeys.Control, false)]
    public void HotkeyBoxAcceptsOnlyGlobalCombinations(Key key, ModifierKeys modifiers, bool accepted) =>
        Assert.Equal(accepted, HotkeyBox.FromKeyPress(key, modifiers) is not null);
}

public class SettingsWindowTests : IDisposable
{
    private readonly string _keyPath = $@"Software\LensToolTests\{Guid.NewGuid():N}";

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);

    [Fact]
    public void SaveProducesEditedSettings()
    {
        AppSettings? result = null;
        bool? dialogResult = null;
        string? error = null;

        RunSta(() =>
        {
            var window = new SettingsWindow(new AppSettings(), new Autostart(_keyPath), @"C:\Apps\LensTool.exe");
            window.Loaded += (_, _) => window.Dispatcher.BeginInvoke(() =>
            {
                ((System.Windows.Controls.CheckBox)window.FindName("DeepLCheck")).IsChecked = true;
                ((System.Windows.Controls.ComboBox)window.FindName("TargetLanguageBox")).SelectedValue = "EN-US";
                ((HotkeyBox)window.FindName("SearchHotkeyBox")).Gesture = new HotkeyGesture(ModifierKeys.Control | ModifierKeys.Alt, Key.L);
                var save = (System.Windows.Controls.Button)window.FindName("SaveButton");
                save.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                var errorText = (System.Windows.Controls.TextBlock)window.FindName("ErrorText");
                if (errorText.Visibility == System.Windows.Visibility.Visible)
                {
                    error = errorText.Text;
                    window.Close();
                }
            });
            dialogResult = window.ShowDialog();
            result = window.Result;
        });

        Assert.Null(error);
        Assert.True(dialogResult);
        Assert.Equal(["DeepL", "Offline"], result!.TranslationEngines);
        Assert.Equal("EN-US", result.TargetLanguage);
        Assert.Equal("RU", result.FallbackTargetLanguage); // English text goes to Russian when the target is English
        Assert.Equal(new HotkeyGesture(ModifierKeys.Control | ModifierKeys.Alt, Key.L), result.ImageSearchHotkey);
    }

    [Fact]
    public void SameHotkeyTwiceIsRejected()
    {
        string? error = null;
        AppSettings? result = null;

        RunSta(() =>
        {
            var settings = new AppSettings();
            var window = new SettingsWindow(settings, new Autostart(_keyPath), @"C:\Apps\LensTool.exe");
            window.Loaded += (_, _) => window.Dispatcher.BeginInvoke(() =>
            {
                ((HotkeyBox)window.FindName("SearchHotkeyBox")).Gesture = settings.TranslateHotkey;
                ((System.Windows.Controls.Button)window.FindName("SaveButton"))
                    .RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                error = ((System.Windows.Controls.TextBlock)window.FindName("ErrorText")).Text;
                window.Close();
            });
            window.ShowDialog();
            result = window.Result;
        });

        Assert.Contains("разные", error);
        Assert.Null(result);
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
            throw new Xunit.Sdk.XunitException("UI thread failed: " + failure);
    }
}

public class AutostartTests : IDisposable
{
    private readonly string _keyPath = $@"Software\LensToolTests\{Guid.NewGuid():N}";

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);

    [Fact]
    public void EnableAndDisable()
    {
        var autostart = new Autostart(_keyPath);
        const string exe = @"C:\Apps\LensTool\LensTool.exe";

        Assert.False(autostart.IsEnabled(exe));

        autostart.Set(true, exe);
        Assert.True(autostart.IsEnabled(exe));
        Assert.False(autostart.IsEnabled(@"C:\Other\LensTool.exe")); // an entry for another copy does not count

        autostart.Set(false, exe);
        Assert.False(autostart.IsEnabled(exe));
    }
}
