using DisplayPlus.Core.Models;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.App;

/// <summary>Segoe Fluent Icons code points (Segoe MDL2 Assets on Windows 10 uses the same ones).</summary>
internal static class Glyphs
{
    public const string Monitor = "\uE7F4";
    public const string Tv = "\uE7F3";
    public const string Both = "\uE975";
    public const string Laptop = "\uE7F8";
    public const string Game = "\uE7FC";
    public const string Film = "\uE8B2";
    public const string Work = "\uE821";
    public const string Moon = "\uE708";
    public const string Star = "\uE734";
    public const string StarFilled = "\uE735";
    public const string Projector = "\uE95D";

    public const string Home = "\uE80F";
    public const string Add = "\uE710";
    public const string Delete = "\uE74D";
    public const string Settings = "\uE713";
    public const string Refresh = "\uE72C";
    public const string Identify = "\uE890";
    public const string Sync = "\uE895";
    public const string Play = "\uE768";
    public const string Volume = "\uE767";
    public const string Brightness = "\uE706";
    public const string Keyboard = "\uE765";
    public const string Warning = "\uE7BA";
    public const string Info = "\uE946";
    public const string Close = "\uE711";
    public const string Check = "\uE73E";
    public const string Cycle = "\uE8AB";

    public static string For(ProfileIcon icon) => icon switch
    {
        ProfileIcon.Tv => Tv,
        ProfileIcon.Both => Both,
        ProfileIcon.Laptop => Laptop,
        ProfileIcon.Game => Game,
        ProfileIcon.Film => Film,
        ProfileIcon.Work => Work,
        ProfileIcon.Moon => Moon,
        ProfileIcon.Star => Star,
        ProfileIcon.Projector => Projector,
        _ => Monitor,
    };

    public static string For(DisplayInfo display) => For(ProfileFactory.IconFor(display));
}
