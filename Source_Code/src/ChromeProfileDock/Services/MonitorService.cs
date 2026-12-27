using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Interop;

namespace ChromeProfileDock.Services;

public sealed record MonitorOption(
    string DeviceName,
    string DisplayLabel,
    bool IsPrimary,
    System.Drawing.Rectangle PhysicalWorkingArea);

public readonly record struct MonitorScaleMetrics(
    ScreenBounds DipWorkingArea,
    double ScaleX,
    double ScaleY);

public static class MonitorService
{
    public static IReadOnlyList<MonitorOption> GetMonitors()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        var list = new List<MonitorOption>(screens.Length);

        for (var i = 0; i < screens.Length; i++)
        {
            var s = screens[i];
            var primaryTag = s.Primary ? " (Chính)" : string.Empty;
            var label = $"Màn hình {i + 1}{primaryTag} — {s.Bounds.Width}×{s.Bounds.Height}";
            list.Add(new MonitorOption(s.DeviceName, label, s.Primary, s.WorkingArea));
        }

        if (list.Count == 0)
        {
            list.Add(new MonitorOption(
                "PRIMARY",
                "Màn hình chính",
                true,
                new System.Drawing.Rectangle(0, 0, 1920, 1040)));
        }

        return list;
    }

    public static MonitorOption ResolveTargetMonitor(string? preferredDeviceName)
    {
        var monitors = GetMonitors();
        if (!string.IsNullOrWhiteSpace(preferredDeviceName))
        {
            var matched = monitors.FirstOrDefault(m =>
                string.Equals(m.DeviceName, preferredDeviceName, StringComparison.OrdinalIgnoreCase));
            if (matched is not null)
            {
                return matched;
            }
        }

        return monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0];
    }

    public static MonitorScaleMetrics GetMonitorMetrics(MonitorOption monitor)
    {
        var rect = monitor.PhysicalWorkingArea;
        var centerPoint = new NativeMethods.POINT
        {
            X = rect.Left + (rect.Width / 2),
            Y = rect.Top + (rect.Height / 2)
        };

        var scaleX = 1.0;
        var scaleY = 1.0;
        var hMonitor = NativeMethods.MonitorFromPoint(centerPoint, NativeMethods.MONITOR_DEFAULTTONEAREST);
        if (hMonitor != 0 &&
            NativeMethods.GetDpiForMonitor(hMonitor, NativeMethods.MDT_EFFECTIVE_DPI, out var dpiX, out var dpiY) == 0 &&
            dpiX > 0 &&
            dpiY > 0)
        {
            scaleX = dpiX / 96.0;
            scaleY = dpiY / 96.0;
        }

        var dipBounds = new ScreenBounds(
            Left: rect.Left / scaleX,
            Top: rect.Top / scaleY,
            Width: Math.Max(200, rect.Width / scaleX),
            Height: Math.Max(200, rect.Height / scaleY));

        return new MonitorScaleMetrics(dipBounds, scaleX, scaleY);
    }

    public static (int Left, int Top, int Width, int Height) ConvertDipToPhysicalPixels(
        DockBounds dipBounds,
        MonitorScaleMetrics metrics)
    {
        return (
            Left: (int)Math.Round(dipBounds.Left * metrics.ScaleX),
            Top: (int)Math.Round(dipBounds.Top * metrics.ScaleY),
            Width: Math.Max(4, (int)Math.Round(dipBounds.Width * metrics.ScaleX)),
            Height: Math.Max(4, (int)Math.Round(dipBounds.Height * metrics.ScaleY)));
    }
}
