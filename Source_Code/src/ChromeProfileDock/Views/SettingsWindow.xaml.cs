using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Services;
using ChromeProfileDock.ViewModels;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;
using Brushes = System.Windows.Media.Brushes;
using Brush = System.Windows.Media.Brush;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;

namespace ChromeProfileDock.Views;

public partial class SettingsWindow : Window
{
    public sealed class ProfileVisibilityOption
    {
        public required string ProfileId { get; init; }
        public required ImageSource Icon { get; init; }
        public required string TitleText { get; init; }
        public required string SubtitleText { get; init; }
        public bool IsVisibleOnDock { get; set; }
        public bool CanMoveUp { get; set; }
        public bool CanMoveDown { get; set; }
        public double MoveUpOpacity => CanMoveUp ? 1.0 : 0.3;
        public double MoveDownOpacity => CanMoveDown ? 1.0 : 0.3;
    }

    private const string ProfileDragFormat = "ChromeProfileDock.ProfileId";

    private readonly DockController _controller;
    private readonly Action _requestApplicationExit;
    private readonly List<ProfileVisibilityOption> _profileOptions = [];
    private bool _isSyncingControls = true;
    private bool _isPushingFromForm;
    private bool _hasCustomProfileOrder;
    private Point? _dragStartPoint;
    private string? _draggedProfileId;

    public SettingsWindow(DockController controller, Action requestApplicationExit)
    {
        InitializeComponent();
        _controller = controller;
        _requestApplicationExit = requestApplicationExit;

        _controller.PropertyChanged += OnControllerPropertyChanged;
        Closed += (_, _) => _controller.PropertyChanged -= OnControllerPropertyChanged;

        LoadControlsFromSettings();
        _isSyncingControls = false;
    }

