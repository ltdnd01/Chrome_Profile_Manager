using System.Runtime.InteropServices;
using ChromeProfileDock.Core.Taskbar;

namespace ChromeProfileDock.Interop;

public sealed class TaskbarListGateway : ITaskbarGateway, IDisposable
{
    private const uint COINIT_APARTMENTTHREADED = 0x2;
    private readonly int _ownerThreadId;
    private NativeMethods.ITaskbarList? _taskbarList;
    private bool _disposed;

    public TaskbarListGateway()
    {
        _ownerThreadId = Environment.CurrentManagedThreadId;
        InitializeComInstance();
    }

    public bool HideWindowFromTaskbar(nint hwnd)
    {
        if (hwnd == 0 || !NativeMethods.IsWindow(hwnd))
        {
            return false;
        }

        if (Environment.CurrentManagedThreadId != _ownerThreadId)
        {
            return false;
        }

        return UpdateTaskbar(hwnd, hide: true);
    }

    public bool ShowWindowOnTaskbar(nint hwnd)
    {
        if (hwnd == 0 || !NativeMethods.IsWindow(hwnd))
        {
            return false;
        }

        // During emergency ProcessExit or background UnhandledException, avoid marshaling back to a stopped
        // STA UI pump (which would deadlock); create an independent thread-local COM instance instead.
        if (Environment.CurrentManagedThreadId != _ownerThreadId)
        {
            return TryEmergencyRestoreOnCurrentThread(hwnd);
        }

        return UpdateTaskbar(hwnd, hide: false);
    }

    private bool UpdateTaskbar(nint hwnd, bool hide)
    {
        EnsureInitialized();
        if (_taskbarList is null) return false;

        try
        {
            var result = hide ? _taskbarList.DeleteTab(hwnd) : _taskbarList.AddTab(hwnd);
            if (result >= 0) return true;
        }
        catch (COMException)
        {
            // The shell can disconnect before TaskbarCreated is delivered.
        }

        ReleaseComInstance();
        return false;
    }

    public bool IsValidWindow(nint hwnd) => hwnd != 0 && NativeMethods.IsWindow(hwnd);

    public void Reinitialize()
    {
        if (Environment.CurrentManagedThreadId != _ownerThreadId)
        {
            return;
        }

        ReleaseComInstance();
        InitializeComInstance();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Environment.CurrentManagedThreadId == _ownerThreadId)
        {
            ReleaseComInstance();
        }
        else
        {
            _taskbarList = null;
        }
    }

    private static bool TryEmergencyRestoreOnCurrentThread(nint hwnd)
    {
        var hrCoInit = NativeMethods.CoInitializeEx(0, COINIT_APARTMENTTHREADED);
        var shouldUninit = hrCoInit is 0 or 1;
        try
        {
            var localCom = (NativeMethods.ITaskbarList)new NativeMethods.TaskbarListComObject();
            try
            {
                return localCom.HrInit() >= 0 && localCom.AddTab(hwnd) >= 0;
            }
            finally
            {
                if (Marshal.IsComObject(localCom))
                {
                    Marshal.FinalReleaseComObject(localCom);
                }
            }
        }
        catch
        {
            return false;
        }
        finally
        {
            if (shouldUninit)
            {
                NativeMethods.CoUninitialize();
            }
        }
    }

    private void EnsureInitialized()
    {
        if (_taskbarList is null && !_disposed)
        {
            InitializeComInstance();
        }
    }

    private void InitializeComInstance()
    {
        try
        {
            var comObj = (NativeMethods.ITaskbarList)new NativeMethods.TaskbarListComObject();
            if (comObj.HrInit() >= 0)
            {
                _taskbarList = comObj;
            }
            else if (Marshal.IsComObject(comObj))
            {
                Marshal.FinalReleaseComObject(comObj);
            }
        }
        catch (COMException)
        {
            _taskbarList = null;
        }
    }

    private void ReleaseComInstance()
    {
        if (_taskbarList is not null && Marshal.IsComObject(_taskbarList))
        {
            Marshal.FinalReleaseComObject(_taskbarList);
        }

        _taskbarList = null;
    }
}
