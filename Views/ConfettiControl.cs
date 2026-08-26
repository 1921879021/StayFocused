using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;

namespace StandUpNow.Views;

/// <summary>完成休息时的彩带粒子动画（约 1.6 秒）。</summary>
public class ConfettiControl : Control
{
    private sealed class Particle
    {
        public double X, Y, Vx, Vy, Size, Rot, Vr;
        public IBrush Brush = Brushes.White;
    }

    private readonly List<Particle> _particles = new();
    private readonly Random _rnd = new();
    private DispatcherTimer? _timer;
    private int _frames;

    private static readonly string[] Palette =
    {
        "#10B981", "#F59E0B", "#3B82F6", "#EF4444", "#A855F7", "#FBBF24", "#34D399"
    };

    public void Start()
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 0 || h <= 0) { w = 500; h = 400; }

        _particles.Clear();
        for (int i = 0; i < 100; i++)
        {
            _particles.Add(new Particle
            {
                X = _rnd.NextDouble() * w,
                Y = -_rnd.NextDouble() * h * 0.6 - 10,
                Vx = -1.6 + _rnd.NextDouble() * 3.2,
                Vy = 3.5 + _rnd.NextDouble() * 5,
                Size = 5 + _rnd.NextDouble() * 8,
                Rot = _rnd.NextDouble() * 360,
                Vr = -9 + _rnd.NextDouble() * 18,
                Brush = new ImmutableSolidColorBrush(Color.Parse(Palette[_rnd.Next(Palette.Length)]))
            });
        }

        _frames = 0;
        _timer?.Stop();
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Background,
            (_, _) => Frame());
        _timer.Start();
        InvalidateVisual();
    }

    private void Frame()
    {
        _frames++;
        foreach (var p in _particles)
        {
            p.X += p.Vx;
            p.Y += p.Vy;
            p.Vy += 0.10;
            p.Rot += p.Vr;
        }
        InvalidateVisual();

        if (_frames > 48)
        {
            _timer?.Stop();
            IsVisible = false;
        }
    }

    public override void Render(DrawingContext ctx)
    {
        foreach (var p in _particles)
        {
            double a = p.Rot * Math.PI / 180;
            var m = new Matrix(Math.Cos(a), Math.Sin(a), -Math.Sin(a), Math.Cos(a), p.X, p.Y);
            using var _ = ctx.PushTransform(m);
            ctx.FillRectangle(p.Brush, new Rect(-p.Size / 2, -p.Size / 2, p.Size, p.Size * 0.62), 2);
        }
    }
}
