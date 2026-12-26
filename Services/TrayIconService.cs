using System;
using System.Drawing;
using System.Windows.Forms;

namespace OpenShortcut.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly Icon _icon;
    private bool _disposed;

    public TrayIconService(Action openSettings, Action exitApplication)
    {
        Icon? extracted = null;
        try
        {
            string? processPath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(processPath))
            {
                extracted = Icon.ExtractAssociatedIcon(processPath);
            }
        }
        catch
        {
            extracted = null;
        }

        _icon = extracted ?? (Icon)SystemIcons.Application.Clone();

        _menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            Font = new Font("Segoe UI", 9.5f)
        };

        var openItem = new ToolStripMenuItem("Ayarları aç")
        {
            Font = new Font(_menu.Font, FontStyle.Bold)
        };
        openItem.Click += (_, _) => openSettings();

        var exitItem = new ToolStripMenuItem("Çıkış");
        exitItem.Click += (_, _) => exitApplication();

        _menu.Items.Add(openItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "Open Shortcut — Shift + Shift",
            ContextMenuStrip = _menu,
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                openSettings();
            }
        };
    }

    public void ShowError(string title, string message)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _notifyIcon.BalloonTipTitle = title;
            _notifyIcon.BalloonTipText = message;
            _notifyIcon.BalloonTipIcon = ToolTipIcon.Warning;
            _notifyIcon.ShowBalloonTip(4000);
        }
        catch
        {
            // Notifications are best-effort.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }
}
