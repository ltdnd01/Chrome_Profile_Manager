using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Core.Profiles;

namespace ChromeProfileDock.Core.Taskbar;

public interface ITaskbarGateway
{
    bool HideWindowFromTaskbar(nint hwnd);
    bool ShowWindowOnTaskbar(nint hwnd);
    bool IsValidWindow(nint hwnd);
    void Reinitialize();
}

public sealed record ChromeWindowEntry(
    nint Handle,
    string ProfileId,
    string Title,
    bool IsMinimized,
    bool IsForeground);

public sealed record DockProfileSnapshot(
    ChromeProfileInfo Profile,
    IReadOnlyList<ChromeWindowEntry> Windows)
{
    public bool IsRunning => Windows.Count > 0;
    public int WindowCount => Windows.Count;
    public bool HasForegroundWindow => Windows.Any(w => w.IsForeground);
}

public enum WindowActionKind
{
    LaunchProfile,
    ActivateWindow,
    MinimizeWindow
}

public readonly record struct WindowClickDecision(WindowActionKind Kind, nint TargetHandle);

public sealed class ChromeTaskbarCoordinator(ITaskbarGateway gateway)
{
    private const int InitialHideConfirmationPasses = 3;
    private const int PeriodicHideReconfirmInterval = 4;

    private readonly ITaskbarGateway _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
    private readonly Dictionary<nint, int> _hiddenHandlePasses = [];
    private readonly Dictionary<nint, long> _windowCreationOrder = [];
    private long _nextWindowSequence;

    public IReadOnlyCollection<nint> HiddenWindowHandles => _hiddenHandlePasses.Keys;

    public IReadOnlyList<DockProfileSnapshot> Synchronize(
        IReadOnlyList<ChromeProfileInfo> discoveredProfiles,
        IReadOnlyList<ChromeWindowMetadata> scannedWindows,
        DockSettings settings)
    {
        ArgumentNullException.ThrowIfNull(discoveredProfiles);
        ArgumentNullException.ThrowIfNull(scannedWindows);
        ArgumentNullException.ThrowIfNull(settings);

        var knownIds = discoveredProfiles.Select(p => p.ProfileId).ToList();
        var windowsByProfile = new Dictionary<string, List<ChromeWindowEntry>>(StringComparer.OrdinalIgnoreCase);
        var dynamicProfiles = new Dictionary<string, ChromeProfileInfo>(StringComparer.OrdinalIgnoreCase);
        var activeManagedHandles = new HashSet<nint>();

        foreach (var win in scannedWindows)
        {
            var match = ChromeAumiMatcher.MatchWindow(win, knownIds, settings.ExcludePwaApps);
            if (!match.ShouldManage)
            {
                _windowCreationOrder.Remove(win.Handle);
                continue;
            }

            activeManagedHandles.Add(win.Handle);
            if (!_windowCreationOrder.ContainsKey(win.Handle))
            {
                _windowCreationOrder[win.Handle] = ++_nextWindowSequence;
            }

            if (settings.HideFromTaskbar)
            {
                var passes = _hiddenHandlePasses.GetValueOrDefault(win.Handle, 0);
                // Re-apply DeleteTab on initial passes and periodically so fullscreen exits or download
                // progress overlays never leave a stray button stuck on the Windows Taskbar.
                if (passes < InitialHideConfirmationPasses || (passes % PeriodicHideReconfirmInterval) == 0)
                {
                    if (_gateway.HideWindowFromTaskbar(win.Handle))
                    {
                        _hiddenHandlePasses[win.Handle] = passes + 1;
                    }
                }
                else
                {
                    _hiddenHandlePasses[win.Handle] = passes + 1;
                }
            }

            if (!windowsByProfile.TryGetValue(match.ProfileId, out var bucket))
            {
                bucket = [];
                windowsByProfile[match.ProfileId] = bucket;
            }

            bucket.Add(new ChromeWindowEntry(
                Handle: win.Handle,
                ProfileId: match.ProfileId,
                Title: CleanWindowTitle(win.Title),
                IsMinimized: win.IsMinimized,
                IsForeground: win.IsForeground));

            if (!discoveredProfiles.Any(p => string.Equals(p.ProfileId, match.ProfileId, StringComparison.OrdinalIgnoreCase)) &&
                !dynamicProfiles.ContainsKey(match.ProfileId))
            {
                dynamicProfiles[match.ProfileId] = BuildDynamicProfile(match.ProfileId, win);
            }
        }

        // Sort each profile's windows by stable first-seen order rather than Win32 EnumWindows Z-order
        // so cycling 3+ windows reaches every window deterministically and context menu numbering never jumps.
        foreach (var bucket in windowsByProfile.Values)
        {
            bucket.Sort((a, b) =>
                _windowCreationOrder.GetValueOrDefault(a.Handle).CompareTo(_windowCreationOrder.GetValueOrDefault(b.Handle)));
        }

        if (!settings.HideFromTaskbar)
        {
            RestoreAll();
        }
        else
        {
            RestoreUnmanagedHandles(activeManagedHandles);
        }

        PruneClosedWindowOrder(activeManagedHandles);

        return BuildOrderedSnapshots(discoveredProfiles, dynamicProfiles, windowsByProfile, settings);
    }

