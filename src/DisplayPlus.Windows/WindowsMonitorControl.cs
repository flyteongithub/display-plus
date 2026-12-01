using System.Collections.Concurrent;
using System.Text;
using DisplayPlus.Core;
using DisplayPlus.Core.Ddc;
using DisplayPlus.Core.Models;
using DisplayPlus.Windows.Interop;

namespace DisplayPlus.Windows;

/// <summary>
/// DDC/CI through dxva2. Monitors are slow to answer (tens of milliseconds per value, seconds
/// for the capabilities string), so everything runs on a background thread, one call at a time.
/// </summary>
public sealed class WindowsMonitorControl : IMonitorControl
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ConcurrentDictionary<string, MccsCapabilities> _capabilities = new(StringComparer.OrdinalIgnoreCase);

    public async Task<MonitorControls?> ReadAsync(DisplayInfo display, CancellationToken cancellationToken = default)
    {
        if (!display.IsActive || display.SourceName is null)
        {
            return null;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(() => Read(display), cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> SetAsync(DisplayInfo display, byte code, uint value, CancellationToken cancellationToken = default)
    {
        if (!display.IsActive || display.SourceName is null)
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(() =>
            {
                using var monitor = PhysicalMonitor.Open(display.SourceName);
                return monitor is not null && Retry(() => Dxva2.SetVCPFeature(monitor.Handle, code, value));
            }, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private MonitorControls? Read(DisplayInfo display)
    {
        using var monitor = PhysicalMonitor.Open(display.SourceName!);
        if (monitor is null)
        {
            return null;
        }

        var brightness = Get(monitor.Handle, VcpCode.Brightness);
        var contrast = Get(monitor.Handle, VcpCode.Contrast);
        var input = Get(monitor.Handle, VcpCode.InputSource);
        if (brightness is null && contrast is null && input is null)
        {
            return null;
        }

        var capabilities = _capabilities.GetOrAdd(display.Key.DevicePath, _ => ReadCapabilities(monitor.Handle));
        return new MonitorControls(
            brightness,
            contrast,
            input is { } i ? (int)(i.Current & 0xFF) : null,
            capabilities.ValuesFor(VcpCode.InputSource).Select(v => v & 0xFF).Distinct().ToList());
    }

    private static VcpValue? Get(IntPtr handle, byte code)
    {
        uint current = 0, maximum = 0;
        var ok = Retry(() => Dxva2.GetVCPFeatureAndVCPFeatureReply(handle, code, out _, out current, out maximum));
        return ok ? new VcpValue(current, maximum) : null;
    }

    private static MccsCapabilities ReadCapabilities(IntPtr handle)
    {
        if (!Dxva2.GetCapabilitiesStringLength(handle, out var length) || length == 0 || length > 64 * 1024)
        {
            return MccsCapabilities.None;
        }

        var buffer = new byte[length];
        return Dxva2.CapabilitiesRequestAndCapabilitiesReply(handle, buffer, length)
            ? MccsCapabilities.Parse(Encoding.ASCII.GetString(buffer).TrimEnd('\0'))
            : MccsCapabilities.None;
    }

    /// <summary>DDC/CI is a slow, chatty bus and the odd request just gets dropped.</summary>
    private static bool Retry(Func<bool> call)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (call())
            {
                return true;
            }

            Thread.Sleep(40);
        }

        return false;
    }

    private sealed class PhysicalMonitor : IDisposable
    {
        private readonly PHYSICAL_MONITOR[] _monitors;

        private PhysicalMonitor(PHYSICAL_MONITOR[] monitors) => _monitors = monitors;

        public IntPtr Handle => _monitors[0].hPhysicalMonitor;

        public static PhysicalMonitor? Open(string sourceName)
        {
            var hMonitor = Gdi.FindMonitor(sourceName);
            if (hMonitor == IntPtr.Zero ||
                !Dxva2.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) ||
                count == 0)
            {
                return null;
            }

            var monitors = new PHYSICAL_MONITOR[count];
            return Dxva2.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, monitors) ? new PhysicalMonitor(monitors) : null;
        }

        public void Dispose() => Dxva2.DestroyPhysicalMonitors((uint)_monitors.Length, _monitors);
    }
}
