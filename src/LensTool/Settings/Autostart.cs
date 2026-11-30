using Microsoft.Win32;

namespace LensTool.Settings;

/// <summary>Start with Windows: a value in the current user's Run key (no admin rights needed).</summary>
public sealed class Autostart(string runKeyPath = Autostart.RunKeyPath, string valueName = "LensTool")
{
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>True when the Run entry exists and points at <paramref name="exePath"/>.</summary>
    public bool IsEnabled(string exePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(runKeyPath);
        return key?.GetValue(valueName) is string command
               && string.Equals(command, Command(exePath), StringComparison.OrdinalIgnoreCase);
    }

    public void Set(bool enabled, string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(runKeyPath);
        if (enabled)
            key.SetValue(valueName, Command(exePath));
        else
            key.DeleteValue(valueName, throwOnMissingValue: false);
    }

    private static string Command(string exePath) => $"\"{exePath}\"";
}
