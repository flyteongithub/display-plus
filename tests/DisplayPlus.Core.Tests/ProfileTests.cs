using DisplayPlus.Core.Ddc;
using DisplayPlus.Core.Demo;
using DisplayPlus.Core.Hotkeys;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.Core.Tests;

public class ProfileTests
{
    [Fact]
    public void StartersForAMonitorAndATv()
    {
        var profiles = ProfileFactory.Starters(TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv()));

        Assert.Equal(["Monitor", "TV", "Both", "Duplicate"], profiles.Select(p => p.Name));
        Assert.Equal(["Ctrl+Alt+1", "Ctrl+Alt+2", "Ctrl+Alt+3", "Ctrl+Alt+4"], profiles.Select(p => p.Hotkey.ToString()));
        Assert.Equal(TestDisplays.MonitorKey, profiles[3].Displays.Single(d => d.Display == TestDisplays.TvKey).MirrorOf);
        Assert.Equal(ProfileIcon.Tv, profiles[1].Icon);

        var tv = profiles[1].Displays.Single(d => d.Enabled);
        Assert.Equal(TestDisplays.TvKey, tv.Display);
        Assert.Equal(new DisplayMode(3840, 2160, 60), tv.Mode);
    }

    [Fact]
    public void ThreeDisplaysGetAllDisplaysAndNoDuplicate()
    {
        var profiles = ProfileFactory.Starters(TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv(), TestDisplays.Side()));
        Assert.Equal(4, profiles.Count);
        Assert.Equal("All displays", profiles[^1].Name);
        Assert.Equal(3, profiles[^1].Displays.Count(d => d.Enabled));
    }

    [Fact]
    public void NoStartersForOneDisplay() =>
        Assert.Empty(ProfileFactory.Starters(TestDisplays.Snapshot(TestDisplays.Monitor())));

    [Fact]
    public void StarterProfilesAllApplyCleanly()
    {
        var snapshot = TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv());
        foreach (var profile in ProfileFactory.Starters(snapshot))
        {
            var plan = ProfilePlanner.Plan(profile, snapshot);
            Assert.True(plan.CanApply, profile.Name);
            Assert.DoesNotContain(plan.Issues, i => i.Severity != IssueSeverity.Info);
        }
    }

    [Fact]
    public void SettingsSurviveASaveAndLoad()
    {
        var path = Path.Combine(Path.GetTempPath(), $"display-plus-{Guid.NewGuid():N}", "settings.json");
        try
        {
            var snapshot = TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv(active: true));
            var settings = new AppSettings
            {
                Profiles = [ProfileFactory.Capture(snapshot, "Both") with { Hotkey = Hotkey.Parse("Ctrl+Alt+3"), Audio = new AudioTarget("id", "TV") }],
                Theme = AppTheme.Dark,
            };

            SettingsStore.Save(settings, path);
            var loaded = SettingsStore.Load(path, out var isNew);

            Assert.False(isNew);
            Assert.Equal(AppTheme.Dark, loaded.Theme);
            var profile = Assert.Single(loaded.Profiles);
            Assert.Equal("Both", profile.Name);
            Assert.Equal("Ctrl+Alt+3", profile.Hotkey.ToString());
            Assert.Equal("TV", profile.Audio?.Name);
            Assert.True(ProfileChecks.IsActive(profile, snapshot));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }

    [Fact]
    public void BrokenSettingsAreKeptAside()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"display-plus-{Guid.NewGuid():N}");
        var path = Path.Combine(folder, "settings.json");
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(path, "{ not json");
            var settings = SettingsStore.Load(path, out var isNew);
            Assert.False(isNew);
            Assert.Empty(settings.Profiles);
            Assert.True(File.Exists(path + ".bad"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void MissingSettingsAreNew()
    {
        SettingsStore.Load(Path.Combine(Path.GetTempPath(), $"nope-{Guid.NewGuid():N}.json"), out var isNew);
        Assert.True(isNew);
    }

    [Fact]
    public void MemoryFillsInADisplayThatsOff()
    {
        var memory = new Dictionary<string, DisplayMemory>();
        DisplayMemories.Apply(TestDisplays.Snapshot(TestDisplays.Tv(active: true)), memory, out var learned);
        Assert.True(learned);

        var filled = DisplayMemories.Apply(TestDisplays.Snapshot(TestDisplays.Tv(active: false)), memory, out var changed);
        Assert.False(changed);
        var tv = filled.Displays.Single();
        Assert.Equal(TestDisplays.TvModes.Count, tv.Modes.Count);
        Assert.True(tv.ModesFromMemory);
        Assert.True(tv.Hdr?.Supported);
        Assert.Equal(300, tv.Scale?.RecommendedPercent);
    }

    [Fact]
    public void ANeverSeenDisplayStillOffersItsNativeMode()
    {
        var filled = DisplayMemories.Apply(TestDisplays.Snapshot(TestDisplays.Tv()), new Dictionary<string, DisplayMemory>(), out _);
        Assert.Equal([new DisplayMode(3840, 2160, 60)], filled.Displays.Single().Modes);
    }

    [Fact]
    public void HotkeyClashesAreFound()
    {
        var settings = new AppSettings
        {
            CycleHotkey = Hotkey.Parse("Ctrl+Alt+0"),
            Profiles = [new Profile { Name = "TV", Hotkey = Hotkey.Parse("Ctrl+Alt+2") }],
        };

        Assert.Equal("TV", ProfileChecks.HotkeyClash(settings, Hotkey.Parse("Ctrl+Alt+2"), exceptProfile: null));
        Assert.Null(ProfileChecks.HotkeyClash(settings, Hotkey.Parse("Ctrl+Alt+2"), exceptProfile: settings.Profiles[0].Id));
        Assert.Equal("Next profile", ProfileChecks.HotkeyClash(settings, Hotkey.Parse("Ctrl+Alt+0"), exceptProfile: null));
    }

    [Fact]
    public void NextProfileWrapsRound()
    {
        List<Profile> profiles = [new() { Name = "A" }, new() { Name = "B" }];
        Assert.Equal("B", ProfileChecks.Next(profiles, profiles[0].Id)?.Name);
        Assert.Equal("A", ProfileChecks.Next(profiles, profiles[1].Id)?.Name);
        Assert.Equal("A", ProfileChecks.Next(profiles, null)?.Name);
        Assert.Null(ProfileChecks.Next([], null));
    }

    [Fact]
    public void UniqueNames()
    {
        List<Profile> profiles = [new() { Name = "TV" }, new() { Name = "TV 2" }];
        Assert.Equal("TV 3", ProfileChecks.UniqueName(profiles, "TV"));
        Assert.Equal("Desk", ProfileChecks.UniqueName(profiles, "Desk"));
    }

    [Fact]
    public void FindProfileByNameOrId()
    {
        var settings = new AppSettings { Profiles = [new Profile { Name = "TV" }] };
        Assert.NotNull(settings.FindProfile("tv"));
        Assert.NotNull(settings.FindProfile(settings.Profiles[0].Id.ToString()));
        Assert.Null(settings.FindProfile("Desk"));
    }

    [Fact]
    public async Task DemoHardwareFollowsAPlan()
    {
        var demo = new DemoHardware();
        var before = await demo.GetSnapshotAsync();
        var memory = new Dictionary<string, DisplayMemory>();
        before = DisplayMemories.Apply(before, memory, out _);

        var tv = ProfileFactory.Starters(before).Single(p => p.Name == "TV");
        var result = await demo.ApplyAsync(ProfilePlanner.Plan(tv, before));
        Assert.True(result.Succeeded);
        Assert.True(result.Changed);

        var after = await demo.GetSnapshotAsync();
        Assert.True(ProfileChecks.IsActive(tv, after));
        Assert.Contains(demo.GetOutputs(), d => d.Name.StartsWith("LG TV", StringComparison.Ordinal));
    }

    [Fact]
    public void CapabilitiesStringIsParsed()
    {
        const string caps = "(prot(monitor)type(LCD)model(Q27G4SDR)cmds(01 02 03 07 0C E3 F3)vcp(02 04 05 08 10 12 14(01 05 06 08 0B) 16 18 1A 52 60(0F 11 12) 62 87 AC AE B2 B6 C6 C8 CA CC(01 02 03 04 05 06 07 08 09 0A 0C 0D 14 16 1E) D6(01 04 05) DF FF)mswhql(1)asset_eep(40)mccs_ver(2.2))";
        var parsed = MccsCapabilities.Parse(caps);

        Assert.Equal("Q27G4SDR", parsed.Model);
        Assert.True(parsed.Supports(VcpCode.Brightness));
        Assert.True(parsed.Supports(VcpCode.Contrast));
        Assert.True(parsed.Supports(VcpCode.Volume));
        Assert.Equal([0x0F, 0x11, 0x12], parsed.ValuesFor(VcpCode.InputSource));
        Assert.Empty(parsed.ValuesFor(VcpCode.Brightness));
        Assert.False(parsed.Supports(0x13));
    }

    [Fact]
    public void SloppyCapabilitiesStillParse()
    {
        var parsed = MccsCapabilities.Parse("vcp(10 12 60( 11 12 0f ");
        Assert.True(parsed.Supports(VcpCode.Brightness));
        Assert.Equal([0x11, 0x12, 0x0F], parsed.ValuesFor(VcpCode.InputSource));
    }

    [Fact]
    public void EmptyCapabilities() => Assert.Empty(MccsCapabilities.Parse(null).Features);

    [Theory]
    [InlineData(0x0F, "DisplayPort 1")]
    [InlineData(0x11, "HDMI 1")]
    [InlineData(0x0311, "HDMI 1")]
    [InlineData(0x55, "Input 55")]
    public void InputNames(int value, string name) => Assert.Equal(name, InputSources.Describe(value));
}
