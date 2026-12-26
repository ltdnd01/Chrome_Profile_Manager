using System.Drawing;
using System.Drawing.Drawing2D;
using ChromeProfileDock.Core.Models;
using ChromeProfileDock.ViewModels;

namespace ChromeProfileDock.Services;

public sealed class SystemTrayService : IDisposable
{
    private readonly DockController _controller;
    private readonly Action _revealDock;
    private readonly Action _openSettings;
    private readonly Action _exitApplication;
    private readonly System.Windows.Forms.NotifyIcon _notifyIcon;
    private readonly System.Windows.Forms.ContextMenuStrip _contextMenu;
    private readonly Font _boldMenuFont;
    private readonly Icon _trayIcon;

    private readonly System.Windows.Forms.ToolStripMenuItem _floatingItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _edgeTopItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _edgeBottomItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _edgeLeftItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _edgeRightItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _autoHideItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _hideTaskbarItem;

    private bool _disposed;

    public SystemTrayService(
        DockController controller,
        Action revealDock,
        Action openSettings,
        Action exitApplication)
    {
        _controller = controller;
        _revealDock = revealDock;
        _openSettings = openSettings;
        _exitApplication = exitApplication;

        _trayIcon = CreateDynamicTrayIcon();
        _contextMenu = new System.Windows.Forms.ContextMenuStrip();
        _boldMenuFont = new Font(_contextMenu.Font, FontStyle.Bold);

        var revealItem = new System.Windows.Forms.ToolStripMenuItem("Hiện thanh Dock Chrome")
        {
            Font = _boldMenuFont
        };
        revealItem.Click += (_, _) => _revealDock();
        _contextMenu.Items.Add(revealItem);

        var edgeMenu = new System.Windows.Forms.ToolStripMenuItem("Vị trí Dock");
        _edgeTopItem = CreateEdgeItem("⬆ Sát mép trên (Top)", DockEdge.Top);
        _edgeBottomItem = CreateEdgeItem("⬇ Sát mép dưới (Bottom)", DockEdge.Bottom);
        _edgeLeftItem = CreateEdgeItem("⬅ Sát mép trái (Left)", DockEdge.Left);
        _edgeRightItem = CreateEdgeItem("➡ Sát mép phải (Right)", DockEdge.Right);
        _floatingItem = CreateEdgeItem("Tự do", DockEdge.Floating);
        edgeMenu.DropDownItems.AddRange([_edgeTopItem, _edgeBottomItem, _edgeLeftItem, _edgeRightItem, _floatingItem]);
        _contextMenu.Items.Add(edgeMenu);

        _autoHideItem = new System.Windows.Forms.ToolStripMenuItem("Tự ẩn khi không rê chuột (Auto-hide)");
        _autoHideItem.Click += (_, _) => _controller.ToggleAutoHide();
        _contextMenu.Items.Add(_autoHideItem);

        _hideTaskbarItem = new System.Windows.Forms.ToolStripMenuItem("Ẩn cửa sổ Chrome khỏi Taskbar");
        _hideTaskbarItem.Click += (_, _) => _controller.ToggleTaskbarHiding();
        _contextMenu.Items.Add(_hideTaskbarItem);

        _contextMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        var settingsItem = new System.Windows.Forms.ToolStripMenuItem("Cài đặt (Settings)...");
        settingsItem.Click += (_, _) => _openSettings();
        _contextMenu.Items.Add(settingsItem);

        var restoreItem = new System.Windows.Forms.ToolStripMenuItem("Khôi phục tất cả lên Taskbar ngay");
        restoreItem.Click += (_, _) => _controller.RestoreAllWindowsToTaskbar(pauseHiding: true);
        _contextMenu.Items.Add(restoreItem);

        _contextMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        var exitItem = new System.Windows.Forms.ToolStripMenuItem("Thoát (Tự động trả lại Taskbar)");
        exitItem.Click += (_, _) => _exitApplication();
        _contextMenu.Items.Add(exitItem);

        _contextMenu.Opening += OnContextMenuOpening;

        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = _trayIcon,
            Text = "Chrome Profile Dock (Nhấp trái để hiện Dock / Chuột phải mở cài đặt)",
            Visible = true,
            ContextMenuStrip = _contextMenu
        };

        _notifyIcon.MouseUp += (_, e) =>
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Left)
            {
                _revealDock();
            }
        };
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _contextMenu.Opening -= OnContextMenuOpening;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();
        _boldMenuFont.Dispose();
        _trayIcon.Dispose();
    }

    private void OnContextMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        var s = _controller.Settings;
        _edgeTopItem.Checked = s.Edge == DockEdge.Top;
        _edgeBottomItem.Checked = s.Edge == DockEdge.Bottom;
        _edgeLeftItem.Checked = s.Edge == DockEdge.Left;
        _edgeRightItem.Checked = s.Edge == DockEdge.Right;
        _floatingItem.Checked = s.Edge == DockEdge.Floating;
        _autoHideItem.Enabled = !_floatingItem.Checked;
        _autoHideItem.Checked = s.AutoHide && _autoHideItem.Enabled;
        _hideTaskbarItem.Checked = s.HideFromTaskbar;
    }

    private System.Windows.Forms.ToolStripMenuItem CreateEdgeItem(string text, DockEdge edge)
    {
        var item = new System.Windows.Forms.ToolStripMenuItem(text);
        item.Click += (_, _) =>
        {
            _controller.SetEdge(edge);
            // A tray selection can move the dock without a MouseLeave event to arm auto-hide.
            _revealDock();
        };
        return item;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(nint hIcon);

    private static Icon CreateDynamicTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(Color.FromArgb(255, 24, 30, 42));
            using var borderPen = new Pen(Color.FromArgb(255, 56, 189, 248), 2.2f);
            g.FillEllipse(bgBrush, 2, 2, 28, 28);
            g.DrawEllipse(borderPen, 2, 2, 28, 28);

            using var dot1 = new SolidBrush(Color.FromArgb(255, 56, 189, 248));
            using var dot2 = new SolidBrush(Color.FromArgb(255, 52, 211, 153));
            using var dot3 = new SolidBrush(Color.FromArgb(255, 251, 191, 36));
            g.FillEllipse(dot1, 8, 9, 6, 6);
            g.FillEllipse(dot2, 18, 9, 6, 6);
            g.FillEllipse(dot3, 13, 18, 6, 6);
        }

        var hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }
}
