namespace StandUpNow.ViewModels;

public sealed class DayBarVm(
    string label,
    string dateLabel,
    int breaks,
    int maxSit,
    int activeMin,
    bool isToday)
{
    public string Label { get; } = label;
    public string DateLabel { get; } = dateLabel;
    public int Breaks { get; } = breaks;
    public int MaxSit { get; } = maxSit;
    public int ActiveMin { get; } = activeMin;
    public bool IsToday { get; } = isToday;
    public string Foreground => IsToday ? "#10B981" : "#334155";

    /// <summary>完成次数柱高（最大 72px）。</summary>
    public double BreaksBarHeight => breaks == 0 ? 3 : Math.Min(72, 8 + breaks * 8);

    /// <summary>最长连坐柱高：180 分钟封顶。</summary>
    public double SitBarHeight => maxSit <= 0 ? 3 : Math.Min(72, Math.Max(4, maxSit / 180.0 * 72));

    public string Tooltip =>
        $"{Label} {DateLabel}\n完成休息 {Breaks} 次\n最长连坐 {MaxSit} 分钟\n活跃使用 {ActiveMin / 60} 小时 {ActiveMin % 60} 分";
}

public sealed class HistoryRowVm(
    string dateLabel,
    int micro,
    int full,
    int longestSit,
    int activeMin,
    int points)
{
    public string DateLabel { get; } = dateLabel;
    public int Micro { get; } = micro;
    public int Full { get; } = full;
    public int LongestSit { get; } = longestSit;
    public int ActiveMin { get; } = activeMin;
    public int Points { get; } = points;
}

/// <summary>趋势图数据点：柱=完成休息次数，线=最长连坐分钟。</summary>
public sealed record ChartPoint(string Label, double Bar, double Line);
