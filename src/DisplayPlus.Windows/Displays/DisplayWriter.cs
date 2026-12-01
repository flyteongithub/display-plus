using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;
using DisplayPlus.Windows.Interop;

namespace DisplayPlus.Windows.Displays;

/// <summary>
/// Carries out a plan in four steps, each skipped when there's nothing to do so the screens
/// only flicker when they have to:
/// 1. switch displays on and off and set up duplicates (CCD),
/// 2. resolution, refresh rate, rotation, position and main display in one batch (GDI),
/// 3. scaling, 4. HDR (CCD device info).
/// </summary>
internal static class DisplayWriter
{
    public static ApplyResult Apply(ApplyPlan plan)
    {
        if (!plan.CanApply)
        {
            return ApplyResult.Failed(plan.FirstProblem ?? "That profile can't be applied.");
        }

        var problems = new List<string>();
        var changed = false;
        var current = DisplayReader.Read();

        // 1. On and off.
        var wantOn = plan.Enabled
            .Select(t => current.Find(t.Display.Key.DevicePath))
            .OfType<DisplayInfo>()
            .ToList();

        if (wantOn.Count == 0)
        {
            return ApplyResult.Failed("None of the profile's displays are connected any more.");
        }

        // Which display each duplicate copies, by system ID.
        var mirrorOf = new Dictionary<string, string>();
        foreach (var target in plan.Enabled.Where(t => t.IsMirror))
        {
            if (current.Find(target.Display.Key.DevicePath) is { } copy &&
                current.Find(target.MirrorOf!.Key.DevicePath) is { } main)
            {
                mirrorOf[copy.SystemId] = main.SystemId;
            }
        }

        var isOn = current.Active.Select(d => d.SystemId).ToHashSet();
        if (!isOn.SetEquals(wantOn.Select(d => d.SystemId)) || plan.GroupsDiffer(current))
        {
            var primaryPath = plan.Enabled.FirstOrDefault(t => t.Primary)?.Display.Key.DevicePath;
            var primaryId = primaryPath is null ? null : current.Find(primaryPath)?.SystemId;
            try
            {
                problems.AddRange(SetTopology(wantOn, primaryId, mirrorOf));
            }
            catch (DisplayException ex)
            {
                return ApplyResult.Failed(ex.Message);
            }

            changed = true;
            current = WaitFor(wantOn.Select(d => d.Key.DevicePath).ToList());
        }

        // 2. Modes and layout.
        var pairs = new List<(DisplayTarget Target, DisplayInfo Current)>();
        foreach (var target in plan.Enabled)
        {
            var now = current.Find(target.Display.Key.DevicePath);
            if (now is null || !now.IsActive || now.SourceName is null)
            {
                problems.Add($"{target.Display.Name} didn't turn on.");
                continue;
            }

            pairs.Add((target, now));
        }

        pairs.RemoveAll(p => p.Target.IsMirror);
        if (pairs.Any(p => p.Target.ChangesLayout(p.Current)))
        {
            problems.AddRange(SetLayout(pairs));
            changed = true;
            current = DisplayReader.Read();
        }

        // 3. Scaling and 4. HDR. Both need the display's current CCD path.
        foreach (var target in plan.Enabled)
        {
            var now = current.Find(target.Display.Key.DevicePath);
            if (now is null)
            {
                continue;
            }

            if (target.ChangesScale(now) && target.ScalePercent is { } scale)
            {
                if (SetScale(now, scale))
                {
                    changed = true;
                }
                else
                {
                    problems.Add($"Couldn't set {now.Name} to {scale}% scaling.");
                }
            }

            if (target.ChangesHdr(now) && target.Hdr is { } hdr)
            {
                if (SetHdr(now, hdr))
                {
                    changed = true;
                }
                else
                {
                    problems.Add($"Couldn't turn HDR {(hdr ? "on" : "off")} on {now.Name}.");
                }
            }
        }

        return new ApplyResult(true, changed, problems);
    }

