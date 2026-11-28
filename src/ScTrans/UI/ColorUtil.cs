using System.Windows.Media;

namespace ScTrans.UI;

internal static class ColorUtil
{
    /// <summary>Đọc màu dạng "#AARRGGBB", "#RRGGBB" hoặc tên màu WPF.</summary>
    public static bool TryParse(string? text, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        try
        {
            if (ColorConverter.ConvertFromString(text.Trim()) is Color c) { color = c; return true; }
        }
        catch (FormatException) { }
        return false;
    }
}
