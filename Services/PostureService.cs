using CommunityToolkit.Mvvm.ComponentModel;
using OpenCvSharp;
using StandUpNow.Models;

namespace StandUpNow.Services;

/// <summary>
/// 摄像头姿势识别（Windows + OpenCV Haar 人脸）：
/// 以开启动后前 25 帧人脸框建立基线，之后检测
/// ① 脸部变宽变大 → 头部前倾靠近屏幕；② 脸中心下移/变矮 → 低头驼背。
/// 阈值与冷却时间可在设置中调优，状态栏实时显示当前读数。
/// </summary>
public sealed partial class PostureService : ObservableObject, IDisposable
{
    private readonly AppSettings _s;
    private Thread? _thread;
    private volatile bool _run;
    private DateTime _lastTip = DateTime.MinValue;

    public event Action<string>? TipRaised;

    [ObservableProperty] private string _status = "未启用";

    public PostureService(AppSettings settings) => _s = settings;

    public void Start()
    {
        if (_run) return;
        _run = true;
        Status = "正在启动摄像头…";
        _thread = new Thread(Loop) { IsBackground = true };
        _thread.Start();
    }

    private void Loop()
    {
        try
        {
            string? cascadePath = PrepareCascade();
            if (cascadePath == null)
            {
                Status = "缺少人脸模型文件（Assets/haarcascade_frontalface_default.xml），姿势识别不可用";
                return;
            }

            using var cap = new VideoCapture(0);
            if (!cap.IsOpened())
            {
                Status = "未检测到摄像头，姿势识别不可用";
                return;
            }
            cap.Set(VideoCaptureProperties.FrameWidth, 320);
            cap.Set(VideoCaptureProperties.FrameHeight, 240);
            cap.Set(VideoCaptureProperties.Fps, 5);

            using var classifier = new CascadeClassifier(cascadePath);
            if (classifier.Empty())
            {
                Status = "人脸模型加载失败";
                return;
            }

            using var frame = new Mat();
            using var gray = new Mat();

            double emaW = 0, emaCy = 0, emaH = 0;
            double baseW = 0, baseCy = 0, baseH = 0;
            int frames = 0;

            while (_run)
            {
                cap.Read(frame);
                if (frame.Empty()) { Thread.Sleep(800); continue; }

                Cv2.CvtColor(frame, gray, ColorConversionCodes.BGR2GRAY);
                Cv2.EqualizeHist(gray, gray);

                var faces = classifier.DetectMultiScale(
                    gray, 1.1, 4, HaarDetectionTypes.ScaleImage, new Size(48, 48));

                if (faces.Length > 0)
                {
                    Rect r = faces.OrderByDescending(f => (long)f.Width * f.Height).First();

                    double w = r.Width / (double)frame.Width;                 // 脸宽占比 → 距离
                    double cy = (r.Y + r.Height / 2.0) / frame.Height;        // 脸中心纵向占比 → 低头
                    double h = r.Height / (double)frame.Height;               // 脸高占比 → 驼背缩

                    if (frames < 25)
                    {
                        emaW = w; emaCy = cy; emaH = h;
                        frames++;
                        if (frames == 25)
                        {
                            baseW = emaW; baseCy = emaCy; baseH = emaH;
                            Status = "姿势监测中 📷";
                        }
                    }
                    else
                    {
                        emaW = Lerp(emaW, w, 0.25);
                        emaCy = Lerp(emaCy, cy, 0.25);
                        emaH = Lerp(emaH, h, 0.25);

                        double leanThr = Math.Max(1.02, _s.PostureLeanThreshold);
                        double dipThr = Math.Max(0.02, _s.PostureDipThreshold);
                        int cooldownSec = Math.Max(1, _s.PostureTipCooldownMin) * 60;

                        // 实时读数，方便在设置里调阈值
                        Status = $"监测中 📷 · 距离比 {emaW / Math.Max(0.01, baseW):F2} / {leanThr:F2}"
                               + $" · 低头偏移 {(emaCy - baseCy):+0.000;-0.000} / {dipThr:F3}";

                        if ((DateTime.Now - _lastTip).TotalSeconds > cooldownSec)
                        {
                            if (emaW > baseW * leanThr)
                                Tip("头部离屏幕有点近啦，往后靠一点，护住眼睛和颈椎 🙂");
                            else if (emaCy > baseCy + dipThr || emaH < baseH * (1.0 - dipThr * 2))
                                Tip("下巴有点低、背部有些弯，坐直一点会轻松很多 💪");
                        }
                    }
                }

                Thread.Sleep(700);
            }
        }
        catch (DllNotFoundException)
        {
            Status = "OpenCV 原生库不可用，姿势识别仅支持 Windows";
        }
        catch (Exception ex)
        {
            Status = "姿势识别不可用：" + ex.Message;
        }
        finally { _run = false; }
    }

    private void Tip(string msg)
    {
        _lastTip = DateTime.Now;
        TipRaised?.Invoke(msg);
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    /// <summary>级联文件放到纯 ASCII 路径，避免 OpenCV 在中文路径下加载失败。</summary>
    private static string? PrepareCascade()
    {
        string src = Path.Combine(AppContext.BaseDirectory, "Assets", "haarcascade_frontalface_default.xml");
        if (!File.Exists(src)) return null;
        string tmp = Path.Combine(Path.GetTempPath(), "haar_face_default.xml");
        try
        {
            if (!File.Exists(tmp) || new FileInfo(tmp).Length != new FileInfo(src).Length)
                File.Copy(src, tmp, true);
        }
        catch { tmp = src; }
        return tmp;
    }

    public void Dispose()
    {
        _run = false;
        try { _thread?.Join(2000); } catch { }
    }
}
