using System.Text;
using System.Text.Json;

namespace ScTrans.Translation;

/// <summary>
/// Google Dịch miễn phí qua endpoint không chính thức (client=gtx). Không cần API key,
/// nhưng có thể bị giới hạn tần suất hoặc thay đổi bất cứ lúc nào.
/// </summary>
public sealed class GoogleFreeTranslator : ITranslator
{
    private const string Endpoint = "https://translate.googleapis.com/translate_a/single";

    public string Name => "Google";

    public async Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken ct)
    {
        try
        {
            var url = $"{Endpoint}?client=gtx&dt=t&sl={Uri.EscapeDataString(source)}&tl={Uri.EscapeDataString(target)}";
            using var content = new FormUrlEncodedContent([new("q", text)]);
            using var resp = await Http.Client.PostAsync(url, content, ct);
            var body = await Http.ReadOrThrowAsync(resp, Name, ct);
            return Parse(body);
        }
        catch (Exception ex) when (ex is not TranslationException && !ct.IsCancellationRequested)
        {
            throw new TranslationException($"{Name}: {ex.Message}", ex);
        }
    }

    /// <summary>Định dạng: [[["bản dịch","gốc",...],...], null, "ja", ...]</summary>
    internal static TranslationResult Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
            throw new TranslationException("Google: phản hồi không hợp lệ");

        var sb = new StringBuilder();
        if (root[0].ValueKind == JsonValueKind.Array)
        {
            foreach (var seg in root[0].EnumerateArray())
            {
                if (seg.ValueKind == JsonValueKind.Array && seg.GetArrayLength() > 0 && seg[0].ValueKind == JsonValueKind.String)
                    sb.Append(seg[0].GetString());
            }
        }

        string? detected = root.GetArrayLength() > 2 && root[2].ValueKind == JsonValueKind.String ? root[2].GetString() : null;
        if (sb.Length == 0) throw new TranslationException("Google: không có bản dịch trong phản hồi");
        return new TranslationResult(sb.ToString().Trim(), detected, "Google");
    }
}
