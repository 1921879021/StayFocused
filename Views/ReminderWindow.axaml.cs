using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StandUpNow.Models;
using StandUpNow.Services;
using StandUpNow.ViewModels;

namespace StandUpNow.Views;

public partial class ReminderWindow : Window
{
    private readonly ReminderViewModel _vm;

    public ReminderWindow(ReminderViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Icon = IconFactory.CreateAppIcon();

        vm.RequestClose += Close;
        vm.Finished += OnFinished;
        Closed += (_, _) => _vm.Stop();

        this.FindControl<ConfettiControl>("Confetti");

        if (vm.IsLockMode)
        {
            // 全屏锁定：覆盖主屏工作区、无边框、置顶
            SystemDecorations = SystemDecorations.None;
            SizeToContent = SizeToContent.Manual;
            ShowInTaskbar = false;
            ShowActivated = true;

            var screen = Screens.Primary;
            if (screen != null)
            {
                var wa = screen.WorkingArea;
                double scl = screen.Scaling;
                Width = wa.Width / scl;
                Height = wa.Height / scl;
                Position = new PixelPoint(wa.X, wa.Y);
            }
        }
        else
        {
            // 右下角弹出，不抢焦点
            ShowActivated = false;
            SizeToContent = SizeToContent.Height;
            Opened += (_, _) => PositionToBottomRight();
            PositionToBottomRight();
        }
    }

    private void OnFinished(ReminderResult result)
    {
        if (result.Status != BreakStatus.Completed) return;   // 其他状态由 RequestClose 立即关闭

        // 🎉 完成庆祝：提示音 + 彩带，1.6 秒后自动关闭
        ChimeService.Play();
        var confetti = this.FindControl<ConfettiControl>("Confetti");
        if (confetti != null)
        {
            confetti.IsVisible = true;
            Dispatcher.UIThread.Post(() => confetti.Start());
        }
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
        t.Tick += (_, _) => { t.Stop(); Close(); };
        t.Start();
    }

    private void PositionToBottomRight()
    {
        try
        {
            var screen = Screens.Primary;
            if (screen == null) return;
            var wa = screen.WorkingArea;
            double scl = screen.Scaling;
            Position = new PixelPoint(
                wa.Right - (int)(Width * scl) - 24,
                wa.Bottom - (int)(Height * scl) - 24);
        }
        catch { }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Enter && !_vm.IsLockMode)
            _vm.ConfirmCommand.Execute(null);
    }
}
