using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace StandUpNow.Services;

/// <summary>
/// Win32 剪贴板：把图片同时以 CF_DIB（位图）和 CF_HDROP（文件）写入，
/// 微信/QQ 聊天框 Ctrl+V 直接粘贴为图片。
/// </summary>
internal static class ClipboardHelper
{
    private const uint CF_DIB = 8;
    private const uint CF_HDROP = 15;
    private const uint GMEM_MOVEABLE = 0x0002;

    [DllImport("user32.dll")]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll")]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    private static extern IntPtr SetClipboardData(uint format, IntPtr hMem);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalAlloc(uint flags, nuint bytes);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalLock(IntPtr h);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(IntPtr h);

    /// <summary>复制成功返回 true。</summary>
    public static bool CopyImageFile(IntPtr owner, string imagePath)
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            byte[]? dib = BuildDib(imagePath);
            if (dib == null) return false;
            byte[] drop = BuildDropFiles(imagePath);

            if (!OpenClipboard(owner)) return false;
            try
            {
                EmptyClipboard();
                SetData(CF_DIB, dib);
                SetData(CF_HDROP, drop);
                return true;
            }
            finally
            {
                CloseClipboard();
            }
        }
        catch
        {
            return false;
        }
    }

    private static void SetData(uint format, byte[] payload)
    {
        var h = GlobalAlloc(GMEM_MOVEABLE, (nuint)payload.Length);
        if (h == IntPtr.Zero) return;
        var p = GlobalLock(h);
        if (p != IntPtr.Zero)
        {
            Marshal.Copy(payload, 0, p, payload.Length);
            GlobalUnlock(h);
        }
        SetClipboardData(format, h);   // 成功后内存归系统所有
    }

    /// <summary>PNG → 32bpp BI_RGB DIB（自下而上行序）。</summary>
    private static byte[]? BuildDib(string path)
    {
        try
        {
            using var bmp = new Bitmap(path);
            int w = bmp.Width, h = bmp.Height;
            var rect = new Rectangle(0, 0, w, h);
            var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                int copyLen = Math.Min(stride, w * 4);

                var dib = new byte[40 + stride * h];
                WriteInt32(dib, 0, 40);          // biSize
                WriteInt32(dib, 4, w);           // biWidth
                WriteInt32(dib, 8, h);           // biHeight 正值 = bottom-up
                WriteInt16(dib, 12, 1);          // biPlanes
                WriteInt16(dib, 14, 32);         // biBitCount
                WriteInt32(dib, 16, 0);          // BI_RGB
                WriteInt32(dib, 20, stride * h); // biSizeImage

                for (int y = 0; y < h; y++)
                    Marshal.Copy(data.Scan0 + y * stride, dib, 40 + (h - 1 - y) * stride, copyLen);

                return dib;
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }
        catch
        {
            return null;
        }
    }

    /// <summary>CF_HDROP 的 DROPFILES 结构。</summary>
    private static byte[] BuildDropFiles(string path)
    {
        var pathBytes = Encoding.Unicode.GetBytes(path + "\0\0");
        var b = new byte[20 + pathBytes.Length];
        WriteInt32(b, 0, 20);            // pFiles 偏移
        WriteInt32(b, 12, 1);            // fWide = Unicode
        Array.Copy(pathBytes, 0, b, 20, pathBytes.Length);
        return b;
    }

    private static void WriteInt32(byte[] b, int off, int v)
    {
        b[off] = (byte)v; b[off + 1] = (byte)(v >> 8); b[off + 2] = (byte)(v >> 16); b[off + 3] = (byte)(v >> 24);
    }

    private static void WriteInt16(byte[] b, int off, short v)
    {
        b[off] = (byte)v; b[off + 1] = (byte)(v >> 8);
    }
}