    public void OnTaskbarRecreated()
    {
        _gateway.Reinitialize();

        foreach (var handle in _hiddenHandlePasses.Keys.ToList())
        {
            _hiddenHandlePasses[handle] = 0;
        }
    }

    public void RestoreAll() => RestoreUnmanagedHandles(null);

    public static WindowClickDecision DecidePrimaryClick(IReadOnlyList<ChromeWindowEntry> profileWindows)
    {
        ArgumentNullException.ThrowIfNull(profileWindows);

        if (profileWindows.Count == 0)
        {
            return new WindowClickDecision(WindowActionKind.LaunchProfile, 0);
        }

        if (profileWindows.Count == 1)
        {
            var only = profileWindows[0];
            return only.IsForeground && !only.IsMinimized
                ? new WindowClickDecision(WindowActionKind.MinimizeWindow, only.Handle)
                : new WindowClickDecision(WindowActionKind.ActivateWindow, only.Handle);
        }

        var foregroundIndex = -1;
        for (var i = 0; i < profileWindows.Count; i++)
        {
            if (profileWindows[i].IsForeground)
            {
                foregroundIndex = i;
                break;
            }
        }

        if (foregroundIndex >= 0)
        {
            var nextIndex = (foregroundIndex + 1) % profileWindows.Count;
            return new WindowClickDecision(WindowActionKind.ActivateWindow, profileWindows[nextIndex].Handle);
        }

        var preferred = profileWindows.FirstOrDefault(w => !w.IsMinimized) ?? profileWindows[0];
        return new WindowClickDecision(WindowActionKind.ActivateWindow, preferred.Handle);
    }

    private void RestoreUnmanagedHandles(HashSet<nint>? activeManagedHandles)
    {
        foreach (var handle in _hiddenHandlePasses.Keys.ToList())
        {
            if (activeManagedHandles?.Contains(handle) == true)
            {
                continue;
            }

            // Keep a failed AddTab tracked so the next scan can retry while Explorer recovers.
            if (!_gateway.IsValidWindow(handle) || _gateway.ShowWindowOnTaskbar(handle))
            {
                _hiddenHandlePasses.Remove(handle);
            }
        }
    }

    private void PruneClosedWindowOrder(HashSet<nint> activeManagedHandles)
    {
        foreach (var handle in _windowCreationOrder.Keys.ToList())
        {
            if (!activeManagedHandles.Contains(handle))
            {
                _windowCreationOrder.Remove(handle);
            }
        }
    }

