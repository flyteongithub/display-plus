using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;

namespace DisplayPlus.Core.Tests;

public class ModeAndScaleTests
{
    [Fact]
    public void ExactModeIsKept()
    {
        var mode = ModePicker.Pick(new DisplayMode(2560, 1440, 144), TestDisplays.MonitorModes, out var exact);
        Assert.True(exact);
        Assert.Equal(new DisplayMode(2560, 1440, 144), mode);
    }

    [Fact]
    public void MissingRefreshRateFallsBackToTheNearest()
    {
        var mode = ModePicker.Pick(new DisplayMode(2560, 1440, 165), TestDisplays.MonitorModes, out var exact);
        Assert.False(exact);
        Assert.Equal(new DisplayMode(2560, 1440, 144), mode);
    }

    [Fact]
    public void MissingResolutionFallsBackToTheSameShape()
    {
        var mode = ModePicker.Pick(new DisplayMode(3840, 2160, 60), TestDisplays.MonitorModes, out var exact);
        Assert.False(exact);
        Assert.Equal(2560, mode.Width);
        Assert.Equal(60, mode.RefreshHz);
    }

    [Fact]
    public void NoListMeansTrustTheRequest()
    {
        var mode = ModePicker.Pick(new DisplayMode(1234, 567, 89), [], out var exact);
        Assert.True(exact);
        Assert.Equal(new DisplayMode(1234, 567, 89), mode);
    }

    [Fact]
    public void BestIsNativeAtTheFastestRefresh() =>
        Assert.Equal(new DisplayMode(2560, 1440, 360), ModePicker.Best(TestDisplays.Monitor()));

    [Fact]
    public void BestForADisplayWithNoModesIsItsPreferredMode() =>
        Assert.Equal(new DisplayMode(3840, 2160, 60), ModePicker.Best(TestDisplays.Tv()));

    [Fact]
    public void ResolutionsAreBiggestFirstAndDistinct()
    {
        var list = ModePicker.Resolutions(TestDisplays.MonitorModes);
        Assert.Equal(2, list.Count);
        Assert.Equal(2560, list[0].Width);
    }

    [Fact]
    public void RefreshRatesAreFastestFirst() =>
        Assert.Equal([360, 240, 144, 60], ModePicker.RefreshRates(TestDisplays.MonitorModes, 2560, 1440));

    [Fact]
    public void SidewaysRotationSwapsTheSize() =>
        Assert.Equal((1440, 2560), new DisplayMode(2560, 1440, 60).SizeFor(Rotation.Rotate90));

    [Fact]
    public void ScaleFromWindowsNumbers()
    {
        // A 4K TV: recommended 300% (7 steps above 100%), currently 150%, max 350%.
        var info = ScalingMath.FromRelative(-7, -5, 1);
        Assert.NotNull(info);
        Assert.Equal(150, info.CurrentPercent);
        Assert.Equal(300, info.RecommendedPercent);
        Assert.Equal(350, info.Available[^1]);
        Assert.Equal(100, info.Available[0]);
    }

    [Fact]
    public void ScaleToWindowsNumbers()
    {
        Assert.Equal(-5, ScalingMath.ToRelative(150, 300));
        Assert.Equal(0, ScalingMath.ToRelative(100, 100));
        Assert.Equal(1, ScalingMath.ToRelative(125, 100));
        Assert.Null(ScalingMath.ToRelative(130, 100));
    }

    [Fact]
    public void NonsenseScaleNumbersGiveNothing() => Assert.Null(ScalingMath.FromRelative(-30, 0, 0));

    [Fact]
    public void NearestScale() => Assert.Equal(175, ScalingMath.Nearest(200, [100, 125, 150, 175]));
}
