using System;
using System.Collections.Generic;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using StandUpNow.Models;
using StandUpNow.Services;
using StandUpNow.ViewModels;
using StandUpNow.Views;

namespace StandUpNow;

public sealed class App : Application
{
    private DbService _db = null!;
    private AppSettings _settings = null!;
    private ActivityMonitor _monitor = null!;
    private BreakScheduler _scheduler = null!;
    private PointsService _points = null!;
    private ReportService _reports = null!;
    private CardService _cards = null!;
    private PostureService? _posture;
    private HotkeyService? _hotkeys;
    private TrayIcon? _tray;
    private WindowIcon? _iconOk, _iconWarn, _iconOver;
    private MainWindow? _mainWindow;
    private ReminderWindow? _reminderWindow;
    private bool _allowExit;

    public static App Instance { get; private set; } = null!;

    /// <summary>供 ViewModel 访问剪贴板等 TopLevel 服务。</summary>
    internal TopLevel? MainTopLevel => _mainWindow;

    public override void Initialize()
        => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Instance = this;

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _db = new DbService();
            _db.Init();
            _settings = _db.LoadSettings();

            _monitor = new ActivityMonitor(_db, _settings);
            _scheduler = new BreakScheduler(_settings, _monitor);
            _points = new PointsService(_db);
            _reports = new ReportService(_db, _points);
            _cards = new CardService(_db, _points);

            if (OperatingSystem.IsWindows() && _settings.StartWithWindows)
                AutostartService.Set(true);

            if (_settings.PostureDetectionEnabled && OperatingSystem.IsWindows())
                StartPosture();

            _scheduler.ReminderRequested += OnReminderRequested;

            BuildTrayIcon(desktop);

            var mainVm = new MainViewModel(
                _db, _settings, _monitor, _scheduler, _points, _reports, _cards,
                postureChanged: enabled =>
                {
                    if (enabled) StartPosture(); else StopPosture();
                },
                postureStatus: () => _posture?.Status ?? "未启用",
                testReminder: () => _scheduler.TriggerNow(BreakType.Micro));

            _mainWindow = new MainWindow { DataContext = mainVm };
            _mainWindow.Closing += (_, e) =>
            {
                if (!_allowExit)
                {
                    e.Cancel = true;
                    _mainWindow.Hide();
                }
            };

            desktop.ShutdownRequested += (_, _) => Cleanup();
            desktop.MainWindow = _mainWindow;

            // 首次启动：先显示引导向导，结束后进入主界面
            if (_db.LoadRawSetting("first_run_done") == null)
            {
                var wizardVm = new WizardViewModel(_db, _settings,
                    enabled => { if (enabled) StartPosture(); else StopPosture(); });
                var wizard = new WizardWindow(wizardVm);
                wizard.Closed += (_, _) =>
                {
                    if (_db.LoadRawSetting("first_run_done") == null)
                        _db.SaveRawSetting("first_run_done", "1");   // 跳过引导也视为完成
                    Dispatcher.UIThread.Post(ShowMain);
                };
                wizard.Show();
            }
            else
            {
                _mainWindow.Show();
            }

            _monitor.Start();
            _scheduler.Start();

            // 全局热键：Ctrl+Alt+B / F / P
            if (OperatingSystem.IsWindows())
            {
                _hotkeys = new HotkeyService();
                _hotkeys.HotkeyPressed += OnHotkey;
                _hotkeys.Start();
            }

