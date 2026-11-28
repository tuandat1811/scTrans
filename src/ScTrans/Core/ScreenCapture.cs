using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace ScTrans.Core;

public static class ScreenCapture
{
    private static readonly Color MaskColor = Color.FromArgb(128, 128, 128);

    /// <summary>
    /// Chụp một vùng màn hình (pixel vật lý). Cửa sổ có WDA_EXCLUDEFROMCAPTURE (overlay của scTrans)
    /// không xuất hiện trong ảnh. Với <paramref name="maskOwnWindows"/>, phần bị cửa sổ khác của scTrans
    /// (cửa sổ chính, cài đặt…) che sẽ được tô xám để không OCR lại chính bản dịch của mình.
    /// </summary>
    public static Bitmap Capture(RegionRect r, bool maskOwnWindows = false)
    {
        var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        try
        {
            using var g = Graphics.FromImage(bmp);
            g.CopyFromScreen(r.X, r.Y, 0, 0, new Size(r.Width, r.Height), CopyPixelOperation.SourceCopy);
            if (maskOwnWindows) MaskRects(g, r, Native.Win32.OwnCapturableWindowRects());
            return bmp;
        }
        catch
        {
            bmp.Dispose();
            throw;
        }
    }

    /// <summary>Tô các khung (toạ độ màn hình) giao với vùng chụp. Trả về số khung đã tô.</summary>
    internal static int MaskRects(Graphics g, RegionRect region, IEnumerable<Rectangle> screenRects)
    {
        var bounds = new Rectangle(region.X, region.Y, region.Width, region.Height);
        using var brush = new SolidBrush(MaskColor);
        int count = 0;
        foreach (var rect in screenRects)
        {
            var hit = Rectangle.Intersect(bounds, rect);
            if (hit.IsEmpty) continue;
            hit.Offset(-region.X, -region.Y);
            g.FillRectangle(brush, hit);
            count++;
        }
        return count;
    }

    public static Bitmap Scale(Bitmap src, double factor)
    {
        int w = Math.Max(1, (int)Math.Round(src.Width * factor));
        int h = Math.Max(1, (int)Math.Round(src.Height * factor));
        var dst = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(dst);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(src, new Rectangle(0, 0, w, h));
        return dst;
    }

    /// <summary>Lấy mảng BGRA (stride = width*4) của bitmap 32bpp.</summary>
    public static byte[] GetBgra(Bitmap bmp)
    {
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int rowBytes = bmp.Width * 4;
            var buffer = new byte[rowBytes * bmp.Height];
            for (int y = 0; y < bmp.Height; y++)
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, buffer, y * rowBytes, rowBytes);
            return buffer;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }
}
