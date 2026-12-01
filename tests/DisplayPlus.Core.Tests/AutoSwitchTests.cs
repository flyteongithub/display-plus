using DisplayPlus.Core.Profiles;

namespace DisplayPlus.Core.Tests;

public class AutoSwitchTests
{
    private static readonly Profile Laptop = new()
    {
        Name = "Monitor only",
        AutoSwitch = true,
        Displays =
        [
            new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true },
            new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = false },
        ],
    };

    private static readonly Profile Desk = new()
    {
        Name = "Desk",
        AutoSwitch = true,
        Displays =
        [
            new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true },
            new ProfileDisplay { Display = TestDisplays.SideKey, Enabled = true },
        ],
    };

    [Fact]
    public void PicksTheProfileThatUsesTheMostConnectedDisplays()
    {
        var picked = AutoSwitch.Pick([Laptop, Desk], TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Side()));
        Assert.Equal("Desk", picked?.Name);
    }

    [Fact]
    public void SkipsProfilesWhoseDisplaysArentAllThere()
    {
        var picked = AutoSwitch.Pick([Laptop, Desk], TestDisplays.Snapshot(TestDisplays.Monitor()));
        Assert.Equal("Monitor only", picked?.Name);
    }

    [Fact]
    public void IgnoresProfilesWithAutoSwitchOff()
    {
        var picked = AutoSwitch.Pick([Desk with { AutoSwitch = false }], TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Side()));
        Assert.Null(picked);
    }

    [Fact]
    public void DisplaysThatAreOffStillCountAsConnected()
    {
        var picked = AutoSwitch.Pick([Desk], TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Side(active: false)));
        Assert.Equal("Desk", picked?.Name);
    }

    [Fact]
    public void FingerprintIgnoresOrderAndOnOff()
    {
        var a = AutoSwitch.Connected(TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv()));
        var b = AutoSwitch.Connected(TestDisplays.Snapshot(TestDisplays.Tv(active: true), TestDisplays.Monitor()));
        var c = AutoSwitch.Connected(TestDisplays.Snapshot(TestDisplays.Monitor()));
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void SavesWithTheProfile()
    {
        var json = SettingsStore.Serialize(new AppSettings { Profiles = [Desk] });
        Assert.True(SettingsStore.Deserialize(json).Profiles.Single().AutoSwitch);
    }
}