            // 每周首次启动自动生成上周周报
            Dispatcher.UIThread.Post(() =>
            {
                try
                {
                    var path = _reports.MaybeGenerateWeeklyReport();
                    if (path != null) Toast.Show("📄 上周健康周报已生成：" + path);
                }
                catch { }
            });
        }

        base.OnFrameworkInitializationCompleted();
    }

    // ---------- 提醒弹窗 ----------

    private void OnReminderRequested(BreakType type)
    {
        if (_reminderWindow != null)
        {
            _scheduler.SnoozeMinutes(2);
            return;
        }

        var vm = new ReminderViewModel(type, _settings, _scheduler.IgnoreStreak, _monitor.TodaySitMinutes);

        vm.Finished += r =>
        {
            _db.InsertBreak(new BreakRecord(DateTime.Now, r.Type, r.Status));
            if (r.Status == BreakStatus.Completed)
            {
                int earned = _points.RecordCompletion(r.Type);
                Toast.Show($"休息完成，+{earned} 积分 🎉");
            }
            _scheduler.NotifyReminderClosed(r.Type, r.Status);
        };

        var win = new ReminderWindow(vm);
        win.Closed += (_, _) => _reminderWindow = null;

        _reminderWindow = win;
        win.Show();
    }

    // ---------- 姿势识别 ----------

    private void StartPosture()
    {
        if (_posture != null) return;
        _posture = new PostureService(_settings);
        _posture.TipRaised += msg => Dispatcher.UIThread.Post(() => Toast.Show("🧍 " + msg));
        _posture.Start();
    }

    private void StopPosture()
    {
        _posture?.Dispose();
        _posture = null;
    }

    // ---------- 托盘 ----------

    private void BuildTrayIcon(IClassicDesktopStyleApplicationLifetime desktop)
    {
        static NativeMenuItem Item(string header, Action action)
            => new(header) { Command = new CommunityToolkit.Mvvm.Input.RelayCommand(action) };

        var menu = new NativeMenu();
        menu.Items.Add(Item("打开主界面", ShowMain));
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(Item("立即微休息", () => _scheduler.TriggerNow(BreakType.Micro)));
        menu.Items.Add(Item("立即大休息", () => _scheduler.TriggerNow(BreakType.Full)));
        menu.Items.Add(Item("暂停提醒 1 小时", () =>
        {
            _scheduler.PauseForMinutes(60);
            Toast.Show("已暂停提醒 1 小时，到时自动恢复 ⏸");
        }));
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(Item("退出", () =>
        {
            _allowExit = true;
            desktop.Shutdown();
        }));

        var tray = new TrayIcon
        {
            Icon = IconFactory.CreateAppIcon(),
            ToolTipText = "站起来 · 久坐健康助手",
            Menu = menu,
            IsVisible = true
        };
        _tray = tray;
        tray.Clicked += (_, _) => ToggleMainWindow();
        _iconOk = IconFactory.CreateAppIcon("#10B981");
        _iconWarn = IconFactory.CreateAppIcon("#F59E0B");
        _iconOver = IconFactory.CreateAppIcon("#EF4444");
        tray.Icon = _iconOk;

        var statusTimer = new DispatcherTimer(TimeSpan.FromSeconds(5), DispatcherPriority.Background,
            (_, _) => UpdateTrayStatus());
        statusTimer.Start();
        UpdateTrayStatus();

        var icons = new TrayIcons();
        icons.Add(tray);
        TrayIcon.SetIcons(this, icons);
    }

    /// <summary>托盘图标随连续坐姿变色：绿→琥珀→红，tooltip 显示实时状态。</summary>
    private void UpdateTrayStatus()
    {
        if (_tray == null) return;
        try
        {
            int sit = _monitor.CurrentSitMinutes;
            double frac = (double)sit / Math.Max(15, _settings.MicroBreakIntervalMin);
            var icon = frac >= 1 ? _iconOver : frac >= 0.5 ? _iconWarn : _iconOk;
            if (icon != null && _tray.Icon != icon) _tray.Icon = icon;

            string suffix = _scheduler.IsPaused ? " · 已暂停 ⏸" : "";
            _tray.ToolTipText = $"站起来 · 已连续坐 {sit} 分钟{suffix}";
        }
        catch { }
    }

    private void OnHotkey(int id)
    {
        switch (id)
        {
            case HotkeyService.IdMicro:
                _scheduler.TriggerNow(BreakType.Micro);
                break;
            case HotkeyService.IdFull:
                _scheduler.TriggerNow(BreakType.Full);
                break;
            case HotkeyService.IdPause:
                if (_scheduler.IsPaused)
                {
                    _scheduler.Resume();
                    Toast.Show("已恢复提醒 ▶");
                }
                else
                {
                    _scheduler.PauseForMinutes(60);
                    Toast.Show("已暂停提醒 1 小时 ⏸");
                }
                break;
        }
    }

    internal void ShowMain()
    {
        if (_mainWindow == null) return;
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    /// <summary>点击托盘图标：主界面在前台则收起，否则弹出并置前。</summary>
    internal void ToggleMainWindow()
    {
        if (_mainWindow == null) return;
        if (_mainWindow.IsVisible && IsMainWindowForeground())
        {
            _mainWindow.Hide();
        }
        else
        {
            ShowMain();
        }
    }

    private bool IsMainWindowForeground()
    {
        try
        {
            var winHandle = _mainWindow!.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (winHandle == IntPtr.Zero) return _mainWindow.IsActive;
            return NativeWindow.ForegroundWindow == winHandle;
        }
        catch
        {
            return _mainWindow.IsActive;
        }
    }

    private void Cleanup()
    {
        try { _hotkeys?.Dispose(); } catch { }
        try { _monitor.Dispose(); } catch { }
        try { _scheduler.Dispose(); } catch { }
        try { _posture?.Dispose(); } catch { }
        try { _db.Dispose(); } catch { }
    }
}
