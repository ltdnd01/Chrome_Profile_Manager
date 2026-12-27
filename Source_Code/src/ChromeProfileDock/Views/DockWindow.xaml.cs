using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;
using System.Windows.Threading;
using ChromeProfileDock.Core.Layout;
using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Interop;
using ChromeProfileDock.Services;
using ChromeProfileDock.ViewModels;

namespace ChromeProfileDock.Views;

public partial class DockWindow : Window
{
    public const string WindowTitle = "Chrome Profile Dock";
    public const string RevealDockBroadcastName = "ChromeProfileDock_RevealDock_v1";
    public const string OpenSettingsBroadcastName = "ChromeProfileDock_OpenSettings_v1";
    public const string ExitApplicationBroadcastName = "ChromeProfileDock_ExitApp_v1";

    private readonly DockController _controller;
    private readonly Action _requestApplicationExit;
    private readonly DispatcherTimer _expandTimer;
    private readonly DispatcherTimer _collapseTimer;
    private HwndSource? _hwndSource;
    private uint _taskbarCreatedMessageId;
    private uint _revealDockMessageId;
    private uint _openSettingsMessageId;
    private uint _exitApplicationMessageId;
    private bool? _appliedHorizontalOrientation;
    private bool _isExpanded = true;
    private bool _allowExplicitClose;
    private int _holdOpenCount;
    private SettingsWindow? _activeSettingsWindow;

    public DockWindow(DockController controller, Action requestApplicationExit)
    {
        InitializeComponent();
        Title = WindowTitle;
        _controller = controller;
        _requestApplicationExit = requestApplicationExit;

        ProfilesItemsControl.ItemsSource = _controller.Items;
        _controller.LayoutRefreshRequested += ApplyDockLayoutAndVisualState;

        _expandTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _expandTimer.Tick += (_, _) =>
        {
            _expandTimer.Stop();
            SetExpanded(true);
        };

        _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            if (AutoHideActive && _holdOpenCount <= 0 && !IsMouseOver)
            {
                SetExpanded(false);
            }
        };

