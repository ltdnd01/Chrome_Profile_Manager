using ChromeProfileDock.Core.Layout;
using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Core.Settings;
using Xunit;

namespace ChromeProfileDock.Tests.Layout;

public class DockLayoutAndSettingsTests
{
    private static readonly ScreenBounds PrimaryMonitor = new(0, 0, 1920, 1040);
    private static readonly ScreenBounds LeftSecondaryMonitor = new(-1920, 0, 1920, 1080);

    [Fact]
    public void CalculateBounds_TopEdge_PlacesHorizontalDockFlushWithTopCenter()
    {
        var settings = new DockSettings
        {
            Edge = DockEdge.Top,
            IconSize = DockIconSize.Medium,
            ShowProfileLabels = false,
            EdgeOffsetRatio = 0.5
        };

        var bounds = DockLayoutCalculator.CalculateBounds(PrimaryMonitor, settings, visibleItemCount: 8, isExpanded: true);

        Assert.Equal(PrimaryMonitor.Top, bounds.Top, precision: 1);
        Assert.True(bounds.Width > bounds.Height);
        Assert.InRange(bounds.Left + (bounds.Width / 2.0), 955, 965);
    }

    [Fact]
    public void CalculateBounds_LeftAndRightEdges_PlaceVerticalDockOnCorrectMonitorSides()
    {
        var leftSettings = new DockSettings { Edge = DockEdge.Left, EdgeOffsetRatio = 0.5 };
        var rightSettings = new DockSettings { Edge = DockEdge.Right, EdgeOffsetRatio = 0.5 };

        var leftBounds = DockLayoutCalculator.CalculateBounds(LeftSecondaryMonitor, leftSettings, visibleItemCount: 6, isExpanded: true);
        var rightBounds = DockLayoutCalculator.CalculateBounds(PrimaryMonitor, rightSettings, visibleItemCount: 6, isExpanded: true);

        Assert.Equal(LeftSecondaryMonitor.Left, leftBounds.Left, precision: 1);
        Assert.True(leftBounds.Height > leftBounds.Width);

        Assert.Equal(PrimaryMonitor.Right, rightBounds.Right, precision: 1);
        Assert.True(rightBounds.Height > rightBounds.Width);
    }

    [Fact]
    public void CalculateBounds_CollapsedAutoHide_ReturnsThinTriggerStripFlushWithChosenEdge()
    {
        var rightSettings = new DockSettings { Edge = DockEdge.Right, AutoHide = true };
        var topSettings = new DockSettings { Edge = DockEdge.Top, AutoHide = true };
        var leftSettings = new DockSettings { Edge = DockEdge.Left, AutoHide = true };

        var rightCollapsed = DockLayoutCalculator.CalculateBounds(PrimaryMonitor, rightSettings, visibleItemCount: 10, isExpanded: false);
        var rightExpanded = DockLayoutCalculator.CalculateBounds(PrimaryMonitor, rightSettings, visibleItemCount: 10, isExpanded: true);
        var topCollapsed = DockLayoutCalculator.CalculateBounds(PrimaryMonitor, topSettings, visibleItemCount: 10, isExpanded: false);
        var leftCollapsed = DockLayoutCalculator.CalculateBounds(LeftSecondaryMonitor, leftSettings, visibleItemCount: 10, isExpanded: false);

        Assert.True(rightCollapsed.Width <= 10);
        Assert.True(rightExpanded.Width > rightCollapsed.Width);
        Assert.Equal(PrimaryMonitor.Right, rightCollapsed.Right, precision: 1);

        Assert.True(topCollapsed.Height <= 10);
        Assert.Equal(PrimaryMonitor.Top, topCollapsed.Top, precision: 1);

        Assert.True(leftCollapsed.Width <= 10);
        Assert.Equal(LeftSecondaryMonitor.Left, leftCollapsed.Left, precision: 1);
    }

    [Fact]
    public void JsonDockSettingsStore_RecoversGracefullyFromCorruptJsonAndClampsOutOfRangeValues()
    {
        var scratchDir = Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "..",
            ".important", "scratch-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratchDir);
        var filePath = Path.Combine(scratchDir, "settings.json");

        try
        {
            File.WriteAllText(filePath, "{ broken json");
            var store = new JsonDockSettingsStore(filePath);
            var fallback = store.Load();
            Assert.Equal(DockEdge.Right, fallback.Edge);

            store.Save(new DockSettings
            {
                HoverExpandDelayMs = -999,
                AutoCollapseDelayMs = 999_999,
                EdgeOffsetRatio = 5.0
            });

            var clamped = store.Load();
            Assert.Equal(DockSettings.MinHoverDelayMs, clamped.HoverExpandDelayMs);
            Assert.Equal(DockSettings.MaxCollapseDelayMs, clamped.AutoCollapseDelayMs);
            Assert.Equal(DockSettings.MaxEdgeOffsetRatio, clamped.EdgeOffsetRatio, precision: 2);
        }
        finally
        {
            if (Directory.Exists(scratchDir))
            {
                Directory.Delete(scratchDir, recursive: true);
            }
        }
    }

