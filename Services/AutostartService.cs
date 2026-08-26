using Microsoft.Win32;

namespace StandUpNow.Services;

public static class AutostartService
{
    private const string AppName = "StandUpNow";

    public static void Set(bool enable)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (key == null) return;

            if (enable)
            {
                string exe = Environment.ProcessPath ?? AppContext.BaseDirectory + "StandUpNow.exe";
                key.SetValue(AppName, $"\"{exe}\"");
            }
            else
            {
                if (key.GetValue(AppName) != null)
                    key.DeleteValue(AppName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // 注册表失败不影响主流程
        }
    }
}
