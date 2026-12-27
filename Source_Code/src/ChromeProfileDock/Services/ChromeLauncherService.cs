using System.Diagnostics;
using System.IO;
using ChromeProfileDock.Core.Models;
using ChromeProfileDock.Interop;
using Microsoft.Win32;

namespace ChromeProfileDock.Services;

public sealed class ChromeLauncherService
{
    public static string GetDefaultLocalStatePath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Google",
            "Chrome",
            "User Data",
            "Local State");

    public static bool IsTrustedGoogleChromePath(string? fullExePath)
    {
        if (string.IsNullOrWhiteSpace(fullExePath) ||
            fullExePath.StartsWith(@"\\", StringComparison.Ordinal) ||
            !string.Equals(Path.GetFileName(fullExePath), "chrome.exe", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Exclude headless/automation test browsers (Playwright/Puppeteer) and temporary download folders.
        if (fullExePath.Contains("playwright", StringComparison.OrdinalIgnoreCase) ||
            fullExePath.Contains("puppeteer", StringComparison.OrdinalIgnoreCase) ||
            fullExePath.Contains(@"\Temp\", StringComparison.OrdinalIgnoreCase) ||
            fullExePath.Contains(@"\Downloads\", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (var standard in GetStandardInstallCandidates())
        {
            if (string.Equals(fullExePath, standard, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return fullExePath.Contains(@"\Google\Chrome\", StringComparison.OrdinalIgnoreCase);
    }

    public string? ResolveChromeExecutable(string? detectedFromProcess = null)
    {
        // Always prioritize official installed Google Chrome locations before falling back to a running process path.
        foreach (var candidate in GetStandardInstallCandidates())
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe")
                ?? Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe");
            var regValue = key?.GetValue(null) as string;
            if (IsTrustedGoogleChromePath(regValue) && File.Exists(regValue))
            {
                return regValue;
            }
        }
        catch
        {
        }

        if (IsTrustedGoogleChromePath(detectedFromProcess) && File.Exists(detectedFromProcess))
        {
            return detectedFromProcess;
        }

        return null;
    }

    public bool LaunchProfile(string profileId, string? detectedChromeExe, bool forceNewWindow = false)
    {
        var chromeExe = ResolveChromeExecutable(detectedChromeExe);
        if (string.IsNullOrWhiteSpace(chromeExe))
        {
            return false;
        }

        var psi = new ProcessStartInfo
        {
            FileName = chromeExe,
            UseShellExecute = false
        };

        if (!string.Equals(profileId, ChromeProfileInfo.FallbackProfileId, StringComparison.OrdinalIgnoreCase))
        {
            psi.ArgumentList.Add($"--profile-directory={profileId}");
        }
        else
        {
            psi.ArgumentList.Add("--incognito");
        }

        if (forceNewWindow)
        {
            psi.ArgumentList.Add("--new-window");
        }

        try
        {
            Process.Start(psi);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void ActivateWindow(nint hwnd)
    {
        if (hwnd == 0 || !NativeMethods.IsWindow(hwnd))
        {
            return;
        }

        if (NativeMethods.IsIconic(hwnd))
        {
            NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
        }
        else
        {
            NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOW);
        }

        if (NativeMethods.SetForegroundWindow(hwnd))
        {
            return;
        }

        var foreground = NativeMethods.GetForegroundWindow();
        var foregroundThread = foreground != 0 ? NativeMethods.GetWindowThreadProcessId(foreground, out _) : 0;
        var currentThread = NativeMethods.GetCurrentThreadId();
        var attached = false;

        try
        {
            if (foregroundThread != 0 && foregroundThread != currentThread)
            {
                attached = NativeMethods.AttachThreadInput(currentThread, foregroundThread, true);
            }

            NativeMethods.BringWindowToTop(hwnd);
            NativeMethods.SetForegroundWindow(hwnd);
        }
        finally
        {
            if (attached)
            {
                NativeMethods.AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
    }

    public void MinimizeWindow(nint hwnd)
    {
        if (hwnd != 0 && NativeMethods.IsWindow(hwnd))
        {
            NativeMethods.ShowWindow(hwnd, NativeMethods.SW_MINIMIZE);
        }
    }

    private static string[] GetStandardInstallCandidates() =>
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Google", "Chrome", "Application", "chrome.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "Application", "chrome.exe")
    ];
}
