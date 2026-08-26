using System.Runtime.InteropServices;

namespace StandUpNow.Services;

/// <summary>通过 Win32 GetLastInputInfo 获取最后一次键鼠输入的时间。</summary>
internal static class NativeIdle
{
    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll", SetLastError = false)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    /// <summary>距离上次键鼠活动过去的秒数。非 Windows 平台恒为 0（视为一直活跃）。</summary>
    public static double GetIdleSeconds()
    {
        if (!OperatingSystem.IsWindows()) return 0;
        var li = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref li)) return 0;
        uint now = (uint)Environment.TickCount;   // 无符号减法可正确处理回绕
        return (now - li.dwTime) / 1000.0;
    }
}
