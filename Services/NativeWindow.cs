using System.Runtime.InteropServices;
using System.Text;

namespace StandUpNow.Services;

/// <summary>前台窗口全屏检测（演示/视频/游戏时自动静默提醒）。</summary>
internal static class NativeWindow
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public int cbSize; public RECT Monitor, Work; public uint dwFlags; }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    /// <summary>当前前台窗口句柄（非 Windows 返回 IntPtr.Zero）。</summary>
    public static IntPtr ForegroundWindow => OperatingSystem.IsWindows() ? GetForegroundWindow() : IntPtr.Zero;

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int maxCount);

    /// <summary>前台窗口是否覆盖了整个显示器（最大化窗口只覆盖工作区，不算全屏）。</summary>
    public static bool IsForegroundFullscreen()
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return false;

            var cls = new StringBuilder(64);
            GetClassName(hwnd, cls, 64);
            string c = cls.ToString();
            if (c is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;   // 桌面/任务栏

            if (!GetWindowRect(hwnd, out var r)) return false;

            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(MonitorFromWindow(hwnd, 1), ref mi)) return false;

            return r.Left <= mi.Monitor.Left && r.Top <= mi.Monitor.Top
                && r.Right >= mi.Monitor.Right && r.Bottom >= mi.Monitor.Bottom;
        }
        catch { return false; }
    }
}
