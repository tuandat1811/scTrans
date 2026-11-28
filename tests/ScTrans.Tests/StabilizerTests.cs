using System.Drawing;
using ScTrans.Core;

namespace ScTrans.Tests;

public class TextStabilizerTests
{
    private const double Threshold = 0.9;

    /// <summary>Mô phỏng một lần quét; trả về text sẽ được dịch (nếu có) và đánh dấu đã hiển thị.</summary>
    private static string? Step(TextStabilizer s, string? ocr, int stableFrames = 2)
    {
        var d = s.Observe(ocr, stableFrames, Threshold, clearWhenEmpty: true);
        if (d != StabilizerDecision.Translate) return null;
        s.MarkPublished(s.Pending!);
        return s.Pending;
    }

    [Fact]
    public void Translates_once_after_text_is_stable()
    {
        var s = new TextStabilizer();
        Assert.Null(Step(s, "The dragon is coming tonight"));       // lần đầu: chờ
        Assert.Equal("The dragon is coming tonight", Step(s, null)); // khung không đổi → ổn định
        Assert.Null(Step(s, null));                                   // không dịch lại
        Assert.Null(Step(s, "The dragon is corning tonight"));        // nhiễu OCR, cùng câu
        Assert.Null(Step(s, null));
    }

    [Fact]
    public void Typewriter_text_ends_with_full_sentence_translated()
    {
        // Chữ hiện dần: mỗi lần quét thêm vài ký tự. Trước đây bản dịch dừng ở câu gần đủ
        // vì câu đầy đủ "giống ≥ 90%" câu đã dịch nên bị bỏ qua.
        const string full = "Long ago, in a kingdom beyond the northern mountains, there lived a young knight named Aldric.";
        var s = new TextStabilizer();
        var translated = new List<string>();
        for (int len = 40; len < full.Length; len += 3)
            if (Step(s, full[..len]) is { } t) translated.Add(t);
        if (Step(s, full) is { } a) translated.Add(a);
        if (Step(s, null) is { } b) translated.Add(b);
        if (Step(s, null) is { } c) translated.Add(c);

        Assert.Equal(full, translated.Last());
    }

    [Fact]
    public void Typewriter_at_normal_speed_translates_only_the_full_sentence()
    {
        // ~15 ký tự/giây, quét mỗi 400 ms → mỗi lần quét thêm khoảng 6 ký tự.
        const string full = "Long ago, in a kingdom beyond the northern mountains, there lived a young knight named Aldric.";
        var s = new TextStabilizer();
        var translated = new List<string>();
        for (int len = 6; len < full.Length; len += 6)
            if (Step(s, full[..len]) is { } t) translated.Add(t);
        Step(s, full);
        if (Step(s, null) is { } done) translated.Add(done);
        Assert.Equal([full], translated);
    }

    [Fact]
    public void Clears_when_text_disappears_and_retranslates_when_it_returns()
    {
        var s = new TextStabilizer();
        Step(s, "Hello there, friend");
        Assert.Equal("Hello there, friend", Step(s, null));

        Assert.Equal(StabilizerDecision.Wait, s.Observe("", 2, Threshold, true));
        Assert.Equal(StabilizerDecision.Clear, s.Observe(null, 2, Threshold, true));
        Assert.Equal(StabilizerDecision.Wait, s.Observe(null, 2, Threshold, true)); // chỉ xoá một lần

        Assert.Null(Step(s, "Hello there, friend"));
        Assert.Equal("Hello there, friend", Step(s, null));
    }

    [Fact]
    public void Reset_forgets_last_translation()
    {
        var s = new TextStabilizer();
        Step(s, "Good morning everyone");
        Assert.NotNull(Step(s, null));
        s.Reset();
        Assert.Null(Step(s, "Good morning everyone"));
        Assert.Equal("Good morning everyone", Step(s, null)); // vd sau khi đổi ngôn ngữ đích
    }

    [Theory]
    [InlineData("Hello world", "hello  world", true)]
    [InlineData("The quick brown fox jumps", "The quick brovvn fox jumps", true)] // nhiễu OCR, dài hơn 1 ký tự
    [InlineData("Long ago, in a kingdom beyond the northern mountains", "Long ago, in a kingdom beyond the northern mount", false)]
    [InlineData("Yes.", "No.", false)]
    public void Same_text_rejects_growing_text(string a, string b, bool expected) =>
        Assert.Equal(expected, TextUtil.SameText(a, b, Threshold));
}

public class ChangeDetectorTests
{
    private static Bitmap Gray(int level)
    {
        var bmp = new Bitmap(320, 60);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(level, level, level));
        return bmp;
    }

    [Fact]
    public void Detects_slow_fade_accumulated_over_frames()
    {
        // Mỗi bước chỉ đổi 8 mức sáng (dưới ngưỡng 14) nhưng tổng cộng đổi hẳn khung hình.
        var detector = new ChangeDetector();
        using (var first = Gray(0)) Assert.True(detector.Analyze(first).Changed);
        bool sawChange = false;
        for (int level = 8; level <= 64; level += 8)
        {
            using var frame = Gray(level);
            sawChange |= detector.Analyze(frame).Changed;
        }
        Assert.True(sawChange);
    }

    [Fact]
    public void Dark_scene_is_not_reported_as_black()
    {
        using var dark = Gray(6);
        Assert.False(new ChangeDetector().Analyze(dark).IsBlack);
        using var black = Gray(0);
        Assert.True(new ChangeDetector().Analyze(black).IsBlack);
    }
}
