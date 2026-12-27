using ChromeProfileDock.Core.Profiles;

namespace ChromeProfileDock.Core.Models;

public enum DockEdge
{
    Top,
    Left,
    Right,
    Floating,
    Bottom
}

public static class DockEdgeExtensions
{
    public static bool IsHorizontal(this DockEdge edge) => edge is DockEdge.Top or DockEdge.Bottom;
}

public enum DockIconSize
{
    Compact,
    Medium,
    Large,
    Tiny,
    Small
}

public sealed class DockSettings
{
    public const int MinSideWidth = 48;
    public const int MaxSideWidth = 200;
    public const int MinTopWidth = 192;
    public const int MaxTopWidth = 2400;
    public const string DefaultBackground = "#171A20";
    public const int MinHoverDelayMs = 0;
    public const int MaxHoverDelayMs = 1500;
    public const int MinCollapseDelayMs = 100;
    public const int MaxCollapseDelayMs = 5000;
    public const double MinEdgeOffsetRatio = 0;
    public const double MaxEdgeOffsetRatio = 1;

    public DockEdge Edge { get; set; } = DockEdge.Right;
    public string? MonitorDeviceName { get; set; }
    public bool AutoHide { get; set; } = true;
    public int HoverExpandDelayMs { get; set; } = 100;
    public int AutoCollapseDelayMs { get; set; } = 350;
    public DockIconSize IconSize { get; set; } = DockIconSize.Small;
    public int SideWidthLimit { get; set; } = 112;
    public int TopWidthLimit { get; set; } = 960;
    public string BackgroundColor { get; set; } = DefaultBackground;
    public int BackgroundTransparency { get; set; } = 5;
    public bool ShowProfileLabels { get; set; } = true;
    public bool HideFromTaskbar { get; set; } = true;
    public bool ExcludePwaApps { get; set; } = true;
    public bool ShowOnlyRunningProfiles { get; set; } = false;
    public double FloatingX { get; set; } = 0.5;
    public double FloatingY { get; set; } = 0.5;
    public double EdgeOffsetRatio { get; set; } = 0.5;
    public List<string> HiddenProfileIds { get; set; } = [];
    public List<string> ProfileOrder { get; set; } = [];

    public DockSettings Clone() =>
        new()
        {
            Edge = Edge,
            MonitorDeviceName = MonitorDeviceName,
            AutoHide = AutoHide,
            HoverExpandDelayMs = HoverExpandDelayMs,
            AutoCollapseDelayMs = AutoCollapseDelayMs,
            IconSize = IconSize,
            SideWidthLimit = SideWidthLimit,
            TopWidthLimit = TopWidthLimit,
            BackgroundColor = BackgroundColor,
            BackgroundTransparency = BackgroundTransparency,
            ShowProfileLabels = ShowProfileLabels,
            HideFromTaskbar = HideFromTaskbar,
            ExcludePwaApps = ExcludePwaApps,
            ShowOnlyRunningProfiles = ShowOnlyRunningProfiles,
            FloatingX = FloatingX,
            FloatingY = FloatingY,
            EdgeOffsetRatio = EdgeOffsetRatio,
            HiddenProfileIds = HiddenProfileIds is null ? [] : [.. HiddenProfileIds],
            ProfileOrder = ProfileOrder is null ? [] : [.. ProfileOrder]
        };

    public DockSettings Normalize()
    {
        if (!Enum.IsDefined(IconSize)) IconSize = DockIconSize.Small;
        if (!Enum.IsDefined(Edge)) Edge = DockEdge.Right;
        SideWidthLimit = Math.Clamp(SideWidthLimit, MinSideWidth, MaxSideWidth);
        TopWidthLimit = Math.Clamp(TopWidthLimit, MinTopWidth, MaxTopWidth);
        BackgroundTransparency = Math.Clamp(BackgroundTransparency, 0, 100);
        BackgroundColor = BackgroundColor is { Length: 7 } && BackgroundColor[0] == '#' &&
                          BackgroundColor.Skip(1).All(Uri.IsHexDigit)
            ? BackgroundColor.ToUpperInvariant()
            : DefaultBackground;
        HoverExpandDelayMs = Math.Clamp(HoverExpandDelayMs, MinHoverDelayMs, MaxHoverDelayMs);
        AutoCollapseDelayMs = Math.Clamp(AutoCollapseDelayMs, MinCollapseDelayMs, MaxCollapseDelayMs);
        FloatingX = Math.Clamp(FloatingX, 0, 1);
        FloatingY = Math.Clamp(FloatingY, 0, 1);
        EdgeOffsetRatio = Math.Clamp(EdgeOffsetRatio, MinEdgeOffsetRatio, MaxEdgeOffsetRatio);
        HiddenProfileIds ??= [];
        ProfileOrder = ChromeProfileOrderer.NormalizeOrder(ProfileOrder);
        return this;
    }
}

public readonly record struct ScreenBounds(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;
}

public readonly record struct DockBounds(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;
}
