using System.Text;
using StandUpNow.Models;

namespace StandUpNow.Services;

/// <summary>周报生成：Markdown 格式，保存到「文档\StandUpNowReports」。</summary>
public sealed class ReportService
{
    private readonly DbService _db;
    private readonly PointsService _points;

    public ReportService(DbService db, PointsService points)
    {
        _db = db;
        _points = points;
    }

    private static DateTime CurrentWeekMonday()
    {
        var t = DateTime.Today;
        int offset = ((int)t.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        return t.AddDays(-offset);
    }

    public static DateTime LastWeekMonday() => CurrentWeekMonday().AddDays(-7);

    /// <summary>每周首次启动时自动生成上周周报；已生成过或无数据则返回 null。</summary>
    public string? MaybeGenerateWeeklyReport()
    {
        var monday = LastWeekMonday();
        string key = DbService.D(monday);
        if (_db.LoadRawSetting("last_weekly_report") == key) return null;
        _db.SaveRawSetting("last_weekly_report", key);

        var breaks = _db.CompletedCountsByDay(monday, monday.AddDays(7));
        if (breaks.Count == 0) return null;   // 上周没用过，不生成空报告
        return GenerateReport(monday);
    }

    public string GenerateLastWeekReport() => GenerateReport(LastWeekMonday());

    public string GenerateReport(DateTime monday)
    {
        var end = monday.AddDays(7);
        var breaks = _db.CompletedCountsByDay(monday, end);
        var longest = _db.LongestSitByDay(monday, end.AddDays(-1));
        var active = _db.ActiveSecondsByDay(monday, end.AddDays(-1));
        var pts = _db.PointsByDay(monday, end.AddDays(-1));

        int totMicro = 0, totFull = 0, totPts = 0, totActive = 0, maxSit = 0;
        var sitValues = new List<int>();
        var rows = new List<string>();

        for (int i = 0; i < 7; i++)
        {
            var d = monday.AddDays(i);
            string key = DbService.D(d);
            breaks.TryGetValue(key, out var bc);
            longest.TryGetValue(key, out var ms);
            active.TryGetValue(key, out var ac);
            pts.TryGetValue(key, out var p);

            totMicro += bc.Micro;
            totFull += bc.Full;
            totPts += p;
            totActive += ac;
            if (ms > maxSit) maxSit = ms;
            if (ms > 0) sitValues.Add(ms);

            rows.Add($"| {d:MM-dd} {WeekName(d)} | {bc.Micro} | {bc.Full} | {ms} | {ac} | {p} |");
        }

        int totBreaks = totMicro + totFull;
        double avgSit = sitValues.Count == 0 ? 0 : sitValues.Average();
        int streak = _points.StreakDays();

        // 上周对比
        var pm = monday.AddDays(-7);
        var pBreaks = _db.CompletedCountsByDay(pm, pm.AddDays(7));
        int pTot = pBreaks.Values.Sum(b => b.Micro + b.Full);
        var pLong = _db.LongestSitByDay(pm, pm.AddDays(6));
        var pSitVals = pLong.Values.Where(v => v > 0).ToList();
        double pAvgSit = pSitVals.Count == 0 ? 0 : pSitVals.Average();

        string breaksCmp = pTot == 0
            ? "上周无记录"
            : $"上周 {pTot} 次，{(totBreaks >= pTot ? "增加" : "减少")} {Math.Abs(totBreaks - pTot)} 次（{Pct(totBreaks - pTot, pTot)}）";
        string sitCmp = pAvgSit == 0
            ? "上周无记录"
            : $"上周 {pAvgSit:F0} 分钟，{(avgSit <= pAvgSit ? "改善" : "变差")} {Math.Abs(avgSit - pAvgSit):F0} 分钟（{Pct((int)(avgSit - pAvgSit), (int)pAvgSit)}）";

        var sb = new StringBuilder();
        sb.AppendLine($"# 📄 站起来 · 健康周报");
        sb.AppendLine();
        sb.AppendLine($"统计周期：{monday:yyyy/MM/dd}（周一）~ {monday.AddDays(6):yyyy/MM/dd}（周日）");
        sb.AppendLine();
        sb.AppendLine("## 总览");
        sb.AppendLine();
        sb.AppendLine($"- ✅ 完成休息 **{totBreaks}** 次（微休息 {totMicro} · 大休息 {totFull}）");
        sb.AppendLine($"- 🪑 平均最长连续坐姿 **{avgSit:F0}** 分钟，单日最高 **{maxSit}** 分钟");
        sb.AppendLine($"- 🚶 活跃使用合计 **{totActive / 60} 小时 {totActive % 60} 分**");
        sb.AppendLine($"- 🏅 获得积分 **{totPts}** 分");
        sb.AppendLine($"- 🔥 截至今日的连续坚持：**{streak}** 天");
        sb.AppendLine();
        sb.AppendLine("## 每日明细");
        sb.AppendLine();
        sb.AppendLine("| 日期 | 微休息 | 大休息 | 最长连坐(分) | 活跃(分) | 积分 |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var r in rows) sb.AppendLine(r);
        sb.AppendLine();
        sb.AppendLine("## 与上周对比");
        sb.AppendLine();
        sb.AppendLine($"- 完成休息：{breaksCmp}");
        sb.AppendLine($"- 平均最长连坐：{sitCmp}");
        sb.AppendLine();
        sb.AppendLine("> 数据仅来自本机使用记录，由「站起来 · 久坐健康助手」自动生成。");
        sb.AppendLine("> 健康小贴士：每 30–45 分钟起身活动一下，每 2 小时离开座位走动 5 分钟以上。");

        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "StandUpNowReports");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, $"站起来_周报_{monday:yyyy-MM-dd}.md");
        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        return file;
    }

    private static string Pct(long diff, long baseVal)
        => baseVal == 0 ? "" : $"{(diff >= 0 ? "+" : "")}{Math.Round(diff * 100.0 / baseVal)}%";

    private static string WeekName(DateTime d)
        => new[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" }[(int)d.DayOfWeek];
}
