using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StandUpNow.Models;
using StandUpNow.Services;

namespace StandUpNow.ViewModels;

public sealed partial class ReminderViewModel : ObservableObject
{
    private readonly DispatcherTimer _timer;
    private readonly DateTime _end;
    private readonly double _totalSeconds;
    private readonly List<string> _stretches;
    private int _stretchIdx;
    private DateTime _lastStretchChange = DateTime.Now;
    private bool _finished;
    private bool _skipArmed;

    public BreakType Type { get; }
    public bool IsLockMode { get; }
    public string CaptchaCode { get; }
    public ReminderResult? Result { get; private set; }

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _body = "";
    [ObservableProperty] private string _stretchText = "";
    [ObservableProperty] private string _remainingText = "";
    [ObservableProperty] private string _captchaCodeDisplay = "";
    [ObservableProperty] private string _captchaInput = "";
    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private double _progress = 1;
    [ObservableProperty] private bool _isSkipArmed;
    [ObservableProperty] private string _skipButtonText = "紧急跳过";

    public event Action<ReminderResult>? Finished;
    public event Action? RequestClose;

    public ReminderViewModel(BreakType type, AppSettings settings, int ignoreStreak, int sitTodayMinutes)
    {
        Type = type;
        IsLockMode = settings.LockScreenModeEnabled && type == BreakType.Full;

        (Title, Body) = MessageProvider.Get(type, sitTodayMinutes, ignoreStreak);
        _stretches = MessageProvider.Stretches(type);
        StretchText = "🧘 " + _stretches[0];

        CaptchaCode = Random.Shared.Next(1000, 9999).ToString();
        CaptchaCodeDisplay = string.Join(' ', CaptchaCode.ToCharArray());

        int dur = type == BreakType.Micro ? settings.MicroBreakDurationSec : settings.FullBreakDurationSec;
        _totalSeconds = Math.Max(10, dur);
        _end = DateTime.Now.AddSeconds(_totalSeconds);

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, OnTick);
        _timer.Start();
        OnTick(this, EventArgs.Empty);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (_finished) return;

        var left = _end - DateTime.Now;
        if (left < TimeSpan.Zero) left = TimeSpan.Zero;

        RemainingText = $"{(int)left.TotalMinutes:D2}:{left.Seconds:D2}";
        Progress = 1 - left.TotalSeconds / _totalSeconds;

        // 跟随式健身动作轮播：每 10 秒换一个
        if ((DateTime.Now - _lastStretchChange).TotalSeconds >= 10 && _stretches.Count > 0)
        {
            _stretchIdx = (_stretchIdx + 1) % _stretches.Count;
            StretchText = "🧘 " + _stretches[_stretchIdx];
            _lastStretchChange = DateTime.Now;
        }

        if (left == TimeSpan.Zero)
        {
            if (IsLockMode)
                Complete();                       // 锁定模式到点自动完成
            else
                Finish(new ReminderResult(Type, BreakStatus.Missed));   // 普通弹窗超时未理 → 记为错过
        }
    }

    [RelayCommand]
    private void Confirm()
    {
        if (_finished) return;
        if (CaptchaInput.Trim() == CaptchaCode)
            Complete();
        else
            ErrorText = "验证码不对哦，抬头看看左边的数字～";
    }

    [RelayCommand]
    private void Postpone()
        => Finish(new ReminderResult(Type, BreakStatus.Postponed));

    [RelayCommand]
    private void Skip()
    {
        if (_finished) return;
        if (!IsLockMode)
        {
            Finish(new ReminderResult(Type, BreakStatus.Skipped));
            return;
        }

        // 锁定模式下的"紧急跳过"需要两次确认，防止无意识点击
        if (!_skipArmed)
        {
            _skipArmed = true;
            IsSkipArmed = true;
            SkipButtonText = "再点一次确认跳过！";

            var disarm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            disarm.Tick += (_, _) =>
            {
                disarm.Stop();
                if (_finished || !_skipArmed) return;
                _skipArmed = false;
                IsSkipArmed = false;
                SkipButtonText = "紧急跳过";
            };
            disarm.Start();
        }
        else
        {
            Finish(new ReminderResult(Type, BreakStatus.Skipped));
        }
    }

    private void Complete()
    {
        Body = "休息完成，干得漂亮！🎉";
        Finish(new ReminderResult(Type, BreakStatus.Completed));
    }

    private void Finish(ReminderResult result)
    {
        if (_finished) return;
        _finished = true;
        _timer.Stop();
        Result = result;
        Finished?.Invoke(result);

        // 完成时不立即关闭：由窗口播放彩带动画后自行关闭
        if (result.Status != BreakStatus.Completed)
            RequestClose?.Invoke();
    }

    /// <summary>窗口被外部关闭（如 Alt+F4）时兜底记为 Missed。</summary>
    public void Stop()
    {
        if (_finished) return;
        _finished = true;
        _timer.Stop();
        Finished?.Invoke(new ReminderResult(Type, BreakStatus.Missed));
    }
}
