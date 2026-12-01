using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;

namespace DisplayPlus.Core.Tests;

public class LayoutTests
{
    private static readonly PixelRect Monitor = new(0, 0, 2560, 1440);

    [Fact]
    public void SideBySideIsValid() =>
        Assert.True(LayoutMath.IsValid([Monitor, new PixelRect(2560, 0, 3840, 2160)]));

    [Fact]
    public void OverlapIsInvalid() =>
        Assert.False(LayoutMath.IsValid([Monitor, new PixelRect(2000, 0, 3840, 2160)]));

    [Fact]
    public void GapIsInvalid() =>
        Assert.False(LayoutMath.IsValid([Monitor, new PixelRect(2600, 0, 3840, 2160)]));

    [Fact]
    public void CornerOnlyIsInvalid() =>
        Assert.False(LayoutMath.IsValid([Monitor, new PixelRect(2560, 1440, 1920, 1080)]));

    [Fact]
    public void NormalizeMovesTheMainDisplayToZero()
    {
        var result = LayoutMath.Normalize([new PixelRect(-1920, 100, 1920, 1080), new PixelRect(0, 0, 2560, 1440)], primary: 0);
        Assert.Equal(new PixelPoint(0, 0), result[0].Position);
        Assert.Equal(new PixelPoint(1920, -100), result[1].Position);
    }

    [Fact]
    public void RepairCloseAGap()
    {
        var result = LayoutMath.Repair([Monitor, new PixelRect(3000, 200, 1920, 1080)], primary: 0);
        Assert.True(LayoutMath.IsValid(result));
        Assert.Equal(new PixelPoint(2560, 200), result[1].Position);
    }

    [Fact]
    public void RepairPushesOutOfAnOverlap()
    {
        var result = LayoutMath.Repair([Monitor, new PixelRect(100, 100, 1920, 1080)], primary: 0);
        Assert.True(LayoutMath.IsValid(result));
        Assert.Equal(Monitor, result[0]);
    }

    [Fact]
    public void RepairLeavesAValidLayoutAlone()
    {
        PixelRect[] rects = [new(0, 0, 2560, 1440), new(-1920, 360, 1920, 1080)];
        Assert.Equal(rects, LayoutMath.Repair(rects, primary: 0));
    }

    [Fact]
    public void RepairKeepsThreeDisplaysConnected()
    {
        var result = LayoutMath.Repair(
            [Monitor, new PixelRect(5000, 0, 1920, 1080), new PixelRect(-3000, 0, 1920, 1080)],
            primary: 0);
        Assert.True(LayoutMath.IsValid(result));
    }

    [Fact]
    public void SnapPullsToANearbyEdge()
    {
        var moving = new PixelRect(2580, 15, 1920, 1080);
        var snapped = LayoutMath.Snap(moving, [Monitor], threshold: 40);
        Assert.Equal(new PixelPoint(2560, 0), snapped.Position);
    }

    [Fact]
    public void SnapNeverLeavesAnOverlap()
    {
        var moving = new PixelRect(1000, 300, 1920, 1080);
        var snapped = LayoutMath.Snap(moving, [Monitor], threshold: 10);
        Assert.False(snapped.Overlaps(Monitor));
    }

    [Fact]
    public void RightOfLinesUpWithTheTop()
    {
        var spot = LayoutMath.RightOf([Monitor, new PixelRect(-1920, 200, 1920, 1080)], 3840, 2160);
        Assert.Equal(new PixelRect(2560, 0, 3840, 2160), spot);
    }
}
