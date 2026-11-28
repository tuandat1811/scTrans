namespace ScTrans.Core;

/// <summary>Vùng theo dõi, tính bằng pixel vật lý trên toạ độ màn hình ảo.</summary>
public sealed record RegionRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool IsValid => Width >= 8 && Height >= 8;
}

public static class TranslatorModes
{
    public const string GoogleThenMyMemory = "GoogleThenMyMemory";
    public const string GoogleOnly = "GoogleOnly";
    public const string MyMemoryOnly = "MyMemoryOnly";

    public static IReadOnlyDictionary<string, string> Labels { get; } = new Dictionary<string, string>
    {
        [GoogleThenMyMemory] = "Google Dịch → MyMemory dự phòng",
        [GoogleOnly] = "Chỉ Google Dịch",
        [MyMemoryOnly] = "Chỉ MyMemory (~5.000 ký tự/ngày)",
    };
}

/// <summary>Cách hiển thị bản dịch.</summary>
public static class DisplayModes
{
    /// <summary>Overlay đè đúng lên vùng chọn, che chữ gốc bằng bản dịch.</summary>
    public const string ReplaceRegion = "ReplaceRegion";
    /// <summary>Overlay nằm ngay dưới (hoặc trên) vùng chọn, không che chữ gốc.</summary>
    public const string BelowRegion = "BelowRegion";
    /// <summary>Overlay ở vị trí tự do do người dùng kéo thả.</summary>
    public const string Floating = "Floating";
    /// <summary>Không có overlay; bản dịch chỉ hiện trong cửa sổ scTrans.</summary>
    public const string WindowOnly = "WindowOnly";

    public static IReadOnlyDictionary<string, string> Labels { get; } = new Dictionary<string, string>
    {
        [ReplaceRegion] = "Thay thế chữ trong vùng chọn",
        [BelowRegion] = "Overlay bên dưới vùng chọn",
        [Floating] = "Overlay tự do (kéo thả)",
        [WindowOnly] = "Chỉ trong cửa sổ scTrans",
    };

    public static bool UsesOverlay(string mode) => mode != WindowOnly;
}

public sealed class AppConfig
{
    // --- Vùng & ngôn ngữ ---
    public RegionRect? Region { get; set; }
    public string SourceLanguage { get; set; } = "auto";
    public string TargetLanguage { get; set; } = "en";
    public string TranslatorMode { get; set; } = TranslatorModes.GoogleThenMyMemory;

    // --- Theo dõi ---
    public int ScanIntervalMs { get; set; } = 400;
    /// <summary>Số lần OCR liên tiếp ra cùng text trước khi dịch.</summary>
    public int StableFrames { get; set; } = 2;
    public double SimilarityThreshold { get; set; } = 0.9;
    public int MinTranslateIntervalMs { get; set; } = 250;
    /// <summary>0 = tự động, 1..3 = phóng to ảnh trước khi OCR.</summary>
    public int OcrUpscale { get; set; } = 0;
    public bool ClearOverlayWhenNoText { get; set; } = true;
    public bool AutoStartMonitoring { get; set; } = true;
    /// <summary>Mở app mà không hiện cửa sổ chính (chỉ có icon ở khay).</summary>
    public bool StartMinimized { get; set; } = false;

    // --- Overlay ---
    public string DisplayMode { get; set; } = DisplayModes.BelowRegion;
    /// <summary>Nền của overlay ở chế độ thay thế; nên gần như đặc để che hẳn chữ gốc.</summary>
    public string ReplaceBackground { get; set; } = "#F2141414";
    public int OverlayX { get; set; } = 100;
    public int OverlayY { get; set; } = 100;
    public int OverlayMinWidth { get; set; } = 320;
    public string OverlayFontFamily { get; set; } = "Segoe UI";
    public double OverlayFontSize { get; set; } = 20;
    public string OverlayTextColor { get; set; } = "#FFFFFFFF";
    public string OverlayBackground { get; set; } = "#C8101010";
    public bool ClickThrough { get; set; } = true;
    public bool ShowOriginal { get; set; } = false;
    public bool ShowLanguageLabel { get; set; } = true;

    // --- Phím tắt ---
    public string HotkeySelectRegion { get; set; } = "Ctrl+Shift+S";
    public string HotkeyToggleMonitoring { get; set; } = "Ctrl+Shift+T";
    public string HotkeyTranslateOnce { get; set; } = "Ctrl+Shift+D";
    public string HotkeyToggleOverlay { get; set; } = "Ctrl+Shift+H";

    public AppConfig Clone() => (AppConfig)MemberwiseClone(); // RegionRect là record bất biến

    /// <summary>Đưa các giá trị về khoảng hợp lệ (phòng khi sửa tay file config).</summary>
    public AppConfig Normalize()
    {
        ScanIntervalMs = Math.Clamp(ScanIntervalMs, 100, 5000);
        StableFrames = Math.Clamp(StableFrames, 1, 10);
        SimilarityThreshold = Math.Clamp(SimilarityThreshold, 0.5, 1.0);
        MinTranslateIntervalMs = Math.Clamp(MinTranslateIntervalMs, 0, 10000);
        OcrUpscale = Math.Clamp(OcrUpscale, 0, 3);
        OverlayFontSize = Math.Clamp(OverlayFontSize, 8, 72);
        OverlayMinWidth = Math.Clamp(OverlayMinWidth, 120, 4000);
        if (Region is { IsValid: false }) Region = null;
        if (string.IsNullOrWhiteSpace(SourceLanguage)) SourceLanguage = "auto";
        if (string.IsNullOrWhiteSpace(TargetLanguage)) TargetLanguage = "en";
        if (TranslatorMode is not (TranslatorModes.GoogleThenMyMemory or TranslatorModes.GoogleOnly or TranslatorModes.MyMemoryOnly))
            TranslatorMode = TranslatorModes.GoogleThenMyMemory;
        if (!DisplayModes.Labels.ContainsKey(DisplayMode ?? ""))
            DisplayMode = DisplayModes.BelowRegion;
        return this;
    }
}
