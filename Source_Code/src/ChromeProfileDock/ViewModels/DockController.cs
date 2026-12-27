using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Threading;
using ChromeProfileDock.Core.Layout;
using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Core.Profiles;
using ChromeProfileDock.Core.Settings;
using ChromeProfileDock.Core.Taskbar;
using ChromeProfileDock.Interop;
using ChromeProfileDock.Services;

namespace ChromeProfileDock.ViewModels;

public sealed class DockController : INotifyPropertyChanged, IDisposable
{
    private readonly JsonDockSettingsStore _settingsStore;
    private readonly TaskbarListGateway _taskbarGateway;
    private readonly ChromeTaskbarCoordinator _coordinator;
    private readonly ChromeWindowScanner _windowScanner;
    private readonly WinEventMonitor _winEventMonitor;
    private readonly ProfileIconLoader _iconLoader;
    private readonly ChromeLauncherService _launcher;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _reconcileTimer;
    private readonly DispatcherTimer _debounceTimer;
    private readonly DispatcherTimer _saveSettingsTimer;
    private readonly string _localStatePath;

    private IReadOnlyList<ChromeProfileInfo> _cachedProfiles = [];
    private IReadOnlyList<DockProfileSnapshot> _lastSnapshots = [];
    private DateTime _lastLocalStateWriteUtc = DateTime.MinValue;
    private DockSettings _settings;
    private bool _settingsSavePending;
    private int _eventCoalesceFlag;
    private bool _disposed;

    public ObservableCollection<ProfileDockItemViewModel> Items { get; } = [];

    private DockSettings? _previewPlacement;
    public DockSettings Settings => _settings;

    public IReadOnlyList<ChromeProfileInfo> AllDiscoveredProfiles => _cachedProfiles;

    public IReadOnlyList<ChromeProfileInfo> GetOrderedDiscoveredProfiles() =>
        ChromeProfileOrderer.OrderProfiles(_cachedProfiles, _settings.ProfileOrder);

    public int RunningWindowTotal { get; private set; }

    public int RunningProfileTotal { get; private set; }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? LayoutRefreshRequested;

    public DockController(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        var settingsPath = ResolveUnifiedSettingsFilePath();
        _settingsStore = new JsonDockSettingsStore(settingsPath);
        _settings = _settingsStore.Load();

        _taskbarGateway = new TaskbarListGateway();
        _coordinator = new ChromeTaskbarCoordinator(_taskbarGateway);
        _windowScanner = new ChromeWindowScanner();
        _winEventMonitor = new WinEventMonitor();
        _iconLoader = new ProfileIconLoader();
        _launcher = new ChromeLauncherService();
        _localStatePath = ChromeLauncherService.GetDefaultLocalStatePath();

        _debounceTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(120)
        };
        _debounceTimer.Tick += (_, _) =>
        {
            _debounceTimer.Stop();
            Interlocked.Exchange(ref _eventCoalesceFlag, 0);
            RefreshNow();
        };

