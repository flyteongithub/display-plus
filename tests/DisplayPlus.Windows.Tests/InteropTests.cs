using System.Runtime.InteropServices;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Profiles;
using DisplayPlus.Core.Planning;
using DisplayPlus.Windows.Displays;
using DisplayPlus.Windows.Interop;

namespace DisplayPlus.Windows.Tests;

/// <summary>
/// The struct sizes Windows expects, from the 64-bit SDK headers. A wrong size makes the API
/// fail with ERROR_INVALID_PARAMETER, or worse, read the wrong fields. These run on any OS.
/// </summary>
public class StructLayoutTests
{
    [Theory]
    [InlineData(typeof(DISPLAYCONFIG_PATH_SOURCE_INFO), 20)]
    [InlineData(typeof(DISPLAYCONFIG_PATH_TARGET_INFO), 48)]
    [InlineData(typeof(DISPLAYCONFIG_PATH_INFO), 72)]
    [InlineData(typeof(DISPLAYCONFIG_VIDEO_SIGNAL_INFO), 48)]
    [InlineData(typeof(DISPLAYCONFIG_SOURCE_MODE), 20)]
    [InlineData(typeof(DISPLAYCONFIG_DESKTOP_IMAGE_INFO), 40)]
    [InlineData(typeof(DISPLAYCONFIG_MODE_INFO), 64)]
    [InlineData(typeof(DISPLAYCONFIG_DEVICE_INFO_HEADER), 20)]
    [InlineData(typeof(DISPLAYCONFIG_TARGET_DEVICE_NAME), 420)]
    [InlineData(typeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME), 84)]
    [InlineData(typeof(DISPLAYCONFIG_TARGET_PREFERRED_MODE), 80)]
    [InlineData(typeof(DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO), 32)]
    [InlineData(typeof(DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE), 24)]
    [InlineData(typeof(DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2), 36)]
    [InlineData(typeof(DISPLAYCONFIG_SET_HDR_STATE), 24)]
    [InlineData(typeof(DISPLAYCONFIG_SOURCE_DPI_SCALE_GET), 32)]
    [InlineData(typeof(DISPLAYCONFIG_SOURCE_DPI_SCALE_SET), 24)]
    [InlineData(typeof(DEVMODE), 220)]
    [InlineData(typeof(MONITORINFOEX), 104)]
    [InlineData(typeof(PROPERTYKEY), 20)]
    public void MatchesTheWindowsHeaders(Type type, int size) => Assert.Equal(size, Marshal.SizeOf(type));

    [Fact]
    public void ModeUnionStartsAtSixteen() =>
        Assert.Equal(16, (int)Marshal.OffsetOf<DISPLAYCONFIG_MODE_INFO>(nameof(DISPLAYCONFIG_MODE_INFO.sourceMode)));

    [Fact]
    public void RotationRoundTripsThroughGdi()
    {
        foreach (var rotation in Enum.GetValues<Rotation>())
        {
            Assert.Equal(rotation, DisplayReader.RotationFromGdi(DisplayReader.ToGdi(rotation)));
        }
    }
}

/// <summary>
/// Reads the real displays. Read-only, so it's safe anywhere, but it needs Windows. CI runs it on
/// a Windows runner, which has one virtual display.
/// </summary>
public class RealDisplayTests
{
    [Fact]
    public async Task ReadsTheDisplays()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var snapshot = await new WindowsDisplaySystem().GetSnapshotAsync();
        foreach (var display in snapshot.Displays)
        {
            Console.WriteLine($"{display.Name} [{display.Connector}] active={display.IsActive} primary={display.IsPrimary} " +
                $"{display.CurrentMode} at {display.Position}, {display.Modes.Count} modes, scale={display.Scale?.CurrentPercent}, hdr={display.Hdr}");
        }

        Assert.All(snapshot.Active, d => Assert.NotNull(d.SourceName));
    }

    [Fact]
    public async Task ApplyingTheCurrentSetupChangesNothing()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var system = new WindowsDisplaySystem();
        var snapshot = await system.GetSnapshotAsync();
        if (!snapshot.Active.Any())
        {
            return;
        }

        var plan = ProfilePlanner.Plan(ProfileFactory.Capture(snapshot, "Now"), snapshot);
        var result = await system.ApplyAsync(plan);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        Assert.False(result.Changed);
    }

    [Fact]
    public void ListsSoundOutputsWithoutThrowing()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        foreach (var device in new WindowsAudio().GetOutputs())
        {
            Console.WriteLine($"{device.Name} default={device.IsDefault}");
        }
    }

    [Fact]
    public async Task GdiAcceptsTheCurrentModeInTestMode()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        // CDS_TEST asks the driver whether it would accept the mode without changing anything.
        // Proves DEVMODE goes across correctly.
        const uint CDS_TEST = 0x2;
        var snapshot = await new WindowsDisplaySystem().GetSnapshotAsync();
        foreach (var display in snapshot.Active)
        {
            var dm = DEVMODE.Create();
            Assert.True(Gdi.EnumDisplaySettingsEx(display.SourceName!, Gdi.ENUM_CURRENT_SETTINGS, ref dm, 0));
            dm.dmFields = Gdi.DM_PELSWIDTH | Gdi.DM_PELSHEIGHT | Gdi.DM_DISPLAYFREQUENCY;
            Assert.Equal(Gdi.DISP_CHANGE_SUCCESSFUL, Gdi.ChangeDisplaySettingsEx(display.SourceName!, ref dm, IntPtr.Zero, CDS_TEST, IntPtr.Zero));
        }
    }

    [Fact]
    public void ValidatesTheCurrentConfigRoundTrip()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        // Hand the active setup straight back with SDC_VALIDATE. Proves the path and mode structs
        // survive a trip through SetDisplayConfig without changing anything.
        var (paths, modes) = Ccd.Query(Ccd.QDC_ONLY_ACTIVE_PATHS);
        if (paths.Length == 0)
        {
            return;
        }

        var error = Ccd.SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes,
            Ccd.SDC_VALIDATE | Ccd.SDC_USE_SUPPLIED_DISPLAY_CONFIG);
        Assert.Equal(0, error);
    }
}
