using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using StandUpNow.Models;

namespace StandUpNow.Services;

/// <summary>
/// 每秒采样一次键鼠空闲时间，推导：连续坐姿时长、是否离开、今日累计久坐，
/// 并把活跃秒数按小时聚合写入 SQLite。
/// </summary>
public sealed partial class ActivityMonitor : ObservableObject, IDisposable
{
    private readonly DbService _db;
    private readonly AppSettings _s;
    private readonly DispatcherTimer _timer;

    private DateTime _last = DateTime.Now;
    private DateOnly _day = DateOnly.FromDateTime(DateTime.Now);
    private int _lastHour = DateTime.Now.Hour;
    private double _sitStreakSec;      // 当前连续坐姿
    private double _hourAccumSec;      // 本小时待写入的活跃秒数
    private double _todayTotalSec;     // 今日累计久坐秒数（内存实时）
    private double _sinceFlushSec;

    [ObservableProperty] private int _currentSitMinutes;
    [ObservableProperty] private bool _isAway;
    [ObservableProperty] private string _stateText = "工作中";

    public ActivityMonitor(DbService db, AppSettings settings)
    {
        _db = db;
        _s = settings;
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, OnTick);
        _todayTotalSec = _db.ActiveSecondsOnDay(DateTime.Today);
    }

    public void Start() => _timer.Start();

    /// <summary>用户最近是否在打字/移动鼠标（懒惰模式判定用）。</summary>
    public bool ActiveRecently => NativeIdle.GetIdleSeconds() <= Math.Max(60, _s.ActiveThresholdSec);

    public int TodaySitMinutes => (int)(_todayTotalSec / 60);
    public string TodaySitText => $"{TodaySitMinutes / 60} 小时 {TodaySitMinutes % 60} 分";

    private static string D() => DateTime.Now.ToString("yyyy-MM-dd");

    private void OnTick(object? sender, EventArgs e)
    {
        var now = DateTime.Now;
        double dt = (now - _last).TotalSeconds;
        if (dt < 0 || dt > 120) dt = 1;   // 系统休眠等异常间隔钳制
        _last = now;

        double idle = NativeIdle.GetIdleSeconds();
        bool away = idle >= Math.Max(1, _s.AwayThresholdMin) * 60;

        if (away)
        {
            if (!IsAway)
            {
                EndSitStreak();
                IsAway = true;
                StateText = "已离开座位 🚶";
            }
        }
        else
        {
            if (IsAway)
            {
                IsAway = false;
                StateText = "工作中 💻";
            }
            _sitStreakSec += dt;
            _todayTotalSec += dt;
            _hourAccumSec += dt;
            _sinceFlushSec += dt;

            int m = (int)(_sitStreakSec / 60);
            if (m != CurrentSitMinutes) CurrentSitMinutes = m;
        }

        // 小时切换：把上一小时的数据落盘
        if (now.Hour != _lastHour)
        {
            FlushHour(_lastHour);
            _hourAccumSec = 0;
            _lastHour = now.Hour;
        }
        if (_sinceFlushSec >= 60) FlushHour(now.Hour);

        // 日期切换
        var today = DateOnly.FromDateTime(now);
        if (today != _day)
        {
            EndSitStreak();
            _day = today;
            _todayTotalSec = _db.ActiveSecondsOnDay(DateTime.Today);
            CurrentSitMinutes = 0;
        }

        OnPropertyChanged(nameof(TodaySitMinutes));
        OnPropertyChanged(nameof(TodaySitText));
    }

    private void FlushHour(int hour)
    {
        if (_hourAccumSec < 0.5) return;
        _db.AddActiveSeconds(D(), hour, (int)Math.Round(_hourAccumSec));
        _hourAccumSec = 0;
        _sinceFlushSec = 0;
    }

    private void EndSitStreak()
    {
        if (_sitStreakSec >= 60)
            _db.UpsertLongestSit(D(), (int)(_sitStreakSec / 60));
        _sitStreakSec = 0;
        CurrentSitMinutes = 0;
    }

    public void Dispose()
    {
        try
        {
            _timer.Stop();
            FlushHour(_lastHour);
            EndSitStreak();
        }
        catch { /* 退出时尽力而为 */ }
    }
}
