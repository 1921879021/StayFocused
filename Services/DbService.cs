using Microsoft.Data.Sqlite;
using StandUpNow.Models;

namespace StandUpNow.Services;

public sealed class DbService : IDisposable
{
    private readonly object _gate = new();
    private readonly SqliteConnection _conn;

    public static string DefaultPath
    {
        get
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "StandUpNow");
            return Path.Combine(dir, "standupnow.db");
        }
    }

    public DbService()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DefaultPath)!);
        _conn = new SqliteConnection($"Data Source={DefaultPath}");
        _conn.Open();
    }

    public void Init()
    {
        Exec("""
            CREATE TABLE IF NOT EXISTS break_records(id INTEGER PRIMARY KEY AUTOINCREMENT, ts TEXT NOT NULL, type INTEGER NOT NULL, status INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS day_stats(d TEXT PRIMARY KEY, longest_sit_min INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS activity_minutes(d TEXT NOT NULL, h INTEGER NOT NULL, sec INTEGER NOT NULL, PRIMARY KEY(d,h));
            CREATE TABLE IF NOT EXISTS points_ledger(id INTEGER PRIMARY KEY AUTOINCREMENT, d TEXT NOT NULL, ts TEXT NOT NULL, reason TEXT NOT NULL, pts INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS kv(k TEXT PRIMARY KEY, v TEXT NOT NULL);
            """);
    }

    // ---------- 基础执行 ----------

    private void Exec(string sql)
    {
        lock (_gate)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }
    }

    private int ExecScalar(string sql, params (string Name, object Value)[] ps)
    {
        lock (_gate)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v);
            var o = cmd.ExecuteScalar();
            return o == null || o is DBNull ? 0 : Convert.ToInt32(o);
        }
    }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string Name, object Value)[] ps)
    {
        lock (_gate)
        {
            var list = new List<T>();
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v);
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(map(r));
            return list;
        }
    }

    private void Run(string sql, params (string Name, object Value)[] ps)
    {
        lock (_gate)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v);
            cmd.ExecuteNonQuery();
        }
    }

    internal static string D(DateTime t) => t.ToString("yyyy-MM-dd");
    internal static string T(DateTime t) => t.ToString("yyyy-MM-dd HH:mm:ss");

    // ---------- break_records ----------

    public void InsertBreak(BreakRecord r)
        => Run("INSERT INTO break_records(ts,type,status) VALUES($t,$ty,$s)",
            ("$t", T(r.Ts)), ("$ty", (int)r.Type), ("$s", (int)r.Status));

    /// <summary>按天统计【已完成】的休息次数（key=yyyy-MM-dd）。</summary>
    public Dictionary<string, (int Micro, int Full)> CompletedCountsByDay(DateTime from, DateTime to)
    {
        var rows = Query(
            """
            SELECT substr(ts,1,10) d,
                      SUM(CASE WHEN type=0 THEN 1 ELSE 0 END) m,
                      SUM(CASE WHEN type=1 THEN 1 ELSE 0 END) f
               FROM break_records WHERE status=0 AND ts >= $a AND ts < $b GROUP BY d
            """,
            r => (r.GetString(0), r.GetInt32(1), r.GetInt32(2)),
            ("$a", T(from)), ("$b", T(to)));
        var dict = new Dictionary<string, (int, int)>();
        foreach (var (d, m, f) in rows) dict[d] = (m, f);
        return dict;
    }

    public int CountCompleted(DateTime dayStart)
        => ExecScalar("SELECT COUNT(*) FROM break_records WHERE status=0 AND ts >= $a AND ts < $b",
            ("$a", T(dayStart)), ("$b", T(dayStart.AddDays(1))));

    public int CountCompletedAll()
        => ExecScalar("SELECT COUNT(*) FROM break_records WHERE status=0");

    public bool ExistsCompletedInHourRange(int fromHour, int toHour)
        => ExecScalar(
            "SELECT COUNT(*) FROM break_records WHERE status=0 AND CAST(substr(ts,12,2) AS INTEGER) >= $a AND CAST(substr(ts,12,2) AS INTEGER) < $b",
            ("$a", fromHour), ("$b", toHour)) > 0;

    // ---------- day_stats ----------

    public void UpsertLongestSit(string day, int minutes)
        => Run("""
               INSERT INTO day_stats(d, longest_sit_min) VALUES($d, $m)
               ON CONFLICT(d) DO UPDATE SET longest_sit_min = MAX(longest_sit_min, excluded.longest_sit_min)
               """,
            ("$d", day), ("$m", minutes));

    public Dictionary<string, int> LongestSitByDay(DateTime from, DateTime to)
    {
        var rows = Query("SELECT d, longest_sit_min FROM day_stats WHERE d >= $a AND d <= $b",
            r => (r.GetString(0), r.GetInt32(1)),
            ("$a", D(from.Date)), ("$b", D(to.Date)));
        var dict = new Dictionary<string, int>();
        foreach (var (d, m) in rows) dict[d] = m;
        return dict;
    }

    // ---------- activity_minutes ----------

    public void AddActiveSeconds(string day, int hour, int seconds)
        => Run("""
               INSERT INTO activity_minutes(d,h,sec) VALUES($d,$h,$s)
               ON CONFLICT(d,h) DO UPDATE SET sec = sec + excluded.sec
               """,
            ("$d", day), ("$h", hour), ("$s", seconds));

    public int ActiveSecondsOnDay(DateTime day)
        => ExecScalar("SELECT COALESCE(SUM(sec),0) FROM activity_minutes WHERE d=$d", ("$d", D(day)));

    public Dictionary<string, int> ActiveSecondsByDay(DateTime from, DateTime to)
    {
        var rows = Query(
            "SELECT d, SUM(sec) FROM activity_minutes WHERE d >= $a AND d <= $b GROUP BY d",
            r => (r.GetString(0), r.GetInt32(1)),
            ("$a", D(from.Date)), ("$b", D(to.Date)));
        var dict = new Dictionary<string, int>();
        foreach (var (d, s) in rows) dict[d] = s;
        return dict;
    }

    // ---------- points_ledger ----------

    public void AddPoint(DateTime ts, string reason, int pts)
        => Run("INSERT INTO points_ledger(d,ts,reason,pts) VALUES($d,$t,$r,$p)",
            ("$d", D(ts)), ("$t", T(ts)), ("$r", reason), ("$p", pts));

    public int PointsOnDay(DateTime day)
        => ExecScalar("SELECT COALESCE(SUM(pts),0) FROM points_ledger WHERE d=$d", ("$d", D(day)));

    public int PointsTotal()
        => ExecScalar("SELECT COALESCE(SUM(pts),0) FROM points_ledger");

    public Dictionary<string, int> PointsByDay(DateTime from, DateTime to)
    {
        var rows = Query("SELECT d, SUM(pts) FROM points_ledger WHERE d >= $a AND d <= $b GROUP BY d",
            r => (r.GetString(0), r.GetInt32(1)),
            ("$a", D(from.Date)), ("$b", D(to.Date)));
        var dict = new Dictionary<string, int>();
        foreach (var (d, p) in rows) dict[d] = p;
        return dict;
    }

    // ---------- 设置（KV） ----------

    public void SaveSettings(Models.AppSettings s)
        => SaveRawSetting("settings", System.Text.Json.JsonSerializer.Serialize(s));

    public Models.AppSettings LoadSettings()
    {
        try
        {
            string? json = LoadRawSetting("settings");
            if (json != null)
                return System.Text.Json.JsonSerializer.Deserialize<Models.AppSettings>(json) ?? new();
        }
        catch { }
        return new Models.AppSettings();
    }

    public void SaveRawSetting(string key, string value)
        => Run("INSERT INTO kv(k,v) VALUES($k,$v) ON CONFLICT(k) DO UPDATE SET v=excluded.v",
            ("$k", key), ("$v", value));

    public string? LoadRawSetting(string key)
    {
        lock (_gate)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT v FROM kv WHERE k=$k";
            cmd.Parameters.AddWithValue("$k", key);
            var o = cmd.ExecuteScalar();
            return o is string s ? s : null;
        }
    }

    public void Dispose()
    {
        lock (_gate) _conn.Dispose();
    }
}
