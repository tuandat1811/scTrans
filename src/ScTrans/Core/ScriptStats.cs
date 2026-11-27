namespace ScTrans.Core;

/// <summary>Đếm ký tự theo hệ chữ viết (Unicode script).</summary>
public readonly record struct ScriptStats(int Letters, int Latin, int Cyrillic, int Han, int Kana, int Hangul)
{
    public int Cjk => Han + Kana + Hangul;

    /// <summary>
    /// Câu tiếng Nhật thật luôn có nhiều kana (trợ từ, đuôi động từ). Vài ký tự kana lẻ trong
    /// một câu toàn chữ Hán thường là do OCR tiếng Nhật đọc sai chữ Trung.
    /// </summary>
    public bool LooksJapanese => Kana > 0 && Kana >= (Han + Kana) * 0.15;
    public double Ratio(int count) => Letters == 0 ? 0 : (double)count / Letters;

    public static ScriptStats Of(string? text)
    {
        int letters = 0, latin = 0, cyr = 0, han = 0, kana = 0, hangul = 0;
        if (text is null) return default;
        foreach (var ch in text)
        {
            if (IsKana(ch)) { kana++; letters++; continue; }
            if (IsHan(ch)) { han++; letters++; continue; }
            if (IsHangul(ch)) { hangul++; letters++; continue; }
            if (!char.IsLetter(ch)) continue;
            letters++;
            if (ch is >= 'Ѐ' and <= 'ӿ') cyr++;
            else if (ch <= 'ɏ' || ch is >= 'Ḁ' and <= 'ỿ') latin++;
        }
        return new ScriptStats(letters, latin, cyr, han, kana, hangul);
    }

    public static bool IsHan(char c) => c is (>= '一' and <= '鿿') or (>= '㐀' and <= '䶿') or (>= '豈' and <= '﫿');
    public static bool IsKana(char c) => c is (>= '぀' and <= 'ヿ') or (>= 'ㇰ' and <= 'ㇿ') or (>= 'ｦ' and <= 'ﾟ');
    public static bool IsHangul(char c) => c is (>= '가' and <= '힯') or (>= 'ᄀ' and <= 'ᇿ') or (>= '㄰' and <= '㆏');

    /// <summary>Ký tự thuộc nhóm chữ/dấu câu CJK (viết liền, không cần dấu cách).</summary>
    public static bool IsCjkLike(char c) =>
        IsHan(c) || IsKana(c) || c is (>= '　' and <= '〿') or (>= '＀' and <= '･');
}
