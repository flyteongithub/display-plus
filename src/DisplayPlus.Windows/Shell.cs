using System.Runtime.InteropServices;
using DisplayPlus.Core.Hotkeys;
using Microsoft.Win32;

namespace DisplayPlus.Windows;

/// <summary>Global hotkeys through RegisterHotKey. Presses arrive as WM_HOTKEY on the window.</summary>
public static class GlobalHotkeys
{
    public const int WM_HOTKEY = 0x0312;

    // Holding the keys down shouldn't fire the same profile over and over.
    private const uint MOD_NOREPEAT = 0x4000;

    public static bool Register(IntPtr window, int id, Hotkey hotkey) =>
        RegisterHotKey(window, id, (uint)hotkey.Modifiers | MOD_NOREPEAT, (uint)hotkey.Key);

    public static void Unregister(IntPtr window, int id) => UnregisterHotKey(window, id);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}

/// <summary>Start with Windows, through the per-user Run key. No admin needed.</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Display+";

    public static string CommandFor(string exePath) => $"\"{exePath}\" --tray";

    public static bool IsEnabled(string exePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string value &&
            string.Equals(value, CommandFor(exePath), StringComparison.OrdinalIgnoreCase);
    }

    public static void Set(bool enabled, string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            key.SetValue(ValueName, CommandFor(exePath));
        }
        else if (key.GetValue(ValueName) is not null)
        {
            key.DeleteValue(ValueName);
        }
    }
}
