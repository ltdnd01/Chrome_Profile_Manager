using System.Text;

namespace ChromeProfileDock.Interop;

public sealed class WinEventMonitor : IDisposable
{
    private readonly NativeMethods.WinEventDelegate _callbackDelegate;
    private readonly StringBuilder _reusableClassBuffer = new(64);
    private readonly List<nint> _hookHandles = [];
    private int _hookOwnerThreadId;
    private bool _disposed;

    public event Action? RelevantWindowEventOccurred;

    public WinEventMonitor()
    {
        _callbackDelegate = OnWinEvent;
    }

    public void Start()
    {
        if (_hookHandles.Count > 0 || _disposed)
        {
            return;
        }

        _hookOwnerThreadId = Environment.CurrentManagedThreadId;
        const uint flags = NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS;

        AddHook(NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND, flags);
        AddHook(NativeMethods.EVENT_SYSTEM_MINIMIZESTART, NativeMethods.EVENT_SYSTEM_MINIMIZEEND, flags);
        AddHook(NativeMethods.EVENT_OBJECT_CREATE, NativeMethods.EVENT_OBJECT_HIDE, flags);
        AddHook(NativeMethods.EVENT_OBJECT_NAMECHANGE, NativeMethods.EVENT_OBJECT_NAMECHANGE, flags);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // Win32 requires UnhookWinEvent to run on the same thread that installed SetWinEventHook.
        if (Environment.CurrentManagedThreadId == _hookOwnerThreadId)
        {
            foreach (var handle in _hookHandles)
            {
                if (handle != 0)
                {
                    NativeMethods.UnhookWinEvent(handle);
                }
            }
        }

        _hookHandles.Clear();
    }

    private void AddHook(uint eventMin, uint eventMax, uint flags)
    {
        var hook = NativeMethods.SetWinEventHook(eventMin, eventMax, 0, _callbackDelegate, 0, 0, flags);
        if (hook != 0)
        {
            _hookHandles.Add(hook);
        }
    }

    private void OnWinEvent(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (_disposed ||
            hwnd == 0 ||
            idObject != NativeMethods.OBJID_WINDOW ||
            idChild != NativeMethods.CHILDID_SELF)
        {
            return;
        }

        if (eventType == NativeMethods.EVENT_SYSTEM_FOREGROUND)
        {
            RelevantWindowEventOccurred?.Invoke();
            return;
        }

        // Ignore owned child popups and tooltips before inspecting class name.
        if (NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER) != 0)
        {
            return;
        }

        _reusableClassBuffer.Clear();
        var len = NativeMethods.GetClassName(hwnd, _reusableClassBuffer, _reusableClassBuffer.Capacity);
        if (len == 18 && _reusableClassBuffer.ToString().Equals("Chrome_WidgetWin_1", StringComparison.Ordinal))
        {
            RelevantWindowEventOccurred?.Invoke();
        }
    }
}
