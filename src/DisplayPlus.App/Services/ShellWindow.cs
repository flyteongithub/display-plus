using System.Windows.Interop;
using System.Windows.Threading;
using DisplayPlus.Windows;

namespace DisplayPlus.App.Services;

/// <summary>
/// A hidden window that owns the tray icon and the global hotkeys, and hears about displays
/// being plugged in or changed. It stays alive while the main window is closed.
/// </summary>
internal sealed class ShellWindow : IDisposable
{
    public const int TrayMessage = Native.WM_APP + 1;

    private readonly HwndSource _source;
    private readonly uint _taskbarCreated;
    private readonly DispatcherTimer _displayDebounce;

    public ShellWindow()
    {
        var parameters = new HwndSourceParameters("Display+")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ExtendedWindowStyle = 0x80, // WS_EX_TOOLWINDOW: never on the taskbar or in Alt+Tab.
        };

        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
        _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");

        // Plugging in a display fires a burst of messages. Wait for it to settle.
        _displayDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _displayDebounce.Tick += (_, _) =>
        {
            _displayDebounce.Stop();
            DisplaysChanged?.Invoke();
        };
    }

    public IntPtr Handle => _source.Handle;

    public event Action<int>? HotkeyPressed;

    /// <summary>Left click (true) or right click (false) on the tray icon.</summary>
    public event Action<bool>? TrayClicked;

    public event Action? DisplaysChanged;

    /// <summary>Explorer restarted, so the tray icon has to be added again.</summary>
    public event Action? TaskbarRestarted;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case GlobalHotkeys.WM_HOTKEY:
                HotkeyPressed?.Invoke(wParam.ToInt32());
                handled = true;
                break;

            case TrayMessage:
                // With NOTIFYICON_VERSION_4 the event is in the low word of lParam. Windows also
                // sends the raw button-up messages, so only react to the select and menu events
                // or every click would count twice.
                var trayEvent = lParam.ToInt32() & 0xFFFF;
                if (trayEvent is Native.NIN_SELECT or Native.NIN_KEYSELECT)
                {
                    TrayClicked?.Invoke(true);
                }
                else if (trayEvent is Native.WM_CONTEXTMENU)
                {
                    TrayClicked?.Invoke(false);
                }

                handled = true;
                break;

            case Native.WM_DISPLAYCHANGE:
            case Native.WM_DEVICECHANGE:
                _displayDebounce.Stop();
                _displayDebounce.Start();
                break;

            default:
                if (msg == _taskbarCreated && _taskbarCreated != 0)
                {
                    TaskbarRestarted?.Invoke();
                }

                break;
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        _displayDebounce.Stop();
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}
