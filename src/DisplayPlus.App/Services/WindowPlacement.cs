using System.Windows;
using System.Windows.Interop;
using DisplayPlus.Core.Models;

namespace DisplayPlus.App.Services;

/// <summary>
/// Puts small windows exactly where they belong in physical pixels. WPF's own Left and Top are
/// in DIPs of whichever display the window starts on, which goes wrong across displays with
/// different scaling.
/// </summary>
internal static class WindowPlacement
{
    public enum Anchor
    {
        Center,
        BottomCenter,
        NearTray,
    }

    /// <summary>Shows the window (if needed) and places it inside <paramref name="area"/>.</summary>
    public static void Place(Window window, PixelRect area, Anchor anchor, bool activate)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        var hwnd = new WindowInteropHelper(window).EnsureHandle();

        // Move onto the target display first, so WPF picks up its scaling and resizes the window.
        Native.SetWindowPos(hwnd, IntPtr.Zero, area.X + 8, area.Y + 8, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        var firstShow = !window.IsVisible;
        if (firstShow)
        {
            // Invisible until it's in the right place, so it doesn't flash in the corner first.
            window.Opacity = 0;
            window.ShowActivated = activate;
            window.Show();
        }

        window.UpdateLayout();
        Native.GetWindowRect(hwnd, out var rect);
        var (w, h) = (rect.Width, rect.Height);
        var margin = (int)(12 * Math.Max(1, h / Math.Max(1, window.ActualHeight)));

        var (x, y) = anchor switch
        {
            Anchor.BottomCenter => (area.X + (area.Width - w) / 2, area.Bottom - h - margin * 5),
            Anchor.NearTray => TrayCorner(area, w, h, margin),
            _ => (area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2),
        };

        Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        if (firstShow)
        {
            window.Opacity = 1;
        }

        if (activate)
        {
            window.Activate();
        }
    }

    public static PixelRect WorkArea(Native.MONITORINFO info) =>
        new(info.rcWork.Left, info.rcWork.Top, info.rcWork.Width, info.rcWork.Height);

    // The taskbar can sit on any edge. Work out which from the gap between the monitor and its work area.
    private static (int X, int Y) TrayCorner(PixelRect work, int w, int h, int margin)
    {
        var monitor = Native.MonitorUnderCursor().rcMonitor;
        var x = work.Right - w - margin;
        var y = work.Bottom - h - margin;
        if (work.Y > monitor.Top)
        {
            y = work.Y + margin;
        }

        if (work.X > monitor.Left)
        {
            x = work.X + margin;
        }

        return (x, y);
    }
}
