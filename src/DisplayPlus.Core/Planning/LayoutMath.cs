using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Planning;

/// <summary>
/// Desktop arrangement rules. Windows wants the main display at 0,0, no overlaps and every
/// display touching the group, so these keep layouts inside those rules.
/// </summary>
public static class LayoutMath
{
    /// <summary>Moves everything so the main display's corner is at 0,0.</summary>
    public static PixelRect[] Normalize(IReadOnlyList<PixelRect> rects, int primary)
    {
        if (rects.Count == 0)
        {
            return [];
        }

        var origin = rects[primary];
        return rects.Select(r => r.Offset(-origin.X, -origin.Y)).ToArray();
    }

    /// <summary>No overlaps, and every display reachable from every other by shared edges.</summary>
    public static bool IsValid(IReadOnlyList<PixelRect> rects)
    {
        for (var i = 0; i < rects.Count; i++)
        {
            for (var j = i + 1; j < rects.Count; j++)
            {
                if (rects[i].Overlaps(rects[j]))
                {
                    return false;
                }
            }
        }

        if (rects.Count <= 1)
        {
            return true;
        }

        var seen = new bool[rects.Count];
        var queue = new Queue<int>([0]);
        seen[0] = true;
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            for (var i = 0; i < rects.Count; i++)
            {
                if (!seen[i] && rects[current].Touches(rects[i]))
                {
                    seen[i] = true;
                    queue.Enqueue(i);
                }
            }
        }

        return seen.All(s => s);
    }

    /// <summary>
    /// Makes a layout valid while moving things as little as possible: the main display stays
    /// put and each other display is nudged until it touches the group without overlapping.
    /// The result is normalized.
    /// </summary>
    public static PixelRect[] Repair(IReadOnlyList<PixelRect> rects, int primary)
    {
        if (rects.Count == 0)
        {
            return [];
        }

        if (IsValid(rects))
        {
            return Normalize(rects, primary);
        }

        var result = rects.ToArray();
        var placed = new List<int> { primary };
        var anchor = rects[primary];
        var order = Enumerable.Range(0, rects.Count)
            .Where(i => i != primary)
            .OrderBy(i => Distance(rects[i], anchor))
            .ToList();

        foreach (var i in order)
        {
            var group = placed.Select(p => result[p]).ToList();
            var touchesGroup = group.Any(g => result[i].Touches(g));
            var overlapsGroup = group.Any(g => result[i].Overlaps(g));
            if (!touchesGroup || overlapsGroup)
            {
                result[i] = Attach(result[i], group);
            }

            placed.Add(i);
        }

        return Normalize(result, primary);
    }

    /// <summary>
    /// The nearest spot where <paramref name="moving"/> touches one of <paramref name="others"/>
    /// and overlaps none of them.
    /// </summary>
    public static PixelRect Attach(PixelRect moving, IReadOnlyList<PixelRect> others)
    {
        if (others.Count == 0)
        {
            return moving;
        }

        PixelRect? best = null;
        var bestDistance = double.MaxValue;
        foreach (var other in others)
        {
            foreach (var candidate in Sides(moving, other))
            {
                if (others.Any(o => candidate.Overlaps(o)))
                {
                    continue;
                }

                var distance = Distance(candidate, moving);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
        }

        // Something always fits to the right of everything.
        return best ?? RightOf(others, moving.Width, moving.Height);
    }

    /// <summary>
    /// Snaps a display being dragged to nearby edges and pushes it out of any overlap. Used while
    /// dragging in the layout view. <paramref name="threshold"/> is in desktop pixels.
    /// </summary>
    public static PixelRect Snap(PixelRect moving, IReadOnlyList<PixelRect> others, int threshold)
    {
        if (others.Count == 0)
        {
            return moving;
        }

        var x = Closest(moving.X, others.SelectMany(o => new[] { o.Right, o.X - moving.Width, o.X, o.Right - moving.Width }), threshold);
        var y = Closest(moving.Y, others.SelectMany(o => new[] { o.Bottom, o.Y - moving.Height, o.Y, o.Bottom - moving.Height }), threshold);
        var snapped = moving.MoveTo(x, y);

        // Push out of overlaps along whichever axis needs the smallest move.
        for (var pass = 0; pass < others.Count * 2; pass++)
        {
            var hit = others.FirstOrDefault(o => snapped.Overlaps(o));
            if (hit == default)
            {
                break;
            }

            var left = snapped.Right - hit.X;
            var right = hit.Right - snapped.X;
            var up = snapped.Bottom - hit.Y;
            var down = hit.Bottom - snapped.Y;
            var min = Math.Min(Math.Min(left, right), Math.Min(up, down));
            snapped = min == left ? snapped.Offset(-left, 0)
                : min == right ? snapped.Offset(right, 0)
                : min == up ? snapped.Offset(0, -up)
                : snapped.Offset(0, down);
        }

        return snapped;
    }

    /// <summary>Just right of everything, lined up with the top of the rightmost display.</summary>
    public static PixelRect RightOf(IEnumerable<PixelRect> rects, int width, int height)
    {
        var list = rects.ToList();
        if (list.Count == 0)
        {
            return new PixelRect(0, 0, width, height);
        }

        var rightmost = list.MaxBy(r => r.Right);
        return new PixelRect(rightmost.Right, rightmost.Y, width, height);
    }

    private static IEnumerable<PixelRect> Sides(PixelRect moving, PixelRect other)
    {
        var y = Math.Clamp(moving.Y, other.Y - moving.Height + 1, other.Bottom - 1);
        var x = Math.Clamp(moving.X, other.X - moving.Width + 1, other.Right - 1);
        yield return moving.MoveTo(other.Right, y);
        yield return moving.MoveTo(other.X - moving.Width, y);
        yield return moving.MoveTo(x, other.Bottom);
        yield return moving.MoveTo(x, other.Y - moving.Height);
    }

    private static int Closest(int value, IEnumerable<int> candidates, int threshold)
    {
        var best = value;
        var bestDistance = threshold + 1;
        foreach (var candidate in candidates)
        {
            var distance = Math.Abs(candidate - value);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best;
    }

    private static double Distance(PixelRect a, PixelRect b)
    {
        var dx = (a.X + a.Width / 2.0) - (b.X + b.Width / 2.0);
        var dy = (a.Y + a.Height / 2.0) - (b.Y + b.Height / 2.0);
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
