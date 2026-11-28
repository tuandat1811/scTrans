using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Bitmap = System.Drawing.Bitmap;

namespace ScTrans.Core;

public sealed record OcrOutcome(string Text, string? RecognizerTag)
{
    public static OcrOutcome Empty { get; } = new("", null);
}

/// <summary>
/// OCR bằng Windows.Media.Ocr (offline, có sẵn trong Windows 10/11).
/// Ở chế độ tự động: thử bộ nhận dạng CJK trước, rồi Cyrillic, rồi Latin; chọn theo hệ chữ đọc được.
/// </summary>
public sealed class OcrService
{
    private static readonly string[] CjkOrder = ["ja", "zh-CN", "zh-TW", "ko"];
    private readonly Dictionary<string, OcrEngine> _engines = new();
    private readonly object _gate = new();

    public IReadOnlyList<Language> AvailableLanguages => OcrEngine.AvailableRecognizerLanguages;

    public string AvailableLanguagesText =>
        string.Join(", ", AvailableLanguages.Select(l => $"{l.DisplayName} ({l.LanguageTag})"));

    public bool HasRecognizerFor(string code) => FindTag(code) is not null;

    public async Task<OcrOutcome> RecognizeAsync(Bitmap source, string sourceLanguage, int upscale, CancellationToken ct = default)
    {
        double factor = ChooseScale(source.Width, source.Height, upscale);
        using var prepared = Math.Abs(factor - 1.0) < 0.01 ? (Bitmap)source.Clone() : ScreenCapture.Scale(source, factor);
        using var sb = ToSoftwareBitmap(prepared);

        if (sourceLanguage != LanguageCodes.Auto)
        {
            var tag = FindTag(sourceLanguage) ?? DefaultTag();
            if (tag is null) return OcrOutcome.Empty;
            return new OcrOutcome(await RunAsync(tag, sb, ct), tag);
        }

        // 1) CJK: bộ nhận dạng CJK cũng đọc được chữ Latin cơ bản, nên chỉ chấp nhận khi thực sự ra chữ CJK.
        string? firstCjk = CjkOrder.Select(FindTag).FirstOrDefault(t => t is not null);
        if (firstCjk is not null)
        {
            var text = await RunAsync(firstCjk, sb, ct);
            var s = ScriptStats.Of(text);
            if (s.Cjk >= 2 && s.Ratio(s.Cjk) >= 0.3)
            {
                string? better =
                    s.Hangul > s.Kana && s.Hangul > 0 ? FindTag("ko") :
                    s.LooksJapanese ? FindTag("ja") :
                    FindTag("zh-CN") ?? FindTag("zh-TW");
                if (better is not null && better != firstCjk)
                    return new OcrOutcome(await RunAsync(better, sb, ct), better);
                return new OcrOutcome(text, firstCjk);
            }
        }

        // 2) Cyrillic
        if (FindTag("ru") is { } ruTag)
        {
            var text = await RunAsync(ruTag, sb, ct);
            var s = ScriptStats.Of(text);
            if (s.Cyrillic >= 2 && s.Ratio(s.Cyrillic) >= 0.5) return new OcrOutcome(text, ruTag);
        }

        // 3) Latin
        var latinTag = FindTag("en") ?? AvailableLanguages
            .Select(l => l.LanguageTag)
            .FirstOrDefault(t => !CjkOrder.Any(c => LanguageCodes.SameLanguage(c, t)));
        if (latinTag is not null) return new OcrOutcome(await RunAsync(latinTag, sb, ct), latinTag);

        return firstCjk is null ? OcrOutcome.Empty : new OcrOutcome(await RunAsync(firstCjk, sb, ct), firstCjk);
    }

    internal static double ChooseScale(int width, int height, int upscale)
    {
        double max = OcrEngine.MaxImageDimension;
        double factor = upscale > 0 ? upscale : (height <= 300 && width * 2 <= max ? 2.0 : 1.0);
        double fit = max / Math.Max(width, height);
        return Math.Min(factor, fit);
    }

    private string? FindTag(string code) =>
        AvailableLanguages.Select(l => l.LanguageTag).FirstOrDefault(t => LanguageCodes.MatchesOcrTag(code, t));

    private string? DefaultTag() => AvailableLanguages.Count > 0 ? AvailableLanguages[0].LanguageTag : null;

    private OcrEngine GetEngine(string tag)
    {
        lock (_gate)
        {
            if (!_engines.TryGetValue(tag, out var engine))
            {
                engine = OcrEngine.TryCreateFromLanguage(new Language(tag))
                         ?? throw new InvalidOperationException($"Không tạo được OCR cho {tag}");
                _engines[tag] = engine;
            }
            return engine;
        }
    }

    private async Task<string> RunAsync(string tag, SoftwareBitmap sb, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var result = await GetEngine(tag).RecognizeAsync(sb).AsTask(ct);
        return TextUtil.JoinLines(result.Lines.Select(l => l.Text));
    }

    private static SoftwareBitmap ToSoftwareBitmap(Bitmap bmp)
    {
        var bytes = ScreenCapture.GetBgra(bmp);
        return SoftwareBitmap.CreateCopyFromBuffer(bytes.AsBuffer(), BitmapPixelFormat.Bgra8, bmp.Width, bmp.Height, BitmapAlphaMode.Premultiplied);
    }
}
