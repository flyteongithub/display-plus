using DisplayPlus.Core.Demo;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.Core.Tests;

public class MirrorTests
{
    private static Profile Duplicate() => new()
    {
        Name = "Duplicate",
        Displays =
        [
            new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true, Mode = new DisplayMode(2560, 1440, 360) },
            new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = true, MirrorOf = TestDisplays.MonitorKey },
        ],
    };

    private static DisplaySnapshot Duplicated() =>
        TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv(active: true, x: 0, duplicatingMonitor: true));

    [Fact]
    public void SnapshotGroupsDuplicates()
    {
        var snapshot = Duplicated();
        Assert.Single(snapshot.Groups);
        Assert.Equal(TestDisplays.MonitorKey, snapshot.MirrorSourceOf(snapshot.Displays[1])?.Key);
        Assert.Null(snapshot.MirrorSourceOf(snapshot.Displays[0]));
    }

    [Fact]
    public void DuplicatingTurnsTheTvOnAsACopy()
    {
        var plan = ProfilePlanner.Plan(Duplicate(), TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv()));
        var tv = plan.Targets.Single(t => t.Display.Key == TestDisplays.TvKey);
        var monitor = plan.Targets.Single(t => t.Display.Key == TestDisplays.MonitorKey);

        Assert.True(plan.CanApply);
        Assert.True(tv.IsMirror);
        Assert.False(tv.Primary);
        Assert.True(monitor.Primary);
        Assert.Equal(monitor.Position, tv.Position);
        Assert.True(plan.ChangesTopology);
        var group = Assert.Single(plan.Groups);
        Assert.Equal(2, group.Count);
    }

    [Fact]
    public void GoingFromExtendToDuplicateIsATopologyChangeEvenWithTheSameDisplaysOn()
    {
        var extended = TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv(active: true));
        var plan = ProfilePlanner.Plan(Duplicate(), extended);
        Assert.DoesNotContain(plan.Targets, t => t.TurnsOn || t.TurnsOff);
        Assert.True(plan.GroupsDiffer());
        Assert.False(plan.IsAlreadyApplied);
    }

    [Fact]
    public void GoingFromDuplicateToExtendIsAChangeToo()
    {
        var both = new Profile
        {
            Displays =
            [
                new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true },
                new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = true },
            ],
        };

        var plan = ProfilePlanner.Plan(both, Duplicated());
        Assert.True(plan.GroupsDiffer());
        Assert.False(plan.IsAlreadyApplied);
        Assert.Equal(2, plan.Groups.Count);
    }

    [Fact]
    public void CapturingADuplicateSetupRoundTrips()
    {
        var snapshot = Duplicated();
        var profile = ProfileFactory.Capture(snapshot, "Now");
        Assert.Equal(TestDisplays.MonitorKey, profile.Displays.Single(d => d.Display == TestDisplays.TvKey).MirrorOf);

        var plan = ProfilePlanner.Plan(profile, snapshot);
        Assert.True(plan.IsAlreadyApplied);
        Assert.Empty(plan.Issues);
        Assert.True(ProfileChecks.IsActive(profile, snapshot));
    }

    [Fact]
    public void DuplicatingADisplayThatsOffFallsBackToItsOwnSpace()
    {
        var profile = new Profile
        {
            Displays =
            [
                new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = false },
                new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = true, MirrorOf = TestDisplays.MonitorKey },
            ],
        };

        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv()));
        var tv = plan.Targets.Single(t => t.Display.Key == TestDisplays.TvKey);
        Assert.True(plan.CanApply);
        Assert.False(tv.IsMirror);
        Assert.True(tv.Primary);
        Assert.Contains(plan.Issues, i => i.Code == IssueCodes.MirrorUnavailable);
    }

    [Fact]
    public void DuplicatesOfDuplicatesArentAllowed()
    {
        var profile = new Profile
        {
            Displays =
            [
                new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true },
                new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = true, MirrorOf = TestDisplays.MonitorKey },
                new ProfileDisplay { Display = TestDisplays.SideKey, Enabled = true, MirrorOf = TestDisplays.TvKey },
            ],
        };

        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv(), TestDisplays.Side()));
        Assert.True(plan.Targets.Single(t => t.Display.Key == TestDisplays.TvKey).IsMirror);
        Assert.False(plan.Targets.Single(t => t.Display.Key == TestDisplays.SideKey).IsMirror);
        Assert.Contains(plan.Issues, i => i.Code == IssueCodes.MirrorUnavailable);
    }

    [Fact]
    public void ADuplicateIsNeverTheMainDisplay()
    {
        var profile = Duplicate() with
        {
            Displays =
            [
                new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true },
                new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = true, Primary = true, MirrorOf = TestDisplays.MonitorKey },
            ],
        };

        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv()));
        Assert.True(plan.Targets.Single(t => t.Display.Key == TestDisplays.MonitorKey).Primary);
        Assert.False(plan.Targets.Single(t => t.Display.Key == TestDisplays.TvKey).Primary);
    }

    [Fact]
    public void ADisplayTheProfileDoesntMentionKeepsDuplicating()
    {
        var monitorOnly = new Profile
        {
            Displays = [new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true }],
        };

        var plan = ProfilePlanner.Plan(monitorOnly, Duplicated());
        Assert.True(plan.Targets.Single(t => t.Display.Key == TestDisplays.TvKey).IsMirror);
        Assert.True(plan.IsAlreadyApplied);
    }

    [Fact]
    public async Task DemoHardwareDuplicates()
    {
        var demo = new DemoHardware();
        var memory = new Dictionary<string, DisplayMemory>();
        demo.Teach(memory);
        var before = DisplayMemories.Apply(await demo.GetSnapshotAsync(), memory, out _);

        var profile = new Profile
        {
            Displays =
            [
                new ProfileDisplay { Display = DemoHardware.MonitorKey, Enabled = true, Primary = true },
                new ProfileDisplay { Display = DemoHardware.TvKey, Enabled = true, MirrorOf = DemoHardware.MonitorKey },
            ],
        };

        var result = await demo.ApplyAsync(ProfilePlanner.Plan(profile, before));
        Assert.True(result.Changed);

        var after = await demo.GetSnapshotAsync();
        Assert.Single(after.Groups);
        Assert.True(ProfileChecks.IsActive(profile, after));
    }
}
