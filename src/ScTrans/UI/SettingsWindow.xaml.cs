using System.Windows;
using System.Windows.Media;
using ScTrans.Core;
using ScTrans.Native;

namespace ScTrans.UI;

public partial class SettingsWindow : Window
{
    private readonly AppConfig _config;

    /// <summary>Cấu hình mới sau khi bấm Lưu (null nếu huỷ).</summary>
    public AppConfig? Result { get; private set; }

    public SettingsWindow(AppConfig current, string ocrLanguages)
    {
        InitializeComponent();
        _config = current.Clone();

        SourceLang.ItemsSource = new[] { new LanguageInfo(LanguageCodes.Auto, "Tự động phát hiện") }.Concat(LanguageCodes.Supported).ToList();
        TargetLang.ItemsSource = LanguageCodes.Supported;
        Engine.ItemsSource = new Dictionary<string, string>
        {
            [TranslatorModes.GoogleThenMyMemory] = "Google Dịch → MyMemory dự phòng (miễn phí)",
            [TranslatorModes.GoogleOnly] = "Chỉ Google Dịch (miễn phí)",
            [TranslatorModes.MyMemoryOnly] = "Chỉ MyMemory (miễn phí, ~5.000 ký tự/ngày)",
        };
        Upscale.ItemsSource = new Dictionary<int, string> { [0] = "Tự động", [1] = "1× (không)", [2] = "2×", [3] = "3×" };
        Position.ItemsSource = DisplayModes.Labels;

        SourceLang.SelectedValue = _config.SourceLanguage;
        TargetLang.SelectedValue = _config.TargetLanguage;
        Engine.SelectedValue = _config.TranslatorMode;
        ScanInterval.Text = _config.ScanIntervalMs.ToString();
        StableFrames.Text = _config.StableFrames.ToString();
        Upscale.SelectedValue = _config.OcrUpscale;
        OcrLanguages.Text = ocrLanguages +
            "\nThiếu ngôn ngữ? Chạy PowerShell (Admin): Add-WindowsCapability -Online -Name \"Language.OCR~~~ja-JP~0.0.1.0\"";
        ClearWhenEmpty.IsChecked = _config.ClearOverlayWhenNoText;
        AutoStart.IsChecked = _config.AutoStartMonitoring;
        StartMinimized.IsChecked = _config.StartMinimized;
        Position.SelectedValue = _config.DisplayMode;
        ReplaceBackgroundBox.Text = _config.ReplaceBackground;
        FontFamilyBox.Text = _config.OverlayFontFamily;
        FontSizeBox.Text = _config.OverlayFontSize.ToString();
        TextColorBox.Text = _config.OverlayTextColor;
        BackgroundBox.Text = _config.OverlayBackground;
        MinWidthBox.Text = _config.OverlayMinWidth.ToString();
        ClickThrough.IsChecked = _config.ClickThrough;
        ShowOriginal.IsChecked = _config.ShowOriginal;
        ShowLabel.IsChecked = _config.ShowLanguageLabel;
        HkSelect.Text = _config.HotkeySelectRegion;
        HkToggle.Text = _config.HotkeyToggleMonitoring;
        HkOnce.Text = _config.HotkeyTranslateOnce;
        HkOverlay.Text = _config.HotkeyToggleOverlay;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var errors = new List<string>();
        var c = _config;

        c.SourceLanguage = SourceLang.SelectedValue as string ?? LanguageCodes.Auto;
        c.TargetLanguage = TargetLang.SelectedValue as string ?? "en";
        c.TranslatorMode = Engine.SelectedValue as string ?? TranslatorModes.GoogleThenMyMemory;
        c.OcrUpscale = Upscale.SelectedValue is int up ? up : 0;
        c.DisplayMode = Position.SelectedValue as string ?? DisplayModes.BelowRegion;
        if (IsColor(ReplaceBackgroundBox.Text)) c.ReplaceBackground = ReplaceBackgroundBox.Text.Trim();
        else errors.Add("Màu nền khi thay thế chữ không hợp lệ.");

        if (int.TryParse(ScanInterval.Text, out var scan)) c.ScanIntervalMs = scan; else errors.Add("Chu kỳ quét phải là số.");
        if (int.TryParse(StableFrames.Text, out var stable)) c.StableFrames = stable; else errors.Add("Số lần ổn định phải là số.");
        if (double.TryParse(FontSizeBox.Text, out var fs)) c.OverlayFontSize = fs; else errors.Add("Cỡ chữ phải là số.");
        if (int.TryParse(MinWidthBox.Text, out var mw)) c.OverlayMinWidth = mw; else errors.Add("Độ rộng tối thiểu phải là số.");

        c.OverlayFontFamily = string.IsNullOrWhiteSpace(FontFamilyBox.Text) ? "Segoe UI" : FontFamilyBox.Text.Trim();
        if (IsColor(TextColorBox.Text)) c.OverlayTextColor = TextColorBox.Text.Trim(); else errors.Add("Màu chữ không hợp lệ.");
        if (IsColor(BackgroundBox.Text)) c.OverlayBackground = BackgroundBox.Text.Trim(); else errors.Add("Màu nền không hợp lệ.");

        c.ClearOverlayWhenNoText = ClearWhenEmpty.IsChecked == true;
        c.AutoStartMonitoring = AutoStart.IsChecked == true;
        c.StartMinimized = StartMinimized.IsChecked == true;
        c.ClickThrough = ClickThrough.IsChecked == true;
        c.ShowOriginal = ShowOriginal.IsChecked == true;
        c.ShowLanguageLabel = ShowLabel.IsChecked == true;

        var hotkeys = new[] { (HkSelect, "Chọn vùng"), (HkToggle, "Bật/tắt theo dõi"), (HkOnce, "Dịch một lần"), (HkOverlay, "Ẩn/hiện overlay") };
        foreach (var (box, name) in hotkeys)
            if (!Hotkey.TryParse(box.Text, out _)) errors.Add($"Phím tắt \"{name}\" không hợp lệ.");
        if (hotkeys.Select(h => h.Item1.Text.Replace(" ", "").ToLowerInvariant()).Distinct().Count() != hotkeys.Length)
            errors.Add("Các phím tắt không được trùng nhau.");
        c.HotkeySelectRegion = HkSelect.Text.Trim();
        c.HotkeyToggleMonitoring = HkToggle.Text.Trim();
        c.HotkeyTranslateOnce = HkOnce.Text.Trim();
        c.HotkeyToggleOverlay = HkOverlay.Text.Trim();

        if (errors.Count > 0)
        {
            ErrorText.Text = string.Join("\n", errors);
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        Result = c.Normalize();
        DialogResult = true;
    }

    private static bool IsColor(string text)
    {
        try { return ColorConverter.ConvertFromString(text.Trim()) is Color; }
        catch (FormatException) { return false; }
    }
}
