namespace DisplayPlus.Core.Models;

/// <summary>
/// A resolution and refresh rate. Always stored the way the panel is built (landscape for
/// almost every monitor), whatever the current rotation is.
/// </summary>
public readonly record struct DisplayMode(int Width, int Height, int RefreshHz) : IComparable<DisplayMode>
{
    public long Area => (long)Width * Height;

    public string ResolutionText => $"{Width} × {Height}";

    public string RefreshText => $"{RefreshHz} Hz";

    public bool SameResolution(DisplayMode other) => Width == other.Width && Height == other.Height;

    /// <summary>The size on the desktop once rotation is applied.</summary>
    public (int Width, int Height) SizeFor(Rotation rotation) =>
        rotation.IsSideways() ? (Height, Width) : (Width, Height);

    /// <summary>Biggest resolution first, then fastest refresh rate.</summary>
    public int CompareTo(DisplayMode other)
    {
        var byArea = other.Area.CompareTo(Area);
        if (byArea != 0)
        {
            return byArea;
        }

        var byWidth = other.Width.CompareTo(Width);
        return byWidth != 0 ? byWidth : other.RefreshHz.CompareTo(RefreshHz);
    }

    public override string ToString() => $"{Width} × {Height} @ {RefreshHz} Hz";
}

public enum Rotation
{
    None = 0,
    Rotate90 = 90,
    Rotate180 = 180,
    Rotate270 = 270,
}

public static class RotationExtensions
{
    public static bool IsSideways(this Rotation rotation) => rotation is Rotation.Rotate90 or Rotation.Rotate270;

    public static string DisplayName(this Rotation rotation) => rotation switch
    {
        Rotation.Rotate90 => "Portrait",
        Rotation.Rotate180 => "Landscape (flipped)",
        Rotation.Rotate270 => "Portrait (flipped)",
        _ => "Landscape",
    };
}
