using System.Windows;
using Forms = System.Windows.Forms;

namespace BoomStick;

/// <summary>The handcannon next to the clock. It is there while the app is open.</summary>
public sealed class Tray : IDisposable
{
    readonly Forms.NotifyIcon icon;
    readonly Window window;

    public Tray(Window w)
    {
        window = w;
        using var s = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico")).Stream;
        icon = new() { Icon = new(s, Forms.SystemInformation.SmallIconSize), Text = "BoomStick", ContextMenuStrip = new() };
        icon.ContextMenuStrip.Items.Add("Open BoomStick", null, (_, _) => Show());
        icon.ContextMenuStrip.Items.Add("Exit", null, (_, _) => { if (window.OwnedWindows.Count == 0) { Show(); window.Close(); } });
        icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Show(); };
        icon.BalloonTipClicked += (_, _) => Show();
        icon.Visible = true;
    }

    void Show()
    {
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    /// <summary>Shown when the mouse rests on the icon. Windows allows 127 characters.</summary>
    public string Text { set => icon.Text = value.Length > 127 ? value[..127] : value; }

    /// <summary>Shows a notification, unless the user is already looking at the window.</summary>
    public void Notify(string text, bool ok)
    {
        if (!window.IsActive) icon.ShowBalloonTip(10000, "BoomStick", text, ok ? Forms.ToolTipIcon.Info : Forms.ToolTipIcon.Warning);
    }

    public void Dispose() { icon.Visible = false; icon.ContextMenuStrip?.Dispose(); icon.Dispose(); }
}
