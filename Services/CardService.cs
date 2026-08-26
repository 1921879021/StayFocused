using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;

namespace StandUpNow.Services;

/// <summary>渲染最近 7 天健康周卡为 PNG 图片，方便分享到群/朋友圈。</summary>
public sealed class CardService
{
    private const int W = 1000, H = 1250;
    private static readonly Typeface Cn = new(new FontFamily("Microsoft YaHei UI, PingFang SC, Segoe UI"));
    private static readonly IBrush White = Brushes.White;

    private readonly DbService _db;
    private readonly PointsService _points;

    public CardService(DbService db, PointsService points)
    {
        _db = db;
        _points = points;
    }

    public string GenerateLast7DaysCard()
    {
        var today = DateTime.Today;
        var start = today.AddDays(-6);

        var breaks = _db.CompletedCountsByDay(start, today.AddDays(1));
        var longest = _db.LongestSitByDay(start, today);
        var active = _db.ActiveSecondsByDay(start, today);
        var pts = _db.PointsByDay(start, today);

        int totBreaks = 0, totPts = 0, totActive = 0, maxSit = 0;
        var days = new List<(DateTime D, int Breaks, int Sit)>();

        for (int i = 0; i < 7; i++)
        {
            var d = start.AddDays(i);
            string key = DbService.D(d);
            breaks.TryGetValue(key, out var bc);
            longest.TryGetValue(key, out var ms);
            active.TryGetValue(key, out var ac);
            pts.TryGetValue(key, out var p);

            int b = bc.Micro + bc.Full;
            totBreaks += b;
            totPts += p;
            totActive += ac;
            if (ms > maxSit) maxSit = ms;
            days.Add((d, b, ms));
        }

        int streak = _points.StreakDays();
        string activeText = $"{totActive / 60}h{totActive % 60:D2}m";

        // ---------- 绘制 ----------
        var rtb = new RenderTargetBitmap(new PixelSize(W, H), new Vector(96, 96));
        using (var ctx = rtb.CreateDrawingContext())
        {
            var bg = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop { Color = Color.Parse("#0B1220"), Offset = 0 },
                    new GradientStop { Color = Color.Parse("#16324F"), Offset = 1 }
                }
            };
            ctx.FillRectangle(bg, new Rect(0, 0, W, H), 36);

            Draw(ctx, "🌿 站起来 · 健康周卡", 46, White, W / 2, 96, bold: true);
            Draw(ctx, $"{start:yyyy/MM/dd} - {today:MM/dd}", 24, B("#94A3B8"), W / 2, 158);

            // 2×2 数据块
            var tiles = new (string Value, string Label)[]
            {
                (totBreaks.ToString(), "完成休息（次）"),
                (maxSit.ToString(), "最长连坐（分钟）"),
                (activeText, "活跃使用"),
                (totPts.ToString(), "获得积分"),
            };
            double tileW = (W - 60 * 2 - 24) / 2, tileH = 130;
            for (int i = 0; i < 4; i++)
            {
                double x = 60 + (i % 2) * (tileW + 24);
                double y = 210 + (i / 2) * (tileH + 22);
                ctx.FillRectangle(B("#1E293B"), new Rect(x, y, tileW, tileH), 24);
                Draw(ctx, tiles[i].Value, 54, B("#FBBF24"), x + 30, y + 52, bold: true, left: true);
                Draw(ctx, tiles[i].Label, 22, B("#94A3B8"), x + 30, y + 100, left: true);
            }

            // 每日柱状图
            Draw(ctx, "每日完成休息", 28, White, 60, 560, bold: true, left: true);
            double chartX = 60, chartW = W - 120, chartY = 620, chartH = 380;
            int maxBar = Math.Max(5, days.Max(d => d.Breaks));
            double slot = chartW / 7, barW = Math.Min(56, slot * 0.5);
            for (int i = 0; i < 7; i++)
            {
                var (d, b, _) = days[i];
                double cx = chartX + slot * i + slot / 2;
                double bh = b == 0 ? 6 : Math.Max(10, b / (double)maxBar * chartH);
                ctx.FillRectangle(B(b == 0 ? "#334155" : "#F59E0B"),
                    new Rect(cx - barW / 2, chartY + chartH - bh, barW, bh), 10);
                Draw(ctx, b.ToString(), 22, B(b == 0 ? "#475569" : "#FBBF24"), cx, chartY + chartH - bh - 20, bold: true);
                Draw(ctx, $"{d.Month}/{d.Day}", 20, B("#94A3B8"), cx, chartY + chartH + 24);
                Draw(ctx, WeekName(d), 18, B("#64748B"), cx, chartY + chartH + 52);
            }

            // 连续天数胶囊
            string streakText = $"🔥 连续坚持 {streak} 天";
            var pillFont = new Typeface(Cn.FontFamily, FontStyle.Normal, FontWeight.Bold);
            var ftPill = new FormattedText(streakText, CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, pillFont, 30, White);
            double pillW = ftPill.Width + 90, pillH = 76;
            ctx.FillRectangle(B("#10B981"), new Rect((W - pillW) / 2, 1090, pillW, pillH), 38);
            Draw(ctx, streakText, 30, White, W / 2, 1090 + pillH / 2, bold: true);

            Draw(ctx, "每 45 分钟，给自己一个喘息 · 站起来 StandUpNow", 20, B("#64748B"), W / 2, 1206);
        }

        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "StandUpNowReports");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, $"站起来_分享卡片_{DateTime.Now:yyyyMMdd_HHmm}.png");
        rtb.Save(file);
        return file;
    }

    private static IBrush B(string hex) => new ImmutableSolidColorBrush(Color.Parse(hex));

    private static void Draw(DrawingContext ctx, string text, double size, IBrush brush,
        double x, double y, bool bold = false, bool left = false)
    {
        var typeface = new Typeface(Cn.FontFamily, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal);
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            typeface, size, brush);
        ctx.DrawText(ft, new Point(left ? x : x - ft.Width / 2, y - ft.Height / 2));
    }

    private static string WeekName(DateTime d)
        => new[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" }[(int)d.DayOfWeek];
}

/// <summary>winmm PlaySound 播放合成提示音（Windows）。</summary>
internal static class ChimePlayback
{
    private const uint SND_FILENAME = 0x20000, SND_ASYNC = 0x1;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern bool PlaySound(string pszSound, IntPtr hmod, uint fdwSound);

    public static void Play(string path)
        => PlaySound(path, IntPtr.Zero, SND_FILENAME | SND_ASYNC);
}
