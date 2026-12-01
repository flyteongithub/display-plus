using System.IO;
using System.Runtime.InteropServices;
using System.Windows;

namespace DisplayPlus.App.Services;

/// <summary>The notification area icon, through Shell_NotifyIcon.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly IntPtr _window;
    private readonly IntPtr _icon;
    private string _tip = "Display+";
    private bool _added;

    public TrayIcon(IntPtr window)
    {
        _window = window;
        _icon = LoadAppIcon(Native.GetSystemMetrics(Native.SM_CXSMICON));
    }

    public void Show()
    {
        var data = Data();
        _added = Native.Shell_NotifyIcon(Native.NIM_ADD, ref data);
        if (_added)
        {
            data.uVersion = Native.NOTIFYICON_VERSION_4;
            Native.Shell_NotifyIcon(Native.NIM_SETVERSION, ref data);
        }
    }

    public void SetTip(string tip)
    {
        _tip = tip.Length > 120 ? tip[..120] : tip;
        if (_added)
        {
            var data = Data();
            Native.Shell_NotifyIcon(Native.NIM_MODIFY, ref data);
        }
    }

    public void Dispose()
    {
        if (_added)
        {
            var data = Data();
            Native.Shell_NotifyIcon(Native.NIM_DELETE, ref data);
            _added = false;
        }

        if (_icon != IntPtr.Zero)
        {
            Native.DestroyIcon(_icon);
        }
    }

    private Native.NOTIFYICONDATA Data() => new()
    {
        cbSize = (uint)Marshal.SizeOf<Native.NOTIFYICONDATA>(),
        hWnd = _window,
        uID = 1,
        uFlags = Native.NIF_MESSAGE | Native.NIF_ICON | Native.NIF_TIP | Native.NIF_SHOWTIP,
        uCallbackMessage = ShellWindow.TrayMessage,
        hIcon = _icon,
        szTip = _tip,
        szInfo = "",
        szInfoTitle = "",
    };

    /// <summary>
    /// Picks the right size out of the app's .ico. Reading the file directly avoids pulling in
    /// WinForms or System.Drawing just for a tray icon.
    /// </summary>
    internal static unsafe IntPtr LoadAppIcon(int size)
    {
        var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/DisplayPlus.ico"));
        if (resource is null)
        {
            return IntPtr.Zero;
        }

        byte[] bytes;
        using (var stream = resource.Stream)
        using (var memory = new MemoryStream())
        {
            stream.CopyTo(memory);
            bytes = memory.ToArray();
        }

        // ICONDIR: reserved, type, count. Then 16-byte entries: width, height, ..., size at 8, offset at 12.
        int count = BitConverter.ToUInt16(bytes, 4);
        var best = -1;
        var bestWidth = int.MaxValue;
        for (var i = 0; i < count; i++)
        {
            var entry = 6 + i * 16;
            var width = bytes[entry] == 0 ? 256 : bytes[entry];
            var fits = width >= size;
            if ((fits && width < bestWidth) || best < 0)
            {
                best = entry;
                bestWidth = fits ? width : int.MaxValue;
            }
        }

        var length = BitConverter.ToInt32(bytes, best + 8);
        var offset = BitConverter.ToInt32(bytes, best + 12);
        fixed (byte* start = &bytes[offset])
        {
            return Native.CreateIconFromResourceEx(start, (uint)length, true, 0x00030000, size, size, 0);
        }
    }
}
