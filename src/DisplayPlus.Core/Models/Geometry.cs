namespace DisplayPlus.Core.Models;

/// <summary>A point on the Windows desktop, in physical pixels.</summary>
public readonly record struct PixelPoint(int X, int Y)
{
    public static readonly PixelPoint Origin = new(0, 0);

    public override string ToString() => $"{X}, {Y}";
}

/// <summary>A rectangle on the Windows desktop, in physical pixels.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public PixelPoint Position => new(X, Y);

    public long Area => (long)Width * Height;

    public bool Overlaps(PixelRect other) =>
        X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    /// <summary>True when the two share part of an edge. Corners alone don't count.</summary>
    public bool Touches(PixelRect other)
    {
        if (Overlaps(other))
        {
            return false;
        }

        var sideBySide = (X == other.Right || Right == other.X) && Y < other.Bottom && other.Y < Bottom;
        var stacked = (Y == other.Bottom || Bottom == other.Y) && X < other.Right && other.X < Right;
        return sideBySide || stacked;
    }

    public PixelRect MoveTo(int x, int y) => this with { X = x, Y = y };

    public PixelRect Offset(int dx, int dy) => this with { X = X + dx, Y = Y + dy };

    public override string ToString() => $"{Width}x{Height} at {X}, {Y}";
}
