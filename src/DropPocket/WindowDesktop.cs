using Microsoft.Win32;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DropPocket;

public partial class PocketWindow
{
    private Preferences _prefs = new();
    private string? _prefsFile;
    private DesktopIntegration? _desktop;
    private EdgeSide _edge;
    private Size _regular;
    private Point? _miniDown;
    private readonly DispatcherTimer _autoFold = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer _hover = new() { Interval = TimeSpan.FromMilliseconds(320) };
    private DateTime _lastFolded;
    internal bool Compact { get; private set; }
    private bool Busy => _showing || _dragging || Picking || _press.HasValue || _miniDown.HasValue || _sorting != null || _menu != null;

    internal void EnableDesktop(string path)
    {
        _prefsFile = path;
        _prefs = Preferences.Read(path);
        UseAppearance(_prefs.Theme);
        SourceInitialized += (_, _) =>
        {
            _desktop = new DesktopIntegration(this);
            _desktop.Configure(_prefs);
        };
        ContentRendered += (_, _) => DesktopStatus();
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized && _desktop?.InTray == true) Hide();
        };
    }

    private void DesktopStatus()
    {
        if (_desktop is null) return;
        if (_prefs.Shortcut && !_desktop.HasHotkey)
            Say("Ctrl+Alt+P 已被占用，可从托盘或任务栏打开。", true);
        else if (_prefs.Tray && !_desktop.InTray)
            Say("托盘暂不可用，最小化时将保留任务栏入口。", true);
    }

    private void SetUpPocketMode()
    {
        _autoFold.Tick += (_, _) =>
        {
            _autoFold.Stop();
            if (!Idle()) return;
            if (StatusBar.IsVisible) { ScheduleFold(); return; }
            Fold(_edge);
        };
        _hover.Tick += (_, _) =>
        {
            _hover.Stop();
            if (Compact && MiniPanel.IsMouseOver && !Busy) Expand();
        };
        MouseEnter += (_, _) => _autoFold.Stop();
        MouseLeave += (_, _) => { _hover.Stop(); ScheduleFold(); };
        Closed += (_, _) => { _autoFold.Stop(); _hover.Stop(); _desktop?.Dispose(); };
        UseAppearance(_prefs.Theme);
    }

    private bool Idle() => !Compact && IsVisible && WindowState == WindowState.Normal &&
        DockPolicy.MayFold(_prefs, _edge, Busy || DropZone.IsVisible, IsMouseOver);

    private void ScheduleFold()
    {
        _autoFold.Stop();
        if (Idle()) _autoFold.Start();
    }

    internal void DisplayChanged(bool moved, bool settings)
    {
        if (settings && _prefs.Theme == Appearance.System) UseAppearance(_prefs.Theme);
        if (WindowState != WindowState.Normal) return;
        var desired = moved ? EdgeSide.None : _edge;
        _edge = ScreenBounds.Place(this, desired, snap: moved && _prefs.Dock && !Compact, closest: moved && Compact);
        ScheduleFold();
    }

    internal void Fold(EdgeSide side)
    {
        if (Busy || Compact || WindowState != WindowState.Normal) return;
        _hover.Stop();
        _autoFold.Stop();
        _edge = ScreenBounds.Place(this, side, closest: side == EdgeSide.None);
        if (_edge == EdgeSide.None) _edge = EdgeSide.Right;
        _regular = new Size(Width, Height);
        Compact = true;
        _lastFolded = DateTime.UtcNow;
        MainPanel.Visibility = Visibility.Collapsed;
        MiniPanel.Visibility = Visibility.Visible;
        ResizeMode = ResizeMode.NoResize;
        MinWidth = 64; MinHeight = 64; Width = 64; Height = 64;
        ScreenBounds.Place(this, _edge);
    }

    internal void Expand()
    {
        _hover.Stop();
        if (!Compact) return;
        Compact = false;
        ResizeMode = ResizeMode.CanResize;
        MinWidth = 320; MinHeight = 320;
        Width = _regular.Width; Height = _regular.Height;
        MainPanel.Visibility = Visibility.Visible;
        MiniPanel.Visibility = Visibility.Collapsed;
        ScreenBounds.Place(this, _edge);
        if (!_prefs.Dock) _edge = EdgeSide.None;
        ScheduleFold();
    }

    internal void Reveal()
    {
        DismissMenu(false);
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Expand();
        Activate();
        if (Picking) CancelPick.Focus();
        ScheduleFold();
    }

    private void ToggleMini(object sender, RoutedEventArgs e)
    {
        if (Compact) Expand(); else Fold(EdgeSide.None);
    }
    private void HoverMini(object sender, MouseEventArgs e)
    {
        if (Compact && DateTime.UtcNow - _lastFolded > TimeSpan.FromMilliseconds(280)) _hover.Start();
    }
    private void PressMini(object sender, MouseButtonEventArgs e)
    {
        _hover.Stop();
        _miniDown = e.GetPosition(MiniPanel);
        MiniPanel.CaptureMouse();
        e.Handled = true;
    }
    private void SlideMini(object sender, MouseEventArgs e)
    {
        if (!_miniDown.HasValue || e.LeftButton != MouseButtonState.Pressed) return;
        var delta = e.GetPosition(MiniPanel) - _miniDown.Value;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
           Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _miniDown = null;
        MiniPanel.ReleaseMouseCapture();
        if (Mouse.LeftButton == MouseButtonState.Pressed) DragMove();
    }
    private void ReleaseMini(object sender, MouseButtonEventArgs e)
    {
        bool expand = _miniDown.HasValue;
        _miniDown = null;
        MiniPanel.ReleaseMouseCapture();
        if (expand) Expand();
        e.Handled = true;
    }

    private static bool SystemIsDark()
    {
        try
        {
            return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is int value && value == 0;
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { return false; }
    }

    internal void UseAppearance(Appearance mode)
    {
        bool darkMode = mode == Appearance.Dark || (mode == Appearance.System && SystemIsDark());
        void ColorKey(string name, string light, string dark)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(darkMode ? dark : light)!;
            brush.Freeze();
            Resources[name] = brush;
        }
        ColorKey("Paper", "#FCFDFE", "#191B21");
        ColorKey("Card", "#FFFFFF", "#23262F");
        ColorKey("Ink", "#202633", "#F0F1F5");
        ColorKey("Mute", "#626C7C", "#B5BBC9");
        ColorKey("Subtle", "#96A0B0", "#8790A5");
        ColorKey("Hairline", "#E9ECF1", "#30343E");
        ColorKey("HairlineStrong", "#CEDBFD", "#455A7C");
        ColorKey("MenuLine", "#E0E4EC", "#3D414E");
        ColorKey("Accent", "#2E58C7", "#A5BFFF");
        ColorKey("Pill", "#ECF1FF", "#273653");
        ColorKey("Well", "#F0F3F8", "#282C35");
        ColorKey("HoverFill", "#0F293F66", "#12A2C1FF");
        ColorKey("Veil", "#66A5ADBC", "#9907090D");
        ColorKey("TickBorder", "#ACB5C4", "#79869D");
        ColorKey("PickFill", "#426EE5", "#86ADFF");
        ColorKey("TickInk", "#FFFFFF", "#102544");
        ColorKey("FolderFill", "#E3AE49", "#DFC07B");
        ColorKey("WarnBg", "#FFF3E3", "#392F24");
        ColorKey("WarnInk", "#935416", "#FFD294");
        ColorKey("Scroll", "#C6CBD5", "#50586A");
        UpdatePin();
    }

    private void OpenSettings(object sender, RoutedEventArgs e) => ShowSettings();
    internal void ShowSettings()
    {
        if (Busy) return;
        Expand();
        _showing = true;
        _lastFocused = Keyboard.FocusedElement;
        SystemOption.IsChecked = _prefs.Theme == Appearance.System;
        LightOption.IsChecked = _prefs.Theme == Appearance.Light;
        DarkOption.IsChecked = _prefs.Theme == Appearance.Dark;
        DockOption.IsChecked = _prefs.Dock;
        FoldOption.IsChecked = _prefs.AutoFold;
        TrayOption.IsChecked = _prefs.Tray;
        ShortcutOption.IsChecked = _prefs.Shortcut;
        MainPanel.IsEnabled = false;
        SettingsLayer.Visibility = Visibility.Visible;
        SaveSettingsButton.Focus();
    }
    private void CancelSettings(object sender, RoutedEventArgs e) => CloseDialog(sender, e);
    private void SettingsHelp(object sender, RoutedEventArgs e) { CloseDialog(sender, e); ShowHelp(sender, e); }
    private void SaveSettings(object sender, RoutedEventArgs e)
    {
        _prefs = new Preferences(DarkOption.IsChecked == true ? Appearance.Dark :
            LightOption.IsChecked == true ? Appearance.Light : Appearance.System,
            DockOption.IsChecked == true, FoldOption.IsChecked == true,
            TrayOption.IsChecked == true, ShortcutOption.IsChecked == true);
        UseAppearance(_prefs.Theme);
        _desktop?.Configure(_prefs);
        if (!_prefs.Dock) _edge = EdgeSide.None;
        CloseDialog(sender, e);
        if (_prefsFile != null && !_prefs.Write(_prefsFile))
            Say("本次设置已生效，未能保存到下次启动。", true);
        else
        {
            DesktopStatus();
        }
        ScheduleFold();
    }
}
