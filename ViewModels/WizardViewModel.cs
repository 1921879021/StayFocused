using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StandUpNow.Models;
using StandUpNow.Services;

namespace StandUpNow.ViewModels;

/// <summary>首次启动引导：选场景 → 偏好开关 → 应用并进入主界面。</summary>
public sealed partial class WizardViewModel : ObservableObject
{
    private readonly DbService _db;
    private readonly AppSettings _s;
    private readonly Action<bool> _postureChanged;

    public WizardViewModel(DbService db, AppSettings settings, Action<bool> postureChanged)
    {
        _db = db;
        _s = settings;
        _postureChanged = postureChanged;
    }

    public event Action? FinishRequested;

    [ObservableProperty] private int _selectedScenario;

    [ObservableProperty]
    private int _step;

    partial void OnStepChanged(int value)
    {
        OnPropertyChanged(nameof(Step0));
        OnPropertyChanged(nameof(Step1));
    }

    public bool Step0 => Step == 0;
    public bool Step1 => Step == 1;

    [ObservableProperty] private bool _lazyEnabled = true;
    [ObservableProperty] private bool _lockMode;
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _postureEnabled;

    [RelayCommand]
    private void Next() => Step = 1;

    [RelayCommand]
    private void Back() => Step = 0;

    [RelayCommand]
    private void Finish()
    {
        // 场景预设：微休息间隔 / 大休息间隔
        (int Micro, int Full)[] presets = { (45, 120), (40, 110), (40, 120), (40, 100) };
        var p = presets[Math.Clamp(SelectedScenario, 0, presets.Length - 1)];

        _s.MicroBreakIntervalMin = p.Micro;
        _s.FullBreakIntervalMin = p.Full;
        _s.LazyModeEnabled = LazyEnabled;
        _s.LockScreenModeEnabled = LockMode;
        _s.StartWithWindows = StartWithWindows;
        _s.PostureDetectionEnabled = PostureEnabled;

        _db.SaveSettings(_s);
        if (OperatingSystem.IsWindows())
            AutostartService.Set(_s.StartWithWindows);
        _postureChanged(_s.PostureDetectionEnabled);
        _db.SaveRawSetting("first_run_done", "1");

        FinishRequested?.Invoke();
    }
}
