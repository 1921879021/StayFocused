using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StandUpNow.Models;
using StandUpNow.Services;

namespace StandUpNow.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private static readonly JsonSerializerOptions JsonOpt = new() { WriteIndented = false };

    private readonly AppSettings _s;
    private readonly DbService _db;
    private readonly Action<bool> _postureChanged;
    private readonly Func<string> _postureStatusGetter;
    private readonly Action _testReminder;

    public SettingsViewModel(
        AppSettings settings,
        DbService db,
        Action<bool> postureChanged,
        Func<string> postureStatus,
        Action testReminder)
    {
        _s = settings;
        _db = db;
        _postureChanged = postureChanged;
        _postureStatusGetter = postureStatus;
        _testReminder = testReminder;

        _microIntervalMin = settings.MicroBreakIntervalMin;
        _microDurationSec = settings.MicroBreakDurationSec;
        _fullIntervalMin = settings.FullBreakIntervalMin;
        _fullDurationSec = settings.FullBreakDurationSec;
        _lazyEnabled = settings.LazyModeEnabled;
        _lazyPostponeMin = settings.LazyPostponeMin;
        _maxAutoPostpones = settings.MaxAutoPostpones;
        _lockMode = settings.LockScreenModeEnabled;
        _postureEnabled = settings.PostureDetectionEnabled;
        _startWithWindows = settings.StartWithWindows;
        _postureStatusText = postureStatus();
        _postureLean = settings.PostureLeanThreshold;
        _postureDip = settings.PostureDipThreshold;
        _postureCooldown = settings.PostureTipCooldownMin;
        _dndEnabled = settings.DndEnabled;
        _dndStartIndex = Math.Clamp(settings.DndStartMin / 30, 0, 47);
        _dndEndIndex = Math.Clamp(settings.DndEndMin / 30, 0, 47);
        _pauseOnFullscreen = settings.PauseOnFullscreen;
    }

    public List<string> TimeOptions { get; } =
        Enumerable.Range(0, 48).Select(i => $"{i / 2:D2}:{i % 2 * 30:D2}").ToList();

    // ---------- 提醒节奏 ----------

    private int _microIntervalMin;
    public int MicroIntervalMin
    {
        get => _microIntervalMin;
        set { value = Math.Clamp(value, 15, 180); if (SetProperty(ref _microIntervalMin, value)) { _s.MicroBreakIntervalMin = value; Save(); } }
    }

    private int _microDurationSec;
    public int MicroDurationSec
    {
        get => _microDurationSec;
        set { value = Math.Clamp(value, 30, 600); if (SetProperty(ref _microDurationSec, value)) { _s.MicroBreakDurationSec = value; Save(); } }
    }

    private int _fullIntervalMin;
    public int FullIntervalMin
    {
        get => _fullIntervalMin;
        set { value = Math.Clamp(value, 60, 360); if (SetProperty(ref _fullIntervalMin, value)) { _s.FullBreakIntervalMin = value; Save(); } }
    }

    private int _fullDurationSec;
    public int FullDurationSec
    {
        get => _fullDurationSec;
        set { value = Math.Clamp(value, 120, 1800); if (SetProperty(ref _fullDurationSec, value)) { _s.FullBreakDurationSec = value; Save(); } }
    }

    // ---------- 懒惰模式 ----------

    private bool _lazyEnabled;
    public bool LazyEnabled
    {
        get => _lazyEnabled;
        set { if (SetProperty(ref _lazyEnabled, value)) { _s.LazyModeEnabled = value; Save(); } }
    }

    private int _lazyPostponeMin;
    public int LazyPostponeMin
    {
        get => _lazyPostponeMin;
        set { value = Math.Clamp(value, 1, 30); if (SetProperty(ref _lazyPostponeMin, value)) { _s.LazyPostponeMin = value; Save(); } }
    }

    private int _maxAutoPostpones;
    public int MaxAutoPostpones
    {
        get => _maxAutoPostpones;
        set { value = Math.Clamp(value, 0, 10); if (SetProperty(ref _maxAutoPostpones, value)) { _s.MaxAutoPostpones = value; Save(); } }
    }

    // ---------- 交互 / 集成 ----------

    private bool _lockMode;
    public bool LockMode
    {
        get => _lockMode;
        set { if (SetProperty(ref _lockMode, value)) { _s.LockScreenModeEnabled = value; Save(); } }
    }

    private bool _postureEnabled;
    public bool PostureEnabled
    {
        get => _postureEnabled;
        set { if (SetProperty(ref _postureEnabled, value)) { _s.PostureDetectionEnabled = value; Save(); } }
    }

    private bool _startWithWindows;
    public bool StartWithWindows
    {
        get => _startWithWindows;
        set { if (SetProperty(ref _startWithWindows, value)) { _s.StartWithWindows = value; Save(); } }
    }

    // ---------- 姿势识别阈值 ----------

    private double _postureLean;
    public double PostureLean
    {
        get => _postureLean;
        set { value = Math.Clamp(value, 1.00, 1.40); if (SetProperty(ref _postureLean, value)) { _s.PostureLeanThreshold = value; Save(); } }
    }

    private double _postureDip;
    public double PostureDip
    {
        get => _postureDip;
        set { value = Math.Clamp(value, 0.02, 0.12); if (SetProperty(ref _postureDip, value)) { _s.PostureDipThreshold = value; Save(); } }
    }

    private int _postureCooldown;
    public int PostureCooldown
    {
        get => _postureCooldown;
        set { value = Math.Clamp(value, 1, 60); if (SetProperty(ref _postureCooldown, value)) { _s.PostureTipCooldownMin = value; Save(); } }
    }

    // ---------- 免打扰与全屏 ----------

    private bool _dndEnabled;
    public bool DndEnabled
    {
        get => _dndEnabled;
        set { if (SetProperty(ref _dndEnabled, value)) { _s.DndEnabled = value; Save(); } }
    }

    private int _dndStartIndex;
    public int DndStartIndex
    {
        get => _dndStartIndex;
        set { if (SetProperty(ref _dndStartIndex, value)) { _s.DndStartMin = value * 30; Save(); } }
    }

    private int _dndEndIndex;
    public int DndEndIndex
    {
        get => _dndEndIndex;
        set { if (SetProperty(ref _dndEndIndex, value)) { _s.DndEndMin = value * 30; Save(); } }
    }

    private bool _pauseOnFullscreen;
    public bool PauseOnFullscreen
    {
        get => _pauseOnFullscreen;
        set { if (SetProperty(ref _pauseOnFullscreen, value)) { _s.PauseOnFullscreen = value; Save(); } }
    }

    [ObservableProperty] private string _postureStatusText;

    public void RefreshPostureStatus() => PostureStatusText = _postureStatusGetter();

    [RelayCommand]
    private void TestReminder() => _testReminder();

    private void Save()
    {
        try
        {
            _db.SaveRawSetting("settings", JsonSerializer.Serialize(_s, JsonOpt));
            if (OperatingSystem.IsWindows())
                AutostartService.Set(_s.StartWithWindows);
            _postureChanged(_s.PostureDetectionEnabled);
        }
        catch { /* 设置保存失败不中断 */ }
    }
}
