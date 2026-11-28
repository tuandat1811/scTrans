using System.Drawing;

namespace ScTrans.Core;

public readonly record struct FrameInfo(bool Changed, bool IsBlack);

/// <summary>
/// So sánh ảnh thu nhỏ (grayscale, trung bình khối) với lần trước để quyết định có cần OCR lại không.
/// </summary>
public sealed class ChangeDetector
{
    private const int ThumbWidth = 160;
    private const int PixelThreshold = 14;     // chênh lệch độ sáng 0..255 coi là "đổi"
    private const double ChangedFraction = 0.0015;
    private const int BlackLevel = 2;

    private byte[]? _prev;
    private int _prevW, _prevH;

    public void Reset() => _prev = null;

    public FrameInfo Analyze(Bitmap bmp)
    {
        var thumb = Thumbnail(bmp, out int w, out int h);
        // Nội dung DRM bị chụp ra đen tuyệt đối; cảnh tối trong game thì hiếm khi toàn bộ ≤ 2.
        bool black = thumb.All(v => v <= BlackLevel);

        if (_prev is null || w != _prevW || h != _prevH)
        {
            _prev = thumb; _prevW = w; _prevH = h;
            return new FrameInfo(true, black);
        }

        int diff = 0;
        for (int i = 0; i < thumb.Length; i++)
            if (Math.Abs(thumb[i] - _prev[i]) > PixelThreshold) diff++;

        // So với khung hình đã OCR gần nhất (không phải khung ngay trước): phụ đề hiện/mờ dần đổi rất ít
        // giữa hai lần quét liên tiếp nhưng cộng dồn lại vẫn phải được phát hiện.
        bool changed = diff >= Math.Max(1, (int)(thumb.Length * ChangedFraction));
        if (changed) _prev = thumb;
        return new FrameInfo(changed, black);
    }

    internal static byte[] Thumbnail(Bitmap bmp, out int tw, out int th)
    {
        var bgra = ScreenCapture.GetBgra(bmp);
        int w = bmp.Width, h = bmp.Height;
        tw = Math.Min(ThumbWidth, w);
        th = Math.Max(1, (int)Math.Round((double)h * tw / w));
        var sums = new int[tw * th];
        var counts = new int[tw * th];
        for (int y = 0; y < h; y++)
        {
            int ty = Math.Min(th - 1, y * th / h);
            int row = y * w * 4;
            for (int x = 0; x < w; x++)
            {
                int tx = Math.Min(tw - 1, x * tw / w);
                int p = row + x * 4;
                // BGRA → độ sáng xấp xỉ
                int lum = (bgra[p] * 29 + bgra[p + 1] * 150 + bgra[p + 2] * 77) >> 8;
                int idx = ty * tw + tx;
                sums[idx] += lum;
                counts[idx]++;
            }
        }
        var result = new byte[tw * th];
        for (int i = 0; i < result.Length; i++)
            result[i] = (byte)(counts[i] == 0 ? 0 : sums[i] / counts[i]);
        return result;
    }
}
