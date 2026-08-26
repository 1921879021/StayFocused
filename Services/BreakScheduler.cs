using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using StandUpNow.Models;

namespace StandUpNow.Services;

/// <summary>
/// 休息调度器：微休息/大休息双定时；懒惰模式下若用户正专注则自动推迟；
/// 支持手动触发、暂停、顺延。
/// </summary>
public sealed partial class BreakScheduler : ObservableObject, IDisposable
{
    private readonly AppSettings _s;
    private readonly ActivityMonitor _m;
    private readonly DispatcherTimer _t;

    private DateTime _nextMicro, _nextFull;
    private DateTime _pausedUntil = DateTime.MinValue;
    private int _microPostpones, _fullPostpones;
    private bool _showing;

    public int IgnoreStreak { get; private set; }

    public event Action<BreakType>? ReminderRequested;

    [ObservableProperty] private string _nextMicroText = "--";
    [ObservableProperty] private string _nextFullText = "--";
    [ObservableProperty] private string _statusText = "智能提醒中";
    [ObservableProperty] private bool _isPaused;

    public BreakScheduler(AppSettings settings, ActivityMonitor monitor)
    {
        _s = settings;
        _m = monitor;
        _t = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, Tick);
    }

    public void Start()
    {
        var n = DateTime.Now;
        _nextMicro = n.AddMinutes(_s.MicroBreakIntervalMin);
        _nextFull = n.AddMinutes(_s.FullBreakIntervalMin);
        _t.Start();
        Refresh();
    }

    private void Tick(object? sender, EventArgs e)
    {
        var now = DateTime.Now;

        if (_showing) return;

        IsPaused = now < _pausedUntil;
        if (IsPaused)
        {
            StatusText = $"已暂停至 {_pausedUntil:HH:mm}";
            Refresh();
            return;
        }

        bool dnd = _s.DndEnabled && InDndWindow(now);
        bool fullscreen = _s.PauseOnFullscreen && NativeWindow.IsForegroundFullscreen();

        if (dnd)
            StatusText = $"免打扰时段（至 {FormatMinutes(_s.DndEndMin)}）😴";
        else if (fullscreen)
            StatusText = "检测到全屏应用，暂时不打扰 ⏳";
        else
            StatusText = _s.LazyModeEnabled ? "智能提醒中 · 懒惰模式已开启 😴" : "智能提醒中";

        if (dnd || fullscreen)
        {
            // 到期的提醒顺延，避免时段结束后堆积连弹
            if (now >= _nextFull) _nextFull = now.AddMinutes(1);
            if (now >= _nextMicro) _nextMicro = now.AddMinutes(1);
            Refresh();
            return;
        }

        if (now >= _nextFull) TryFire(BreakType.Full);
        else if (now >= _nextMicro) TryFire(BreakType.Micro);

        Refresh();
    }

    private bool InDndWindow(DateTime now)
    {
        int t = now.Hour * 60 + now.Minute;
        int s = _s.DndStartMin, end = _s.DndEndMin;
        if (s == end) return false;
        return s < end ? (t >= s && t < end) : (t >= s || t < end);   // 支持跨午夜
    }

    internal static string FormatMinutes(int minutes) => $"{minutes / 60:D2}:{minutes % 60:D2}";

    private void TryFire(BreakType type)
    {
        bool lazyHit = _s.LazyModeEnabled && _m.ActiveRecently;
        int postponed = type == BreakType.Micro ? _microPostpones : _fullPostpones;

        if (lazyHit && postponed < _s.MaxAutoPostpones)
        {
            // 懒惰模式：不打断心流，自动顺延
            if (type == BreakType.Micro)
            {
                _microPostpones++;
                _nextMicro = _nextMicro.AddMinutes(Math.Max(1, _s.LazyPostponeMin));
            }
            else
            {
                _fullPostpones++;
                _nextFull = _nextFull.AddMinutes(Math.Max(1, _s.LazyPostponeMin));
            }
            return;
        }

        _showing = true;
        ReminderRequested?.Invoke(type);
    }

    public void NotifyReminderClosed(BreakType type, BreakStatus status)
    {
        _showing = false;
        var n = DateTime.Now;

        switch (status)
        {
            case BreakStatus.Completed:
                IgnoreStreak = 0;
                break;
            case BreakStatus.Postponed:
                if (type == BreakType.Micro) _nextMicro = n.AddMinutes(Math.Max(1, _s.LazyPostponeMin));
                else _nextFull = n.AddMinutes(Math.Max(1, _s.LazyPostponeMin));
                Refresh();
                return;
            default: // Skipped / Missed：下次文案升级
                IgnoreStreak++;
                break;
        }

        if (type == BreakType.Micro)
        {
            _nextMicro = n.AddMinutes(_s.MicroBreakIntervalMin);
            _microPostpones = 0;
        }
        else
        {
            _nextFull = n.AddMinutes(_s.FullBreakIntervalMin);
            _fullPostpones = 0;
        }
        Refresh();
    }

    public void SnoozeMinutes(int minutes)
    {
        _nextMicro = _nextMicro.AddMinutes(minutes);
        _nextFull = _nextFull.AddMinutes(minutes);
        Refresh();
    }

    public void PauseForMinutes(int minutes)
    {
        _pausedUntil = DateTime.Now.AddMinutes(minutes);
        Refresh();
    }

    public void Resume()
    {
        _pausedUntil = DateTime.MinValue;
        Refresh();
    }

    public void TriggerNow(BreakType type)
    {
        if (_showing) return;
        _showing = true;
        ReminderRequested?.Invoke(type);
    }

    private void Refresh()
    {
        var n = DateTime.Now;
        NextMicroText = Describe(n, _nextMicro);
        NextFullText = Describe(n, _nextFull);
    }

    private static string Describe(DateTime now, DateTime due)
    {
        if (due <= now) return "即将开始 ⏰";
        var m = (due - now).TotalMinutes;
        return m >= 1 ? $"{(int)m} 分钟后" : "1 分钟内";
    }

    public void Dispose() => _t.Stop();
}
