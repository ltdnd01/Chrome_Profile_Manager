using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Core.Taskbar;
using Xunit;

namespace ChromeProfileDock.Tests.Taskbar;

public class ChromeTaskbarCoordinatorTests
{
    private sealed class FakeTaskbarGateway : ITaskbarGateway
    {
        public HashSet<nint> HiddenOnOsTaskbar { get; } = [];
        public HashSet<nint> AliveWindows { get; } = [];
        public List<nint> HideCalls { get; } = [];
        public List<nint> ShowCalls { get; } = [];
        public bool FailRestore { get; set; }
        public int ReinitializeCount { get; private set; }

        public bool HideWindowFromTaskbar(nint hwnd)
        {
            HideCalls.Add(hwnd);
            HiddenOnOsTaskbar.Add(hwnd);
            return true;
        }

        public bool ShowWindowOnTaskbar(nint hwnd)
        {
            ShowCalls.Add(hwnd);
            if (FailRestore) return false;
            HiddenOnOsTaskbar.Remove(hwnd);
            return true;
        }

        public bool IsValidWindow(nint hwnd) => AliveWindows.Contains(hwnd);

        public void Reinitialize()
        {
            ReinitializeCount++;
            // Simulate Explorer restart resetting all taskbar buttons back to visible.
            HiddenOnOsTaskbar.Clear();
        }
    }

    private static ChromeProfileInfo CreateProfile(string id, string name) =>
        new(id, name, null, ChromeProfileInfo.DefaultAccentArgb, null, null, 0);

    [Fact]
    public void Synchronize_HidesBrowserWindowsSkipsPwasAndKeepsHiddenProfilesVisibleWhileRunning()
    {
        var gateway = new FakeTaskbarGateway();
        gateway.AliveWindows.UnionWith([10, 20, 30]);
        var coordinator = new ChromeTaskbarCoordinator(gateway);

        var profiles = new[]
        {
            CreateProfile("Default", "Main"),
            CreateProfile("Profile 3", "Dũng (01)"),
            CreateProfile("Profile 9", "Archived")
        };

        var windows = new[]
        {
            new ChromeWindowMetadata(10, "Work - Chrome", "Chrome.UserData.Profile3", null, null, null, IsForeground: true),
            new ChromeWindowMetadata(20, "ChatGPT", "Chrome._crx_chatgpt.UserData.Default", null, null, null),
            new ChromeWindowMetadata(30, "Old Tab - Chrome", "Chrome.UserData.Profile9", null, null, null)
        };

        // Even though Profile 9 and Profile 12 are marked hidden in settings, Profile 9 has a live window
        // so it MUST still appear on the dock so the user never loses access to a hidden taskbar window.
        var settings = new DockSettings
        {
            HideFromTaskbar = true,
            ExcludePwaApps = true,
            HiddenProfileIds = ["Profile 9"]
        };

        var snapshots = coordinator.Synchronize(profiles, windows, settings);

        Assert.Contains((nint)10, gateway.HiddenOnOsTaskbar);
        Assert.DoesNotContain((nint)20, gateway.HiddenOnOsTaskbar);
        Assert.Contains((nint)30, gateway.HiddenOnOsTaskbar);

        Assert.Equal(3, snapshots.Count);
        Assert.Single(snapshots.First(s => s.Profile.ProfileId == "Profile 3").Windows);
        Assert.Single(snapshots.First(s => s.Profile.ProfileId == "Profile 9").Windows);
        Assert.Empty(snapshots.First(s => s.Profile.ProfileId == "Default").Windows);
    }

