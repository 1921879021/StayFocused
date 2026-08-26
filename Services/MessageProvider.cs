namespace StandUpNow.Services;

using StandUpNow.Models;

/// <summary>有"说服力"的提醒文案，随忽略次数和当日久坐时长升级。</summary>
public static class MessageProvider
{
    private static readonly Random Rnd = new();

    public static (string Title, string Body) Get(BreakType type, int sitTodayMin, int ignoreStreak)
    {
        bool escalate = ignoreStreak >= 2 || sitTodayMin >= 240;
        string sitTxt = sitTodayMin >= 60
            ? $"{sitTodayMin / 60} 小时 {sitTodayMin % 60} 分钟"
            : $"{sitTodayMin} 分钟";

        if (escalate)
            return ("⚠️ 健康提示",
                $"今天已经累计坐了{sitTxt}。久坐人群患心血管疾病的风险增加15%。你不必一次做很多，但必须开始做。");

        if (type == BreakType.Micro)
        {
            string[] bodies =
            {
                "已经连续坐了一会儿，血液循环开始变慢。站起来伸个懒腰吧，只需要1分钟！",
                "喝口水、望望远处，让眼睛和腰都松一松，1 分钟就够～"
            };
            return (Pick("该微休息啦 ☕", "起身活动一下 🤸"), Pick(bodies));
        }

        string[] fullBodies =
        {
            "连续坐的时间不短了，腰椎压力已经接近站立时的2倍。起来走动几分钟，能让大脑重新清醒。",
            "去接杯水、走廊溜达一圈吧！身体动起来，思路也会更清晰。"
        };
        var body = Pick(fullBodies);
        if (Rnd.NextDouble() < 0.35)
            body += "\n小贴士：如果有升降桌，可以把桌面升高，站立工作 15 分钟效果更佳。";
        return (Pick("大休息时间到 🚶", "该离开座位啦 🌿"), body);
    }

    public static List<string> Stretches(BreakType type)
        => type == BreakType.Micro
            ? new List<string>
            {
                "缓慢抬头看天花板 5 秒",
                "双手背后交叉拉伸 10 秒",
                "左右转头，耳朵找肩膀，各 5 秒",
                "耸肩后沉肩，重复 8 次",
                "手腕绕环 10 秒"
            }
            : new List<string>
            {
                "起身接一杯水，慢慢喝完",
                "来回走动 2 分钟，摆动手臂",
                "靠墙站立，体侧拉伸各 30 秒",
                "缓慢深蹲 10 次",
                "闭眼远眺窗外 20 秒"
            };

    private static string Pick(params string[] arr) => arr[Rnd.Next(arr.Length)];
}
