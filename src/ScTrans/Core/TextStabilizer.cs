namespace ScTrans.Core;

public enum StabilizerDecision { Wait, Translate, Clear }

/// <summary>
/// Quyết định khi nào text OCR đã "đứng yên" đủ lâu để dịch, và khi nào là text mới so với lần dịch trước.
/// Không thread-safe: pipeline gọi tuần tự.
/// </summary>
public sealed class TextStabilizer
{
    private int _stableCount;
    private string? _lastSource;
    private bool _hasContent;

    /// <summary>Text OCR gần nhất đang chờ ổn định.</summary>
    public string? Pending { get; private set; }

    public void Reset()
    {
        Pending = null;
        _stableCount = 0;
        _lastSource = null;
    }

    /// <summary>
    /// Ghi nhận một lần quét. <paramref name="ocrText"/> là kết quả OCR khi khung hình đổi,
    /// hoặc null khi khung hình không đổi (không OCR lại).
    /// </summary>
    public StabilizerDecision Observe(string? ocrText, int stableFrames, double threshold, bool clearWhenEmpty)
    {
        if (ocrText is not null)
        {
            if (Pending is not null && TextUtil.SameText(ocrText, Pending, threshold)) _stableCount++;
            else _stableCount = 1;
            Pending = ocrText; // giữ bản OCR mới nhất
        }
        else if (Pending is not null)
        {
            _stableCount++;
        }

        if (Pending is null || _stableCount < stableFrames) return StabilizerDecision.Wait;
        _stableCount = Math.Min(_stableCount, 1000);

        if (Pending.Length == 0)
        {
            if (!clearWhenEmpty || !_hasContent) return StabilizerDecision.Wait;
            _hasContent = false;
            _lastSource = "";
            return StabilizerDecision.Clear;
        }

        if (_lastSource is not null && TextUtil.SameText(Pending, _lastSource, threshold)) return StabilizerDecision.Wait;
        return StabilizerDecision.Translate;
    }

    /// <summary>Dùng cho "dịch một lần": coi text là đã ổn định.</summary>
    public void Force(string text, int stableFrames)
    {
        Pending = text;
        _stableCount = stableFrames;
    }

    /// <summary>Đã hiển thị bản dịch cho <paramref name="source"/>: không dịch lại text giống vậy.</summary>
    public void MarkPublished(string source)
    {
        _lastSource = source;
        _hasContent = true;
    }
}
