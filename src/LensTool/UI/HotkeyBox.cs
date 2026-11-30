using System.Windows.Controls;
using System.Windows.Input;
using LensTool.Settings;

namespace LensTool.UI;

/// <summary>Read-only text box that records the key combination pressed in it.</summary>
public sealed class HotkeyBox : TextBox
{
    private HotkeyGesture? _gesture;

    public HotkeyBox()
    {
        IsReadOnly = true;
        IsReadOnlyCaretVisible = false;
        Cursor = Cursors.Hand;
        ToolTip = "Щёлкните и нажмите новое сочетание (например Ctrl+Alt+T)";
    }

    public HotkeyGesture? Gesture
    {
        get => _gesture;
        set
        {
            _gesture = value;
            Text = value?.ToString() ?? "";
        }
    }

    /// <summary>
    /// The gesture for a key press, or null while only modifiers are held or when the combination
    /// cannot be a global hotkey (no Ctrl/Alt/Win).
    /// </summary>
    public static HotkeyGesture? FromKeyPress(Key key, ModifierKeys modifiers)
    {
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.None)
            return null;
        var gesture = new HotkeyGesture(modifiers, key);
        return SettingsStore.IsUsable(gesture) ? gesture : null;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        // Tab and Esc keep their usual meaning (next field, close the dialog).
        if (Keyboard.Modifiers == ModifierKeys.None && e.Key is Key.Tab or Key.Escape)
        {
            base.OnPreviewKeyDown(e);
            return;
        }

        // With Alt held WPF reports Key.System and the real key in SystemKey.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (FromKeyPress(key, Keyboard.Modifiers) is { } gesture)
            Gesture = gesture;
        e.Handled = true;
    }
}
