using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Services;

namespace ChromeProfileDock.Interop;

public sealed class ChromeWindowScanner
{
    public string? LastDetectedChromeExecutablePath { get; private set; }

    public IReadOnlyList<ChromeWindowMetadata> ScanOpenChromeWindows()
    {
        var results = new List<ChromeWindowMetadata>();
        var processCache = new Dictionary<uint, (bool IsTrustedChrome, string? ExePath)>();
        var foregroundHwnd = NativeMethods.GetForegroundWindow();
        var classBuffer = new StringBuilder(64);

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hwnd))
            {
                return true;
            }

            if (NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER) != 0)
            {
                return true;
            }

            var exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0)
            {
                return true;
            }

            // Require a standard minimizable browser top-level window so non-minimizable helper popups
            // (Picture-in-Picture, transient Chrome bubbles) are left untouched.
            var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE);
            if ((style & NativeMethods.WS_MINIMIZEBOX) == 0)
            {
                return true;
            }

            classBuffer.Clear();
            NativeMethods.GetClassName(hwnd, classBuffer, classBuffer.Capacity);
            if (!classBuffer.ToString().Equals("Chrome_WidgetWin_1", StringComparison.Ordinal))
            {
                return true;
            }

            // Keep windows with DWM_CLOAKED_SHELL (windows on another Virtual Desktop) so switching
            // Virtual Desktops never drops tracked Chrome profiles or re-exposes them on the Taskbar;
            // only skip windows cloaked directly by the application itself.
            if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0 &&
                (cloaked & ~NativeMethods.DWM_CLOAKED_SHELL) != 0)
            {
                return true;
            }

            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0)
            {
                return true;
            }

            if (!processCache.TryGetValue(pid, out var procInfo))
            {
                procInfo = InspectProcess(pid);
                processCache[pid] = procInfo;
            }

            if (!procInfo.IsTrustedChrome)
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(procInfo.ExePath))
            {
                LastDetectedChromeExecutablePath = procInfo.ExePath;
            }

            var titleLength = NativeMethods.GetWindowTextLength(hwnd);
            var windowTitle = "Google Chrome";
            if (titleLength > 0)
            {
                var titleBuilder = new StringBuilder(titleLength + 2);
                NativeMethods.GetWindowText(hwnd, titleBuilder, titleBuilder.Capacity);
                windowTitle = titleBuilder.ToString();
            }

            var (aumi, relaunchCmd, relaunchIcon, relaunchName) = ReadWindowProperties(hwnd);

            results.Add(new ChromeWindowMetadata(
                Handle: hwnd,
                Title: windowTitle,
                AppUserModelId: aumi,
                RelaunchCommand: relaunchCmd,
                RelaunchIconResource: relaunchIcon,
                RelaunchDisplayName: relaunchName,
                IsMinimized: NativeMethods.IsIconic(hwnd),
                IsForeground: hwnd == foregroundHwnd));

            return true;
        }, 0);

        return results;
    }

    private static (bool IsTrustedChrome, string? ExePath) InspectProcess(uint pid)
    {
        var hProcess = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == 0)
        {
            return (false, null);
        }

        try
        {
            var buffer = new StringBuilder(512);
            var size = buffer.Capacity;
            if (!NativeMethods.QueryFullProcessImageName(hProcess, 0, buffer, ref size))
            {
                return (false, null);
            }

            var fullPath = buffer.ToString();
            var isTrusted = ChromeLauncherService.IsTrustedGoogleChromePath(fullPath);
            return (isTrusted, isTrusted ? fullPath : null);
        }
        finally
        {
            NativeMethods.CloseHandle(hProcess);
        }
    }

    private static (string? Aumi, string? RelaunchCmd, string? RelaunchIcon, string? RelaunchName) ReadWindowProperties(nint hwnd)
    {
        var iid = NativeMethods.IID_IPropertyStore;
        if (NativeMethods.SHGetPropertyStoreForWindow(hwnd, ref iid, out var store) != 0 || store is null)
        {
            return (null, null, null, null);
        }

        try
        {
            var aumi = ReadPropertyString(store, NativeMethods.PKEY_AppUserModel_ID);
            var cmd = ReadPropertyString(store, NativeMethods.PKEY_AppUserModel_RelaunchCommand);
            var icon = ReadPropertyString(store, NativeMethods.PKEY_AppUserModel_RelaunchIconResource);
            var name = ReadPropertyString(store, NativeMethods.PKEY_AppUserModel_RelaunchDisplayNameResource);
            return (aumi, cmd, icon, name);
        }
        finally
        {
            if (Marshal.IsComObject(store))
            {
                Marshal.FinalReleaseComObject(store);
            }
        }
    }

    private static string? ReadPropertyString(NativeMethods.IPropertyStore store, NativeMethods.PROPERTYKEY key)
    {
        if (store.GetValue(ref key, out var pv) != 0)
        {
            return null;
        }

        try
        {
            if (pv.vt == 0)
            {
                return null;
            }

            if (NativeMethods.PropVariantToStringAlloc(ref pv, out var strPtr) == 0 && strPtr != 0)
            {
                try
                {
                    var text = Marshal.PtrToStringUni(strPtr);
                    return string.IsNullOrWhiteSpace(text) ? null : text;
                }
                finally
                {
                    Marshal.FreeCoTaskMem(strPtr);
                }
            }

            return null;
        }
        finally
        {
            NativeMethods.PropVariantClear(ref pv);
        }
    }
}
