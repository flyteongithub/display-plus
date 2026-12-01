using DisplayPlus.Core.Profiles;

namespace DisplayPlus.Core.Tests;

public class StartupTests
{
    private static readonly Profile Tv = new()
    {
        Name = "TV",
        Displays =
        [
            new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = false },
            new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = true, Primary = true },
        ],
    };

    private static readonly Profile Monitor = new()
    {
        Name = "Monitor",
        Displays =
        [
            new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true },
            new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = false },
        ],
    };

    [Fact]
    public void PicksTheChosenProfile()
    {
        var settings = new AppSettings { Profiles = [Monitor, Tv], StartupProfileId = Tv.Id };
        Assert.Equal("TV", StartupSwitch.Pick(settings)?.Name);
    }

    [Fact]
    public void NothingWithoutStartWithWindows()
    {
        var settings = new AppSettings { Profiles = [Tv], StartupProfileId = Tv.Id, StartWithWindows = false };
        Assert.Null(StartupSwitch.Pick(settings));
    }

    [Fact]
    public void NothingWhenNoneIsChosenOrItWasDeleted()
    {
        Assert.Null(StartupSwitch.Pick(new AppSettings { Profiles = [Tv] }));
        Assert.Null(StartupSwitch.Pick(new AppSettings { Profiles = [Monitor], StartupProfileId = Tv.Id }));
    }

    [Fact]
    public void WaitsForTheDisplaysItTurnsOn()
    {
        Assert.False(StartupSwitch.IsReady(Tv, TestDisplays.Snapshot(TestDisplays.Monitor())));
        Assert.True(StartupSwitch.IsReady(Tv, TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv())));
    }

    [Fact]
    public void DoesntWaitForDisplaysItTurnsOff() =>
        Assert.True(StartupSwitch.IsReady(Monitor, TestDisplays.Snapshot(TestDisplays.Monitor())));

    [Fact]
    public void NotReadyWithNoDisplaysAtAll() =>
        Assert.False(StartupSwitch.IsReady(Monitor, TestDisplays.Snapshot()));

    [Fact]
    public void ChoiceSurvivesASaveAndLoad()
    {
        var settings = new AppSettings { Profiles = [Monitor, Tv], StartupProfileId = Tv.Id };
        var loaded = SettingsStore.Deserialize(SettingsStore.Serialize(settings));
        Assert.Equal(Tv.Id, loaded.StartupProfileId);
        Assert.Equal("TV", StartupSwitch.Pick(loaded)?.Name);
    }

    [Fact]
    public void OlderSettingsHaveNoStartupProfile()
    {
        var loaded = SettingsStore.Deserialize("""{ "version": 1, "profiles": [], "startWithWindows": true }""");
        Assert.Null(loaded.StartupProfileId);
    }
}