    private static List<DockProfileSnapshot> BuildOrderedSnapshots(
        IReadOnlyList<ChromeProfileInfo> discoveredProfiles,
        Dictionary<string, ChromeProfileInfo> dynamicProfiles,
        Dictionary<string, List<ChromeWindowEntry>> windowsByProfile,
        DockSettings settings)
    {
        var hiddenIds = new HashSet<string>(settings.HiddenProfileIds ?? [], StringComparer.OrdinalIgnoreCase);
        var candidateProfiles = new List<ChromeProfileInfo>(discoveredProfiles.Count + dynamicProfiles.Count);

        foreach (var profile in discoveredProfiles)
        {
            var isRunning = windowsByProfile.TryGetValue(profile.ProfileId, out var list) && list.Count > 0;
            if (!isRunning && (settings.ShowOnlyRunningProfiles || hiddenIds.Contains(profile.ProfileId)))
            {
                continue;
            }

            candidateProfiles.Add(profile);
        }

        foreach (var dynamicProfile in dynamicProfiles.Values
            .OrderBy(p => p.IsSyntheticFallback ? 1 : 0)
            .ThenBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase))
        {
            if (windowsByProfile.TryGetValue(dynamicProfile.ProfileId, out var list) && list.Count > 0)
            {
                candidateProfiles.Add(dynamicProfile);
            }
        }

        var orderedProfiles = ChromeProfileOrderer.OrderProfiles(candidateProfiles, settings.ProfileOrder);
        var snapshots = new List<DockProfileSnapshot>(orderedProfiles.Count);

        foreach (var profile in orderedProfiles)
        {
            var openWindows = windowsByProfile.TryGetValue(profile.ProfileId, out var list)
                ? list
                : [];
            snapshots.Add(new DockProfileSnapshot(profile, openWindows));
        }

        return snapshots;
    }

    private static ChromeProfileInfo BuildDynamicProfile(string profileId, ChromeWindowMetadata sampleWindow)
    {
        if (string.Equals(profileId, ChromeProfileInfo.FallbackProfileId, StringComparison.OrdinalIgnoreCase))
        {
            return ChromeProfileInfo.CreateFallback();
        }

        var label = sampleWindow.RelaunchDisplayName;
        if (!string.IsNullOrWhiteSpace(label) && label.EndsWith(" - Chrome", StringComparison.OrdinalIgnoreCase))
        {
            label = label[..^9].Trim();
        }

        var iconPath = SanitizeLocalIconResourcePath(sampleWindow.RelaunchIconResource);

        return new ChromeProfileInfo(
            ProfileId: profileId,
            DisplayName: string.IsNullOrWhiteSpace(label) ? profileId : label,
            AccountName: null,
            HighlightColorArgb: ChromeProfileInfo.DefaultAccentArgb,
            IconPath: iconPath,
            AvatarPicturePath: null,
            ActiveTime: 0);
    }

    private static string? SanitizeLocalIconResourcePath(string? rawResource)
    {
        if (string.IsNullOrWhiteSpace(rawResource))
        {
            return null;
        }

        var cleaned = rawResource.Trim().Trim('"');
        var comma = cleaned.LastIndexOf(',');
        if (comma > 0)
        {
            cleaned = cleaned[..comma].Trim().Trim('"');
        }

        // Reject UNC network paths and drive-relative paths to prevent SMB/NTLM leaks or arbitrary path probing.
        if (cleaned.StartsWith(@"\\", StringComparison.Ordinal) ||
            !Path.IsPathFullyQualified(cleaned) ||
            !cleaned.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return cleaned;
    }

    private static string CleanWindowTitle(string rawTitle)
    {
        if (string.IsNullOrWhiteSpace(rawTitle))
        {
            return "Google Chrome";
        }

        const string suffix = " - Google Chrome";
        return rawTitle.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            ? rawTitle[..^suffix.Length].Trim()
            : rawTitle.Trim();
    }
}
