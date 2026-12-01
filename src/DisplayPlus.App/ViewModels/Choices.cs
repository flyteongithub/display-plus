using DisplayPlus.Core.Models;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.App.ViewModels;

// Items for the drop-downs. Records, so a fresh instance still matches the selected one.

public sealed record ResolutionChoice(int Width, int Height, bool IsNative)
{
    public string Label => IsNative ? $"{Width} × {Height} (native)" : $"{Width} × {Height}";

    public override string ToString() => Label;
}

public sealed record RefreshChoice(int Hz)
{
    public string Label => $"{Hz} Hz";

    public override string ToString() => Label;
}

public sealed record RotationChoice(Rotation Rotation)
{
    public static readonly IReadOnlyList<RotationChoice> All =
        [new(Rotation.None), new(Rotation.Rotate90), new(Rotation.Rotate180), new(Rotation.Rotate270)];

    public string Label => Rotation.DisplayName();

    public override string ToString() => Label;
}

/// <summary>A scaling percentage, or null for "leave it as it is".</summary>
public sealed record ScaleChoice(int? Percent, bool IsRecommended)
{
    public string Label => Percent is { } p ? IsRecommended ? $"{p}% (recommended)" : $"{p}%" : "Don't change";

    public override string ToString() => Label;
}

/// <summary>Its own space on the desktop (null) or the same picture as another display.</summary>
public sealed record MirrorChoice(DisplayKey? Key, string Name)
{
    public static readonly MirrorChoice Extend = new(null, "");

    public string Label => Key is null ? "Extend" : $"Duplicate {Name}";

    public override string ToString() => Label;
}

/// <summary>HDR on, off, or null for "leave it as it is".</summary>
public sealed record HdrChoice(bool? On)
{
    public static readonly IReadOnlyList<HdrChoice> All = [new((bool?)null), new(true), new(false)];

    public string Label => On switch
    {
        true => "On",
        false => "Off",
        _ => "Don't change",
    };

    public override string ToString() => Label;
}

public sealed record ThemeChoice(AppTheme Theme)
{
    public static readonly IReadOnlyList<ThemeChoice> All = [new(AppTheme.System), new(AppTheme.Light), new(AppTheme.Dark)];

    public string Label => Theme switch
    {
        AppTheme.Light => "Light",
        AppTheme.Dark => "Dark",
        _ => "Same as Windows",
    };

    public override string ToString() => Label;
}

/// <summary>The profile to switch to when Windows starts, or none when <see cref="Id"/> is null.</summary>
public sealed record StartupChoice(Guid? Id, string Name)
{
    public static readonly StartupChoice None = new(null, "");

    public string Label => Id is null ? "None" : Name;

    public override string ToString() => Label;
}

public sealed record IconChoice(ProfileIcon Icon)
{
    public static readonly IReadOnlyList<IconChoice> All = Enum.GetValues<ProfileIcon>().Select(i => new IconChoice(i)).ToList();

    public string Glyph => Glyphs.For(Icon);
}

/// <summary>A sound output, or "Don't change" when <see cref="Target"/> is null.</summary>
public sealed record AudioChoice(AudioTarget? Target, bool IsAvailable)
{
    // A TV's sound output only exists while the TV is on, so a missing one is normal. Just show its name.
    public string Label => Target?.Name ?? "Don't change";

    public override string ToString() => Label;
}

public sealed record InputChoice(int Value)
{
    public string Label => Core.Ddc.InputSources.Describe(Value);

    public override string ToString() => Label;
}
