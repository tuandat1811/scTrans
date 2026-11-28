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

    /// <summary>Danh sách ngôn ngữ nguồn: "Tự động phát hiện" + các ngôn ngữ hỗ trợ.</summary>
    public static IReadOnlyList<LanguageInfo> SourceOptions { get; } =
        [new(Auto, "Tự động phát hiện"), .. Supported];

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
        var lower = code.ToLowerInvariant();
        return lower switch
        {
            "zh-cn" or "zh" => tag.StartsWith("zh-hans", StringComparison.Ordinal) || tag == "zh-cn",
            "zh-tw" => tag.StartsWith("zh-hant", StringComparison.Ordinal) || tag == "zh-tw",
            _ => tag == lower || tag.StartsWith(lower + "-", StringComparison.Ordinal),
        };
    }
}
