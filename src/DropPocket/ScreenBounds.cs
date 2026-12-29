using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DropPocket;

internal static class ScreenBounds
{
    internal static (int X, int Y, int Width, int Height) Fit(int x, int y, int width, int height,
        int left, int top, int right, int bottom)
    {
        width = Math.Min(width, right - left);
        height = Math.Min(height, bottom - top);
        return (Math.Clamp(x, left, right - width), Math.Clamp(y, top, bottom - height), width, height);
    }

    internal static EdgeSide Place(PocketWindow window, EdgeSide preferred, bool first = false, bool snap = false,
        bool closest = false)
    {
        nint hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == 0 || window.WindowState != WindowState.Normal || !GetWindowRect(hwnd, out var r)) return preferred;
        var monitor = MonitorFromWindow(hwnd, 2);
        var area = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == 0 || !GetMonitorInfo(monitor, ref area)) return preferred;
        var b = area.Work;
        var scale = GetDpiForWindow(hwnd) / 96d;
        int width = r.Right - r.Left, height = r.Bottom - r.Top;
        int x = first ? b.Right - width - (int)(scale * 32) : r.Left;
        int y = first ? b.Top + (b.Bottom - b.Top - height) / 2 : r.Top;
        if (closest) preferred = Math.Abs(r.Left - b.Left) < Math.Abs(r.Right - b.Right) ? EdgeSide.Left : EdgeSide.Right;
        if (snap) preferred = DockPolicy.Pick(r.Left, r.Right, b.Left, b.Right, scale);
        if (preferred == EdgeSide.Left) x = b.Left;
        if (preferred == EdgeSide.Right) x = b.Right - width;
        var next = Fit(x, y, width, height, b.Left, b.Top, b.Right, b.Bottom);
        if (next != (r.Left, r.Top, width, height))
            SetWindowPos(hwnd, 0, next.X, next.Y, next.Width, next.Height, 0x0004 | 0x0010);
        return preferred;
    }

    internal static void Watch(PocketWindow window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        var source = HwndSource.FromHwnd(hwnd);
        if (source is null) return;
        nint Message(nint handle, int message, nint w, nint l, ref bool handled)
        {
            if (message is 0x0232 or 0x007e or 0x02e0 or 0x001a)
                window.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                {
                    if (!source.IsDisposed) window.DisplayChanged(message == 0x0232, message == 0x001a);
                });
            return 0;
        }
        source.AddHook(Message);
        window.Closed += (_, _) => { if (!source.IsDisposed) source.RemoveHook(Message); };
        Place(window, EdgeSide.None, first: true);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public ScreenRect Bounds, Work; public uint Flags; }

    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint hwnd, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out ScreenRect rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);
}