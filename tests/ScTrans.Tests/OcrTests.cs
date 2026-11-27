using System.Drawing;
using System.Drawing.Text;
using ScTrans.Core;

namespace ScTrans.Tests;

/// <summary>OCR thật bằng Windows.Media.Ocr trên ảnh vẽ sẵn. Bỏ qua ngôn ngữ chưa cài bộ OCR.</summary>
public class OcrTests
{
    private readonly OcrService _ocr = new();

    private static Bitmap Render(string text, string font, Color fg, Color bg, float size = 28)
    {
        var bmp = new Bitmap(700, 90);
        using var g = Graphics.FromImage(bmp);
        g.Clear(bg);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var f = new Font(font, size, FontStyle.Regular, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(fg);
        g.DrawString(text, f, brush, 10, 20);
        return bmp;
    }

    [Fact]
    public async Task Reads_english_in_auto_mode()
    {
        if (!_ocr.HasRecognizerFor("en")) return;
        using var bmp = Render("The dragon is coming tonight", "Segoe UI", Color.White, Color.FromArgb(30, 30, 40));
        var r = await _ocr.RecognizeAsync(bmp, LanguageCodes.Auto, 0);
        Assert.Contains("dragon is coming", r.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("en", LanguageDetector.Detect(r.Text));
    }

    [Fact]
    public async Task Reads_chinese_in_auto_mode()
    {
        if (!_ocr.HasRecognizerFor("zh-CN")) return;
        using var bmp = Render("我们今天去哪里吃饭", "Microsoft YaHei", Color.Black, Color.White);
        var r = await _ocr.RecognizeAsync(bmp, LanguageCodes.Auto, 0);
        Assert.DoesNotContain(" ", r.Text);
        Assert.True(TextUtil.Similarity("我们今天去哪里吃饭", r.Text) >= 0.75, r.Text);
        Assert.Equal("zh", LanguageDetector.Detect(r.Text));
    }

    [Fact]
    public async Task Chinese_is_not_read_with_japanese_recognizer()
    {
        if (!_ocr.HasRecognizerFor("zh-CN") || !_ocr.HasRecognizerFor("ja")) return;
        using var bmp = Render("这个任务非常危险，请小心", "Microsoft YaHei", Color.White, Color.FromArgb(25, 25, 35));
        var r = await _ocr.RecognizeAsync(bmp, LanguageCodes.Auto, 0);
        Assert.StartsWith("zh", r.RecognizerTag);
        Assert.True(TextUtil.Similarity("这个任务非常危险，请小心", r.Text) >= 0.8, r.Text);
    }

    [Fact]
    public async Task Japanese_is_read_with_japanese_recognizer()
    {
        if (!_ocr.HasRecognizerFor("ja")) return;
        using var bmp = Render("勇者よ、魔王を倒してくれ", "Yu Gothic", Color.White, Color.FromArgb(25, 25, 35));
        var r = await _ocr.RecognizeAsync(bmp, LanguageCodes.Auto, 0);
        Assert.Equal("ja", r.RecognizerTag);
        Assert.Equal("ja", LanguageDetector.Detect(r.Text));
    }

    [Fact]
    public async Task Change_detector_sees_text_change_but_not_identical_frames()
    {
        var detector = new ChangeDetector();
        using var a = Render("Hello", "Segoe UI", Color.White, Color.Black);
        using var a2 = Render("Hello", "Segoe UI", Color.White, Color.Black);
        using var b = Render("Hellp", "Segoe UI", Color.White, Color.Black);
        Assert.True(detector.Analyze(a).Changed);   // khung đầu tiên
        Assert.False(detector.Analyze(a2).Changed); // y hệt
        Assert.True(detector.Analyze(b).Changed);   // đổi một chữ
        await Task.CompletedTask;
    }

    [Fact]
    public void Detects_black_frame()
    {
        using var black = new Bitmap(200, 50);
        using (var g = Graphics.FromImage(black)) g.Clear(Color.Black);
        Assert.True(new ChangeDetector().Analyze(black).IsBlack);
    }
}
