namespace ScTrans.Core;

/// <summary>
/// Phát hiện ngôn ngữ nhẹ, offline. Dựa trên hệ chữ viết + từ phổ biến cho chữ Latin.
/// Trả về "auto" khi không chắc — khi đó để engine dịch tự phát hiện.
/// Kết quả chủ yếu dùng để bỏ qua việc dịch khi text đã ở ngôn ngữ đích.
/// </summary>
public static class LanguageDetector
{
    private const string VietnameseChars = "ăâđêôơưạảấầẩẫậắằẳẵặẹẻẽếềểễệỉịọỏốồổỗộớờởỡợụủứừửữựỳỵỷỹ";

    private static readonly Dictionary<string, HashSet<string>> StopWords = new()
    {
        ["en"] = ["the", "and", "is", "are", "you", "to", "of", "it", "that", "what", "this", "in", "for", "be",
                  "have", "not", "with", "my", "your", "me", "we", "was", "do", "can", "don't", "i'm", "it's",
                  "will", "just", "there", "they", "he", "she", "his", "her", "all", "at", "on", "if", "so", "but", "a", "an", "i"],
        ["fr"] = ["le", "la", "les", "et", "est", "vous", "je", "tu", "un", "une", "des", "pas", "que", "qui", "ne",
                  "du", "pour", "c'est", "il", "elle", "nous", "ce", "mais", "avec", "sur", "dans", "suis", "au", "j'ai"],
        ["de"] = ["der", "die", "das", "und", "ist", "ich", "du", "nicht", "ein", "eine", "zu", "mit", "es", "sie",
                  "wir", "den", "dem", "auf", "für", "was", "bin", "hast", "auch", "noch", "aber", "wie", "mich"],
        ["es"] = ["el", "los", "las", "y", "es", "que", "no", "una", "por", "con", "para", "yo", "tú", "está",
                  "lo", "se", "qué", "mi", "me", "pero", "como", "muy", "eres", "soy", "estoy", "del"],
    };

    public static string Detect(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return LanguageCodes.Auto;
        var s = ScriptStats.Of(text);
        if (s.Letters == 0) return LanguageCodes.Auto;

        if (s.Ratio(s.Hangul) >= 0.3) return "ko";
        if (s.LooksJapanese && s.Ratio(s.Kana + s.Han) >= 0.3) return "ja";
        if (s.Ratio(s.Han) >= 0.3) return "zh";
        if (s.Ratio(s.Cyrillic) >= 0.5) return "ru";
        if (s.Ratio(s.Latin) < 0.5) return LanguageCodes.Auto;

        var lower = text.ToLowerInvariant();
        int viChars = lower.Count(c => VietnameseChars.Contains(c));
        if (viChars >= 2 || (viChars >= 1 && s.Letters < 12)) return "vi";

        var tokens = lower
            .Split([' ', '\t', '\n', '\r', '.', ',', '!', '?', ';', ':', '"', '(', ')', '…', '-', '¿', '¡'],
                   StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Replace('’', '\''))
            .ToList();
        if (tokens.Count == 0) return LanguageCodes.Auto;

        var scores = StopWords.ToDictionary(kv => kv.Key, kv => (double)tokens.Count(kv.Value.Contains));
        // Ký tự đặc trưng
        scores["de"] += lower.Count(c => c is 'ß' or 'ä' or 'ö' or 'ü') * 1.5;
        scores["es"] += lower.Count(c => c is 'ñ' or '¿' or '¡' or 'á' or 'í' or 'ó' or 'ú') * 1.5;
        scores["fr"] += lower.Count(c => c is 'ç' or 'è' or 'à' or 'ê' or 'ù' or 'î' or 'œ') * 1.5;

        var ranked = scores.OrderByDescending(kv => kv.Value).ToList();
        var best = ranked[0];
        var second = ranked[1].Value;
        // Chỉ trả kết quả khi đủ tự tin; sai "trùng ngôn ngữ đích" sẽ làm bỏ sót bản dịch.
        if (best.Value >= 2 && best.Value >= second * 2) return best.Key;
        if (best.Value >= 1 && second == 0 && tokens.Count <= 3) return best.Key;
        return LanguageCodes.Auto;
    }
}
