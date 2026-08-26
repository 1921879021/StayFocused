using StandUpNow.Models;

namespace StandUpNow.Services;

/// <summary>健康积分与徽章。</summary>
public sealed class PointsService
{
    private readonly DbService _db;

    public PointsService(DbService db) => _db = db;

    /// <summary>记录一次完成的休息并返回本次获得积分（含奖励）。</summary>
    public int RecordCompletion(BreakType type)
    {
        int pts = type == BreakType.Micro ? 5 : 15;
        _db.AddPoint(DateTime.Now, type == BreakType.Micro ? "完成微休息" : "完成大休息", pts);

        int earned = pts;
        bool firstToday = _db.CountCompleted(DateTime.Today) == 1;
        if (firstToday)
        {
            _db.AddPoint(DateTime.Now, "今日首次休息奖励", 5);
            earned += 5;

            int streak = StreakDays();
            if (streak > 0 && streak % 7 == 0)
            {
                _db.AddPoint(DateTime.Now, $"连续坚持 {streak} 天奖励", 20);
                earned += 20;
            }
        }
        return earned;
    }

    public int TodayPoints => _db.PointsOnDay(DateTime.Today);
    public int TotalPoints => _db.PointsTotal();

    /// <summary>连续天数：每天至少完成 1 次休息即算达标。</summary>
    public int StreakDays()
    {
        var d = DateOnly.FromDateTime(DateTime.Today);
        if (_db.CountCompleted(d.ToDateTime(TimeOnly.MinValue)) == 0)
            d = d.AddDays(-1);   // 今天还没休息过，从昨天往前算

        int n = 0;
        while (_db.CountCompleted(d.ToDateTime(TimeOnly.MinValue)) > 0)
        {
            n++;
            d = d.AddDays(-1);
        }
        return n;
    }

    public List<BadgeVm> GetBadges()
    {
        int total = _db.CountCompletedAll();
        int streak = StreakDays();
        int points = _db.PointsTotal();
        bool morning = _db.ExistsCompletedInHourRange(6, 9);
        bool night = _db.ExistsCompletedInHourRange(21, 24);

        return new List<BadgeVm>
        {
            new("🌱", "第一步", "完成第一次休息", total >= 1),
            new("🔥", "七日之约", "连续 7 天坚持休息", streak >= 7),
            new("💪", "百次起身", "累计完成 100 次休息", total >= 100),
            new("🌅", "早起鸟", "在早上 9 点前完成过休息", morning),
            new("🌙", "晚间守护", "在晚上 9 点后完成过休息", night),
            new("👑", "千分达人", "累计健康积分达到 1000", points >= 1000),
        };
    }
}
