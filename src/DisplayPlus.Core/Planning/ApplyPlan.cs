using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Planning;

/// <summary>Exactly how one connected display should end up.</summary>
public sealed record DisplayTarget
{
    public required DisplayInfo Display { get; init; }

    public bool Enabled { get; init; }

    public bool Primary { get; init; }

    /// <summary>Null when nothing is known about the display's modes; Windows then picks.</summary>
    public DisplayMode? Mode { get; init; }

    public Rotation Rotation { get; init; }

    /// <summary>Final position, already normalized so the main display is at 0,0.</summary>
    public PixelPoint Position { get; init; }

    /// <summary>Null leaves scaling alone.</summary>
    public int? ScalePercent { get; init; }

    /// <summary>Null leaves HDR alone.</summary>
    public bool? Hdr { get; init; }

    public bool TurnsOn => Enabled && !Display.IsActive;

    public bool TurnsOff => !Enabled && Display.IsActive;

    /// <summary>Resolution, refresh rate, rotation, position or main display differ from <paramref name="current"/>.</summary>
    public bool ChangesLayout(DisplayInfo current)
    {
        if (!Enabled)
        {
            return false;
        }

        if (!current.IsActive)
        {
            return true;
        }

        return (Mode is { } mode && current.CurrentMode != mode) ||
            Rotation != current.Rotation ||
            Position != current.Position ||
            Primary != current.IsPrimary;
    }

    public bool ChangesScale(DisplayInfo current) =>
        Enabled && ScalePercent is { } scale && current.Scale?.CurrentPercent != scale;

    public bool ChangesHdr(DisplayInfo current) =>
        Enabled && Hdr is { } hdr && current.Hdr is { Supported: true } info && info.Enabled != hdr;

    public bool ChangesAnything(DisplayInfo current) =>
        Enabled != current.IsActive || ChangesLayout(current) || ChangesScale(current) || ChangesHdr(current);

    public override string ToString() =>
        Enabled ? $"{Display.Name}: {Mode} {Rotation} at {Position}{(Primary ? " (main)" : "")}" : $"{Display.Name}: off";
}

/// <summary>What applying a profile would do, worked out up front.</summary>
public sealed record ApplyPlan
{
    public required string Title { get; init; }

    /// <summary>One entry for every connected display, including ones the profile doesn't mention.</summary>
    public required IReadOnlyList<DisplayTarget> Targets { get; init; }

    public AudioTarget? Audio { get; init; }

    public IReadOnlyList<PlanIssue> Issues { get; init; } = [];

    public bool CanApply => Issues.All(i => i.Severity != IssueSeverity.Blocker);

    public IEnumerable<DisplayTarget> Enabled => Targets.Where(t => t.Enabled);

    public bool ChangesTopology => Targets.Any(t => t.TurnsOn || t.TurnsOff);

    /// <summary>True when the displays already look exactly like this.</summary>
    public bool IsAlreadyApplied => Targets.All(t => !t.ChangesAnything(t.Display));

    public string? FirstProblem =>
        Issues.FirstOrDefault(i => i.Severity == IssueSeverity.Blocker)?.Message
        ?? Issues.FirstOrDefault(i => i.Severity == IssueSeverity.Warning)?.Message;
}

/// <summary>What happened when a plan ran.</summary>
public sealed record ApplyResult(bool Succeeded, bool Changed, IReadOnlyList<string> Problems)
{
    public static readonly ApplyResult NothingToDo = new(true, false, []);

    public static ApplyResult Failed(string problem) => new(false, false, [problem]);
}
