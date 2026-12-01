using DisplayPlus.Core.Matching;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;
using DisplayPlus.Windows.Interop;

namespace DisplayPlus.Windows.Displays;

/// <summary>Reads every connected display through CCD, with modes from GDI.</summary>
internal static class DisplayReader
{
    public static string SystemIdOf(in DISPLAYCONFIG_PATH_TARGET_INFO target) => $"{target.adapterId}:{target.id}";

    public static string SourceKeyOf(in DISPLAYCONFIG_PATH_SOURCE_INFO source) => $"{source.adapterId}:{source.id}";

    public static DisplaySnapshot Read()
    {
        var (allPaths, _) = Ccd.Query(Ccd.QDC_ALL_PATHS);
        var (activePaths, activeModes) = Ccd.Query(Ccd.QDC_ONLY_ACTIVE_PATHS);

        var displays = new List<DisplayInfo>();
        var seen = new HashSet<string>();

        // Active paths first, then everything connected but switched off.
        foreach (var path in activePaths.Concat(allPaths))
        {
            var target = path.targetInfo;
            var activePath = activePaths.Cast<DISPLAYCONFIG_PATH_INFO?>()
                .FirstOrDefault(p => SystemIdOf(p!.Value.targetInfo) == SystemIdOf(target));

            if (target.targetAvailable == 0 && activePath is null)
            {
                continue;
            }

            if (!seen.Add(SystemIdOf(target)))
            {
                continue;
            }

            var display = ReadDisplay(target, activePath, activeModes);
            if (display is not null)
            {
                displays.Add(display);
            }
        }

        var ordered = displays
            .Where(d => d.IsActive).OrderBy(d => d.Position.X).ThenBy(d => d.Position.Y)
            .Concat(displays.Where(d => !d.IsActive).OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
            .ToList();

        // Duplicates all sit at the main display's 0,0. Only one of them is the main display.
        var seenPrimary = false;
        for (var i = 0; i < ordered.Count; i++)
        {
            if (ordered[i].IsPrimary)
            {
                if (seenPrimary)
                {
                    ordered[i] = ordered[i] with { IsPrimary = false };
                }

                seenPrimary = true;
            }
        }

        return new DisplaySnapshot(ordered);
    }

    /// <summary>The active path driving a display, or null if it's off.</summary>
    public static DISPLAYCONFIG_PATH_INFO? FindActivePath(string systemId)
    {
        var (paths, _) = Ccd.Query(Ccd.QDC_ONLY_ACTIVE_PATHS);
        foreach (var path in paths)
        {
            if (SystemIdOf(path.targetInfo) == systemId)
            {
                return path;
            }
        }

        return null;
    }

    private static DisplayInfo? ReadDisplay(
        DISPLAYCONFIG_PATH_TARGET_INFO target,
        DISPLAYCONFIG_PATH_INFO? activePath,
        DISPLAYCONFIG_MODE_INFO[] activeModes)
    {
        var request = new DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            header = Ccd.Header<DISPLAYCONFIG_TARGET_DEVICE_NAME>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetTargetName, target.adapterId, target.id),
            monitorFriendlyDeviceName = "",
            monitorDevicePath = "",
        };

        if (Ccd.DisplayConfigGetDeviceInfo(ref request) != Ccd.ERROR_SUCCESS)
        {
            return null;
        }

        var connector = ConnectorFrom(request.outputTechnology);
        var manufacturer = request.EdidIdsValid ? PnpId.FromCcd(request.edidManufactureId) : "";
        var edidName = request.monitorFriendlyDeviceName?.Trim() ?? "";
        var key = new DisplayKey(
            string.IsNullOrEmpty(request.monitorDevicePath) ? SystemIdOf(target) : request.monitorDevicePath,
            manufacturer,
            request.EdidIdsValid ? request.edidProductCodeId : 0,
            (int)request.connectorInstance,
            edidName);

        var preferred = PreferredMode(target);
        var display = new DisplayInfo
        {
            Key = key,
            Name = FriendlyName(edidName, manufacturer, connector),
            Connector = connector,
            SystemId = SystemIdOf(target),
            PreferredMode = preferred,
        };

        if (activePath is not { } path)
        {
            return display;
        }

        var source = SourceName(path.sourceInfo);
        var position = PixelPoint.Origin;
        DisplayMode? current = null;
        var rotation = RotationFrom(path.targetInfo.rotation);