    [Fact]
    public void Synchronize_RestoresWindowsWhenTaskbarHidingPausedOrPwaExclusionToggledAndRestoreAllCleansUp()
    {
        var gateway = new FakeTaskbarGateway();
        gateway.AliveWindows.UnionWith([10, 20]);
        var coordinator = new ChromeTaskbarCoordinator(gateway);
        var profiles = new[] { CreateProfile("Default", "Main") };
        var windows = new[]
        {
            new ChromeWindowMetadata(10, "Tab 1 - Chrome", "Chrome", null, null, null),
            new ChromeWindowMetadata(20, "ChatGPT", "Chrome._crx_abc.UserData.Default", null, null, null)
        };

        // Initially hide everything including PWAs.
        coordinator.Synchronize(profiles, windows, new DockSettings { HideFromTaskbar = true, ExcludePwaApps = false });
        Assert.Equal(2, gateway.HiddenOnOsTaskbar.Count);

        // Turning ExcludePwaApps ON immediately restores the PWA window onto the taskbar.
        coordinator.Synchronize(profiles, windows, new DockSettings { HideFromTaskbar = true, ExcludePwaApps = true });
        Assert.Contains((nint)10, gateway.HiddenOnOsTaskbar);
        Assert.DoesNotContain((nint)20, gateway.HiddenOnOsTaskbar);

        // Pausing HideFromTaskbar restores all remaining windows.
        coordinator.Synchronize(profiles, windows, new DockSettings { HideFromTaskbar = false, ExcludePwaApps = true });
        Assert.Empty(gateway.HiddenOnOsTaskbar);
        Assert.Empty(coordinator.HiddenWindowHandles);
    }

    [Fact]
    public void OnTaskbarRecreated_ReinitializesComAndReHidesManagedWindowsOnNextSync()
    {
        var gateway = new FakeTaskbarGateway();
        gateway.AliveWindows.Add(10);
        var coordinator = new ChromeTaskbarCoordinator(gateway);
        var profiles = new[] { CreateProfile("Default", "Main") };
        var windows = new[] { new ChromeWindowMetadata(10, "Tab - Chrome", "Chrome", null, null, null) };
        var settings = new DockSettings { HideFromTaskbar = true };

        for (var i = 0; i < 5; i++)
        {
            coordinator.Synchronize(profiles, windows, settings);
        }

        var hideCallsBeforeRestart = gateway.HideCalls.Count;
        coordinator.OnTaskbarRecreated();
        Assert.Equal(1, gateway.ReinitializeCount);
        Assert.Empty(gateway.HiddenOnOsTaskbar);

        coordinator.Synchronize(profiles, windows, settings);
        Assert.True(gateway.HideCalls.Count > hideCallsBeforeRestart);
        Assert.Contains((nint)10, gateway.HiddenOnOsTaskbar);

        coordinator.RestoreAll();
        Assert.Empty(gateway.HiddenOnOsTaskbar);
    }

    [Fact]
    public void DecidePrimaryClick_LaunchesMinimizesOrCyclesAcrossMultipleProfileWindows()
    {
        Assert.Equal(
            new WindowClickDecision(WindowActionKind.LaunchProfile, 0),
            ChromeTaskbarCoordinator.DecidePrimaryClick([]));

        var singleActive = new[] { new ChromeWindowEntry(11, "Default", "A", IsMinimized: false, IsForeground: true) };
        Assert.Equal(
            new WindowClickDecision(WindowActionKind.MinimizeWindow, 11),
            ChromeTaskbarCoordinator.DecidePrimaryClick(singleActive));

        var singleInactive = new[] { new ChromeWindowEntry(11, "Default", "A", IsMinimized: true, IsForeground: false) };
        Assert.Equal(
            new WindowClickDecision(WindowActionKind.ActivateWindow, 11),
            ChromeTaskbarCoordinator.DecidePrimaryClick(singleInactive));

        var multiWindows = new[]
        {
            new ChromeWindowEntry(11, "Default", "Window 1", IsMinimized: false, IsForeground: true),
            new ChromeWindowEntry(22, "Default", "Window 2", IsMinimized: false, IsForeground: false)
        };
        Assert.Equal(
            new WindowClickDecision(WindowActionKind.ActivateWindow, 22),
            ChromeTaskbarCoordinator.DecidePrimaryClick(multiWindows));
    }

