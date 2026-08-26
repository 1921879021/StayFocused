# 站起来 StandUpNow

一款跨平台的久坐提醒与健康工具（Avalonia UI + .NET 8），帮助久坐人群养成规律起身习惯。

> 久坐人群患心血管疾病的风险增加 15%。你不必一次做很多，但必须开始做。

## ✨ 功能

### 智能提醒
- **微休息 / 大休息**双定时：默认每 40 分钟起身 1 分钟，每 2 小时走动 6 分钟（可配置）
- **懒惰模式**：检测到打字/鼠标高频操作自动顺延提醒，不打断心流
- **免打扰时段**：午休等时间段静默，支持跨午夜
- **全屏检测**：演示、看视频、游戏时自动静默
- **锁定屏模式**（可选）：大休息全屏倒计时 + 紧急跳过二次确认

### 交互设计
- 提醒弹窗需输入**验证码**才能确认完成（迫使眼睛和手都活动）
- 跟随式拉伸动作轮播（每 10 秒换一个）
- 完成休息时**彩带动画 + 合成提示音**正反馈
- **全局热键**：`Ctrl+Alt+B` 微休息 · `Ctrl+Alt+F` 大休息 · `Ctrl+Alt+P` 暂停/恢复

### 可视化激励
- 仪表盘：今日久坐/活动估算/休息次数/积分/连续天数 + 环形进度
- 本周概览柱状图、6 枚成就徽章
- 历史报表（7/30 天）+ 双轴趋势图 + CSV 导出
- **周报自动生成**（每周首次启动，Markdown 格式）
- **分享卡片**：一键生成精美周卡 PNG 并复制到剪贴板，微信 Ctrl+V 直接发图

### 健康扩展（实验性）
- 摄像头**姿势识别**：检测头前倾/驼背并温柔提示，阈值可调、状态栏实时读数（画面不上传）
- 托盘图标随连续坐姿**绿→琥珀→红**变色

### 系统集成
- 托盘常驻，点击图标显示/收起主界面
- 开机自启（Windows 注册表，HKCU）
- 数据本地 SQLite 存储，不上传任何数据

## 📥 下载

从 [Releases](../../releases) 下载 `StandUpNow_Setup_1.0.0.exe`（免管理员权限、全中文安装向导），或直接运行 `dist/` 中的安装包。

## 🛠 构建

```bash
# 还原 & 编译（需要 .NET 8 SDK）
dotnet build

# 运行
dotnet run

# 发布单文件版（自包含运行时）
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true

# 打包安装程序（需要 Inno Setup 6，ISCC.exe）
iscc setup.iss   # 输出 dist/StandUpNow_Setup_1.0.0.exe
```

## 🧱 技术栈

| 模块 | 技术 |
|---|---|
| UI 框架 | Avalonia UI 11（MVVM，CommunityToolkit.Mvvm） |
| 数据存储 | SQLite（Microsoft.Data.Sqlite） |
| 空闲检测 | Win32 `GetLastInputInfo` |
| 全屏/热键 | Win32（前台窗口监控 / RegisterHotKey） |
| 姿势识别 | OpenCVSharp4（Haar 人脸级联 + 姿态启发式） |
| 安装器 | Inno Setup 6（中文界面） |

## 📁 目录结构

```
├── Models/          # 枚举、设置模型
├── Services/        # 调度器、空闲监控、积分、周报、分享卡片、姿势识别、热键等
├── ViewModels/      # MVVM 视图模型
├── Views/           # 主窗口、提醒窗、向导、自绘控件（环形进度/趋势图/彩带）
├── Assets/          # 应用图标、人脸级联模型
└── setup.iss        # Inno Setup 打包脚本
```

## 📄 许可证

MIT