        if (path.sourceInfo.modeInfoIdx < activeModes.Length &&
            activeModes[path.sourceInfo.modeInfoIdx].infoType == DISPLAYCONFIG_MODE_INFO_TYPE.Source)
        {
            var mode = activeModes[path.sourceInfo.modeInfoIdx].sourceMode;
            position = new PixelPoint(mode.position.x, mode.position.y);
            var hz = (int)Math.Round(path.targetInfo.refreshRate.Value);
            var (w, h) = rotation.IsSideways() ? ((int)mode.height, (int)mode.width) : ((int)mode.width, (int)mode.height);
            current = new DisplayMode(w, h, hz);
        }

        var modes = new List<DisplayMode>();
        if (source is not null)
        {
            // GDI reports refresh rates the same way it takes them (59 vs 60), so prefer its view.
            var dm = DEVMODE.Create();
            if (Gdi.EnumDisplaySettingsEx(source, Gdi.ENUM_CURRENT_SETTINGS, ref dm, 0) && dm.dmPelsWidth > 0)
            {
                rotation = RotationFromGdi(dm.dmDisplayOrientation);
                var (w, h) = rotation.IsSideways()
                    ? ((int)dm.dmPelsHeight, (int)dm.dmPelsWidth)
                    : ((int)dm.dmPelsWidth, (int)dm.dmPelsHeight);
                current = new DisplayMode(w, h, (int)dm.dmDisplayFrequency);
                position = new PixelPoint(dm.dmPositionX, dm.dmPositionY);
            }

            modes = ListModes(source);
        }

        if (current is { } c && !modes.Contains(c))
        {
            modes.Add(c);
        }

        modes.Sort();
        if (preferred is { } p && modes.Count > 0 && !modes.Contains(p))
        {
            // Line the EDID's rate up with how GDI names it (59.94 Hz shows as 59 there).
            var sameSize = modes.Where(m => m.SameResolution(p)).ToList();
            if (sameSize.Count > 0)
            {
                preferred = sameSize.MinBy(m => Math.Abs(m.RefreshHz - p.RefreshHz));
            }
        }

