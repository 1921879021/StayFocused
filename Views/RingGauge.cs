using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace StandUpNow.Views;

/// <summary>
/// 环形进度控件：外圈为进度弧，中心显示数字与副标题。
/// </summary>
public class RingGauge : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<RingGauge, double>(nameof(Value), 0);

    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<RingGauge, string>(nameof(Label), "0");

    public static readonly StyledProperty<string> SubLabelProperty =
        AvaloniaProperty.Register<RingGauge, string>(nameof(SubLabel), "");

    public static readonly StyledProperty<double> StrokeWidthProperty =
        AvaloniaProperty.Register<RingGauge, double>(nameof(StrokeWidth), 13);

    public static readonly StyledProperty<IBrush> ValueBrushProperty =
        AvaloniaProperty.Register<RingGauge, IBrush>(nameof(ValueBrush),
            new ImmutableSolidColorBrush(Color.Parse("#F59E0B")));

    static RingGauge()
    {
        AffectsRender<RingGauge>(ValueProperty, LabelProperty, SubLabelProperty,
            StrokeWidthProperty, ValueBrushProperty);
    }

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string SubLabel { get => GetValue(SubLabelProperty); set => SetValue(SubLabelProperty, value); }
    public double StrokeWidth { get => GetValue(StrokeWidthProperty); set => SetValue(StrokeWidthProperty, value); }
    public IBrush ValueBrush { get => GetValue(ValueBrushProperty); set => SetValue(ValueBrushProperty, value); }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        double sw = StrokeWidth;
        double r = Math.Min(w, h) / 2 - sw / 2 - 2;
        if (r <= 0) return;

        var c = new Point(w / 2, h / 2);

        // 底环
        var trackPen = new Pen(new ImmutableSolidColorBrush(Color.Parse("#E2E8F0")), sw,
            lineCap: PenLineCap.Round);
        ctx.DrawEllipse(null, trackPen, new Rect(c.X - r, c.Y - r, 2 * r, 2 * r));

        // 进度弧（从顶部顺时针）
        double frac = Math.Clamp(Value, 0, 1);
        if (frac > 0.004)
        {
            double sweep = frac * Math.PI * 2;
            double a0 = -Math.PI / 2, a1 = a0 + sweep;
            var start = new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0));
            var end = new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1));

            var geo = new StreamGeometry();
            using (var gc = geo.Open())
            {
                gc.BeginFigure(start, false);
                gc.ArcTo(end, new Size(r, r), 0, sweep > Math.PI, SweepDirection.Clockwise);
                gc.EndFigure(false);
            }

            ctx.DrawGeometry(null,
                new Pen(ValueBrush, sw, lineCap: PenLineCap.Round), geo);
        }

        // 中心文字
        DrawCenter(ctx, c);
    }

    private void DrawCenter(DrawingContext ctx, Point c)
    {
        var typeface = new Typeface(FontFamily.Default, weight: FontWeight.Bold);

        var ftNum = new FormattedText(Label, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, typeface, 30, new ImmutableSolidColorBrush(Color.Parse("#0F172A")));
        ctx.DrawText(ftNum, new Point(c.X - ftNum.Width / 2, c.Y - ftNum.Height / 2 - 6));

        if (!string.IsNullOrEmpty(SubLabel))
        {
            var ftSub = new FormattedText(SubLabel, CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, Typeface.Default, 12,
                new ImmutableSolidColorBrush(Color.Parse("#64748B")));
            ctx.DrawText(ftSub, new Point(c.X - ftSub.Width / 2, c.Y + 8));
        }
    }
}
