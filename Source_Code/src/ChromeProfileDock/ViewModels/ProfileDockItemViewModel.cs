using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using ChromeProfileDock.Core.Taskbar;

namespace ChromeProfileDock.ViewModels;

public sealed class ProfileDockItemViewModel : INotifyPropertyChanged
{
    private static readonly System.Windows.Media.Brush ForegroundIndicatorBrush = CreateFrozenBrush(255, 56, 189, 248);
    private static readonly System.Windows.Media.Brush RunningIndicatorBrush = CreateFrozenBrush(255, 52, 211, 153);
    private static readonly System.Windows.Media.Brush ForegroundCardBrush = CreateFrozenBrush(210, 30, 45, 61);

    private string _displayName = string.Empty;
    private string? _accountName;
    private ImageSource _icon = null!;
    private int _iconPixelSize;
    private bool _showLabel;
    private bool _isHorizontalDock;
    private IReadOnlyList<ChromeWindowEntry> _windows = [];

    public required string ProfileId { get; init; }

    public string DisplayName
    {
        get => _displayName;
        private set
        {
            if (_displayName != value)
            {
                _displayName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TooltipHeader));
            }
        }
    }

    public string? AccountName
    {
        get => _accountName;
        private set
        {
            if (_accountName != value)
            {
                _accountName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TooltipHeader));
            }
        }
    }

    public ImageSource Icon
    {
        get => _icon;
        private set
        {
            if (!ReferenceEquals(_icon, value))
            {
                _icon = value;
                OnPropertyChanged();
            }
        }
    }

    public int IconPixelSize
    {
        get => _iconPixelSize;
        private set
        {
            if (_iconPixelSize != value)
            {
                _iconPixelSize = value;
                OnPropertyChanged();
            }
        }
    }

    public bool ShowLabel
    {
        get => _showLabel;
        private set
        {
            if (_showLabel != value)
            {
                _showLabel = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LabelVisibility));
            }
        }
    }

    public bool IsHorizontalDock
    {
        get => _isHorizontalDock;
        private set
        {
            if (_isHorizontalDock != value)
            {
                _isHorizontalDock = value;
                OnPropertyChanged();
            }
        }
    }

    public IReadOnlyList<ChromeWindowEntry> Windows => _windows;

    public int WindowCount => _windows.Count;
    public bool IsRunning => _windows.Count > 0;
    public bool HasMultipleWindows => _windows.Count > 1;
    public bool HasForegroundWindow => _windows.Any(w => w.IsForeground);

    public Visibility LabelVisibility => ShowLabel ? Visibility.Visible : Visibility.Collapsed;
    public Visibility MultiWindowBadgeVisibility => HasMultipleWindows ? Visibility.Visible : Visibility.Collapsed;

    public string WindowCountText => _windows.Count > 9 ? "9+" : _windows.Count.ToString();

    public System.Windows.Media.Brush IndicatorBrush =>
        HasForegroundWindow
            ? ForegroundIndicatorBrush
            : IsRunning
                ? RunningIndicatorBrush
                : System.Windows.Media.Brushes.Transparent;

    public System.Windows.Media.Brush CardBackgroundBrush =>
        HasForegroundWindow
            ? ForegroundCardBrush
            : System.Windows.Media.Brushes.Transparent;

    public string TooltipHeader =>
        string.IsNullOrWhiteSpace(AccountName)
            ? DisplayName
            : $"{DisplayName} ({AccountName})";

    public string TooltipStatus
    {
        get
        {
            if (_windows.Count == 0)
            {
                return "Chưa mở — Nhấp chuột trái để khởi chạy profile này";
            }

            if (_windows.Count == 1)
            {
                return $"Đang mở: {_windows[0].Title}\n(Chuột trái: chuyển tới/thu nhỏ • Chuột giữa: mở cửa sổ mới)";
            }

            var preview = string.Join("\n• ", _windows.Take(4).Select(w => w.Title));
            return $"Đang mở {_windows.Count} cửa sổ:\n• {preview}\n(Chuột trái: xoay vòng cửa sổ • Chuột phải: chọn cửa sổ cụ thể)";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public static ProfileDockItemViewModel Create(
        DockProfileSnapshot snapshot,
        ImageSource icon,
        int iconPixelSize,
        bool showLabel,
        bool isHorizontalDock)
    {
        var vm = new ProfileDockItemViewModel
        {
            ProfileId = snapshot.Profile.ProfileId
        };
        vm.UpdateFrom(snapshot, icon, iconPixelSize, showLabel, isHorizontalDock);
        return vm;
    }

    public void UpdateFrom(
        DockProfileSnapshot snapshot,
        ImageSource icon,
        int iconPixelSize,
        bool showLabel,
        bool isHorizontalDock)
    {
        DisplayName = snapshot.Profile.DisplayName;
        AccountName = snapshot.Profile.AccountName;
        Icon = icon;
        IconPixelSize = iconPixelSize;
        ShowLabel = showLabel;
        IsHorizontalDock = isHorizontalDock;

        if (!WindowsSequenceEqual(_windows, snapshot.Windows))
        {
            _windows = snapshot.Windows;
            OnPropertyChanged(nameof(Windows));
            OnPropertyChanged(nameof(WindowCount));
            OnPropertyChanged(nameof(IsRunning));
            OnPropertyChanged(nameof(HasMultipleWindows));
            OnPropertyChanged(nameof(HasForegroundWindow));
            OnPropertyChanged(nameof(MultiWindowBadgeVisibility));
            OnPropertyChanged(nameof(WindowCountText));
            OnPropertyChanged(nameof(IndicatorBrush));
            OnPropertyChanged(nameof(CardBackgroundBrush));
            OnPropertyChanged(nameof(TooltipStatus));
        }
    }

    private static bool WindowsSequenceEqual(IReadOnlyList<ChromeWindowEntry> left, IReadOnlyList<ChromeWindowEntry> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (left[i] != right[i])
            {
                return false;
            }
        }

        return true;
    }

    private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
