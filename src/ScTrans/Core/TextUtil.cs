using System.Text;

namespace ScTrans.Core;

public static class TextUtil
{
    /// <summary>Windows OCR chèn dấu cách giữa các chữ CJK; bỏ chúng đi.</summary>
    public static string RemoveCjkSpaces(string text)
    {
        if (text.Length < 3) return text;
        var sb = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == ' ' && i > 0 && i < text.Length - 1 &&
                ScriptStats.IsCjkLike(text[i - 1]) && ScriptStats.IsCjkLike(text[i + 1]))
                continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>Gộp các dòng OCR thành một đoạn: chữ CJK nối liền, còn lại nối bằng dấu cách.</summary>
    public static string JoinLines(IEnumerable<string> lines)
    {
        var sb = new StringBuilder();
        foreach (var raw in lines)
        {
            var line = RemoveCjkSpaces(raw.Trim());
            if (line.Length == 0) continue;
            if (sb.Length > 0)
            {
                bool cjkJoin = ScriptStats.IsCjkLike(sb[^1]) && ScriptStats.IsCjkLike(line[0]);
                bool hyphenJoin = sb[^1] == '-' && char.IsLetter(line[0]);
                if (hyphenJoin) sb.Length--;
                else if (!cjkJoin) sb.Append(' ');
            }
            sb.Append(line);
        }
        return sb.ToString();
    }

    /// <summary>Độ tương đồng 0..1 dựa trên khoảng cách Levenshtein (bỏ qua khoảng trắng, hoa/thường).</summary>
    public static double Similarity(string? a, string? b)
    {
        a = Compact(a); b = Compact(b);
        if (a.Length == 0 && b.Length == 0) return 1;
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1;
        int max = Math.Max(a.Length, b.Length);
        if (Math.Abs(a.Length - b.Length) > max / 2) return 0;
        return 1.0 - (double)Levenshtein(a, b) / max;
    }

    /// <summary>
    /// Hai lần OCR có phải cùng một đoạn text không: giống nhau ≥ ngưỡng và độ dài gần như bằng nhau.
    /// Điều kiện độ dài để chữ hiện dần (kiểu máy đánh chữ) không bị coi là "đã ổn định" hoặc "đã dịch rồi"
    /// khi chỉ mới thêm vài ký tự cuối — nếu không, câu cuối cùng đầy đủ sẽ không bao giờ được dịch.
    /// </summary>
    public static bool SameText(string? a, string? b, double threshold)
    {
        int la = Compact(a).Length, lb = Compact(b).Length;
        int tolerance = Math.Max(2, (int)(Math.Max(la, lb) * 0.02));
        return Math.Abs(la - lb) <= tolerance && Similarity(a, b) >= threshold;
    }

    private static string Compact(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length);
        foreach (var c in s) if (!char.IsWhiteSpace(c)) sb.Append(char.ToLowerInvariant(c));
        return sb.Length > 600 ? sb.ToString(0, 600) : sb.ToString();
    }

    private static int Levenshtein(string a, string b)
    {
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }
}
