using DisplayPlus.Core.Models;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.App;

/// <summary>Segoe Fluent Icons code points (Segoe MDL2 Assets on Windows 10 uses the same ones).</summary>
internal static class Glyphs
{
    public const string Monitor = "";
    public const string Remote = "";
    public const string Both = "";
    public const string Laptop = "";
    public const string Game = "";
    public const string Film = "";
    public const string Work = "";
    public const string Moon = "";
    public const string Star = "";
    public const string StarFilled = "";

    public const string Add = "";
    public const string Delete = "";
    public const string Settings = "";
    public const string Refresh = "";
    public const string Identify = "";
    public const string Sync = "";
    public const string Play = "";
    public const string Volume = "";
    public const string Brightness = "";
    public const string Keyboard = "";
    public const string Warning = "";
    public const string Info = "";
    public const string Close = "";
    public const string Check = "";
    public const string Cycle = "";

    public static string For(ProfileIcon icon) => icon switch
    {
        ProfileIcon.Tv => Remote,
        ProfileIcon.Both => Both,
        ProfileIcon.Laptop => Laptop,
        ProfileIcon.Game => Game,
        ProfileIcon.Film => Film,
        ProfileIcon.Work => Work,
        ProfileIcon.Moon => Moon,
        ProfileIcon.Star => Star,
        _ => Monitor,
    };

    public static string For(DisplayInfo display) => For(ProfileFactory.IconFor(display));
}
