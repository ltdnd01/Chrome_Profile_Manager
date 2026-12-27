using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Services;
using ChromeProfileDock.ViewModels;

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
    }

    private readonly DockController _controller;
    private readonly Action _requestApplicationExit;
    private readonly List<ProfileVisibilityOption> _profileOptions = [];
    private bool _isSyncingControls = true;
    private bool _isPushingFromForm;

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

        var hiddenSet = new HashSet<string>(s.HiddenProfileIds ?? [], StringComparer.OrdinalIgnoreCase);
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
                IsVisibleOnDock = !hiddenSet.Contains(p.ProfileId)
            });
        }

        ProfileTogglesItemsControl.ItemsSource = null;
        ProfileTogglesItemsControl.ItemsSource = _profileOptions;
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
            HiddenProfileIds = hiddenIds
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

        ProfileTogglesItemsControl.ItemsSource = null;
        ProfileTogglesItemsControl.ItemsSource = _profileOptions;
        _isSyncingControls = false;
        PushCurrentFormToController();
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
