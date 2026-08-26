using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace StandUpNow.Views;

/// <summary>右下角轻提示气泡，5 秒后自动消失。</summary>
public sealed class Toast : Window
{
    private Toast(string message)
    {
        SystemDecorations = SystemDecorations.None;
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        TransparencyBackgroundFallback = Brushes.Transparent;
        Background = Brushes.Transparent;

        Content = new Border
        {
            Background = new ImmutableSolidColorBrush(Color.Parse("#E6334155")),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18, 12),
            MaxWidth = 400,
            Child = new TextBlock
            {
                Text = message,
                Foreground = Brushes.White,
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap
            }
        };

        Opened += (_, _) =>
        {
            try
            {
                var screen = Screens.Primary;
                if (screen == null) return;
                var wa = screen.WorkingArea;
                double scl = screen.Scaling;
                Position = new PixelPoint(
                    wa.Right - (int)(Width * scl) - 24,
                    wa.Bottom - (int)(Height * scl) - 24 - 56);
            }
            catch { }
        };

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += (_, _) => { timer.Stop(); Close(); };
        timer.Start();
    }

    public static void Show(string message)
        => Dispatcher.UIThread.Post(() => new Toast(message).Show());
}