        return display with
        {
            SourceName = source,
            SourceKey = SourceKeyOf(path.sourceInfo),
            IsActive = true,
            IsPrimary = position == PixelPoint.Origin,
            Position = position,
            CurrentMode = current,
            Rotation = rotation,
            Modes = modes,
            PreferredMode = preferred,
            Scale = ReadScale(path.sourceInfo),
            Hdr = ReadHdr(target),
        };
    }

    private static List<DisplayMode> ListModes(string source)
    {
        var modes = new HashSet<DisplayMode>();
        var dm = DEVMODE.Create();
        for (var i = 0; Gdi.EnumDisplaySettingsEx(source, i, ref dm, 0); i++)
        {
            const uint interlaced = 0x2;
            if ((dm.dmDisplayFlags & interlaced) != 0 || dm.dmBitsPerPel < 24 || dm.dmDisplayFrequency <= 1)
            {
                continue;
            }

            var sideways = (dm.dmFields & Gdi.DM_DISPLAYORIENTATION) != 0 && dm.dmDisplayOrientation is 1 or 3;
            var (w, h) = sideways ? ((int)dm.dmPelsHeight, (int)dm.dmPelsWidth) : ((int)dm.dmPelsWidth, (int)dm.dmPelsHeight);
            if (w >= 640 && h >= 480)
            {
                modes.Add(new DisplayMode(w, h, (int)dm.dmDisplayFrequency));
            }

            dm = DEVMODE.Create();
        }

        return modes.Order().ToList();
    }

    private static string? SourceName(DISPLAYCONFIG_PATH_SOURCE_INFO source)
    {
        var request = new DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            header = Ccd.Header<DISPLAYCONFIG_SOURCE_DEVICE_NAME>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetSourceName, source.adapterId, source.id),
            viewGdiDeviceName = "",
        };

        return Ccd.DisplayConfigGetDeviceInfo(ref request) == Ccd.ERROR_SUCCESS && !string.IsNullOrEmpty(request.viewGdiDeviceName)
            ? request.viewGdiDeviceName
            : null;
    }

    private static DisplayMode? PreferredMode(DISPLAYCONFIG_PATH_TARGET_INFO target)
    {
        var request = new DISPLAYCONFIG_TARGET_PREFERRED_MODE
        {
            header = Ccd.Header<DISPLAYCONFIG_TARGET_PREFERRED_MODE>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetTargetPreferredMode, target.adapterId, target.id),
        };

        if (Ccd.DisplayConfigGetDeviceInfo(ref request) != Ccd.ERROR_SUCCESS || request.width == 0 || request.height == 0)
        {
            return null;
        }

        var hz = (int)Math.Round(request.targetMode.targetVideoSignalInfo.vSyncFreq.Value);
        return new DisplayMode((int)request.width, (int)request.height, hz > 0 ? hz : 60);
    }

    internal static ScaleInfo? ReadScale(DISPLAYCONFIG_PATH_SOURCE_INFO source)
    {
        var request = new DISPLAYCONFIG_SOURCE_DPI_SCALE_GET
        {
            header = Ccd.Header<DISPLAYCONFIG_SOURCE_DPI_SCALE_GET>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetDpiScale, source.adapterId, source.id),
        };

        return Ccd.DisplayConfigGetDeviceInfo(ref request) == Ccd.ERROR_SUCCESS
            ? ScalingMath.FromRelative(request.minScaleRel, request.curScaleRel, request.maxScaleRel)
            : null;
    }

    /// <summary>True when Windows has the 24H2 HDR calls that tell HDR apart from SDR colour management.</summary>
    internal static bool HasModernHdrApi(DISPLAYCONFIG_PATH_TARGET_INFO target)
    {
        var request = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2
        {
            header = Ccd.Header<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetAdvancedColorInfo2, target.adapterId, target.id),
        };

        return Ccd.DisplayConfigGetDeviceInfo(ref request) == Ccd.ERROR_SUCCESS;
    }

    internal static HdrInfo? ReadHdr(DISPLAYCONFIG_PATH_TARGET_INFO target)
    {
        var modern = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2
        {
            header = Ccd.Header<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetAdvancedColorInfo2, target.adapterId, target.id),
        };

        if (Ccd.DisplayConfigGetDeviceInfo(ref modern) == Ccd.ERROR_SUCCESS)
        {
            return new HdrInfo(modern.HighDynamicRangeSupported, modern.HdrActive);
        }

        var legacy = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
        {
            header = Ccd.Header<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>(DISPLAYCONFIG_DEVICE_INFO_TYPE.GetAdvancedColorInfo, target.adapterId, target.id),
        };

        return Ccd.DisplayConfigGetDeviceInfo(ref legacy) == Ccd.ERROR_SUCCESS
            ? new HdrInfo(legacy.AdvancedColorSupported, legacy.AdvancedColorEnabled)
            : null;
    }

    private static string FriendlyName(string edidName, string manufacturer, ConnectorKind connector)
    {
        if (string.IsNullOrWhiteSpace(edidName))
        {
            return connector == ConnectorKind.Internal ? "Built-in display" : $"{connector.DisplayName()} display";
        }

        var maker = PnpId.MakerName(manufacturer);
        return maker is not null && !edidName.Contains(maker, StringComparison.OrdinalIgnoreCase)
            ? $"{maker} {edidName}"
            : edidName;
    }

    private static ConnectorKind ConnectorFrom(DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY technology) => technology switch
    {
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Hdmi => ConnectorKind.Hdmi,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DisplayPortExternal => ConnectorKind.DisplayPort,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DisplayPortUsbTunnel => ConnectorKind.UsbC,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Dvi => ConnectorKind.Dvi,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Hd15 => ConnectorKind.Vga,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Internal or
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DisplayPortEmbedded or
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Lvds or
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.UdiEmbedded => ConnectorKind.Internal,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.Miracast => ConnectorKind.Wireless,
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.IndirectWired or
        DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.IndirectVirtual => ConnectorKind.Virtual,
        _ => ConnectorKind.Other,
    };

    internal static Rotation RotationFrom(DISPLAYCONFIG_ROTATION rotation) => rotation switch
    {
        DISPLAYCONFIG_ROTATION.Rotate90 => Rotation.Rotate90,
        DISPLAYCONFIG_ROTATION.Rotate180 => Rotation.Rotate180,
        DISPLAYCONFIG_ROTATION.Rotate270 => Rotation.Rotate270,
        _ => Rotation.None,
    };

    internal static Rotation RotationFromGdi(uint orientation) => orientation switch
    {
        1 => Rotation.Rotate90,
        2 => Rotation.Rotate180,
        3 => Rotation.Rotate270,
        _ => Rotation.None,
    };

    internal static uint ToGdi(Rotation rotation) => rotation switch
    {
        Rotation.Rotate90 => 1,
        Rotation.Rotate180 => 2,
        Rotation.Rotate270 => 3,
        _ => 0,
    };
}
