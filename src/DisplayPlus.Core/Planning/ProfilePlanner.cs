using DisplayPlus.Core.Matching;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.Core.Planning;

/// <summary>
/// Turns a profile into an exact plan for the displays connected right now: which ones are on,
/// their modes, where they sit and which is the main one. All the judgement calls live here, so
/// they can be tested without touching real displays.
/// </summary>
public static class ProfilePlanner
{
    /// <summary>Used for layout when nothing at all is known about a display's size.</summary>
    private static readonly DisplayMode FallbackMode = new(1920, 1080, 60);

    public static ApplyPlan Plan(Profile profile, DisplaySnapshot snapshot)
    {
        var issues = new List<PlanIssue>();
        var present = snapshot.Displays;
        var match = DisplayMatcher.Match(
            profile.Displays.Select(d => d.Display).ToList(),
            present.Select(d => d.Key).ToList());

        // Which profile entry (if any) drives each connected display.
        var wanted = new ProfileDisplay?[present.Count];
        var missingEnabled = 0;
        for (var i = 0; i < profile.Displays.Count; i++)
        {
            var entry = profile.Displays[i];
            if (match[i] >= 0)
            {
                wanted[match[i]] = entry;
            }
            else if (entry.Enabled)
            {
                missingEnabled++;
                issues.Add(new PlanIssue(IssueSeverity.Warning, IssueCodes.DisplayMissing, $"{entry.Name} isn't connected, so it's skipped."));
            }
        }

        var drafts = new List<Draft>(present.Count);
        for (var i = 0; i < present.Count; i++)
        {
            drafts.Add(wanted[i] is { } entry ? FromProfile(present[i], entry, issues) : Unchanged(present[i], snapshot));
        }

        ResolveMirrors(drafts, snapshot, issues);
        var enabled = drafts.Where(d => d.Enabled).ToList();
        if (enabled.Count == 0)
        {
            var message = missingEnabled > 0
                ? "None of this profile's displays are connected."
                : "Turn on at least one display.";
            issues.Add(new PlanIssue(IssueSeverity.Blocker, IssueCodes.NoDisplays, message));
            return new ApplyPlan
            {
                Title = profile.Name,
                Targets = drafts.Select(d => d.ToTarget(d.Display.Position)).ToList(),
                Audio = profile.Audio,
                Issues = issues,
            };
        }

        // Duplicates borrow their picture from another display, so they take no part in choosing
        // the main display or in the layout. They sit where the display they copy sits.
        var own = enabled.Where(d => d.Mirror is null).ToList();
        ChoosePrimary(own, profile, issues);
        var positions = Arrange(own, issues);
        foreach (var mirror in enabled.Where(d => d.Mirror is not null))
        {
            positions[mirror] = positions[mirror.Mirror!];
        }

        var targets = drafts
            .Select(d => d.Enabled ? d.ToTarget(positions[d]) : d.ToTarget(d.Display.Position))
            .ToList();

        return new ApplyPlan
        {
            Title = profile.Name,
            Targets = targets,
            Audio = profile.Audio,
            Issues = issues,
        };
    }

    private static Draft FromProfile(DisplayInfo display, ProfileDisplay entry, List<PlanIssue> issues)
    {
        var draft = new Draft(display)
        {
            Enabled = entry.Enabled,
            WantsPrimary = entry.Primary,
            WantsMirrorOf = entry.Enabled ? entry.MirrorOf : null,
        };

        if (!entry.Enabled)
        {
            return draft;
        }

        var mode = entry.Mode ?? display.CurrentMode ?? ModePicker.Best(display);
        if (mode is { } m)
        {
            mode = ModePicker.Pick(m, display.Modes, out var exact);
            if (!exact)
            {
                issues.Add(new PlanIssue(IssueSeverity.Info, IssueCodes.ModeAdjusted,
                    $"{display.Name} can't do {m}, so it uses {mode} instead."));
            }
        }

        draft.Mode = mode;
        draft.Rotation = entry.Rotation ?? (display.IsActive ? display.Rotation : Rotation.None);
        draft.RequestedPosition = entry.Position ?? (display.IsActive ? display.Position : null);

        if (entry.ScalePercent is { } scale)
        {
            if (display.Scale is { Available.Count: > 0 } info && !info.Available.Contains(scale))
            {
                var nearest = ScalingMath.Nearest(scale, info.Available);
                issues.Add(new PlanIssue(IssueSeverity.Info, IssueCodes.ScaleAdjusted,
                    $"{display.Name} can't scale to {scale}%, so it uses {nearest}%."));
                scale = nearest;
            }

            draft.ScalePercent = scale;
        }

        if (entry.Hdr is { } hdr)
        {
            if (hdr && display.Hdr is { Supported: false })
            {
                issues.Add(new PlanIssue(IssueSeverity.Warning, IssueCodes.HdrUnsupported,
                    $"{display.Name} doesn't support HDR."));
            }
            else
            {
                draft.Hdr = hdr;
            }
        }

        return draft;
    }

    /// <summary>A display the profile doesn't mention keeps doing whatever it's doing.</summary>
    private static Draft Unchanged(DisplayInfo display, DisplaySnapshot snapshot) => new(display)
    {
        Enabled = display.IsActive,
        WantsPrimary = display.IsPrimary,
        WantsMirrorOf = snapshot.MirrorSourceOf(display)?.Key,
        Mode = display.CurrentMode,
        Rotation = display.Rotation,
        RequestedPosition = display.IsActive ? display.Position : null,
    };

