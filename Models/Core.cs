namespace StandUpNow.Models;

public enum BreakType
{
    Micro = 0,
    Full = 1
}

public enum BreakStatus
{
    Completed = 0,
    Skipped = 1,
    Missed = 2,
    Postponed = 3
}

public sealed record BreakRecord(DateTime Ts, BreakType Type, BreakStatus Status);

public sealed record ReminderResult(BreakType Type, BreakStatus Status);

public sealed class AppSettings
{
    public int MicroBreakIntervalMin { get; set; } = 40;
    public int MicroBreakDurationSec { get; set; } = 75;
    public int FullBreakIntervalMin { get; set; } = 120;
    public int FullBreakDurationSec { get; set; } = 360;
    public int ActiveThresholdSec { get; set; } = 60;
    public int AwayThresholdMin { get; set; } = 5;

    public bool LazyModeEnabled { get; set; } = true;
    public int LazyPostponeMin { get; set; } = 5;
    public int MaxAutoPostpones { get; set; } = 3;

    public bool LockScreenModeEnabled { get; set; }
    public bool PostureDetectionEnabled { get; set; }
    public bool StartWithWindows { get; set; }

    // 姿势识别阈值（可调优）
    public double PostureLeanThreshold { get; set; } = 1.13;   // 脸宽比基线超过此值 → 头前倾
    public double PostureDipThreshold { get; set; } = 0.05;    // 脸中心下移比例超过此值 → 低头驼背
    public int PostureTipCooldownMin { get; set; } = 5;        // 两次提示的最小间隔

    // 免打扰与全屏
    public bool DndEnabled { get; set; }                        // 免打扰时段开关
    public int DndStartMin { get; set; } = 720;                 // 开始（分钟数，12:00）
    public int DndEndMin { get; set; } = 810;                   // 结束（13:30）
    public bool PauseOnFullscreen { get; set; } = true;         // 检测到全屏应用时静默
}

public sealed class BadgeVm(string emoji, string name, string desc, bool earned)
{
    public string Emoji { get; } = emoji;
    public string Name { get; } = name;
    public string Desc { get; } = desc;
    public bool Earned { get; } = earned;
    public double EarnedOpacity => Earned ? 1.0 : 0.25;
}
