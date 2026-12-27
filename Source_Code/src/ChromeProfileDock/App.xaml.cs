using System.IO;
using System.Text.Json;
using System.Threading;
using System.Windows;
using ChromeProfileDock.Core.Profiles;
using ChromeProfileDock.Interop;
using ChromeProfileDock.Services;
using ChromeProfileDock.ViewModels;
using ChromeProfileDock.Views;

namespace ChromeProfileDock;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private bool _ownsMutex;
    private DockController? _controller;
    private DockWindow? _dockWindow;
    private SystemTrayService? _trayService;
    private int _cleanedUp;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var diagnoseIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--diagnose", StringComparison.OrdinalIgnoreCase));
        if (diagnoseIndex >= 0 && diagnoseIndex + 1 < e.Args.Length)
        {
            var exitCode = RunReadOnlyDiagnostics(e.Args[diagnoseIndex + 1]);
            Shutdown(exitCode);
            return;
        }

        var exitArg = e.Args.Any(a => string.Equals(a, "--exit", StringComparison.OrdinalIgnoreCase));
        if (exitArg)
        {
            RequestRunningInstanceExit();
            Shutdown(0);
            return;
        }

        var openSettingsArg = e.Args.Any(a => string.Equals(a, "--settings", StringComparison.OrdinalIgnoreCase));

        _singleInstanceMutex = new Mutex(true, @"Local\ChromeProfileDock_SingleInstance_v1", out var createdNew);
        _ownsMutex = createdNew;
        if (!createdNew)
        {
            // Notify the already-running instance to either open Settings or reveal the edge dock.
            var msgName = openSettingsArg
                ? DockWindow.OpenSettingsBroadcastName
                : DockWindow.RevealDockBroadcastName;
            var msgId = NativeMethods.RegisterWindowMessage(msgName);
            if (msgId != 0)
            {
                // The borderless dock can miss broadcasts. Target its HWND directly, allowing
                // a little time for the first process to finish creating its window.
                for (var attempt = 0; attempt < 20; attempt++)
                {
                    var dock = NativeMethods.FindWindow(null, DockWindow.WindowTitle);
                    if (dock != 0 && NativeMethods.PostMessage(dock, msgId, 0, 0)) break;
                    Thread.Sleep(50);
                }
            }

            Shutdown(0);
            return;
        }

        DispatcherUnhandledException += (_, _) => SafeCleanup();
        AppDomain.CurrentDomain.UnhandledException += (_, _) => SafeCleanup();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => SafeCleanup();

        _controller = new DockController(Dispatcher);
        _dockWindow = new DockWindow(_controller, RequestGracefulShutdown);
        _trayService = new SystemTrayService(
            _controller,
            revealDock: () => _dockWindow.RevealDockTemporarily(),
            openSettings: () => _dockWindow.OpenSettingsDialog(),
            exitApplication: RequestGracefulShutdown);

        _controller.Start();
        _dockWindow.Show();

        if (openSettingsArg)
        {
            _dockWindow.OpenSettingsDialog();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SafeCleanup();
        base.OnExit(e);
    }

    private static void RequestRunningInstanceExit()
    {
        var msgId = NativeMethods.RegisterWindowMessage(DockWindow.ExitApplicationBroadcastName);
        if (msgId == 0)
        {
            return;
        }

        var posted = false;
        for (var attempt = 0; attempt < 40; attempt++)
        {
            var dock = NativeMethods.FindWindow(null, DockWindow.WindowTitle);
            if (dock == 0)
            {
                return;
            }

            if (!posted)
            {
                posted = NativeMethods.PostMessage(dock, msgId, 0, 0);
            }

            Thread.Sleep(50);
        }
    }

    private void RequestGracefulShutdown()
    {
        SafeCleanup();
        Shutdown(0);
    }

    private void SafeCleanup()
    {
        if (Interlocked.Exchange(ref _cleanedUp, 1) != 0)
        {
            return;
        }

        try
        {
            _trayService?.Dispose();
        }
        catch
        {
        }

        try
        {
            _controller?.Dispose();
        }
        catch
        {
        }

        try
        {
            if (_dockWindow is not null && Dispatcher.CheckAccess())
            {
                _dockWindow.AllowExplicitClose();
                if (_dockWindow.IsVisible)
                {
                    _dockWindow.Close();
                }
            }
        }
        catch
        {
        }

        try
        {
            if (_ownsMutex)
            {
                _singleInstanceMutex?.ReleaseMutex();
            }

            _singleInstanceMutex?.Dispose();
        }
        catch
        {
        }
    }

    private static int RunReadOnlyDiagnostics(string reportPath)
    {
        try
        {
            var localStatePath = ChromeLauncherService.GetDefaultLocalStatePath();
            var profiles = ChromeLocalStateParser.LoadFromFile(localStatePath);
            var scanner = new ChromeWindowScanner();
            var windows = scanner.ScanOpenChromeWindows();
            var launcher = new ChromeLauncherService();
            var iconLoader = new ProfileIconLoader();
            var knownIds = profiles.Select(p => p.ProfileId).ToList();

            var loadedIcons = profiles.Count(p => iconLoader.GetProfileIcon(p).Width > 0);
            var matches = windows.Select(w => ChromeAumiMatcher.MatchWindow(w, knownIds, excludePwaApps: true)).ToList();
            var monitors = MonitorService.GetMonitors()
                .Select(m =>
                {
                    var metrics = MonitorService.GetMonitorMetrics(m);
                    return new
                    {
                        m.DeviceName,
                        m.DisplayLabel,
                        m.IsPrimary,
                        metrics.ScaleX,
                        metrics.ScaleY,
                        DipWidth = metrics.DipWorkingArea.Width,
                        DipHeight = metrics.DipWorkingArea.Height
                    };
                })
                .ToList();

            var summary = new
            {
                TimestampUtc = DateTime.UtcNow,
                ChromeExecutable = launcher.ResolveChromeExecutable(scanner.LastDetectedChromeExecutablePath),
                DiscoveredProfileCount = profiles.Count,
                LoadedProfileIconCount = loadedIcons,
                ScannedChromeWindowCount = windows.Count,
                ManagedBrowserWindowCount = matches.Count(m => m.ShouldManage),
                ExcludedPwaWindowCount = matches.Count(m => m.IsPwaApp && !m.ShouldManage),
                DistinctActiveProfiles = matches.Where(m => m.ShouldManage).Select(m => m.ProfileId).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList(),
                Monitors = monitors
            };

            var dir = Path.GetDirectoryName(Path.GetFullPath(reportPath));
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(reportPath, JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        catch
        {
            return 1;
        }
    }
}
