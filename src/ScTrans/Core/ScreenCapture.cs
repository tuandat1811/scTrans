using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace ScTrans.Core;

public static class ScreenCapture
{
    /// <summary>
    /// Chụp một vùng màn hình (pixel vật lý). Cửa sổ có WDA_EXCLUDEFROMCAPTURE (overlay của scTrans)
    /// không xuất hiện trong ảnh.
    /// </summary>
    public static Bitmap Capture(RegionRect r)
    {
        var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        try
        {
            using var g = Graphics.FromImage(bmp);
            g.CopyFromScreen(r.X, r.Y, 0, 0, new Size(r.Width, r.Height), CopyPixelOperation.SourceCopy);
            return bmp;
        }
        catch
        {
            bmp.Dispose();
            throw;
        }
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
