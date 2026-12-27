using ChromeProfileDock.Core.Models;

namespace ChromeProfileDock.Core.Layout;

public static class DockLayoutCalculator
{
    public const double CollapsedStripThickness = 7.0;
    public const double GripSize = 9;
    public const double SnapDistance = 14;
    // Includes the outer border, padding, item margins and running indicator in DockWindow.
    private const int PanelInset = 8;
    private const int ItemInset = 14;
    private const int HorizontalIconItemInset = 8;
    public const int HorizontalIndicatorHeight = 5;
    public const int UtilityRowWidth = 3 * 24 + PanelInset;
    public const double TopLabelWidth = 72;

    public static int GetEffectiveIconSize(DockSettings settings)
    {
        var size = GetIconPixelSize(settings.IconSize);
        return settings.Edge.IsHorizontal() ? size :
            Math.Min(size, Math.Max(DockSettings.MinSideWidth, settings.SideWidthLimit) - PanelInset - ItemInset);
    }

    public static bool ShowLabels(DockSettings settings) =>
        settings.ShowProfileLabels && (settings.Edge.IsHorizontal() ||
            settings.SideWidthLimit >= GetEffectiveIconSize(settings) + PanelInset + ItemInset + 26);

    public static int GetIconPixelSize(DockIconSize iconSize) =>
        iconSize switch
        {
            DockIconSize.Tiny => 18,
            DockIconSize.Small => 24,
            DockIconSize.Compact => 34,
            DockIconSize.Large => 50,
            _ => 42
        };

    public static DockBounds CalculateBounds(
        ScreenBounds monitorArea,
        DockSettings settings,
        int visibleItemCount,
        bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var safeCount = Math.Max(1, visibleItemCount);
        var iconPx = GetEffectiveIconSize(settings);
        var offsetRatio = Math.Clamp(
            settings.EdgeOffsetRatio,
            DockSettings.MinEdgeOffsetRatio,
            DockSettings.MaxEdgeOffsetRatio);

        if (settings.Edge.IsHorizontal())
        {
            return CalculateHorizontalBounds(monitorArea, settings, safeCount, iconPx, offsetRatio, isExpanded);
        }

        return CalculateSideBounds(monitorArea, settings, safeCount, iconPx, offsetRatio, isExpanded);
    }

    private static DockBounds CalculateHorizontalBounds(
        ScreenBounds monitorArea,
        DockSettings settings,
        int itemCount,
        int iconPx,
        double offsetRatio,
        bool isExpanded)
    {
        var itemSlotWidth = settings.ShowProfileLabels ? TopLabelWidth + 8 : iconPx + HorizontalIconItemInset;
        var utilityWidth = UtilityRowWidth + 9 + GripSize;
        var maxWidth = Math.Min(settings.TopWidthLimit, monitorArea.Width * 0.90);
        var expandedWidth = Math.Min(maxWidth, Math.Max(DockSettings.MinTopWidth, (double)itemCount * itemSlotWidth + utilityWidth));

        var width = isExpanded ? expandedWidth :
            Math.Min(expandedWidth, Math.Clamp(expandedWidth * 0.55, 140, Math.Max(160, monitorArea.Width * 0.45)));
        var height = isExpanded
            ? PanelInset + Math.Max(24, iconPx + 6 + HorizontalIndicatorHeight + (settings.ShowProfileLabels ? 18 : 0))
            : CollapsedStripThickness;
        var left = PositionAlongAxis(monitorArea.Left, monitorArea.Width, width, offsetRatio);
        var top = settings.Edge == DockEdge.Bottom ? monitorArea.Bottom - height : monitorArea.Top;
        return new DockBounds(left, top, width, height);
    }

    private static DockBounds CalculateSideBounds(
        ScreenBounds monitorArea,
        DockSettings settings,
        int itemCount,
        int iconPx,
        double offsetRatio,
        bool isExpanded)
    {
        var itemSlotHeight = iconPx + 6;
        var naturalWidth = iconPx + PanelInset + ItemInset + (ShowLabels(settings) ? 116 : 0);
        var expandedWidth = Math.Min(monitorArea.Width, Math.Min(settings.SideWidthLimit, naturalWidth));
        var utilityHeight = PanelInset + GripSize + 9 + (expandedWidth < UtilityRowWidth ? 72 : 24);
        var maxHeight = monitorArea.Height * 0.90;
        var expandedHeight = Math.Min((double)itemCount * itemSlotHeight + utilityHeight, maxHeight);

        if (settings.Edge == DockEdge.Floating)
        {
            return new DockBounds(
                PositionAlongAxis(monitorArea.Left, monitorArea.Width, expandedWidth, settings.FloatingX),
                PositionAlongAxis(monitorArea.Top, monitorArea.Height, expandedHeight, settings.FloatingY),
                expandedWidth, expandedHeight);
        }

        if (!isExpanded)
        {
            var stripHeight = Math.Min(expandedHeight, Math.Clamp(expandedHeight * 0.55, 100, Math.Max(100, monitorArea.Height * 0.45)));
            var stripTop = PositionAlongAxis(monitorArea.Top, monitorArea.Height, stripHeight, offsetRatio);
            var stripLeft = settings.Edge == DockEdge.Left
                ? monitorArea.Left
                : monitorArea.Right - CollapsedStripThickness;
            return new DockBounds(stripLeft, stripTop, CollapsedStripThickness, stripHeight);
        }

        var top = PositionAlongAxis(monitorArea.Top, monitorArea.Height, expandedHeight, offsetRatio);
        var left = settings.Edge == DockEdge.Left
            ? monitorArea.Left
            : monitorArea.Right - expandedWidth;

        return new DockBounds(left, top, expandedWidth, expandedHeight);
    }

    // Use the original grip offset throughout a drag. Switching orientation must not
    // change the snap threshold and cause a stationary pointer to flip layouts.
    public static void PlaceAtPointer(
        DockSettings placement, ScreenBounds area, int count,
        double pointerX, double pointerY, double grabX, double grabY, bool startedHorizontal)
    {
        var y = pointerY - area.Top - grabY;
        // Measure the original orientation on the target monitor, even during a horizontal preview.
        placement.Edge = startedHorizontal ? DockEdge.Top : DockEdge.Floating;
        var size = CalculateBounds(area, placement, count, true);
        placement.Edge = y <= SnapDistance ? DockEdge.Top :
            y + size.Height >= area.Height - SnapDistance ? DockEdge.Bottom : DockEdge.Floating;
        var sameOrientation = startedHorizontal == placement.Edge.IsHorizontal();
        if (!sameOrientation) size = CalculateBounds(area, placement, count, true);
        var x = pointerX - area.Left - (sameOrientation ? grabX : size.Width / 2);
        var roomX = area.Width - size.Width;
        var roomY = area.Height - size.Height;

        if (placement.Edge.IsHorizontal())
        {
            placement.EdgeOffsetRatio = Fraction(x, roomX);
        }
        else if (x <= SnapDistance || x >= roomX - SnapDistance)
        {
            placement.Edge = x <= SnapDistance ? DockEdge.Left : DockEdge.Right;
            placement.EdgeOffsetRatio = Fraction(y, roomY);
        }
        else
        {
            placement.FloatingX = Fraction(x, roomX);
            placement.FloatingY = Fraction(y, roomY);
        }
    }

    private static double Fraction(double offset, double available) =>
        available > 0 ? Math.Clamp(offset / available, 0, 1) : 0;

    private static double PositionAlongAxis(double start, double totalSpan, double dockSpan, double ratio) =>
        start + Math.Max(0, totalSpan - dockSpan) * Math.Clamp(ratio, 0, 1);
}