    /// <summary>
    /// Links each duplicate to the display it copies. That display has to be on and have its own
    /// picture; duplicates of duplicates aren't a thing. Anything that can't be linked gets its
    /// own space instead, with a warning.
    /// </summary>
    private static void ResolveMirrors(List<Draft> drafts, DisplaySnapshot snapshot, List<PlanIssue> issues)
    {
        foreach (var draft in drafts.Where(d => d.Enabled && d.WantsMirrorOf is not null))
        {
            var key = draft.WantsMirrorOf!;
            var target = DisplayMatcher.Find(key, snapshot);
            var main = target is null ? null : drafts.FirstOrDefault(d => d.Display == target);
            if (main is null || main == draft || !main.Enabled || main.WantsMirrorOf is not null)
            {
                var reason = main is null ? "isn't connected" : main.WantsMirrorOf is not null ? "is itself a duplicate" : "isn't on";
                issues.Add(new PlanIssue(IssueSeverity.Warning, IssueCodes.MirrorUnavailable,
                    $"{draft.Display.Name} can't duplicate {target?.Name ?? key.Name} because it {reason}, so it gets its own space."));
                continue;
            }

            draft.Mirror = main;
        }

        foreach (var draft in drafts.Where(d => d.Mirror is not null))
        {
            draft.WantsPrimary = false;
            draft.ScalePercent = null;
        }
    }

    private static void ChoosePrimary(List<Draft> enabled, Profile profile, List<PlanIssue> issues)
    {
        var chosen = enabled.FirstOrDefault(d => d.WantsPrimary)
            ?? enabled.FirstOrDefault(d => d.Display.IsPrimary)
            ?? enabled.MaxBy(d => d.Size.Width * (long)d.Size.Height)!;

        var profileWanted = profile.Displays.FirstOrDefault(d => d.Enabled && d.Primary);
        if (profileWanted is not null && !chosen.WantsPrimary)
        {
            issues.Add(new PlanIssue(IssueSeverity.Info, IssueCodes.PrimaryMoved,
                $"{chosen.Display.Name} is the main display, because {profileWanted.Name} isn't connected."));
        }

        foreach (var draft in enabled)
        {
            draft.Primary = ReferenceEquals(draft, chosen);
        }
    }

    private static Dictionary<Draft, PixelPoint> Arrange(List<Draft> enabled, List<PlanIssue> issues)
    {
        // Lay out the displays that know where they want to be, then put the rest on the right.
        var rects = new PixelRect[enabled.Count];
        var placed = new List<PixelRect>();
        for (var i = 0; i < enabled.Count; i++)
        {
            if (enabled[i].RequestedPosition is { } position)
            {
                rects[i] = new PixelRect(position.X, position.Y, enabled[i].Size.Width, enabled[i].Size.Height);
                placed.Add(rects[i]);
            }
        }

        for (var i = 0; i < enabled.Count; i++)
        {
            if (enabled[i].RequestedPosition is null)
            {
                rects[i] = LayoutMath.RightOf(placed, enabled[i].Size.Width, enabled[i].Size.Height);
                placed.Add(rects[i]);
            }
        }

        var primary = enabled.FindIndex(d => d.Primary);
        var wasValid = LayoutMath.IsValid(rects);
        var repaired = LayoutMath.Repair(rects, primary);
        if (!wasValid && enabled.Count > 1 && enabled.All(d => d.RequestedPosition is not null))
        {
            issues.Add(new PlanIssue(IssueSeverity.Info, IssueCodes.LayoutAdjusted,
                "Some displays overlapped or didn't touch, so they were moved next to each other."));
        }

        var result = new Dictionary<Draft, PixelPoint>();
        for (var i = 0; i < enabled.Count; i++)
        {
            result[enabled[i]] = repaired[i].Position;
        }

        return result;
    }

    private sealed class Draft(DisplayInfo display)
    {
        public DisplayInfo Display { get; } = display;

        public bool Enabled { get; init; }

        public bool WantsPrimary { get; set; }

        public DisplayKey? WantsMirrorOf { get; init; }

        /// <summary>The display this one duplicates, once resolved.</summary>
        public Draft? Mirror { get; set; }

        public bool Primary { get; set; }

        public DisplayMode? Mode { get; set; }

        public Rotation Rotation { get; set; }

        public PixelPoint? RequestedPosition { get; set; }

        public int? ScalePercent { get; set; }

        public bool? Hdr { get; set; }

        public (int Width, int Height) Size
        {
            get
            {
                if (Mode is { } mode)
                {
                    return mode.SizeFor(Rotation);
                }

                if (Display.Bounds is { Width: > 0 } bounds)
                {
                    return (bounds.Width, bounds.Height);
                }

                return (Display.PreferredMode ?? FallbackMode).SizeFor(Rotation);
            }
        }

        public DisplayTarget ToTarget(PixelPoint position) => new()
        {
            Display = Display,
            Enabled = Enabled,
            Primary = Enabled && Primary,
            Mode = Enabled ? Mode : null,
            Rotation = Rotation,
            Position = position,
            ScalePercent = ScalePercent,
            Hdr = Hdr,
            MirrorOf = Enabled ? Mirror?.Display : null,
        };
    }
}
