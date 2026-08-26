using System;
using System.Threading;
using Avalonia;

namespace StandUpNow;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // 单实例检查放在 Avalonia 启动之前，避免 Dispatcher 已关闭导致崩溃
        using var mutex = new Mutex(true, "Local\\StandUpNow.SingleInstance", out var isNew);
        if (!isNew) return;

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