    /// <summary>
    /// Makes exactly these displays active, with duplicates sharing their main display's source.
    /// Displays that keep their own picture keep their path and modes; everything else gets a
    /// free source on its graphics card and Windows fills in the modes. Returns problems that
    /// didn't stop the switch, like a duplicate that had to get its own space.
    /// </summary>
    private static List<string> SetTopology(List<DisplayInfo> wanted, string? primaryId, Dictionary<string, string> mirrorOf)
    {
        var problems = new List<string>();
        var (allPaths, _) = Ccd.Query(Ccd.QDC_ALL_PATHS);
        var (activePaths, activeModes) = Ccd.Query(Ccd.QDC_ONLY_ACTIVE_PATHS);
        var names = wanted.ToDictionary(d => d.SystemId, d => d.Name);

        var claimed = new HashSet<string>();
        var chosen = new List<(DISPLAYCONFIG_PATH_INFO Path, bool KeepModes, uint SharedSourceMode)>();
        var sources = new Dictionary<string, (DISPLAYCONFIG_PATH_SOURCE_INFO Source, uint ModeIndex)>();

        DISPLAYCONFIG_PATH_INFO FreshPath(string id, Func<DISPLAYCONFIG_PATH_INFO, bool> sourceOk)
        {
            foreach (var candidate in allPaths)
            {
                if (DisplayReader.SystemIdOf(candidate.targetInfo) != id ||
                    candidate.targetInfo.targetAvailable == 0 ||
                    !sourceOk(candidate))
                {
                    continue;
                }

                var path = candidate;
                path.flags = Ccd.DISPLAYCONFIG_PATH_ACTIVE;
                path.sourceInfo.modeInfoIdx = Ccd.DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
                path.targetInfo.modeInfoIdx = Ccd.DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
                path.targetInfo.refreshRate = default;
                path.targetInfo.scanLineOrdering = 0;
                path.targetInfo.rotation = DISPLAYCONFIG_ROTATION.Identity;
                return path;
            }

            throw new DisplayException($"The graphics card has no free output for {names.GetValueOrDefault(id, "that display")}.", 0);
        }

        void AddOwn(string id)
        {
            var active = activePaths.Cast<DISPLAYCONFIG_PATH_INFO?>().FirstOrDefault(p => DisplayReader.SystemIdOf(p!.Value.targetInfo) == id);
            if (active is { } kept && claimed.Add(DisplayReader.SourceKeyOf(kept.sourceInfo)))
            {
                chosen.Add((kept, true, Ccd.DISPLAYCONFIG_PATH_MODE_IDX_INVALID));
                sources[id] = (kept.sourceInfo, kept.sourceInfo.modeInfoIdx);
                return;
            }

            var path = FreshPath(id, p => !claimed.Contains(DisplayReader.SourceKeyOf(p.sourceInfo)));
            claimed.Add(DisplayReader.SourceKeyOf(path.sourceInfo));
            chosen.Add((path, false, Ccd.DISPLAYCONFIG_PATH_MODE_IDX_INVALID));
            sources[id] = (path.sourceInfo, Ccd.DISPLAYCONFIG_PATH_MODE_IDX_INVALID);
        }

        // Displays with their own picture first, the main display before the rest so it keeps
        // its source and modes.
        var own = wanted.Select(d => d.SystemId).Where(id => !mirrorOf.ContainsKey(id))
            .OrderByDescending(id => id == primaryId)
            .ToList();
        foreach (var id in own)
        {
            AddOwn(id);
        }

        // Then the duplicates, each on the same source as the display it copies.
        foreach (var (id, mainId) in mirrorOf)
        {
            if (!sources.TryGetValue(mainId, out var main))
            {
                AddOwn(id);
                continue;
            }

            try
            {
                var path = FreshPath(id, p =>
                    p.sourceInfo.adapterId.Equals(main.Source.adapterId) && p.sourceInfo.id == main.Source.id);
                chosen.Add((path, false, main.ModeIndex));
            }
            catch (DisplayException)
            {
                // Different graphics cards can't share a picture.
                problems.Add($"{names.GetValueOrDefault(id)} can't duplicate {names.GetValueOrDefault(mainId)} from a different graphics card, so it gets its own space.");
                AddOwn(id);
            }
        }

        // First try: hand over the full setup, keeping the existing modes. Windows fills in modes
        // for anything new, and duplicates point at the same source mode as their main display.
        var modes = new List<DISPLAYCONFIG_MODE_INFO>();
        var remap = new Dictionary<uint, uint>();
        uint Remap(uint index)
        {
            if (index == Ccd.DISPLAYCONFIG_PATH_MODE_IDX_INVALID || index >= activeModes.Length)
            {
                return Ccd.DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            }

            if (!remap.TryGetValue(index, out var mapped))
            {
                mapped = (uint)modes.Count;
                modes.Add(activeModes[index]);
                remap[index] = mapped;
            }

            return mapped;
        }

        var supplied = chosen.Select(c =>
        {
            var p = c.Path;
            if (c.KeepModes)
            {
                p.sourceInfo.modeInfoIdx = Remap(p.sourceInfo.modeInfoIdx);
                p.targetInfo.modeInfoIdx = Remap(p.targetInfo.modeInfoIdx);
            }
            else if (c.SharedSourceMode != Ccd.DISPLAYCONFIG_PATH_MODE_IDX_INVALID)
            {
                p.sourceInfo.modeInfoIdx = Remap(c.SharedSourceMode);
            }

            return p;
        }).ToArray();

        // Windows wants the main display at 0,0. If the old main display is going away, slide the
        // ones that stay so the new main display sits there.
        var primary = supplied.Cast<DISPLAYCONFIG_PATH_INFO?>()
            .FirstOrDefault(p => DisplayReader.SystemIdOf(p!.Value.targetInfo) == primaryId);
        if (primary is { } mainPath && mainPath.sourceInfo.modeInfoIdx < modes.Count)
        {
            var origin = modes[(int)mainPath.sourceInfo.modeInfoIdx].sourceMode.position;
            for (var i = 0; i < modes.Count; i++)
            {
                if (modes[i].infoType == DISPLAYCONFIG_MODE_INFO_TYPE.Source)
                {
                    var mode = modes[i];
                    mode.sourceMode.position.x -= origin.x;
                    mode.sourceMode.position.y -= origin.y;
                    modes[i] = mode;
                }
            }
        }

        var error = Ccd.SetDisplayConfig(
            (uint)supplied.Length, supplied, (uint)modes.Count, modes.ToArray(),
            Ccd.SDC_APPLY | Ccd.SDC_USE_SUPPLIED_DISPLAY_CONFIG | Ccd.SDC_ALLOW_CHANGES | Ccd.SDC_SAVE_TO_DATABASE);

        if (error == Ccd.ERROR_SUCCESS)
        {
            return problems;
        }

        // Second try: just the topology, and let Windows use whatever it remembers for it.
        var topology = supplied.Select(p =>
        {
            p.sourceInfo.modeInfoIdx = Ccd.DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            p.targetInfo.modeInfoIdx = Ccd.DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            return p;
        }).ToArray();

        var fallback = Ccd.SetDisplayConfig(
            (uint)topology.Length, topology, 0, null,
            Ccd.SDC_APPLY | Ccd.SDC_TOPOLOGY_SUPPLIED | Ccd.SDC_ALLOW_PATH_ORDER_CHANGES);

        if (fallback != Ccd.ERROR_SUCCESS)
        {
            throw new DisplayException("Windows wouldn't switch the displays over.", error);
        }

        return problems;
    }

