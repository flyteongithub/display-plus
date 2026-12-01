using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DisplayPlus.App.Services;
using DisplayPlus.Core.Hotkeys;

namespace DisplayPlus.App.Controls;

/// <summary>
/// Click it, press a key combination, done. Esc cancels, Backspace or Delete clears it.
/// While it's listening, the app's own global shortcuts are paused so they can be recorded.
/// </summary>
public sealed class HotkeyBox : TextBox
{
    public static readonly DependencyProperty HotkeyProperty = DependencyProperty.Register(
        nameof(Hotkey),
        typeof(Hotkey?),
        typeof(HotkeyBox),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((HotkeyBox)d).ShowCurrent()));

    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder),
        typeof(string),
        typeof(HotkeyBox),
        new PropertyMetadata("None", (d, _) => ((HotkeyBox)d).ShowCurrent()));

    private bool _capturing;

    public HotkeyBox()
    {
        // A subclass doesn't pick up the theme's implicit TextBox style on its own.
        SetResourceReference(StyleProperty, typeof(TextBox));
        IsReadOnly = true;
        IsReadOnlyCaretVisible = false;
        Cursor = Cursors.Hand;
        IsUndoEnabled = false;
        ContextMenu = null;
        ToolTip = "Click, then press the keys you want. Backspace clears it.";
        ShowCurrent();
    }

    /// <summary>Raised when any HotkeyBox starts listening. The app pauses its shortcuts.</summary>
    public static event Action? CaptureStarted;

    /// <summary>Raised when it stops listening.</summary>
    public static event Action? CaptureEnded;

    public Hotkey? Hotkey
    {
        get => (Hotkey?)GetValue(HotkeyProperty);
        set => SetValue(HotkeyProperty, value);
    }

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (!_capturing)
        {
            _capturing = true;
            Text = "Press a shortcut...";
            CaptureStarted?.Invoke();
        }
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        StopCapture();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            _ => e.Key,
        };

        var modifiers = ToModifiers(Keyboard.Modifiers);
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            // Show what's held so far, like "Ctrl + Alt + ...".
            var held = new Hotkey(modifiers, 0).ToString();
            Text = held.Contains('+') ? held[..held.LastIndexOf('+')].Replace("+", " + ") + " + ..." : "Press a shortcut...";
            return;
        }

        if (modifiers == HotkeyModifiers.None && key == Key.Escape)
        {
            Done();
            return;
        }

        if (modifiers == HotkeyModifiers.None && key is Key.Back or Key.Delete)
        {
            Hotkey = null;
            Done();
            return;
        }

        var virtualKey = KeyInterop.VirtualKeyFromKey(key);
        if (!KeyNames.IsKnown(virtualKey))
        {
            return;
        }

        Hotkey = new Hotkey(modifiers, virtualKey);
        Done();
    }

    private static HotkeyModifiers ToModifiers(ModifierKeys keys)
    {
        var result = HotkeyModifiers.None;
        if (keys.HasFlag(ModifierKeys.Control))
        {
            result |= HotkeyModifiers.Control;
        }

        if (keys.HasFlag(ModifierKeys.Alt))
        {
            result |= HotkeyModifiers.Alt;
        }

        if (keys.HasFlag(ModifierKeys.Shift))
        {
            result |= HotkeyModifiers.Shift;
        }

        if (keys.HasFlag(ModifierKeys.Windows))
        {
            result |= HotkeyModifiers.Win;
        }

        return result;
    }

    private void Done()
    {
        StopCapture();
        Keyboard.ClearFocus();
    }

    private void StopCapture()
    {
        if (_capturing)
        {
            _capturing = false;
            CaptureEnded?.Invoke();
        }

        ShowCurrent();
    }

    private void ShowCurrent()
    {
        if (!_capturing)
        {
            Text = Hotkey is { } hotkey ? HotkeyService.Describe(hotkey) : Placeholder;
        }
    }
}
