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

    /// <summary>
    /// Tái hiện vòng lặp dịch: cửa sổ của chính scTrans nằm trong vùng chọn thì không được OCR lại chữ trên nó.
    /// Hiện một cửa sổ thật (thuộc process test = "chính app") trong ~1 giây.
    /// </summary>
    [Fact]
    public void Own_windows_are_masked_from_capture()
    {
        if (!_ocr.HasRecognizerFor("en")) return;
        string? plain = null, masked = null;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var area = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
                var bounds = new Rectangle(area.X + 80, area.Y + 80, 640, 110);
                using var form = new System.Windows.Forms.Form
                {
                    FormBorderStyle = System.Windows.Forms.FormBorderStyle.None,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Bounds = bounds,
                    TopMost = true,
                    ShowInTaskbar = false,
                    BackColor = Color.White,
                };
                form.Controls.Add(new System.Windows.Forms.Label
                {
                    Text = "The dragon is coming tonight",
                    Font = new Font("Segoe UI", 28, GraphicsUnit.Pixel),
                    ForeColor = Color.Black,
                    AutoSize = true,
                    Location = new Point(10, 30),
                });
                form.Show();
                for (int i = 0; i < 20; i++) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(25); }

                var region = new RegionRect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
                using (var a = ScreenCapture.Capture(region))
                    plain = _ocr.RecognizeAsync(a, "en", 0).GetAwaiter().GetResult().Text;
                using (var b = ScreenCapture.Capture(region, maskOwnWindows: true))
                    masked = _ocr.RecognizeAsync(b, "en", 0).GetAwaiter().GetResult().Text;
                form.Close();
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(error);
        Assert.Contains("dragon", plain, StringComparison.OrdinalIgnoreCase); // không che: đọc được chữ của chính mình
        Assert.Equal("", masked!.Trim());                                       // có che: không còn gì để dịch lại
    }

    [Fact]
    public void Mask_only_covers_the_intersection()
    {
        using var bmp = new Bitmap(100, 50);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Black);
        var region = new RegionRect(1000, 500, 100, 50);
        int n = ScreenCapture.MaskRects(g, region, [new Rectangle(1050, 400, 500, 120), new Rectangle(0, 0, 10, 10)]);
        Assert.Equal(1, n);
        Assert.Equal(Color.Black.ToArgb(), bmp.GetPixel(49, 10).ToArgb());
        Assert.NotEqual(Color.Black.ToArgb(), bmp.GetPixel(50, 10).ToArgb());
        Assert.NotEqual(Color.Black.ToArgb(), bmp.GetPixel(99, 19).ToArgb());
        Assert.Equal(Color.Black.ToArgb(), bmp.GetPixel(99, 20).ToArgb());
    }

    [Fact]
    public void Detects_black_frame()
    {
        using var black = new Bitmap(200, 50);
        using (var g = Graphics.FromImage(black)) g.Clear(Color.Black);
        Assert.True(new ChangeDetector().Analyze(black).IsBlack);
    }
}