    [Fact]
    public void CalculateBounds_ClampsExcessiveItemCountWithinMonitorBounds()
    {
        var settings = new DockSettings { Edge = DockEdge.Right, ShowProfileLabels = true };

        var bounds = DockLayoutCalculator.CalculateBounds(PrimaryMonitor, settings, visibleItemCount: 40, isExpanded: true);

        Assert.True(bounds.Height <= PrimaryMonitor.Height * 0.92);
        Assert.True(bounds.Top >= PrimaryMonitor.Top);
        Assert.True(bounds.Bottom <= PrimaryMonitor.Bottom);
    }

    [Theory]
    [InlineData(DockEdge.Top)]
    [InlineData(DockEdge.Bottom)]
    public void JsonDockSettingsStore_RoundTripsAllSettingsInsideWorkspaceScratchDirectory(DockEdge edge)
    {
        var scratchDir = Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "..",
            ".important", "scratch-tests", Guid.NewGuid().ToString("N"));
        var filePath = Path.Combine(scratchDir, "settings.json");

        try
        {
            var store = new JsonDockSettingsStore(filePath);
            var saved = new DockSettings
            {
                Edge = edge,
                MonitorDeviceName = @"\\.\DISPLAY2",
                AutoHide = false,
                HoverExpandDelayMs = 180,
                AutoCollapseDelayMs = 500,
                IconSize = DockIconSize.Tiny,
                BackgroundTransparency = 77,
                BackgroundColor = "#ab12fF",
                SideWidthLimit = 98,
                TopWidthLimit = 630,
                ShowProfileLabels = false,
                HideFromTaskbar = true,
                ExcludePwaApps = true,
                EdgeOffsetRatio = 0.35,
                FloatingX = 0.7,
                FloatingY = 0.23,
                HiddenProfileIds = ["Profile 99"],
                ProfileOrder = ["Profile 2", "Default", "profile 2", "  Profile 5 "]
            };

            store.Save(saved);
            var loaded = store.Load();

            Assert.Equal(edge, loaded.Edge);
            Assert.Equal(@"\\.\DISPLAY2", loaded.MonitorDeviceName);
            Assert.False(loaded.AutoHide);
            Assert.Equal(180, loaded.HoverExpandDelayMs);
            Assert.Equal(500, loaded.AutoCollapseDelayMs);
            Assert.Equal(DockIconSize.Tiny, loaded.IconSize);
            Assert.Equal(77, loaded.BackgroundTransparency);
            Assert.Equal("#AB12FF", loaded.BackgroundColor);
            Assert.Equal(98, loaded.SideWidthLimit);
            Assert.Equal(630, loaded.TopWidthLimit);
            Assert.False(loaded.ShowProfileLabels);
            Assert.Equal(0.35, loaded.EdgeOffsetRatio, precision: 2);
            Assert.Equal(0.7, loaded.FloatingX);
            Assert.Equal(0.23, loaded.FloatingY);
            Assert.Single(loaded.HiddenProfileIds, "Profile 99");
            Assert.Equal(["Profile 2", "Default", "Profile 5"], loaded.ProfileOrder);
        }
        finally
        {
            if (Directory.Exists(scratchDir))
            {
                Directory.Delete(scratchDir, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData(DockEdge.Left, 96)]
    [InlineData(DockEdge.Right, 96)]
    [InlineData(DockEdge.Top, 320)]
    [InlineData(DockEdge.Bottom, 320)]
    public void WidthLimits_ApplyToExpandedAndCollapsedLayouts(DockEdge edge, int limit)
    {
        var s = new DockSettings { Edge = edge, SideWidthLimit = 96, TopWidthLimit = 320 };
        var expanded = DockLayoutCalculator.CalculateBounds(LeftSecondaryMonitor, s, 15, true);
        Assert.Equal(limit, expanded.Width);
        Assert.True(DockLayoutCalculator.CalculateBounds(LeftSecondaryMonitor, s, 15, false).Width <= limit);

        s.IconSize = DockIconSize.Compact;
        var compact = DockLayoutCalculator.CalculateBounds(LeftSecondaryMonitor, s, 15, true);
        s.IconSize = DockIconSize.Tiny;
        var tiny = DockLayoutCalculator.CalculateBounds(LeftSecondaryMonitor, s, 15, true);
        Assert.True(tiny.Height < expanded.Height && expanded.Height < compact.Height);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Bottom_MirrorsTopAboveTaskbar(bool expanded, bool labels)
    {
        var s = new DockSettings
        {
            Edge = DockEdge.Top, ShowProfileLabels = labels, EdgeOffsetRatio = 0.3,
            SideWidthLimit = 48, IconSize = DockIconSize.Large
        };
        var top = DockLayoutCalculator.CalculateBounds(PrimaryMonitor, s, 8, expanded);
        s.Edge = DockEdge.Bottom;
        var bottom = DockLayoutCalculator.CalculateBounds(PrimaryMonitor, s, 8, expanded);
        Assert.Equal(top with { Top = PrimaryMonitor.Bottom - top.Height }, bottom);
        Assert.Equal(labels, DockLayoutCalculator.ShowLabels(s));
        Assert.Equal(50, DockLayoutCalculator.GetEffectiveIconSize(s));
        if (!expanded) Assert.Equal(DockLayoutCalculator.CollapsedStripThickness, bottom.Height);
    }

    [Fact]
    public void MinimumWidth_KeepsLargeIconsAndUtilityControlsInsideDock()
    {
        var s = new DockSettings { SideWidthLimit = 48, IconSize = DockIconSize.Large };
        var bounds = DockLayoutCalculator.CalculateBounds(PrimaryMonitor, s, 1, true);
        Assert.False(DockLayoutCalculator.ShowLabels(s));
        Assert.Equal(48, bounds.Width);
        Assert.True(DockLayoutCalculator.GetEffectiveIconSize(s) + 22 <= bounds.Width);
        Assert.True(bounds.Height >= 3 * 24 + DockLayoutCalculator.GetEffectiveIconSize(s));
    }

    [Theory]
    [InlineData(null, -20, 0)]
    [InlineData("invalid", 246, 100)]
    [InlineData("#FF00ZZ", 50, 50)]
    public void Appearance_NormalizesInvalidColorsAndRanges(string? color, int transparency, int expected)
    {
        var s = new DockSettings
        {
            BackgroundColor = color!, BackgroundTransparency = transparency,
            SideWidthLimit = -50, TopWidthLimit = int.MaxValue
        }.Clone().Normalize();
        Assert.Equal(DockSettings.DefaultBackground, s.BackgroundColor);
        Assert.Equal(expected, s.BackgroundTransparency);
        Assert.Equal(DockSettings.MinSideWidth, s.SideWidthLimit);
        Assert.Equal(DockSettings.MaxTopWidth, s.TopWidthLimit);
    }

    [Fact]
    public void ResolveUnifiedSettingsFilePath_AnchorsAtWorkspaceRootAcrossSourceCodeAndPublishLayouts()
    {
        var scratchRoot = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "..",
            ".important", "scratch-tests", Guid.NewGuid().ToString("N")));

        try
        {
            var repoRoot = Path.Combine(scratchRoot, "repo");
            var sourceCodeDir = Path.Combine(repoRoot, "Source_Code");
            var binDir = Path.Combine(sourceCodeDir, "src", "ChromeProfileDock", "bin", "Release", "net8.0-windows");
            var sourcePublishDir = Path.Combine(sourceCodeDir, "publish");
            var rootPublishDir = Path.Combine(repoRoot, "publish");
            // Nest deeper than the 8-level repo search window so the real workspace root is not matched.
            var portableDir = Path.Combine(scratchRoot, "d1", "d2", "d3", "d4", "d5", "d6", "d7", "d8", "portable");

            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(sourcePublishDir);
            Directory.CreateDirectory(rootPublishDir);
            Directory.CreateDirectory(portableDir);
            File.WriteAllText(Path.Combine(repoRoot, "start.bat"), "@echo off");
            File.WriteAllText(Path.Combine(sourceCodeDir, "ChromeProfileDock.sln"), string.Empty);

            var expectedRepoSettings = Path.Combine(repoRoot, "data", "settings.json");
            Assert.Equal(expectedRepoSettings, JsonDockSettingsStore.ResolveUnifiedSettingsFilePath(binDir));
            Assert.Equal(expectedRepoSettings, JsonDockSettingsStore.ResolveUnifiedSettingsFilePath(sourcePublishDir));
            Assert.Equal(expectedRepoSettings, JsonDockSettingsStore.ResolveUnifiedSettingsFilePath(rootPublishDir));

            var expectedPortableSettings = Path.Combine(portableDir, "data", "settings.json");
            Assert.Equal(expectedPortableSettings, JsonDockSettingsStore.ResolveUnifiedSettingsFilePath(portableDir));
        }
        finally
        {
            if (Directory.Exists(scratchRoot))
            {
                Directory.Delete(scratchRoot, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData(DockEdge.Top, DockIconSize.Tiny, false, 37)]
    [InlineData(DockEdge.Top, DockIconSize.Tiny, true, 55)]
    [InlineData(DockEdge.Top, DockIconSize.Small, false, 43)]
    [InlineData(DockEdge.Bottom, DockIconSize.Small, true, 61)]
    [InlineData(DockEdge.Bottom, DockIconSize.Large, true, 87)]
    public void HorizontalDock_ReservesHeightForBottomRunningIndicator(
        DockEdge edge,
        DockIconSize iconSize,
        bool showLabels,
        double expectedHeight)
    {
        var settings = new DockSettings
        {
            Edge = edge,
            IconSize = iconSize,
            ShowProfileLabels = showLabels
        };

        var bounds = DockLayoutCalculator.CalculateBounds(PrimaryMonitor, settings, visibleItemCount: 6, isExpanded: true);

        Assert.Equal(expectedHeight, bounds.Height, precision: 1);
    }
}