        _reconcileTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(1500)
        };
        _reconcileTimer.Tick += (_, _) => RefreshNow();

        _saveSettingsTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _saveSettingsTimer.Tick += (_, _) => FlushPendingSettingsSave();

        _winEventMonitor.RelevantWindowEventOccurred += OnRelevantWindowEvent;
    }

    public void Start()
    {
        ReloadProfilesIfChanged(force: true);
        RefreshNow();
        _winEventMonitor.Start();
        _reconcileTimer.Start();
    }

    public void RefreshNow(bool forceProfileReload = false)
    {
        if (_disposed)
        {
            return;
        }

        ReloadProfilesIfChanged(forceProfileReload);
        var openWindows = _windowScanner.ScanOpenChromeWindows();
        var snapshots = _coordinator.Synchronize(_cachedProfiles, openWindows, _settings);
        _lastSnapshots = snapshots;

        ReconcileViewModelsInPlace(snapshots);
    }

    // A drag can cross several edges. Keep transient orientation out of saved settings.
    public void PreviewPlacement(DockSettings? placement)
    {
        _previewPlacement = placement;
        ReconcileViewModelsInPlace(_lastSnapshots);
    }

    public void ApplySettings(DockSettings updatedSettings)
    {
        ArgumentNullException.ThrowIfNull(updatedSettings);
        var previous = _settings;
        _settings = updatedSettings.Clone().Normalize();

        ScheduleDebouncedSettingsSave();
        OnPropertyChanged(nameof(Settings));

        var requiresWindowRescan =
            previous.HideFromTaskbar != _settings.HideFromTaskbar ||
            previous.ExcludePwaApps != _settings.ExcludePwaApps ||
            previous.ShowOnlyRunningProfiles != _settings.ShowOnlyRunningProfiles ||
            !HiddenSetsEqual(previous.HiddenProfileIds, _settings.HiddenProfileIds) ||
            !ChromeProfileOrderer.SequenceEqualIgnoreCase(previous.ProfileOrder, _settings.ProfileOrder);

        if (requiresWindowRescan)
        {
            RefreshNow();
        }
        else
        {
            // Layout/appearance-only updates (like dragging EdgeOffsetRatio slider or changing Edge/IconSize)
            // update existing ViewModels in memory without hitting Local State or EnumWindows.
            ReconcileViewModelsInPlace(_lastSnapshots);
        }

        LayoutRefreshRequested?.Invoke();
    }

    public void HideSingleProfileWhenInactive(string profileId)
    {
        if (string.IsNullOrWhiteSpace(profileId) ||
            string.Equals(profileId, ChromeProfileInfo.FallbackProfileId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var clone = _settings.Clone();
        if (!clone.HiddenProfileIds.Contains(profileId, StringComparer.OrdinalIgnoreCase))
        {
            clone.HiddenProfileIds.Add(profileId);
            ApplySettings(clone);
        }
    }

    public bool CanMoveProfileOnDock(string profileId, int direction)
    {
        if (direction == 0 ||
            string.IsNullOrWhiteSpace(profileId) ||
            string.Equals(profileId, ChromeProfileInfo.FallbackProfileId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var visibleIds = Items
            .Select(i => i.ProfileId)
            .Where(id => !string.Equals(id, ChromeProfileInfo.FallbackProfileId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var index = visibleIds.FindIndex(id => string.Equals(id, profileId, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            return false;
        }

        var targetIndex = index + Math.Sign(direction);
        return targetIndex >= 0 && targetIndex < visibleIds.Count;
    }

    public void MoveProfileOnDock(string profileId, int direction)
    {
        if (!CanMoveProfileOnDock(profileId, direction))
        {
            return;
        }

        var visibleIds = Items
            .Select(i => i.ProfileId)
            .Where(id => !string.Equals(id, ChromeProfileInfo.FallbackProfileId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var fullOrder = GetOrderedDiscoveredProfiles()
            .Select(p => p.ProfileId)
            .ToList();

        var updatedOrder = ChromeProfileOrderer.MoveRelativeToVisibleNeighbor(
            fullOrder,
            visibleIds,
            profileId,
            direction);

        var clone = _settings.Clone();
        clone.ProfileOrder = updatedOrder;
        ApplySettings(clone);
    }

    public void ToggleAutoHide()
    {
        var clone = _settings.Clone();
        clone.AutoHide = !clone.AutoHide;
        ApplySettings(clone);
    }

    public void ToggleTaskbarHiding()
    {
        var clone = _settings.Clone();
        clone.HideFromTaskbar = !clone.HideFromTaskbar;
        ApplySettings(clone);
    }

    public void SetEdge(DockEdge edge)
    {
        var clone = _settings.Clone();
        clone.Edge = edge;
        ApplySettings(clone);
    }

    public void RestoreAllWindowsToTaskbar(bool pauseHiding = true)
    {
        if (pauseHiding && _settings.HideFromTaskbar)
        {
            var clone = _settings.Clone();
            clone.HideFromTaskbar = false;
            _settings = clone.Normalize();
            ScheduleDebouncedSettingsSave();
            OnPropertyChanged(nameof(Settings));
        }

        _coordinator.RestoreAll();
        RefreshNow();
    }

    public void HandleExplorerTaskbarRecreated()
    {
        _coordinator.OnTaskbarRecreated();
        ScheduleDebouncedRefresh();
    }

    public void HandlePrimaryItemClick(ProfileDockItemViewModel item)
    {
        var decision = ChromeTaskbarCoordinator.DecidePrimaryClick(item.Windows);
        switch (decision.Kind)
        {
            case WindowActionKind.LaunchProfile:
                _launcher.LaunchProfile(item.ProfileId, _windowScanner.LastDetectedChromeExecutablePath);
                break;
            case WindowActionKind.ActivateWindow:
                _launcher.ActivateWindow(decision.TargetHandle);
                break;
            case WindowActionKind.MinimizeWindow:
                _launcher.MinimizeWindow(decision.TargetHandle);
                break;
        }

        ScheduleDebouncedRefresh();
    }

    public void LaunchNewProfileWindow(string profileId)
    {
        _launcher.LaunchProfile(profileId, _windowScanner.LastDetectedChromeExecutablePath, forceNewWindow: true);
        ScheduleDebouncedRefresh();
    }

    public void ActivateSpecificWindow(nint hwnd)
    {
        _launcher.ActivateWindow(hwnd);
        ScheduleDebouncedRefresh();
    }

    public void MinimizeProfileWindows(ProfileDockItemViewModel item)
    {
        foreach (var win in item.Windows)
        {
            _launcher.MinimizeWindow(win.Handle);
        }

        ScheduleDebouncedRefresh();
    }

    public ImageSource GetIconForProfile(ChromeProfileInfo profile) =>
        _iconLoader.GetProfileIcon(profile);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _reconcileTimer.Stop();
        _debounceTimer.Stop();
        FlushPendingSettingsSave();

        _winEventMonitor.RelevantWindowEventOccurred -= OnRelevantWindowEvent;
        _winEventMonitor.Dispose();

        // Always restore every hidden Chrome window back onto the Windows Taskbar upon exit.
        _coordinator.RestoreAll();
        if (_coordinator.HiddenWindowHandles.Count != 0)
        {
            _taskbarGateway.Reinitialize();
            _coordinator.RestoreAll();
        }
        _taskbarGateway.Dispose();
    }

    private static string ResolveUnifiedSettingsFilePath()
    {
        return JsonDockSettingsStore.ResolveUnifiedSettingsFilePath(AppContext.BaseDirectory);
    }

    private static bool HiddenSetsEqual(List<string>? left, List<string>? right)
    {
        var setA = new HashSet<string>(left ?? [], StringComparer.OrdinalIgnoreCase);
        var setB = new HashSet<string>(right ?? [], StringComparer.OrdinalIgnoreCase);
        return setA.SetEquals(setB);
    }

    private void ScheduleDebouncedSettingsSave()
    {
        _settingsSavePending = true;
        _saveSettingsTimer.Stop();
        _saveSettingsTimer.Start();
    }

    private void FlushPendingSettingsSave()
    {
        _saveSettingsTimer.Stop();
        if (_settingsSavePending)
        {
            _settingsSavePending = false;
            _settingsStore.Save(_settings);
        }
    }

    private void OnRelevantWindowEvent()
    {
        if (_disposed)
        {
            return;
        }

        // Coalesce rapid bursts of Win32 window events into a single UI-thread debounce schedule.
        if (Interlocked.Exchange(ref _eventCoalesceFlag, 1) != 0)
        {
            return;
        }

        if (_dispatcher.CheckAccess())
        {
            ScheduleDebouncedRefresh();
        }
        else
        {
            _dispatcher.BeginInvoke(DispatcherPriority.Normal, ScheduleDebouncedRefresh);
        }
    }

    private void ScheduleDebouncedRefresh()
    {
        if (_disposed)
        {
            return;
        }

        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    private void ReloadProfilesIfChanged(bool force)
    {
        if (!File.Exists(_localStatePath))
        {
            return;
        }

        DateTime currentWrite;
        try
        {
            currentWrite = File.GetLastWriteTimeUtc(_localStatePath);
        }
        catch
        {
            return;
        }

        if (!force && currentWrite == _lastLocalStateWriteUtc)
        {
            return;
        }

        _lastLocalStateWriteUtc = currentWrite;
        var parsed = ChromeLocalStateParser.LoadFromFile(_localStatePath);
        if (parsed.Count > 0 || _cachedProfiles.Count == 0)
        {
            _cachedProfiles = parsed;
        }
    }

    private void ReconcileViewModelsInPlace(IReadOnlyList<DockProfileSnapshot> snapshots)
    {
        var layout = _previewPlacement ?? _settings;
        var iconPx = DockLayoutCalculator.GetEffectiveIconSize(layout);
        var showLabels = DockLayoutCalculator.ShowLabels(layout);
        var isHorizontal = layout.Edge.IsHorizontal();

        var newRunningProfiles = snapshots.Count(s => s.IsRunning);
        var newRunningWindows = snapshots.Sum(s => s.WindowCount);
        var countsChanged = newRunningProfiles != RunningProfileTotal || newRunningWindows != RunningWindowTotal;
        RunningProfileTotal = newRunningProfiles;
        RunningWindowTotal = newRunningWindows;

        var previousCount = Items.Count;
        var desiredIds = new HashSet<string>(snapshots.Select(s => s.Profile.ProfileId), StringComparer.OrdinalIgnoreCase);

        for (var i = Items.Count - 1; i >= 0; i--)
        {
            if (!desiredIds.Contains(Items[i].ProfileId))
            {
                Items.RemoveAt(i);
            }
        }

        var existingById = Items.ToDictionary(vm => vm.ProfileId, StringComparer.OrdinalIgnoreCase);

        for (var targetIndex = 0; targetIndex < snapshots.Count; targetIndex++)
        {
            var snap = snapshots[targetIndex];
            var icon = _iconLoader.GetProfileIcon(snap.Profile);

            if (existingById.TryGetValue(snap.Profile.ProfileId, out var existingVm))
            {
                existingVm.UpdateFrom(snap, icon, iconPx, showLabels, isHorizontal);
                var currentIndex = Items.IndexOf(existingVm);
                if (currentIndex >= 0 && currentIndex != targetIndex)
                {
                    Items.Move(currentIndex, targetIndex);
                }
            }
            else
            {
                var created = ProfileDockItemViewModel.Create(
                    snap,
                    icon,
                    iconPx,
                    showLabels,
                    isHorizontal);
                Items.Insert(targetIndex, created);
                existingById[created.ProfileId] = created;
            }
        }

        if (countsChanged)
        {
            OnPropertyChanged(nameof(RunningProfileTotal));
            OnPropertyChanged(nameof(RunningWindowTotal));
        }

        if (previousCount != Items.Count || countsChanged)
        {
            LayoutRefreshRequested?.Invoke();
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
