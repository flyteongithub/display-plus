using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.Core.Tests;

public class PlannerTests
{
    private static Profile TvOnly() => new()
    {
        Name = "TV",
        Displays =
        [
            new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = false },
            new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = true, Primary = true, Mode = new DisplayMode(3840, 2160, 60), Position = PixelPoint.Origin },
        ],
    };

    private static Profile MonitorOnly() => new()
    {
        Name = "Monitor",
        Displays =
        [
            new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true, Mode = new DisplayMode(2560, 1440, 360) },
            new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = false },
        ],
    };

    [Fact]
    public void SwitchesFromMonitorToTv()
    {
        var plan = ProfilePlanner.Plan(TvOnly(), TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv()));

        Assert.True(plan.CanApply);
        Assert.True(plan.ChangesTopology);
        var monitor = plan.Targets.Single(t => t.Display.Key == TestDisplays.MonitorKey);
        var tv = plan.Targets.Single(t => t.Display.Key == TestDisplays.TvKey);
        Assert.True(monitor.TurnsOff);
        Assert.True(tv.TurnsOn);
        Assert.True(tv.Primary);
        Assert.Equal(PixelPoint.Origin, tv.Position);
    }

    [Fact]
    public void AlreadyAppliedIsANoOp()
    {
        var plan = ProfilePlanner.Plan(MonitorOnly(), TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv()));
        Assert.True(plan.IsAlreadyApplied);
        Assert.True(ProfileChecks.IsActive(MonitorOnly(), TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv())));
        Assert.False(ProfileChecks.IsActive(TvOnly(), TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv())));
    }

    [Fact]
    public void RefusesWhenNoneOfTheDisplaysAreConnected()
    {
        var plan = ProfilePlanner.Plan(TvOnly(), TestDisplays.Snapshot(TestDisplays.Monitor()));
        Assert.False(plan.CanApply);
        Assert.Contains(plan.Issues, i => i.Code == IssueCodes.NoDisplays);
        Assert.Contains(plan.Issues, i => i.Code == IssueCodes.DisplayMissing);
    }

    [Fact]
    public void RefusesToTurnEverythingOff()
    {
        var profile = new Profile
        {
            Displays = [new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = false }],
        };
        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(TestDisplays.Monitor()));
        Assert.False(plan.CanApply);
        Assert.Equal(IssueCodes.NoDisplays, plan.Issues.Single().Code);
    }

    [Fact]
    public void BothOnPutsTheTvNextToTheMonitor()
    {
        var profile = new Profile
        {
            Displays =
            [
                new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true },
                new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = true },
            ],
        };

        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv()));
        var tv = plan.Targets.Single(t => t.Display.Key == TestDisplays.TvKey);
        Assert.Equal(new PixelPoint(2560, 0), tv.Position);
        Assert.Equal(new DisplayMode(3840, 2160, 60), tv.Mode);
        Assert.True(LayoutMath.IsValid(plan.Enabled.Select(t => new PixelRect(t.Position.X, t.Position.Y, t.Mode!.Value.Width, t.Mode.Value.Height)).ToList()));
    }

    [Fact]
    public void MainDisplayEndsUpAtZero()
    {
        var profile = new Profile
        {
            Displays =
            [
                new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Position = new PixelPoint(0, 0) },
                new ProfileDisplay { Display = TestDisplays.TvKey, Enabled = true, Primary = true, Position = new PixelPoint(2560, 0) },
            ],
        };

        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv(active: true)));
        var tv = plan.Targets.Single(t => t.Display.Key == TestDisplays.TvKey);
        var monitor = plan.Targets.Single(t => t.Display.Key == TestDisplays.MonitorKey);
        Assert.Equal(PixelPoint.Origin, tv.Position);
        Assert.Equal(new PixelPoint(-2560, 0), monitor.Position);
        Assert.False(monitor.Primary);
    }

    [Fact]
    public void MissingMainDisplayHandsOverToAnother()
    {
        var profile = new Profile
        {
            Displays =
            [
                new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true },
                new ProfileDisplay { Display = TestDisplays.SideKey, Enabled = true, Primary = true },
            ],
        };

        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(TestDisplays.Monitor()));
        Assert.True(plan.CanApply);
        Assert.True(plan.Targets.Single().Primary);
        Assert.Contains(plan.Issues, i => i.Code == IssueCodes.PrimaryMoved);
    }

    [Fact]
    public void DisplaysTheProfileDoesntKnowAreLeftAlone()
    {
        var plan = ProfilePlanner.Plan(MonitorOnly(), TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv(), TestDisplays.Side()));
        var side = plan.Targets.Single(t => t.Display.Key == TestDisplays.SideKey);
        Assert.True(side.Enabled);
        Assert.False(side.ChangesAnything(side.Display));
    }

    [Fact]
    public void UnsupportedModeIsAdjustedNotRefused()
    {
        var profile = MonitorOnly() with
        {
            Displays =
            [
                new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true, Mode = new DisplayMode(2560, 1440, 165) },
            ],
        };

        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(TestDisplays.Monitor()));
        Assert.True(plan.CanApply);
        Assert.Equal(144, plan.Targets.Single().Mode!.Value.RefreshHz);
        Assert.Contains(plan.Issues, i => i.Code == IssueCodes.ModeAdjusted);
    }

    [Fact]
    public void HdrOnADisplayWithoutItIsAWarning()
    {
        var side = TestDisplays.Side() with { Hdr = new HdrInfo(false, false) };
        var profile = new Profile
        {
            Displays = [new ProfileDisplay { Display = TestDisplays.SideKey, Enabled = true, Hdr = true }],
        };

        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(side));
        Assert.True(plan.CanApply);
        Assert.Null(plan.Targets.Single().Hdr);
        Assert.Contains(plan.Issues, i => i.Code == IssueCodes.HdrUnsupported);
    }

    [Fact]
    public void ScaleIsSnappedToWhatTheDisplayAllows()
    {
        var profile = new Profile
        {
            Displays = [new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, ScalePercent = 300 }],
        };

        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(TestDisplays.Monitor()));
        Assert.Equal(175, plan.Targets.Single().ScalePercent);
    }

    [Fact]
    public void SidewaysDisplayUsesItsRotatedSizeForLayout()
    {
        var profile = new Profile
        {
            Displays =
            [
                new ProfileDisplay { Display = TestDisplays.MonitorKey, Enabled = true, Primary = true, Position = PixelPoint.Origin },
                new ProfileDisplay { Display = TestDisplays.SideKey, Enabled = true, Rotation = Rotation.Rotate90, Position = new PixelPoint(-1920, 0) },
            ],
        };

        var plan = ProfilePlanner.Plan(profile, TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Side()));
        var side = plan.Targets.Single(t => t.Display.Key == TestDisplays.SideKey);

        // Portrait it's 1080 wide, so it slides right to touch the monitor.
        Assert.Equal(new PixelPoint(-1080, 0), side.Position);
    }

    [Fact]
    public void CaptureThenPlanChangesNothing()
    {
        var snapshot = TestDisplays.Snapshot(TestDisplays.Monitor(), TestDisplays.Tv(active: true), TestDisplays.Side());
        var profile = ProfileFactory.Capture(snapshot, "Now");
        var plan = ProfilePlanner.Plan(profile, snapshot);
        Assert.True(plan.IsAlreadyApplied);
        Assert.Empty(plan.Issues);
    }
}
