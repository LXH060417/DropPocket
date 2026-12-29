using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace DropPocket;

/// <summary>Runs only for the application window. No keyboard, clipboard or file watcher.</summary>
internal sealed class DesktopIntegration : IDisposable
{
    private readonly PocketWindow _window;
    private readonly HwndSource _source;
    private const int KeyId = 0x4D0;
    private Forms.NotifyIcon? _tray;
    private Drawing.Icon? _icon;
    private Forms.ContextMenuStrip? _menu;
    private bool _registered;
    public bool InTray => _tray?.Visible == true;
    public bool HasHotkey => _registered;

    internal DesktopIntegration(PocketWindow window)
    {
        _window = window;
        _source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)!;
        _source.AddHook(OnMessage);
    }

    private nint OnMessage(nint window, int message, nint w, nint l, ref bool handled)
    {
        if (message == 0x0312 && w == KeyId && _registered)
        {
            handled = true;
            _window.Dispatcher.InvokeAsync(_window.Reveal);
        }
        return 0;
    }

    private void StartTray()
    {
        try
        {
            _icon = Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
            if (_icon is null) return;
            _menu = new Forms.ContextMenuStrip();
            _menu.Items.Add("打开文件口袋", null, (_, _) => _window.Reveal());
            _menu.Items.Add("收为迷你口袋", null, (_, _) => { _window.Reveal(); _window.Fold(EdgeSide.None); });
            _menu.Items.Add("偏好设置", null, (_, _) => { _window.Reveal(); _window.ShowSettings(); });
            _menu.Items.Add(new Forms.ToolStripSeparator());
            _menu.Items.Add("退出并清空口袋", null, (_, _) => _window.Close());
            _tray = new Forms.NotifyIcon { Text = "DropPocket · 文件口袋", Icon = _icon, ContextMenuStrip = _menu, Visible = true };
            _tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) _window.Reveal(); };
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or ArgumentException or ExternalException or System.IO.IOException)
        { StopTray(); }
    }

    private void StopTray()
    {
        if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
        _menu?.Dispose(); _menu = null;
        _icon?.Dispose(); _icon = null;
    }

    public void Configure(Preferences prefs)
    {
        if (prefs.Tray && _tray is null) StartTray();
        if (!prefs.Tray) StopTray();
        if (prefs.Shortcut && !_registered)
            _registered = RegisterHotKey(_source.Handle, KeyId, 0x4003, 0x50); // Ctrl+Alt+P, MOD_NOREPEAT
        if (!prefs.Shortcut && _registered) FreeKey();
    }
    private void FreeKey()
    {
        if (_registered && !_source.IsDisposed) UnregisterHotKey(_source.Handle, KeyId);
        _registered = false;
    }
    public void Dispose()
    {
        FreeKey();
        StopTray();
        if (!_source.IsDisposed) _source.RemoveHook(OnMessage);
    }

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint hwnd, int id);
}
