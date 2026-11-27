namespace ScTrans.Core;

public sealed record LanguageInfo(string Code, string DisplayName);

/// <summary>Mã ngôn ngữ nội bộ (theo kiểu Google: en, ja, zh-CN…) và chuyển đổi sang các hệ khác.</summary>
public static class LanguageCodes
{
    public const string Auto = "auto";

    public static IReadOnlyList<LanguageInfo> Supported { get; } =
    [
        new("en", "English (Anh)"),
        new("vi", "Tiếng Việt"),
        new("ja", "日本語 (Nhật)"),
        new("zh-CN", "中文简体 (Trung giản thể)"),
        new("zh-TW", "中文繁體 (Trung phồn thể)"),
        new("ko", "한국어 (Hàn)"),
        new("ru", "Русский (Nga)"),
        new("fr", "Français (Pháp)"),
        new("de", "Deutsch (Đức)"),
        new("es", "Español (Tây Ban Nha)"),
    ];

    public static string Primary(string code) => code.Split('-')[0].ToLowerInvariant();

    /// <summary>Hai mã có cùng ngôn ngữ chính không (zh-CN ~ zh ~ zh-TW).</summary>
    public static bool SameLanguage(string? a, string? b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a == Auto || b == Auto) return false;
        return Primary(a) == Primary(b);
    }

    /// <summary>Mã nội bộ có khớp với tag của bộ nhận dạng Windows OCR không (vd "ja" ~ "ja-JP", "zh-CN" ~ "zh-Hans-CN").</summary>
    public static bool MatchesOcrTag(string code, string ocrTag)
    {
        var tag = ocrTag.ToLowerInvariant();
        return code switch
        {
            "zh-CN" or "zh" => tag.StartsWith("zh-hans") || tag == "zh-cn",
            "zh-TW" => tag.StartsWith("zh-hant") || tag == "zh-tw",
            _ => tag == code.ToLowerInvariant() || tag.StartsWith(code.ToLowerInvariant() + "-"),
        };
    }

    public static string DisplayName(string? code) =>
        Supported.FirstOrDefault(l => l.Code == code)?.DisplayName ?? code ?? "?";
}
