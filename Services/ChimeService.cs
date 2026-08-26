namespace StandUpNow.Services;

/// <summary>合成并播放一个轻快的上行琶音提示音（完成休息时），无需音频资源文件。</summary>
public static class ChimeService
{
    private static readonly object Gate = new();
    private static string? _cachedPath;

    public static void Play()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            string path = EnsureWavFile();
            ChimePlayback.Play(path);
        }
        catch { }
    }

    private static string EnsureWavFile()
    {
        lock (Gate)
        {
            if (_cachedPath != null && File.Exists(_cachedPath)) return _cachedPath;

            string path = Path.Combine(Path.GetTempPath(), "standupnow_chime.wav");
            File.WriteAllBytes(path, SynthesizeChime());
            _cachedPath = path;
            return path;
        }
    }

    /// <summary>C5 → E5 → G5 上行琶音，0.55 秒，正弦波 + 指数衰减包络。</summary>
    private static byte[] SynthesizeChime()
    {
        const int sampleRate = 44100;
        const double total = 0.55;
        int samples = (int)(sampleRate * total);
        var data = new byte[44 + samples * 2];

        WriteAscii(data, 0, "RIFF");
        WriteInt(data, 4, 36 + samples * 2);
        WriteAscii(data, 8, "WAVE");
        WriteAscii(data, 12, "fmt ");
        WriteInt(data, 16, 16);
        WriteShort(data, 20, 1);            // PCM
        WriteShort(data, 22, 1);            // mono
        WriteInt(data, 24, sampleRate);
        WriteInt(data, 28, sampleRate * 2);
        WriteShort(data, 32, 2);
        WriteShort(data, 34, 16);
        WriteAscii(data, 36, "data");
        WriteInt(data, 40, samples * 2);

        (double Freq, double Start, double End)[] notes =
        {
            (523.25, 0.00, 0.22),
            (659.25, 0.14, 0.38),
            (783.99, 0.28, 0.55),
        };

        for (int i = 0; i < samples; i++)
        {
            double t = i / (double)sampleRate;
            double v = 0;
            foreach (var (freq, s0, s1) in notes)
            {
                if (t < s0 || t > s1) continue;
                double local = (t - s0) / (s1 - s0);
                double env = Math.Exp(-3.2 * local);              // 衰减包络
                double fade = Math.Min(1.0, local / 0.06);        // 起音防爆音
                v += Math.Sin(2 * Math.PI * freq * (t - s0)) * env * fade;
            }
            short s16 = (short)Math.Clamp(v * 0.32 * short.MaxValue, short.MinValue, short.MaxValue);
            data[44 + i * 2] = (byte)(s16 & 0xFF);
            data[44 + i * 2 + 1] = (byte)((s16 >> 8) & 0xFF);
        }
        return data;
    }

    private static void WriteAscii(byte[] b, int off, string s)
    {
        for (int i = 0; i < s.Length; i++) b[off + i] = (byte)s[i];
    }

    private static void WriteInt(byte[] b, int off, int v)
    {
        b[off] = (byte)v; b[off + 1] = (byte)(v >> 8); b[off + 2] = (byte)(v >> 16); b[off + 3] = (byte)(v >> 24);
    }

    private static void WriteShort(byte[] b, int off, short v)
    {
        b[off] = (byte)v; b[off + 1] = (byte)(v >> 8);
    }
}
