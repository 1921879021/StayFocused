using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;

namespace StandUpNow.Views;

/// <summary>运行时绘制应用图标（圆角方块 + 白色向上箭头，颜色可指定）。</summary>
public static class IconFactory
{
    public static WindowIcon CreateAppIcon(string colorHex = "#10B981")
    {
        var rtb = new RenderTargetBitmap(new PixelSize(64, 64), new Vector(96, 96));
        using (var ctx = rtb.CreateDrawingContext())
        {
            ctx.FillRectangle(
                new ImmutableSolidColorBrush(Color.Parse(colorHex)),
                new Rect(0, 0, 64, 64), 14);

            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(32, 12), true);
                g.LineTo(new Point(48, 34));
                g.LineTo(new Point(39, 34));
                g.LineTo(new Point(39, 52));
                g.LineTo(new Point(25, 52));
                g.LineTo(new Point(25, 34));
                g.LineTo(new Point(16, 34));
                g.EndFigure(true);
            }
            ctx.DrawGeometry(Brushes.White, null, geo);
        }
        return new WindowIcon(rtb);
    }
}
