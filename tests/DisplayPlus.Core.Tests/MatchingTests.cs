using DisplayPlus.Core.Matching;
using DisplayPlus.Core.Models;

namespace DisplayPlus.Core.Tests;

public class MatchingTests
{
    [Theory]
    [InlineData("GSM")]
    [InlineData("AOC")]
    [InlineData("DEL")]
    [InlineData("SAM")]
    public void PnpIdsRoundTrip(string id) => Assert.Equal(id, PnpId.Decode(PnpId.Encode(id)));

    [Fact]
    public void DecodesTheByteSwappedValueWindowsGives()
    {
        var encoded = PnpId.Encode("GSM");
        var swapped = (ushort)((encoded >> 8) | (encoded << 8));
        Assert.Equal("GSM", PnpId.FromCcd(swapped));
    }

    [Fact]
    public void GarbageIdIsEmpty() => Assert.Equal("", PnpId.Decode(0));

    [Fact]
    public void SamePathWins()
    {
        var saved = TestDisplays.TvKey;
        Assert.Equal(DisplayMatcher.SamePath, DisplayMatcher.Score(saved, saved with { Name = "renamed" }));
    }

    [Fact]
    public void FindsAMonitorMovedToAnotherPort()
    {
        var saved = TestDisplays.TvKey;
        var moved = saved with { DevicePath = @"\\?\DISPLAY#GSM5B09#otherport", ConnectorInstance = 2 };
        var result = DisplayMatcher.Match([saved], [TestDisplays.MonitorKey, moved]);
        Assert.Equal(1, result[0]);
    }

    [Fact]
    public void TwoIdenticalMonitorsMatchByPath()
    {
        var left = new DisplayKey(@"path-left", "DEL", 0x4321, 1, "DELL P2422H");
        var right = left with { DevicePath = @"path-right", ConnectorInstance = 2 };
        var result = DisplayMatcher.Match([right, left], [left, right]);
        Assert.Equal([1, 0], result);
    }

    [Fact]
    public void EachPresentDisplayIsOnlyUsedOnce()
    {
        var saved1 = TestDisplays.MonitorKey with { DevicePath = "gone-1" };
        var saved2 = TestDisplays.MonitorKey with { DevicePath = "gone-2" };
        var result = DisplayMatcher.Match([saved1, saved2], [TestDisplays.MonitorKey]);
        Assert.Equal(1, result.Count(r => r == 0));
        Assert.Contains(-1, result);
    }

    [Fact]
    public void FallsBackToTheName()
    {
        var saved = new DisplayKey("old", "", 0, 0, "LG TV SSCR2");
        Assert.Equal(DisplayMatcher.SameName, DisplayMatcher.Score(saved, TestDisplays.TvKey));
    }

    [Fact]
    public void UnrelatedDisplaysDontMatch() =>
        Assert.Equal(0, DisplayMatcher.Score(TestDisplays.MonitorKey, TestDisplays.TvKey));
}