    [Fact]
    public void Synchronize_PreservesStableWindowOrderWhenEnumWindowsZOrderChangesSoThreeWindowsCycleCompletely()
    {
        var gateway = new FakeTaskbarGateway();
        gateway.AliveWindows.UnionWith([101, 202, 303]);
        var coordinator = new ChromeTaskbarCoordinator(gateway);
        var profiles = new[] { CreateProfile("Default", "Main") };
        var settings = new DockSettings { HideFromTaskbar = true };

        // Scan 1: Z-order is [101 (foreground), 202, 303]
        var snap1 = coordinator.Synchronize(profiles,
        [
            new ChromeWindowMetadata(101, "Win A", "Chrome", null, null, null, IsForeground: true),
            new ChromeWindowMetadata(202, "Win B", "Chrome", null, null, null),
            new ChromeWindowMetadata(303, "Win C", "Chrome", null, null, null)
        ], settings);

        var click1 = ChromeTaskbarCoordinator.DecidePrimaryClick(snap1[0].Windows);
        Assert.Equal((nint)202, click1.TargetHandle);

        // Scan 2: After activating 202, Win32 EnumWindows returns Z-order [202 (foreground), 101, 303].
        // Coordinator MUST preserve stable window ordering so the next click advances to 303 instead of ping-ponging back to 101!
        var snap2 = coordinator.Synchronize(profiles,
        [
            new ChromeWindowMetadata(202, "Win B", "Chrome", null, null, null, IsForeground: true),
            new ChromeWindowMetadata(101, "Win A", "Chrome", null, null, null),
            new ChromeWindowMetadata(303, "Win C", "Chrome", null, null, null)
        ], settings);

        var click2 = ChromeTaskbarCoordinator.DecidePrimaryClick(snap2[0].Windows);
        Assert.Equal((nint)303, click2.TargetHandle);
    }

    [Fact]
    public void Synchronize_RejectsUncIconPathInDynamicProfileAndPeriodicallyReconfirmsTaskbarHide()
    {
        var gateway = new FakeTaskbarGateway();
        gateway.AliveWindows.Add(500);
        var coordinator = new ChromeTaskbarCoordinator(gateway);
        var settings = new DockSettings { HideFromTaskbar = true };

        var uncWindow = new[]
        {
            new ChromeWindowMetadata(
                Handle: 500,
                Title: "Brand New Profile - Google Chrome",
                AppUserModelId: "Chrome.UserData.Profile77",
                RelaunchCommand: null,
                RelaunchIconResource: @"\\192.0.2.99\share\Google Profile.ico,0",
                RelaunchDisplayName: "Profile 77 - Chrome")
        };

        DockProfileSnapshot? latest = null;
        for (var cycle = 0; cycle < 10; cycle++)
        {
            latest = coordinator.Synchronize([], uncWindow, settings).Single();
        }

        Assert.NotNull(latest);
        Assert.Null(latest!.Profile.IconPath);
        // Should re-confirm DeleteTab periodically beyond the initial 3 passes (e.g. if fullscreen or download progress re-added tab).
        Assert.True(gateway.HideCalls.Count >= 4);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Synchronize_RetriesFailedRestoreAfterPauseOrExclusion(bool excludePwa)
    {
        var gateway = new FakeTaskbarGateway { FailRestore = true };
        gateway.AliveWindows.Add(42);
        var coordinator = new ChromeTaskbarCoordinator(gateway);
        var windows = new[] { new ChromeWindowMetadata(42, "App", "Chrome._crx_app.UserData.Default", null, null, null) };
        var settings = new DockSettings { ExcludePwaApps = false };
        coordinator.Synchronize([], windows, settings);
        settings.HideFromTaskbar = excludePwa;
        settings.ExcludePwaApps = excludePwa;
        coordinator.Synchronize([], windows, settings);
        Assert.Single(coordinator.HiddenWindowHandles);

        gateway.FailRestore = false;
        coordinator.Synchronize([], windows, settings);
        Assert.Empty(coordinator.HiddenWindowHandles);
        Assert.Empty(gateway.HiddenOnOsTaskbar);
    }

    [Fact]
    public void Synchronize_OrdersSnapshotsAccordingToProfileOrderSetting()
    {
        var gateway = new FakeTaskbarGateway();
        var coordinator = new ChromeTaskbarCoordinator(gateway);
        var profiles = new[]
        {
            CreateProfile("Default", "Main"),
            CreateProfile("Profile 1", "Work"),
            CreateProfile("Profile 2", "Design"),
            CreateProfile("Profile 3", "Personal")
        };

        var settings = new DockSettings
        {
            ProfileOrder = ["Profile 3", "Profile 1"]
        };

        var snapshots = coordinator.Synchronize(profiles, [], settings);

        Assert.Equal(
            ["Profile 3", "Profile 1", "Default", "Profile 2"],
            snapshots.Select(s => s.Profile.ProfileId).ToArray());
    }
}
