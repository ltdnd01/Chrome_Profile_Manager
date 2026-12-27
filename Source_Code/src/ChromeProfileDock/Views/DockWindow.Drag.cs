using System.Windows;
using System.Windows.Input;
using ChromeProfileDock.Core.Layout;
using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Services;
using ChromeProfileDock.ViewModels;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;

namespace ChromeProfileDock.Views;

public partial class DockWindow
{
    private Point? _pressScreen;
    private Point _grab;
    private DockSettings? _dragPlacement;

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        if (!_isExpanded || UtilityBarBorder.IsMouseOver || _pressScreen.HasValue) return;

        _grab = e.GetPosition(this);
        _pressScreen = PointToScreen(_grab);
        // Let the profile button capture a normal click. Take over only after a real drag.
        if (e.OriginalSource is not FrameworkElement { DataContext: ProfileDockItemViewModel })
        {
            if (!CaptureMouse()) _pressScreen = null;
            else e.Handled = true;
        }
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);
        if (_pressScreen is not Point start) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            EndDrag(false);
            return;
        }

        var cursor = System.Windows.Forms.Cursor.Position;
        if (_dragPlacement == null)
        {
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
            if (Math.Abs(cursor.X - start.X) < SystemParameters.MinimumHorizontalDragDistance * dpi.DpiScaleX &&
                Math.Abs(cursor.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance * dpi.DpiScaleY) return;

            if (!IsMouseCaptured && !CaptureMouse()) return;
            _dragPlacement = _controller.Settings.Clone();
            PushHoldOpen();
            ForceCursor = true;
            Cursor = System.Windows.Input.Cursors.SizeAll;
        }

        e.Handled = true;
        MoveDrag(cursor);
    }

    private void MoveDrag(System.Drawing.Point cursor)
    {
        var placement = _dragPlacement!;
        var screen = System.Windows.Forms.Screen.FromPoint(cursor);
        var monitor = new MonitorOption(screen.DeviceName, string.Empty, screen.Primary, screen.WorkingArea);
        var metrics = MonitorService.GetMonitorMetrics(monitor);
        var previous = placement.Edge;
        placement.MonitorDeviceName = screen.DeviceName;
        DockLayoutCalculator.PlaceAtPointer(placement, metrics.DipWorkingArea, _controller.Items.Count,
            cursor.X / metrics.ScaleX, cursor.Y / metrics.ScaleY, _grab.X, _grab.Y,
            _controller.Settings.Edge.IsHorizontal());

        if (previous != placement.Edge)
        {
            _controller.PreviewPlacement(placement);
            ApplyDockLayoutAndVisualState();
        }
        else
        {
            PositionDock(placement, metrics);
        }
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonUp(e);
        if (!_pressScreen.HasValue) return;
        if (_dragPlacement != null)
        {
            e.Handled = true;
            MoveDrag(System.Windows.Forms.Cursor.Position);
        }
        EndDrag(true);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_pressScreen.HasValue && !IsMouseCaptured) EndDrag(false);
    }

    private void EndDrag(bool commit)
    {
        _pressScreen = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (_dragPlacement is not { } placement) return;

        _dragPlacement = null;
        ForceCursor = false;
        ClearValue(CursorProperty);
        _controller.PreviewPlacement(null);
        if (commit) _controller.ApplySettings(placement);
        else ApplyDockLayoutAndVisualState();
        PopHoldOpen();
    }
}
