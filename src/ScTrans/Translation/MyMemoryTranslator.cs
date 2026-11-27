using System.Text;
using System.Text.Json;
using ScTrans.Core;

namespace ScTrans.Translation;

/// <summary>
/// MyMemory (api.mymemory.translated.net): API dịch công khai, miễn phí, không cần key.
/// Hạn mức khoảng 5.000 ký tự/ngày cho mỗi IP; mỗi lần gọi tối đa 500 byte. Dùng làm dự phòng cho Google.
/// </summary>
public sealed class MyMemoryTranslator : ITranslator
{
    private const string Endpoint = "https://api.mymemory.translated.net/get";
    internal const int MaxBytes = 500;

    public string Name => "MyMemory";

    public async Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken ct)
    {
        if (Encoding.UTF8.GetByteCount(text) > MaxBytes)
            throw new TranslationException($"{Name}: đoạn text quá dài (tối đa {MaxBytes} byte)");
        try
        {
            var src = source == LanguageCodes.Auto ? "Autodetect" : source;
            var url = $"{Endpoint}?q={Uri.EscapeDataString(text)}&langpair={Uri.EscapeDataString(src + "|" + target)}";
            using var resp = await Http.Client.GetAsync(url, ct);
            var body = await Http.ReadOrThrowAsync(resp, Name, ct);
            return Parse(body);
        }
        catch (Exception ex) when (ex is not TranslationException && !ct.IsCancellationRequested)
        {
            throw new TranslationException($"{Name}: {ex.Message}", ex);
        }
    }

    /// <summary>Định dạng: {"responseData":{"translatedText":"...","detectedLanguage":"ja"},"quotaFinished":false,"responseStatus":200,...}</summary>
    internal static TranslationResult Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        int status = root.TryGetProperty("responseStatus", out var st)
            ? st.ValueKind == JsonValueKind.Number ? st.GetInt32() : int.TryParse(st.GetString(), out var s) ? s : 0
            : 0;
        bool quotaFinished = root.TryGetProperty("quotaFinished", out var q) && q.ValueKind == JsonValueKind.True;
        if (quotaFinished || status == 429)
            throw new TranslationException("MyMemory: đã hết hạn mức miễn phí trong ngày");
        if (status != 200)
        {
            var details = root.TryGetProperty("responseDetails", out var d) ? d.ToString() : "";
            throw new TranslationException($"MyMemory: lỗi {status} {details}".Trim());
        }

        var data = root.GetProperty("responseData");
        var text = data.GetProperty("translatedText").GetString() ?? "";
        if (text.Length == 0) throw new TranslationException("MyMemory: không có bản dịch trong phản hồi");
        string? detected = data.TryGetProperty("detectedLanguage", out var dl) && dl.ValueKind == JsonValueKind.String
            ? dl.GetString()
            : null;
        return new TranslationResult(text.Trim(), detected, "MyMemory");
    }
}
