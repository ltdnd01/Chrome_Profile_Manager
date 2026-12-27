using ChromeProfileDock.Core.Layout;
using ChromeProfileDock.Core.Models;
using Xunit;

namespace ChromeProfileDock.Tests.Layout;

public class DockDraggingTests
{
    private static readonly ScreenBounds Area = new(-1920, -100, 1920, 1040);

    [Theory]
    [InlineData(10, 400, DockEdge.Left)]
    [InlineData(1800, 600, DockEdge.Right)]
    [InlineData(570, 14, DockEdge.Top)]
    [InlineData(0, 0, DockEdge.Top)]
    [InlineData(15, 15, DockEdge.Floating)]
    [InlineData(650, 420, DockEdge.Floating)]
    public void Drag_UsesFrameAndMonitorOrigin(double x, double y, DockEdge expected)
    {
        var s = new DockSettings { Edge = DockEdge.Left, AutoHide = true };
        for (var i = 0; i < 3; i++)
        {
            DockLayoutCalculator.PlaceAtPointer(s, Area, 12, Area.Left + x + 40, Area.Top + y + 70, 40, 70, false);
            Assert.Equal(expected, s.Edge);
        }

        var bounds = DockLayoutCalculator.CalculateBounds(Area, s.Clone().Normalize(), 12, true);
        Assert.InRange(bounds.Left, Area.Left, Area.Right - bounds.Width);
        Assert.InRange(bounds.Top, Area.Top, Area.Bottom - bounds.Height);
        if (expected == DockEdge.Top)
        {
            Assert.Equal(Area.Top, bounds.Top);
            Assert.True(bounds.Width > bounds.Height);
        }
        else
        {
            Assert.Equal(Area.Top + y, bounds.Top, 6);
            if (expected == DockEdge.Left) Assert.Equal(Area.Left, bounds.Left);
            if (expected == DockEdge.Right) Assert.Equal(Area.Right, bounds.Right);
            if (expected == DockEdge.Floating) Assert.Equal(Area.Left + x, bounds.Left, 6);
        }
    }

    [Fact]
    public void Drag_FromTopBecomesVerticalAndKeepsSavedFreePositionOnRedock()
    {
        var s = new DockSettings { Edge = DockEdge.Top, AutoHide = true };
        DockLayoutCalculator.PlaceAtPointer(s, Area, 12, -800, 500, 750, 20, true);
        Assert.Equal(DockEdge.Floating, s.Edge);
        var free = DockLayoutCalculator.CalculateBounds(Area, s, 12, false);
        Assert.Equal(-800, free.Left + free.Width / 2, 6);
        Assert.True(free.Height > free.Width);
        DockLayoutCalculator.PlaceAtPointer(s, Area, 12, -800, Area.Top, 750, 20, true);
        Assert.Equal(DockEdge.Top, s.Edge);
        Assert.True(s.AutoHide);
        s.Edge = DockEdge.Floating;
        Assert.Equal(free, DockLayoutCalculator.CalculateBounds(Area, s, 12, true));
    }

    [Fact]
    public void Drag_SnapsBottomAndAdaptsToSmallerMonitorAndMoreProfiles()
    {
        var s = new DockSettings();
        DockLayoutCalculator.PlaceAtPointer(s, Area, 4, -1200, Area.Bottom, 10, 4, false);
        Assert.Equal(DockEdge.Bottom, s.Edge);
        Assert.Equal(0.5, s.FloatingY);
        var small = new ScreenBounds(200, 100, 800, 480);
        var bounds = DockLayoutCalculator.CalculateBounds(small, s, 80, true);
        Assert.Equal(small.Bottom, bounds.Bottom);
        Assert.InRange(bounds.Left, small.Left, small.Right - bounds.Width);
        Assert.True(bounds.Top >= small.Top);
    }

    [Theory]
    [InlineData(false, 14, DockEdge.Bottom)]
    [InlineData(false, 15, DockEdge.Floating)]
    [InlineData(true, 14, DockEdge.Bottom)]
    [InlineData(true, 15, DockEdge.Floating)]
    public void Drag_BottomThresholdUsesOriginalFrameThroughoutPreview(bool horizontal, int gap, DockEdge expected)
    {
        var s = new DockSettings { Edge = horizontal ? DockEdge.Top : DockEdge.Floating };
        var original = DockLayoutCalculator.CalculateBounds(Area, s, 12, true);
        var y = Area.Bottom - original.Height - gap + 8;
        for (var i = 0; i < 3; i++)
        {
            DockLayoutCalculator.PlaceAtPointer(s, Area, 12, -1000, y, 40, 8, horizontal);
            Assert.Equal(expected, s.Edge);
        }
    }

    [Fact]
    public void Drag_FromBottomCanUndockAndMoveToTopWithoutLosingHorizontalOffset()
    {
        var s = new DockSettings { Edge = DockEdge.Bottom };
        DockLayoutCalculator.PlaceAtPointer(s, Area, 12, -800, Area.Bottom - 2, 610, 16, true);
        var bottom = DockLayoutCalculator.CalculateBounds(Area, s, 12, true);
        Assert.Equal(Area.Bottom, bottom.Bottom);
        Assert.Equal(-800, bottom.Left + 610, 6);

        DockLayoutCalculator.PlaceAtPointer(s, Area, 12, -800, 250, 610, 16, true);
        Assert.Equal(DockEdge.Floating, s.Edge);
        DockLayoutCalculator.PlaceAtPointer(s, Area, 12, -800, Area.Top, 610, 16, true);
        Assert.Equal(DockEdge.Top, s.Edge);
        Assert.Equal(bottom.Left, DockLayoutCalculator.CalculateBounds(Area, s, 12, true).Left);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Drag_BottomWinsOverSidesAtCorners(int corner)
    {
        var s = new DockSettings();
        var x = corner == 0 ? Area.Left : Area.Right;
        DockLayoutCalculator.PlaceAtPointer(s, Area, 12, x, Area.Bottom, 10, 6, false);
        Assert.Equal(DockEdge.Bottom, s.Edge);
        Assert.Equal((double)corner, s.EdgeOffsetRatio);
    }

    [Fact]
    public void Drag_AlignsTopAtEitherCornerWithoutExtraMargin()
    {
        var s = new DockSettings();
        DockLayoutCalculator.PlaceAtPointer(s, Area, 15, Area.Left, Area.Top, 10, 6, false);
        Assert.Equal(Area.Left, DockLayoutCalculator.CalculateBounds(Area, s, 15, true).Left);
        DockLayoutCalculator.PlaceAtPointer(s, Area, 15, Area.Right, Area.Top, 10, 6, false);
        Assert.Equal(Area.Right, DockLayoutCalculator.CalculateBounds(Area, s, 15, true).Right);
    }
}
