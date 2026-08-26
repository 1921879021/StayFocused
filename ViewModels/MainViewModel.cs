using System.Globalization;
using System.Text;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StandUpNow.Models;
using StandUpNow.Services;

namespace StandUpNow.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private static readonly string[] WeekDayNames = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };

    private readonly DbService _db;
    private readonly AppSettings _s;
    private readonly ActivityMonitor _m;
    private readonly BreakScheduler _scheduler;
    private readonly PointsService _points;
    private readonly ReportService _reports;
    private readonly CardService _cards;

    public SettingsViewModel Settings { get; }
    public ActivityMonitor Monitor => _m;
    public BreakScheduler Scheduler => _scheduler;

    [ObservableProperty] private int _currentSitMinutes;
    [ObservableProperty] private double _ringValue;
    [ObservableProperty] private string _todaySitText = "0 小时 0 分";
    [ObservableProperty] private string _todayStandText = "0 小时 0 分";
    [ObservableProperty] private string _breaksTodayText = "0 次";
    [ObservableProperty] private int _pointsToday;
    [ObservableProperty] private int _streakDays;
    [ObservableProperty] private string _totalPointsText = "累计 0 分";

    [ObservableProperty] private List<DayBarVm> _weekItems = new();
    [ObservableProperty] private List<BadgeVm> _badges = new();
    [ObservableProperty] private List<HistoryRowVm> _historyRows = new();
    [ObservableProperty] private List<ChartPoint> _historyChartPoints = new();
    [ObservableProperty] private string _historySummary = "";
    [ObservableProperty] private bool _historyEmpty = true;
    [ObservableProperty] private string _lastExportText = "";

    private int _historyScopeIndex;

    /// <summary>0=最近7天 1=最近30天</summary>
    public int HistoryScopeIndex
    {
        get => _historyScopeIndex;
        set { if (SetProperty(ref _historyScopeIndex, value)) RebuildHistory(); }
    }

    private readonly DispatcherTimer _refreshTimer;

    public MainViewModel(
        DbService db,
        AppSettings settings,
        ActivityMonitor monitor,
        BreakScheduler scheduler,
        PointsService points,
        ReportService reports,
        CardService cards,
        Action<bool> postureChanged,
        Func<string> postureStatus,
        Action testReminder)
    {
        _db = db;
        _s = settings;
        _m = monitor;
        _scheduler = scheduler;
        _points = points;
        _reports = reports;
        _cards = cards;

        Settings = new SettingsViewModel(settings, db, postureChanged, postureStatus, testReminder);

        _refreshTimer = new DispatcherTimer(TimeSpan.FromSeconds(3),
            DispatcherPriority.Background, (_, _) => RefreshAll());
    }

    public void Start()
    {
        RefreshAll();
        _refreshTimer.Start();
    }

    // ---------- 刷新仪表盘 ----------

    private void RefreshAll()
    {
        CurrentSitMinutes = _m.CurrentSitMinutes;
        RingValue = Math.Clamp((double)CurrentSitMinutes / Math.Max(15, _s.MicroBreakIntervalMin), 0, 1);

        TodaySitText = _m.TodaySitText;
        PointsToday = _points.TodayPoints;
        StreakDays = _points.StreakDays();
        TotalPointsText = $"累计 {_points.TotalPoints} 分";

        // 离开/活动估算：从今天 8 点到现在，减去久坐
        var wakeStart = DateTime.Today.AddHours(8);
        if (wakeStart > DateTime.Now) wakeStart = DateTime.Now;
        int spanMin = Math.Max(0, (int)(DateTime.Now - wakeStart).TotalMinutes);
        int standMin = Math.Max(0, spanMin - _m.TodaySitMinutes);
        TodayStandText = $"{standMin / 60} 小时 {standMin % 60} 分";

        var counts = _db.CompletedCountsByDay(DateTime.Today.AddDays(-1), DateTime.Now.AddDays(1));
        counts.TryGetValue(DbService.D(DateTime.Today), out var c);
        BreaksTodayText = $"{c.Micro + c.Full} 次";

        RebuildWeek();
        RebuildHistory();
        Badges = _points.GetBadges();
        Settings.RefreshPostureStatus();
    }

    private void RebuildWeek()
    {
        var today = DateTime.Today;
        var start = today.AddDays(-6);

        var breaks = _db.CompletedCountsByDay(start, today.AddDays(1));
        var longest = _db.LongestSitByDay(start, today);
        var active = _db.ActiveSecondsByDay(start, today);

        var list = new List<DayBarVm>();
        for (int i = 0; i < 7; i++)
        {
            var d = start.AddDays(i);
            string key = DbService.D(d);
            breaks.TryGetValue(key, out var bc);
            longest.TryGetValue(key, out var ms);
            active.TryGetValue(key, out var ac);
            bool isToday = d == today;

            list.Add(new DayBarVm(
                WeekDayNames[(int)d.DayOfWeek],
                d.ToString("M/d"),
                bc.Micro + bc.Full,
                isToday ? Math.Max(ms, _m.CurrentSitMinutes) : ms,
                ac,
                isToday));
        }
        WeekItems = list;
    }

    private void RebuildHistory()
    {
        int days = HistoryScopeIndex == 0 ? 7 : 30;
        var today = DateTime.Today;
        var start = today.AddDays(-(days - 1));

        var breaks = _db.CompletedCountsByDay(start, today.AddDays(1));
        var longest = _db.LongestSitByDay(start, today);
        var active = _db.ActiveSecondsByDay(start, today);
        var pts = _db.PointsByDay(start, today);

        var rows = new List<HistoryRowVm>();
        var chart = new List<ChartPoint>();
        for (int i = days - 1; i >= 0; i--)
        {
            var d = start.AddDays(i);
            string key = DbService.D(d);
            breaks.TryGetValue(key, out var bc);
            longest.TryGetValue(key, out var ms);
            active.TryGetValue(key, out var ac);
            pts.TryGetValue(key, out var p);

            rows.Add(new HistoryRowVm(
                d.ToString("MM-dd") + " " + WeekDayNames[(int)d.DayOfWeek],
                bc.Micro, bc.Full, ms, ac, p));
            chart.Add(new ChartPoint(d.ToString("M/d"), bc.Micro + bc.Full, ms));
        }

        HistoryRows = rows;
        HistoryChartPoints = chart;
        HistoryEmpty = rows.All(r => r.Micro + r.Full + r.ActiveMin == 0);

        int totalBreaks = rows.Sum(r => r.Micro + r.Full);
        double avgLongest = rows.Count(r => r.LongestSit > 0) == 0
            ? 0
            : rows.Where(r => r.LongestSit > 0).Average(r => r.LongestSit);
        int totalActive = rows.Sum(r => r.ActiveMin);

        HistorySummary = $"近 {days} 天：完成休息 {totalBreaks} 次 · 平均最长连坐 {avgLongest:F0} 分钟 · 活跃使用共 {totalActive / 60} 小时";
    }

    // ---------- 命令 ----------

    [RelayCommand]
    private void StartMicroNow() => _scheduler.TriggerNow(BreakType.Micro);

    [RelayCommand]
    private void StartFullNow() => _scheduler.TriggerNow(BreakType.Full);

    [RelayCommand]
    private void PauseOneHour() => _scheduler.PauseForMinutes(60);

    [RelayCommand]
    private void ResumeReminders() => _scheduler.Resume();

    [RelayCommand]
    private void ExportCsv()
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("日期,微休息次数,大休息次数,最长连坐(分钟),活跃使用(分钟),积分");

            foreach (var r in HistoryRows)
                sb.Append(r.DateLabel).Append(',')
                    .Append(r.Micro).Append(',')
                    .Append(r.Full).Append(',')
                    .Append(r.LongestSit).Append(',')
                    .Append(r.ActiveMin).Append(',')
                    .Append(r.Points).AppendLine();

            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string file = Path.Combine(docs, $"站起来_健康报表_{DateTime.Now:yyyyMMdd_HHmm}.csv");
            File.WriteAllText(file, "\ufeff" + sb.ToString(), new UTF8Encoding(false));
            LastExportText = "已导出：" + file;
        }
        catch (Exception ex)
        {
            LastExportText = "导出失败：" + ex.Message;
        }
    }

    [RelayCommand]
    private void GenerateWeeklyReport()
    {
        try
        {
            string path = _reports.GenerateLastWeekReport();
            LastExportText = "已生成周报：" + path;
        }
        catch (Exception ex)
        {
            LastExportText = "生成周报失败：" + ex.Message;
        }
    }

    [RelayCommand]
    private async Task GenerateShareCard()
    {
        try
        {
            string path = _cards.GenerateLast7DaysCard();

            // Win32 写入 CF_DIB 位图 + 文件双格式：微信聊天框 Ctrl+V 直接出图
            var owner = App.Instance.MainTopLevel?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            bool copied = Services.ClipboardHelper.CopyImageFile(owner, path);

            if (!copied)
            {
                // 兜底：仅复制文件引用
                var clip = App.Instance.MainTopLevel?.Clipboard;
                if (clip != null)
                {
                    var data = new Avalonia.Input.DataObject();
                    data.Set(Avalonia.Input.DataFormats.FileNames, new[] { path });
                    await clip.SetDataObjectAsync(data);
                    copied = true;
                }
            }

            LastExportText = (copied ? "已复制到剪贴板，可直接粘贴 📋：" : "已生成：") + path;
            Views.Toast.Show(copied
                ? "卡片已复制，去微信按 Ctrl+V 粘贴即可发送 📋"
                : "卡片已生成：" + path);
        }
        catch (Exception ex)
        {
            LastExportText = "生成分享卡片失败：" + ex.Message;
        }
    }
}