    private void OnControllerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isPushingFromForm)
        {
            return;
        }

        if (e.PropertyName is nameof(DockController.Settings) or nameof(DockController.RunningWindowTotal))
        {
            _isSyncingControls = true;
            try
            {
                LoadControlsFromSettings();
            }
            finally
            {
                _isSyncingControls = false;
            }
        }
    }

    private void LoadControlsFromSettings()
    {
        var s = _controller.Settings;

        LiveStatusSubtitle.Text =
            $"Đang phát hiện {_controller.AllDiscoveredProfiles.Count} profile Chrome ({_controller.RunningProfileTotal} profile đang chạy với {_controller.RunningWindowTotal} cửa sổ).";

        EdgeTopRadio.IsChecked = s.Edge == DockEdge.Top;
        EdgeBottomRadio.IsChecked = s.Edge == DockEdge.Bottom;
        EdgeLeftRadio.IsChecked = s.Edge == DockEdge.Left;
        EdgeRightRadio.IsChecked = s.Edge == DockEdge.Right;
        FloatingRadio.IsChecked = s.Edge == DockEdge.Floating;

        var monitors = MonitorService.GetMonitors();
        MonitorComboBox.ItemsSource = monitors;
        var resolvedMonitor = MonitorService.ResolveTargetMonitor(s.MonitorDeviceName);
        MonitorComboBox.SelectedValue = resolvedMonitor.DeviceName;

        EdgeOffsetSlider.Value = Math.Clamp(s.EdgeOffsetRatio, DockSettings.MinEdgeOffsetRatio, DockSettings.MaxEdgeOffsetRatio);
        AutoHideCheckBox.IsChecked = s.AutoHide;
        ShowLabelsCheckBox.IsChecked = s.ShowProfileLabels;
        OnlyRunningCheckBox.IsChecked = s.ShowOnlyRunningProfiles;
        HideTaskbarCheckBox.IsChecked = s.HideFromTaskbar;
        ExcludePwaCheckBox.IsChecked = s.ExcludePwaApps;

        IconSizeComboBox.SelectedValue = s.IconSize.ToString();
        LoadPositionControls(s);
        TransparencySlider.Value = s.BackgroundTransparency;
        DisplayColor(s.BackgroundColor);

        _hasCustomProfileOrder = s.ProfileOrder.Count > 0;
        var hiddenSet = new HashSet<string>(s.HiddenProfileIds ?? [], StringComparer.OrdinalIgnoreCase);
        _profileOptions.Clear();

        foreach (var p in _controller.GetOrderedDiscoveredProfiles())
        {
            var subtitle = string.IsNullOrWhiteSpace(p.AccountName)
                ? $"Thư mục: {p.ProfileId}"
                : $"{p.AccountName} • {p.ProfileId}";

            _profileOptions.Add(new ProfileVisibilityOption
            {
                ProfileId = p.ProfileId,
                Icon = _controller.GetIconForProfile(p),
                TitleText = p.DisplayName,
                SubtitleText = subtitle,
                IsVisibleOnDock = !hiddenSet.Contains(p.ProfileId)
            });
        }

        RefreshProfileOptionsList();
    }

    private void PushCurrentFormToController()
    {
        if (_isSyncingControls)
        {
            return;
        }

        var selectedEdge = EdgeTopRadio.IsChecked == true ? DockEdge.Top :
            EdgeBottomRadio.IsChecked == true ? DockEdge.Bottom :
            EdgeLeftRadio.IsChecked == true ? DockEdge.Left :
            FloatingRadio.IsChecked == true ? DockEdge.Floating : DockEdge.Right;

        if (!Enum.TryParse<DockIconSize>(IconSizeComboBox.SelectedValue as string, out var selectedIconSize))
        {
            return;
        }

        var current = _controller.Settings;
        var changingEdge = selectedEdge != current.Edge;
        var width = (int)WidthLimitSlider.Value;
        var hiddenIds = _profileOptions
            .Where(o => !o.IsVisibleOnDock)
            .Select(o => o.ProfileId)
            .ToList();

        var updated = new DockSettings
        {
            Edge = selectedEdge,
            FloatingX = current.FloatingX,
            FloatingY = current.FloatingY,
            MonitorDeviceName = MonitorComboBox.SelectedValue as string,
            EdgeOffsetRatio = EdgeOffsetSlider.Value,
            AutoHide = AutoHideCheckBox.IsChecked == true,
            HoverExpandDelayMs = _controller.Settings.HoverExpandDelayMs,
            AutoCollapseDelayMs = _controller.Settings.AutoCollapseDelayMs,
            IconSize = selectedIconSize,
            SideWidthLimit = !changingEdge && !selectedEdge.IsHorizontal() ? width : current.SideWidthLimit,
            TopWidthLimit = !changingEdge && selectedEdge.IsHorizontal() ? width : current.TopWidthLimit,
            BackgroundTransparency = (int)TransparencySlider.Value,
            BackgroundColor = ColorValue.Text,
            ShowProfileLabels = ShowLabelsCheckBox.IsChecked == true,
            ShowOnlyRunningProfiles = OnlyRunningCheckBox.IsChecked == true,
            HideFromTaskbar = HideTaskbarCheckBox.IsChecked == true,
            ExcludePwaApps = ExcludePwaCheckBox.IsChecked == true,
            HiddenProfileIds = hiddenIds,
            ProfileOrder = _hasCustomProfileOrder
                ? _profileOptions.Select(o => o.ProfileId).ToList()
                : []
        };

        _isPushingFromForm = true;
        try
        {
            _controller.ApplySettings(updated);
            if (changingEdge)
            {
                _isSyncingControls = true;
                try { LoadPositionControls(_controller.Settings); }
                finally { _isSyncingControls = false; }
            }
        }
        finally
        {
            _isPushingFromForm = false;
        }
    }

    private void LoadPositionControls(DockSettings settings)
    {
        var floating = settings.Edge == DockEdge.Floating;
        DragHint.Visibility = floating ? Visibility.Visible : Visibility.Collapsed;
        OffsetRow.Visibility = floating ? Visibility.Collapsed : Visibility.Visible;
        AutoHideCheckBox.IsEnabled = !floating;
        var horizontal = settings.Edge.IsHorizontal();
        WidthLabel.Text = horizontal ? "Rộng tối đa (ngang)" : "Rộng tối đa (bên)";
        WidthLimitSlider.Minimum = horizontal ? DockSettings.MinTopWidth : DockSettings.MinSideWidth;
        WidthLimitSlider.Maximum = horizontal ? DockSettings.MaxTopWidth : DockSettings.MaxSideWidth;
        WidthLimitSlider.LargeChange = horizontal ? 100 : 10;
        WidthLimitSlider.Value = horizontal ? settings.TopWidthLimit : settings.SideWidthLimit;
    }

    private void DisplayColor(string hex)
    {
        ColorValue.Text = hex;
        ColorSample.Background = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
    }

    private void OnPickColor(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.ColorDialog
        {
            Color = System.Drawing.ColorTranslator.FromHtml(ColorValue.Text),
            FullOpen = true
        };
        if (dialog.ShowDialog(new DialogOwner(this)) == System.Windows.Forms.DialogResult.OK)
        {
            var rgb = dialog.Color;
            DisplayColor($"#{rgb.R:X2}{rgb.G:X2}{rgb.B:X2}");
            PushCurrentFormToController();
        }
    }

    private sealed class DialogOwner(Window window) : System.Windows.Forms.IWin32Window
    {
        public nint Handle => new System.Windows.Interop.WindowInteropHelper(window).Handle;
    }

    private void OnResetColor(object sender, RoutedEventArgs e)
    {
        DisplayColor(DockSettings.DefaultBackground);
        PushCurrentFormToController();
    }

    private void OnSettingChangedLive(object sender, RoutedEventArgs e) =>
        PushCurrentFormToController();

    private void OnSliderChangedLive(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        PushCurrentFormToController();

    private void OnProfileVisibilityToggled(object sender, RoutedEventArgs e) =>
        PushCurrentFormToController();

    private void OnShowAllProfilesClick(object sender, RoutedEventArgs e)
    {
        _isSyncingControls = true;
        foreach (var option in _profileOptions)
        {
            option.IsVisibleOnDock = true;
        }

        RefreshProfileOptionsList();
        _isSyncingControls = false;
        PushCurrentFormToController();
    }

    private void OnMoveProfileUpClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ProfileVisibilityOption option })
        {
            var index = _profileOptions.IndexOf(option);
            MoveProfileOptionToIndex(option, index - 1);
        }
    }

    private void OnMoveProfileDownClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ProfileVisibilityOption option })
        {
            var index = _profileOptions.IndexOf(option);
            MoveProfileOptionToIndex(option, index + 1);
        }
    }

    private void OnSortProfilesAlphabeticallyClick(object sender, RoutedEventArgs e)
    {
        if (_profileOptions.Count <= 1)
        {
            return;
        }

        var sorted = _profileOptions
            .OrderBy(o => o.TitleText, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(o => o.ProfileId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        _profileOptions.Clear();
        _profileOptions.AddRange(sorted);
        _hasCustomProfileOrder = true;
        RefreshProfileOptionsList();
        PushCurrentFormToController();
    }

    private void OnResetProfileOrderClick(object sender, RoutedEventArgs e)
    {
        var visibilityById = _profileOptions.ToDictionary(
            o => o.ProfileId,
            o => o.IsVisibleOnDock,
            StringComparer.OrdinalIgnoreCase);

        _profileOptions.Clear();
        foreach (var p in _controller.AllDiscoveredProfiles)
        {
            var subtitle = string.IsNullOrWhiteSpace(p.AccountName)
                ? $"Thư mục: {p.ProfileId}"
                : $"{p.AccountName} • {p.ProfileId}";

            _profileOptions.Add(new ProfileVisibilityOption
            {
                ProfileId = p.ProfileId,
                Icon = _controller.GetIconForProfile(p),
                TitleText = p.DisplayName,
                SubtitleText = subtitle,
                IsVisibleOnDock = visibilityById.GetValueOrDefault(p.ProfileId, true)
            });
        }

        _hasCustomProfileOrder = false;
        RefreshProfileOptionsList();
        PushCurrentFormToController();
    }

    private void OnProfileRowMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideButtonBase(e.OriginalSource as DependencyObject) ||
            sender is not FrameworkElement { DataContext: ProfileVisibilityOption option })
        {
            _dragStartPoint = null;
            _draggedProfileId = null;
            return;
        }

        _dragStartPoint = e.GetPosition(this);
        _draggedProfileId = option.ProfileId;
    }

    private void OnProfileRowMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed ||
            _dragStartPoint is not Point start ||
            string.IsNullOrWhiteSpace(_draggedProfileId) ||
            sender is not DependencyObject dragSource)
        {
            return;
        }

        var current = e.GetPosition(this);
        if (Math.Abs(current.X - start.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(current.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var profileId = _draggedProfileId;
        _dragStartPoint = null;
        _draggedProfileId = null;

        DragDrop.DoDragDrop(dragSource, new System.Windows.DataObject(ProfileDragFormat, profileId), DragDropEffects.Move);
    }

    private void OnProfileRowDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(ProfileDragFormat))
        {
            e.Effects = DragDropEffects.Move;
            if (sender is Border border)
            {
                border.BorderBrush = (Brush)FindResource("BorderFocusBrush");
            }
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void OnProfileRowDragLeave(object sender, DragEventArgs e)
    {
        if (sender is Border border)
        {
            border.BorderBrush = Brushes.Transparent;
        }
    }

    private void OnProfileRowDrop(object sender, DragEventArgs e)
    {
        if (sender is Border border)
        {
            border.BorderBrush = Brushes.Transparent;
        }

        if (!e.Data.GetDataPresent(ProfileDragFormat) ||
            e.Data.GetData(ProfileDragFormat) is not string sourceProfileId ||
            sender is not FrameworkElement { DataContext: ProfileVisibilityOption targetOption })
        {
            return;
        }

        var sourceOption = _profileOptions.FirstOrDefault(
            o => string.Equals(o.ProfileId, sourceProfileId, StringComparison.OrdinalIgnoreCase));
        var targetIndex = _profileOptions.IndexOf(targetOption);

        if (sourceOption is not null && targetIndex >= 0)
        {
            MoveProfileOptionToIndex(sourceOption, targetIndex);
        }

        e.Handled = true;
    }

    private void MoveProfileOptionToIndex(ProfileVisibilityOption option, int targetIndex)
    {
        var currentIndex = _profileOptions.IndexOf(option);
        if (currentIndex < 0 || targetIndex < 0 || targetIndex >= _profileOptions.Count || currentIndex == targetIndex)
        {
            return;
        }

        _profileOptions.RemoveAt(currentIndex);
        _profileOptions.Insert(targetIndex, option);
        _hasCustomProfileOrder = true;
        RefreshProfileOptionsList();
        PushCurrentFormToController();
    }

    private void RefreshProfileOptionsList()
    {
        for (var i = 0; i < _profileOptions.Count; i++)
        {
            _profileOptions[i].CanMoveUp = i > 0;
            _profileOptions[i].CanMoveDown = i < _profileOptions.Count - 1;
        }

        ProfileTogglesItemsControl.ItemsSource = null;
        ProfileTogglesItemsControl.ItemsSource = _profileOptions;
    }

    private static bool IsInsideButtonBase(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ButtonBase)
            {
                return true;
            }

            source = source is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(source)
                : LogicalTreeHelper.GetParent(source);
        }

        return false;
    }

    private void OnRestoreNowClick(object sender, RoutedEventArgs e) =>
        _controller.RestoreAllWindowsToTaskbar(pauseHiding: true);

    private void OnCloseButtonClick(object sender, RoutedEventArgs e) =>
        Close();

    private void OnExitAppClick(object sender, RoutedEventArgs e)
    {
        Close();
        _requestApplicationExit();
    }
}