    /// <summary>Waits up to a few seconds for the new set of displays to show up as active.</summary>
    private static DisplaySnapshot WaitFor(IReadOnlyList<string> devicePaths)
    {
        DisplaySnapshot snapshot;
        var waited = 0;
        do
        {
            Thread.Sleep(250);
            waited += 250;
            snapshot = DisplayReader.Read();
        }
        while (waited < 4000 && !devicePaths.All(p => snapshot.Find(p) is { IsActive: true, SourceName: not null }));

        return snapshot;
    }

    private static List<string> SetLayout(List<(DisplayTarget Target, DisplayInfo Current)> pairs)
    {
        var problems = new List<string>();

        // Queue every display with NORESET, main display last, then apply them all at once.
        foreach (var (target, now) in pairs.OrderBy(p => p.Target.Primary))
        {
            var dm = DEVMODE.Create();
            if (!Gdi.EnumDisplaySettingsEx(now.SourceName!, Gdi.ENUM_CURRENT_SETTINGS, ref dm, 0))
            {
                problems.Add($"Couldn't read {now.Name}'s current settings.");
                continue;
            }

            var fields = Gdi.DM_POSITION | Gdi.DM_DISPLAYORIENTATION;
            if ((target.Mode ?? now.CurrentMode) is { } mode)
            {
                var (w, h) = mode.SizeFor(target.Rotation);
                dm.dmPelsWidth = (uint)w;
                dm.dmPelsHeight = (uint)h;
                dm.dmDisplayFrequency = (uint)mode.RefreshHz;
                fields |= Gdi.DM_PELSWIDTH | Gdi.DM_PELSHEIGHT | Gdi.DM_DISPLAYFREQUENCY;
            }

            dm.dmDisplayOrientation = DisplayReader.ToGdi(target.Rotation);
            dm.dmPositionX = target.Position.X;
            dm.dmPositionY = target.Position.Y;
            dm.dmFields = fields;

            var flags = Gdi.CDS_UPDATEREGISTRY | Gdi.CDS_NORESET | (target.Primary ? Gdi.CDS_SET_PRIMARY : 0);
            var result = Gdi.ChangeDisplaySettingsEx(now.SourceName!, ref dm, IntPtr.Zero, flags, IntPtr.Zero);
            if (result != Gdi.DISP_CHANGE_SUCCESSFUL && result != Gdi.DISP_CHANGE_RESTART)
            {
                problems.Add($"{now.Name}: {Gdi.Describe(result)}");
            }
        }

        var applied = Gdi.ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        if (applied != Gdi.DISP_CHANGE_SUCCESSFUL && applied != Gdi.DISP_CHANGE_RESTART)
        {
            problems.Add(Gdi.Describe(applied));
        }

        return problems;
    }

