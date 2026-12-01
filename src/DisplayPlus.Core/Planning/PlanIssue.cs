namespace DisplayPlus.Core.Planning;

public enum IssueSeverity
{
    /// <summary>Worth knowing. The plan still does what was asked.</summary>
    Info,

    /// <summary>Part of the profile can't happen, the rest still applies.</summary>
    Warning,

    /// <summary>Nothing is changed.</summary>
    Blocker,
}

/// <summary>Something about a plan worth telling the person. Tests check the code, not the words.</summary>
public sealed record PlanIssue(IssueSeverity Severity, string Code, string Message)
{
    public override string ToString() => Message;
}

public static class IssueCodes
{
    public const string NoDisplays = "no-displays";
    public const string DisplayMissing = "display-missing";
    public const string ModeAdjusted = "mode-adjusted";
    public const string ScaleAdjusted = "scale-adjusted";
    public const string HdrUnsupported = "hdr-unsupported";
    public const string PrimaryMoved = "primary-moved";
    public const string LayoutAdjusted = "layout-adjusted";
    public const string MirrorUnavailable = "mirror-unavailable";
}