        Loaded += OnDockLoaded;
    }

    private bool AutoHideActive => _controller.Settings.AutoHide && _controller.Settings.Edge != DockEdge.Floating;

    public void AllowExplicitClose() => _allowExplicitClose = true;

    public void RevealDockTemporarily()
    {
        SetExpanded(true);
        if (AutoHideActive)
        {
            _collapseTimer.Interval = TimeSpan.FromMilliseconds(2200);
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }
    }

    public void OpenSettingsDialog()
    {
        if (_activeSettingsWindow is not null)
        {
            _activeSettingsWindow.Activate();
            return;
        }

        PushHoldOpen();
        SetExpanded(true);

        _activeSettingsWindow = new SettingsWindow(_controller, _requestApplicationExit);
        _activeSettingsWindow.Closed += (_, _) =>
        {
            _activeSettingsWindow = null;
            PopHoldOpen();
        };
        _activeSettingsWindow.Show();
        _activeSettingsWindow.Activate();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
        // WS_EX_TOOLWINDOW keeps the dock itself off Alt+Tab and Taskbar;
        // WS_EX_NOACTIVATE prevents clicking dock buttons from stealing ForegroundWindow away from Chrome.
        NativeMethods.SetWindowLongPtr(
            hwnd,
            NativeMethods.GWL_EXSTYLE,
            exStyle | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE);

        _taskbarCreatedMessageId = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        _revealDockMessageId = NativeMethods.RegisterWindowMessage(RevealDockBroadcastName);
        _openSettingsMessageId = NativeMethods.RegisterWindowMessage(OpenSettingsBroadcastName);
        _exitApplicationMessageId = NativeMethods.RegisterWindowMessage(ExitApplicationBroadcastName);

        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ApplyDockLayoutAndVisualState();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Prevent accidental Alt+F4 from destroying the DockWindow while leaving the background tray running.
        if (!_allowExplicitClose)
        {
            e.Cancel = true;
            return;
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _expandTimer.Stop();
        _collapseTimer.Stop();
        _controller.LayoutRefreshRequested -= ApplyDockLayoutAndVisualState;
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        base.OnClosed(e);
    }

    private void OnDockLoaded(object sender, RoutedEventArgs e)
    {
        ApplyDockLayoutAndVisualState();

        if (AutoHideActive)
        {
            RevealDockTemporarily();
        }
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        var uMsg = (uint)msg;
        if (_taskbarCreatedMessageId != 0 && uMsg == _taskbarCreatedMessageId)
        {
            _controller.HandleExplorerTaskbarRecreated();
        }
        else if (_revealDockMessageId != 0 && uMsg == _revealDockMessageId)
        {
            RevealDockTemporarily();
        }
        else if (_openSettingsMessageId != 0 && uMsg == _openSettingsMessageId)
        {
            OpenSettingsDialog();
        }
        else if (_exitApplicationMessageId != 0 && uMsg == _exitApplicationMessageId)
        {
            handled = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Normal, _requestApplicationExit);
        }
        else if (msg is NativeMethods.WM_DISPLAYCHANGE or NativeMethods.WM_SETTINGCHANGE)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, ApplyDockLayoutAndVisualState);
        }

        return 0;
    }

    private void SetExpanded(bool expanded)
    {
        var effectiveExpanded = !AutoHideActive || expanded;
        _isExpanded = effectiveExpanded;
        ApplyDockLayoutAndVisualState();
    }

    private void ApplyDockLayoutAndVisualState()
    {
        if (!IsLoaded)
        {
            return;
        }

        var settings = _dragPlacement ?? _controller.Settings;
        if (!settings.AutoHide || settings.Edge == DockEdge.Floating || _dragPlacement != null)
        {
            _isExpanded = true;
        }

        var isHorizontal = settings.Edge.IsHorizontal();
        UpdateItemsPanelOrientationIfNeeded(isHorizontal);
        ApplyBackground(settings);

        EmptyStatePanel.Visibility = _controller.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ProfilesScrollViewer.Visibility = _controller.Items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        CollapsedHandleBorder.Visibility = _isExpanded ? Visibility.Collapsed : Visibility.Visible;
        ExpandedDockBorder.Visibility = _isExpanded ? Visibility.Visible : Visibility.Collapsed;

        CollapsedAccentLine.Background = settings.HideFromTaskbar
            ? (Brush)FindResource("AccentFocusBrush")
            : (Brush)FindResource("StatusPausedBrush");

        ExpandedDockBorder.CornerRadius = settings.Edge switch
        {
            DockEdge.Floating => new CornerRadius(12),
            DockEdge.Top => new CornerRadius(0, 0, 12, 12),
            DockEdge.Bottom => new CornerRadius(12, 12, 0, 0),
            DockEdge.Left => new CornerRadius(0, 12, 12, 0),
            _ => new CornerRadius(12, 0, 0, 12)
        };

        var monitor = MonitorService.ResolveTargetMonitor(settings.MonitorDeviceName);
        PositionDock(settings, MonitorService.GetMonitorMetrics(monitor), refreshControls: true);
    }

    private void PositionDock(DockSettings settings, MonitorScaleMetrics monitorMetrics, bool refreshControls = false)
    {
        var isHorizontal = settings.Edge.IsHorizontal();
        var dockDipBounds = DockLayoutCalculator.CalculateBounds(
            monitorMetrics.DipWorkingArea,
            settings,
            _controller.Items.Count,
            _isExpanded);

        if (refreshControls || Width != dockDipBounds.Width)
        {
            UpdateUtilityBarPlacement(isHorizontal, settings, dockDipBounds.Width);
        }
        Width = dockDipBounds.Width;
        Height = dockDipBounds.Height;

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != 0)
        {
            var phys = MonitorService.ConvertDipToPhysicalPixels(dockDipBounds, monitorMetrics);
            NativeMethods.SetWindowPos(
                hwnd,
                NativeMethods.HWND_TOPMOST,
                phys.Left,
                phys.Top,
                phys.Width,
                phys.Height,
                NativeMethods.SWP_NOACTIVATE);
        }
        else
        {
            Left = dockDipBounds.Left;
            Top = dockDipBounds.Top;
        }
    }

    private void ApplyBackground(DockSettings settings)
    {
        var color = (Color)System.Windows.Media.ColorConverter.ConvertFromString(settings.BackgroundColor);
        // A fully transparent layered window passes mouse events through gaps between icons.
        color.A = (byte)Math.Max(1, Math.Round((100 - settings.BackgroundTransparency) * 255.0 / 100));
        ExpandedDockBorder.Background = new SolidColorBrush(color);
        CollapsedHandleBorder.Background = ExpandedDockBorder.Background;
        var light = 0.2126 * color.ScR + 0.7152 * color.ScG + 0.0722 * color.ScB > 0.18;
        var lineColor = light ? Colors.Black : Colors.White;
        lineColor.A = (byte)(color.A / 5);
        ExpandedDockBorder.BorderBrush = UtilityBarBorder.BorderBrush = new SolidColorBrush(lineColor);
        Resources["DockText"] = light ? Brushes.Black : FindResource("TextPrimaryBrush");
        if (settings.BackgroundTransparency >= 45)
        {
            Resources["DockLabelShadow"] = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = light ? Colors.White : Colors.Black, ShadowDepth = 0, BlurRadius = 3
            };
        }
        else
        {
            Resources.Remove("DockLabelShadow");
        }
        SettingsButton.Foreground = (Brush)Resources["DockText"];
        PinToggleButton.Foreground = settings.AutoHide
            ? SettingsButton.Foreground
            : light ? Brushes.DarkSlateBlue : (Brush)FindResource("AccentFocusBrush");
        TaskbarToggleButton.Foreground = settings.HideFromTaskbar
            ? light ? Brushes.DarkGreen : (Brush)FindResource("StatusRunningBrush")
            : light ? Brushes.SaddleBrown : (Brush)FindResource("StatusPausedBrush");
    }

    private void UpdateItemsPanelOrientationIfNeeded(bool isHorizontal)
    {
        if (_appliedHorizontalOrientation == isHorizontal)
        {
            return;
        }

        _appliedHorizontalOrientation = isHorizontal;
        DockPanel.SetDock(DragGrip, isHorizontal ? Dock.Left : Dock.Top);
        DragGrip.Width = isHorizontal ? DockLayoutCalculator.GripSize : double.NaN;
        DragGrip.Height = isHorizontal ? double.NaN : DockLayoutCalculator.GripSize;
        GripLine.Width = isHorizontal ? 3 : 26;
        GripLine.Height = isHorizontal ? 22 : 3;
        ProfilesScrollViewer.HorizontalScrollBarVisibility = isHorizontal ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled;
        ProfilesScrollViewer.VerticalScrollBarVisibility = isHorizontal ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden;
        var panelFactory = new FrameworkElementFactory(typeof(StackPanel));
        panelFactory.SetValue(
            StackPanel.OrientationProperty,
            isHorizontal ? System.Windows.Controls.Orientation.Horizontal : System.Windows.Controls.Orientation.Vertical);
        ProfilesItemsControl.ItemsPanel = new ItemsPanelTemplate(panelFactory);
    }

    private void UpdateUtilityBarPlacement(bool isHorizontal, DockSettings settings, double width)
    {
        if (isHorizontal)
        {
            Grid.SetRow(EmptyStatePanel, 0);
            Grid.SetColumn(EmptyStatePanel, 0);
            Grid.SetColumnSpan(EmptyStatePanel, 1);

            Grid.SetRow(ProfilesScrollViewer, 0);
            Grid.SetColumn(ProfilesScrollViewer, 0);
            Grid.SetColumnSpan(ProfilesScrollViewer, 1);

            Grid.SetRow(UtilityBarBorder, 0);
            Grid.SetColumn(UtilityBarBorder, 1);
            Grid.SetColumnSpan(UtilityBarBorder, 1);

            UtilityBarBorder.BorderThickness = new Thickness(1, 0, 0, 0);
            UtilityBarBorder.Margin = new Thickness(4, 0, 0, 0);
            UtilityBarBorder.Padding = new Thickness(4, 0, 0, 0);
        }
        else
        {
            Grid.SetRow(EmptyStatePanel, 0);
            Grid.SetColumn(EmptyStatePanel, 0);
            Grid.SetColumnSpan(EmptyStatePanel, 2);

            Grid.SetRow(ProfilesScrollViewer, 0);
            Grid.SetColumn(ProfilesScrollViewer, 0);
            Grid.SetColumnSpan(ProfilesScrollViewer, 2);

            Grid.SetRow(UtilityBarBorder, 1);
            Grid.SetColumn(UtilityBarBorder, 0);
            Grid.SetColumnSpan(UtilityBarBorder, 2);

            UtilityBarBorder.BorderThickness = new Thickness(0, 1, 0, 0);
            UtilityBarBorder.Margin = new Thickness(0, 4, 0, 0);
            UtilityBarBorder.Padding = new Thickness(0, 4, 0, 0);
        }

        UtilityStackPanel.Orientation = !isHorizontal && width < DockLayoutCalculator.UtilityRowWidth
            ? System.Windows.Controls.Orientation.Vertical
            : System.Windows.Controls.Orientation.Horizontal;

        var floating = settings.Edge == DockEdge.Floating;
        PinToggleButton.IsEnabled = !floating;
        PinToggleButton.Opacity = floating ? 0.5 : 1;
        ToolTipService.SetShowOnDisabled(PinToggleButton, true);
        PinToggleButton.Content = !floating && settings.AutoHide ? "⇥" : "📌";
        PinToggleButton.ToolTip = floating ? "Dock tự do luôn hiện. Kéo sát mép để dùng tự ẩn." : settings.AutoHide
            ? "Đang bật Tự ẩn về mép màn hình (nhấp để Ghim luôn hiện)"
            : "Đang Ghim luôn hiện (nhấp để bật Tự ẩn về mép màn hình)";

        TaskbarToggleButton.Content = settings.HideFromTaskbar ? "🧹" : "⏸";
        TaskbarToggleButton.ToolTip = settings.HideFromTaskbar
            ? $"Đang ẩn {_controller.RunningWindowTotal} cửa sổ Chrome khỏi Taskbar (nhấp để tạm hiện lại trên Taskbar)"
            : "Đang TẠM DỪNG ẩn Taskbar — các cửa sổ Chrome đang hiện trên Taskbar (nhấp để bật ẩn lại)";
    }

    private void OnWindowMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _collapseTimer.Stop();
        if (!_isExpanded)
        {
            var delay = _controller.Settings.HoverExpandDelayMs;
            if (delay <= 0)
            {
                SetExpanded(true);
            }
            else
            {
                _expandTimer.Interval = TimeSpan.FromMilliseconds(delay);
                _expandTimer.Stop();
                _expandTimer.Start();
            }
        }
    }

    private void OnWindowMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _expandTimer.Stop();
        if (AutoHideActive && _isExpanded && _holdOpenCount <= 0)
        {
            _collapseTimer.Interval = TimeSpan.FromMilliseconds(_controller.Settings.AutoCollapseDelayMs);
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }
    }

    private void OnCollapsedHandleClicked(object sender, MouseButtonEventArgs e)
    {
        _expandTimer.Stop();
        SetExpanded(true);
    }

    private void OnProfilesMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_controller.Settings.Edge.IsHorizontal())
        {
            ProfilesScrollViewer.ScrollToHorizontalOffset(ProfilesScrollViewer.HorizontalOffset - (e.Delta / 2.0));
            e.Handled = true;
        }
    }

    private void OnProfileItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ProfileDockItemViewModel item })
        {
            _controller.HandlePrimaryItemClick(item);
        }
    }

    private void OnProfileItemPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle &&
            sender is FrameworkElement { DataContext: ProfileDockItemViewModel item })
        {
            _controller.LaunchNewProfileWindow(item.ProfileId);
            e.Handled = true;
        }
    }

    private void OnProfileItemRightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ProfileDockItemViewModel item } element)
        {
            return;
        }

        var menu = BuildProfileContextMenu(item);
        menu.PlacementTarget = element;
        PushHoldOpen();
        menu.Closed += (_, _) => PopHoldOpen();
        menu.IsOpen = true;
        e.Handled = true;
    }

    private ContextMenu BuildProfileContextMenu(ProfileDockItemViewModel item)
    {
        var menu = new ContextMenu();

        var headerItem = new MenuItem
        {
            Header = CreateLiteralTextBlock(item.TooltipHeader),
            IsEnabled = false,
            FontWeight = FontWeights.SemiBold
        };
        menu.Items.Add(headerItem);
        menu.Items.Add(new Separator());

        if (item.Windows.Count > 0)
        {
            var index = 1;
            foreach (var win in item.Windows)
            {
                var handle = win.Handle;
                var stateSuffix = win.IsMinimized ? " (Đang thu nhỏ)" : win.IsForeground ? " (Đang chọn)" : string.Empty;
                var winMenuItem = new MenuItem
                {
                    Header = CreateLiteralTextBlock($"{index}. {TruncateTextElements(win.Title, 56)}{stateSuffix}"),
                    IsChecked = win.IsForeground
                };
                winMenuItem.Click += (_, _) => _controller.ActivateSpecificWindow(handle);
                menu.Items.Add(winMenuItem);
                index++;
            }

            menu.Items.Add(new Separator());

            var minimizeAll = new MenuItem { Header = CreateLiteralTextBlock("Thu nhỏ tất cả cửa sổ profile này") };
            minimizeAll.Click += (_, _) => _controller.MinimizeProfileWindows(item);
            menu.Items.Add(minimizeAll);
        }

        var openNewWindow = new MenuItem { Header = CreateLiteralTextBlock("Mở cửa sổ mới cho profile này") };
        openNewWindow.Click += (_, _) => _controller.LaunchNewProfileWindow(item.ProfileId);
        menu.Items.Add(openNewWindow);

        if (!string.Equals(item.ProfileId, ChromeProfileInfo.FallbackProfileId, StringComparison.OrdinalIgnoreCase))
        {
            var canMovePrev = _controller.CanMoveProfileOnDock(item.ProfileId, -1);
            var canMoveNext = _controller.CanMoveProfileOnDock(item.ProfileId, 1);
            if (canMovePrev || canMoveNext)
            {
                var horizontal = _controller.Settings.Edge.IsHorizontal();
                menu.Items.Add(new Separator());

                var movePrevItem = new MenuItem
                {
                    Header = CreateLiteralTextBlock(horizontal ? "Di chuyển sang trái" : "Di chuyển lên trên"),
                    IsEnabled = canMovePrev
                };
                movePrevItem.Click += (_, _) => _controller.MoveProfileOnDock(item.ProfileId, -1);
                menu.Items.Add(movePrevItem);

                var moveNextItem = new MenuItem
                {
                    Header = CreateLiteralTextBlock(horizontal ? "Di chuyển sang phải" : "Di chuyển xuống dưới"),
                    IsEnabled = canMoveNext
                };
                moveNextItem.Click += (_, _) => _controller.MoveProfileOnDock(item.ProfileId, 1);
                menu.Items.Add(moveNextItem);
            }

            menu.Items.Add(new Separator());
            var hideProfileItem = new MenuItem { Header = CreateLiteralTextBlock("Ẩn profile này khỏi Dock (khi không chạy)") };
            hideProfileItem.Click += (_, _) => _controller.HideSingleProfileWhenInactive(item.ProfileId);
            menu.Items.Add(hideProfileItem);
        }

        return menu;
    }

    // Wrap text inside TextBlock so WPF MenuItem never interprets underscores (_) in emails/titles as mnemonics.
    private static TextBlock CreateLiteralTextBlock(string text) => new() { Text = text };

    private static string TruncateTextElements(string title, int maxElements)
    {
        var info = new StringInfo(title);
        return info.LengthInTextElements <= maxElements
            ? title
            : info.SubstringByTextElements(0, maxElements - 3) + "...";
    }

    private void OnPinToggleClick(object sender, RoutedEventArgs e)
    {
        _controller.ToggleAutoHide();
        if (!AutoHideActive)
        {
            SetExpanded(true);
        }
    }

    private void OnTaskbarToggleClick(object sender, RoutedEventArgs e) =>
        _controller.ToggleTaskbarHiding();

    private void OnSettingsButtonClick(object sender, RoutedEventArgs e) =>
        OpenSettingsDialog();

    private void PushHoldOpen()
    {
        _holdOpenCount++;
        _collapseTimer.Stop();
    }

    private void PopHoldOpen()
    {
        _holdOpenCount = Math.Max(0, _holdOpenCount - 1);
        if (AutoHideActive && _holdOpenCount == 0 && !IsMouseOver)
        {
            _collapseTimer.Interval = TimeSpan.FromMilliseconds(_controller.Settings.AutoCollapseDelayMs);
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }
    }
}
