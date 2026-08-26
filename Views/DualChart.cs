using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using StandUpNow.ViewModels;

namespace StandUpNow.Views;

/// <summary>
/// 历史趋势双轴图：琥珀柱 = 每日完成休息（左轴），绿色折线 = 最长连坐分钟（右轴）。
/// </summary>
public class DualChart : Control
{
    public static readonly StyledProperty<IReadOnlyList<ChartPoint>> PointsProperty =
        AvaloniaProperty.Register<DualChart, IReadOnlyList<ChartPoint>>(
            nameof(Points), new List<ChartPoint>());

    public IReadOnlyList<ChartPoint> Points
    {
        get => GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    static DualChart() => AffectsRender<DualChart>(PointsProperty);

    private static readonly IBrush BarBrush = new ImmutableSolidColorBrush(Color.Parse("#F59E0B"));
    private static readonly IBrush LineBrush = new ImmutableSolidColorBrush(Color.Parse("#10B981"));
    private static readonly IBrush GridBrush = new ImmutableSolidColorBrush(Color.Parse("#EEF2F7"));
    private static readonly IBrush AxisTextBrush = new ImmutableSolidColorBrush(Color.Parse("#94A3B8"));

    public override void Render(DrawingContext ctx)
    {
        var pts = Points;
        double w = Bounds.Width, h = Bounds.Height;
        if (pts == null || pts.Count == 0)
        {
            DrawText(ctx, "暂无数据", 14, AxisTextBrush, w / 2, h / 2, bold: true);
            return;
        }

        int n = pts.Count;
        double x0 = 34, x1 = w - 44, y0 = 10, y1 = h - 26;
        if (x1 - x0 < 40 || y1 - y0 < 40) return;

        double maxBar = 5;
        double maxLine = 30;
        foreach (var p in pts)
        {
            if (p.Bar > maxBar) maxBar = p.Bar;
            if (p.Line > maxLine) maxLine = p.Line;
        }
        maxBar = Math.Ceiling(maxBar / 5) * 5;
        maxLine = Math.Ceiling(maxLine / 30) * 30;

        // 网格 + 左右轴刻度
        for (int i = 0; i <= 4; i++)
        {
            double frac = i / 4.0;
            double y = y1 - (y1 - y0) * frac;
            ctx.DrawLine(new Pen(GridBrush, 1), new Point(x0, y), new Point(x1, y));
            int bv = (int)Math.Round(maxBar * frac);
            int lv = (int)Math.Round(maxLine * frac);
            DrawText(ctx, bv.ToString(), 10, AxisTextBrush, x0 - 6, y, alignRight: true);
            DrawText(ctx, lv.ToString(), 10, AxisTextBrush, x1 + 6, y);
        }

        double slot = (x1 - x0) / n;
        double barW = Math.Min(20, slot * 0.55);

        // 柱：完成休息
        for (int i = 0; i < n; i++)
        {
            if (pts[i].Bar <= 0) continue;
            double bh = (pts[i].Bar / maxBar) * (y1 - y0);
            double bx = x0 + slot * i + (slot - barW) / 2;
            ctx.FillRectangle(BarBrush, new Rect(bx, y1 - bh, barW, bh), 3);
        }

        // 折线：最长连坐
        var geo = new StreamGeometry();
        using (var gc = geo.Open())
        {
            bool started = false;
            for (int i = 0; i < n; i++)
            {
                double cx = x0 + slot * i + slot / 2;
                double cy = y1 - (pts[i].Line / maxLine) * (y1 - y0);
                if (!started) { gc.BeginFigure(new Point(cx, cy), false); started = true; }
                else gc.LineTo(new Point(cx, cy));
            }
            if (started) gc.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(LineBrush, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), geo);

        // 折线圆点
        for (int i = 0; i < n; i++)
        {
            double cx = x0 + slot * i + slot / 2;
            double cy = y1 - (pts[i].Line / maxLine) * (y1 - y0);
            ctx.DrawEllipse(LineBrush, null, new Rect(cx - 3, cy - 3, 6, 6));
        }

        // X 轴标签（防拥挤，按步长抽稀）
        int step = Math.Max(1, (int)Math.Ceiling(n / 12.0));
        for (int i = 0; i < n; i += step)
        {
            double cx = x0 + slot * i + slot / 2;
            DrawText(ctx, pts[i].Label, 10, AxisTextBrush, cx, y1 + 6);
        }
    }

    private static void DrawText(DrawingContext ctx, string text, double size, IBrush brush,
        double x, double y, bool bold = false, bool alignRight = false)
    {
        var typeface = new Typeface(FontFamily.Default, weight: bold ? FontWeight.Bold : FontWeight.Normal);
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            typeface, size, brush);
        double dx = alignRight ? x - ft.Width : x - ft.Width / 2;
        ctx.DrawText(ft, new Point(dx, y - ft.Height / 2));
    }
}
