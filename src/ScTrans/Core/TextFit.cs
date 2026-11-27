namespace ScTrans.Core;

public static class TextFit
{
    /// <summary>
    /// Tìm cỡ chữ lớn nhất trong [min, max] (bước 0.5) mà <paramref name="fits"/> trả true.
    /// Giả định: chữ càng nhỏ càng dễ vừa. Nếu cả cỡ nhỏ nhất cũng không vừa, trả về min.
    /// </summary>
    public static double LargestFitting(double max, double min, Func<double, bool> fits)
    {
        if (max <= min) return min;
        if (fits(max)) return max;
        // Tìm nhị phân trên lưới 0.5
        int lo = (int)Math.Ceiling(min * 2), hi = (int)Math.Floor(max * 2) - 1;
        int best = lo;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (fits(mid / 2.0)) { best = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return best / 2.0;
    }
}