    private static bool SetScale(DisplayInfo display, int percent)
    {
        if (DisplayReader.FindActivePath(display.SystemId) is not { } path ||
            DisplayReader.ReadScale(path.sourceInfo) is not { } info ||
            ScalingMath.ToRelative(percent, info.RecommendedPercent) is not { } relative)
        {
            return false;
        }

        var request = new DISPLAYCONFIG_SOURCE_DPI_SCALE_SET
        {
            header = Ccd.Header<DISPLAYCONFIG_SOURCE_DPI_SCALE_SET>(DISPLAYCONFIG_DEVICE_INFO_TYPE.SetDpiScale, path.sourceInfo.adapterId, path.sourceInfo.id),
            scaleRel = relative,
        };

        return Ccd.DisplayConfigSetDeviceInfo(ref request) == Ccd.ERROR_SUCCESS;
    }

    private static bool SetHdr(DisplayInfo display, bool enable)
    {
        if (DisplayReader.FindActivePath(display.SystemId) is not { } path)
        {
            return false;
        }

        var target = path.targetInfo;
        if (DisplayReader.HasModernHdrApi(target))
        {
            var modern = new DISPLAYCONFIG_SET_HDR_STATE
            {
                header = Ccd.Header<DISPLAYCONFIG_SET_HDR_STATE>(DISPLAYCONFIG_DEVICE_INFO_TYPE.SetHdrState, target.adapterId, target.id),
                value = enable ? 1u : 0u,
            };

            if (Ccd.DisplayConfigSetDeviceInfo(ref modern) == Ccd.ERROR_SUCCESS)
            {
                return true;
            }
        }

        var legacy = new DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE
        {
            header = Ccd.Header<DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE>(DISPLAYCONFIG_DEVICE_INFO_TYPE.SetAdvancedColorState, target.adapterId, target.id),
            value = enable ? 1u : 0u,
        };

        return Ccd.DisplayConfigSetDeviceInfo(ref legacy) == Ccd.ERROR_SUCCESS;
    }
}
