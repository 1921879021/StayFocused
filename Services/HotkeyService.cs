using System.Runtime.InteropServices;

namespace StandUpNow.Services;

/// <summary>
/// 全局热键（Win32 RegisterHotKey + 消息窗口后台线程）：
/// Ctrl+Alt+B 微休息 · Ctrl+Alt+F 大休息 · Ctrl+Alt+P 暂停/恢复。
/// </summary>
public sealed class HotkeyService : IDisposable
{
    public const int IdMicro = 1;
    public const int IdFull = 2;
    public const int IdPause = 3;

    public event Action<int>? HotkeyPressed;

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private readonly WndProcDelegate _proc;
    private readonly IntPtr _procPtr;
    private Thread? _thread;
    private uint _threadId;
    private volatile bool _run;

    public HotkeyService()
    {
        _proc = WndProc;
        _procPtr = Marshal.GetFunctionPointerForDelegate(_proc);
    }

    public void Start()
    {
        if (!OperatingSystem.IsWindows()) return;
        _run = true;
        _thread = new Thread(Pump) { IsBackground = true, Name = "StandUpNow-Hotkeys" };
        _thread.Start();
    }

    private void Pump()
    {
        try
        {
            _threadId = GetCurrentThreadId();

            var wc = new WNDCLASS
            {
                lpfnWndProc = _procPtr,
                lpszClassName = "StandUpNowHotkeyWnd",
                hInstance = GetModuleHandle(null)
            };
            RegisterClass(ref wc);
            _hwnd = CreateWindowEx(0, wc.lpszClassName, "", 0, 0, 0, 0, 0,
                IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
            if (_hwnd == IntPtr.Zero) return;

            const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
            RegisterHotKey(_hwnd, IdMicro, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 0x42);  // B
            RegisterHotKey(_hwnd, IdFull, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 0x46);   // F
            RegisterHotKey(_hwnd, IdPause, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 0x50);  // P

            while (_run && GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            UnregisterHotKey(_hwnd, IdMicro);
            UnregisterHotKey(_hwnd, IdFull);
            UnregisterHotKey(_hwnd, IdPause);
            DestroyWindow(_hwnd);
        }
        catch { /* 热键失败不影响主流程 */ }
    }

    private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        const uint WM_HOTKEY = 0x0312;
        if (msg == WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            Avalonia.Threading.Dispatcher.UIThread.Post(() => HotkeyPressed?.Invoke(id));
            return IntPtr.Zero;
        }
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        _run = false;
        try { if (_threadId != 0) PostThreadMessage(_threadId, 0x0012, IntPtr.Zero, IntPtr.Zero); } catch { }
        try { _thread?.Join(1500); } catch { }
    }

    private IntPtr _hwnd;

    // ---- Win32 ----
    [StructLayout(LayoutKind.Sequential)]
    private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int ptX; public int ptY; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASS
    {
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClass(ref WNDCLASS wc);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(uint exStyle, string cls, string name, uint style,
        int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wp, IntPtr lp);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG msg, IntPtr hWnd, uint min, uint max);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG msg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG msg);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetModuleHandle(string? name);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint threadId, uint msg, IntPtr wp, IntPtr lp);
}
