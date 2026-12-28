using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DropPocket;

internal static class ScreenBounds
{
    internal static (int X, int Y, int Width, int Height) Fit(
        int x, int y, int width, int height, int left, int top, int right, int bottom)
    {
        width = Math.Min(width, right - left);
        height = Math.Min(height, bottom - top);
        return (Math.Clamp(x, left, right - width), Math.Clamp(y, top, bottom - height), width, height);
    }

    // All coordinates here are physical pixels in a PerMonitorV2 process.
    internal static void Watch(Window window)
    {
        nint hwnd = new WindowInteropHelper(window).Handle;
        var source = HwndSource.FromHwnd(hwnd);
        if (source is null) return;

        void Clamp(bool first)
        {
            if (window.WindowState != WindowState.Normal || !GetWindowRect(hwnd, out var r)) return;
            var monitor = MonitorFromWindow(hwnd, 2); // MONITOR_DEFAULTTONEAREST
            var area = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (monitor == 0 || !GetMonitorInfo(monitor, ref area)) return;
            var box = area.Work;
            int width = r.Right - r.Left, height = r.Bottom - r.Top;
            int x = first ? box.Right - width - 36 : r.Left;
            int y = first ? box.Top + (box.Bottom - box.Top - height) / 2 : r.Top;
            var next = Fit(x, y, width, height, box.Left, box.Top, box.Right, box.Bottom);
            if (next != (r.Left, r.Top, width, height))
                SetWindowPos(hwnd, 0, next.X, next.Y, next.Width, next.Height, 0x0004 | 0x0010);
        }

        nint OnMessage(nint handle, int message, nint w, nint l, ref bool handled)
        {
            // End of a move/resize, or the desktop work area, DPI or displays changed.
            if (message is 0x0232 or 0x007e or 0x02e0 or 0x001a)
                window.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Clamp(false));
            return 0;
        }
        source.AddHook(OnMessage);
        window.Closed += (_, _) => { if (!source.IsDisposed) source.RemoveHook(OnMessage); };
        Clamp(true);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public ScreenRect Bounds, Work; public uint Flags; }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hwnd, out ScreenRect rect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);
}
