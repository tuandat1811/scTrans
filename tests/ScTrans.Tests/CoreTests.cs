using ScTrans.Core;
using ScTrans.Native;

namespace ScTrans.Tests;

public class LanguageDetectorTests
{
    [Theory]
    [InlineData("おはようございます、今日はいい天気ですね", "ja")]
    [InlineData("勇者よ、魔王を倒してくれ", "ja")]
    [InlineData("你好，我们今天去哪里吃饭", "zh")]
    [InlineData("速个イ壬务非常危险，清小心", "zh")] // chữ Trung bị OCR tiếng Nhật đọc lẫn 1 kana
    [InlineData("안녕하세요 만나서 반갑습니다", "ko")]
    [InlineData("Привет, как у тебя дела?", "ru")]
    [InlineData("Xin chào, hôm nay bạn thế nào?", "vi")]
    [InlineData("What are you doing here? I don't know what to do.", "en")]
    [InlineData("Je ne sais pas ce que tu veux dire, c'est la vie", "fr")]
    [InlineData("Ich weiß nicht, was du meinst, und das ist für mich", "de")]
    [InlineData("¿Qué estás haciendo? No lo sé, pero es muy bueno", "es")]
    public void Detects_language(string text, string expected) =>
        Assert.Equal(expected, LanguageDetector.Detect(text));

    [Theory]
    [InlineData("")]
    [InlineData("12345 !!!")]
    [InlineData("HP 100/100")]
    public void Unsure_returns_auto(string text) =>
        Assert.Equal(LanguageCodes.Auto, LanguageDetector.Detect(text));
}

public class TextUtilTests
{
    [Fact]
    public void Removes_spaces_between_cjk() =>
        Assert.Equal("今日はいい天気", TextUtil.RemoveCjkSpaces("今 日 は い い 天 気"));

    [Fact]
    public void Keeps_spaces_in_latin_and_korean()
    {
        Assert.Equal("hello world", TextUtil.RemoveCjkSpaces("hello world"));
        Assert.Equal("안녕 하세요", TextUtil.RemoveCjkSpaces("안녕 하세요"));
    }

    [Fact]
    public void Joins_lines()
    {
        Assert.Equal("今日はいい天気ですね", TextUtil.JoinLines(["今 日 は い い", "天 気 で す ね"]));
        Assert.Equal("Hello there friend", TextUtil.JoinLines(["Hello there", "friend"]));
        Assert.Equal("translation", TextUtil.JoinLines(["trans-", "lation"]));
    }

    [Fact]
    public void Similarity_handles_ocr_noise()
    {
        Assert.Equal(1.0, TextUtil.Similarity("Hello World", "hello  world"));
        Assert.True(TextUtil.Similarity("The quick brown fox jumps", "The quick brovvn fox jumps") >= 0.9);
        Assert.True(TextUtil.Similarity("Hello", "Goodbye forever my friend") < 0.5);
        Assert.Equal(1.0, TextUtil.Similarity("", null));
    }
}

public class LanguageCodesTests
{
    [Theory]
    [InlineData("ja", "ja-JP", true)]
    [InlineData("zh-CN", "zh-Hans-CN", true)]
    [InlineData("zh-TW", "zh-Hant-TW", true)]
    [InlineData("zh-CN", "zh-Hant-TW", false)]
    [InlineData("en", "en-US", true)]
    [InlineData("en", "es-ES", false)]
    public void Matches_ocr_tags(string code, string tag, bool expected) =>
        Assert.Equal(expected, LanguageCodes.MatchesOcrTag(code, tag));

    [Fact]
    public void Same_language_uses_primary_subtag()
    {
        Assert.True(LanguageCodes.SameLanguage("zh", "zh-CN"));
        Assert.True(LanguageCodes.SameLanguage("en", "en"));
        Assert.False(LanguageCodes.SameLanguage("auto", "en"));
        Assert.False(LanguageCodes.SameLanguage("ja", "en"));
    }
}

public class HotkeyTests
{
    [Fact]
    public void Parses_hotkeys()
    {
        Assert.True(Hotkey.TryParse("Ctrl+Shift+S", out var hk));
        Assert.Equal(Hotkey.MOD_CONTROL | Hotkey.MOD_SHIFT, hk.Modifiers);
        Assert.Equal((uint)'S', hk.VirtualKey);
        Assert.True(Hotkey.TryParse("alt + F2", out hk));
        Assert.Equal(Hotkey.MOD_ALT, hk.Modifiers);
        Assert.True(Hotkey.TryParse("Ctrl+1", out hk));
        Assert.Equal((uint)'1', hk.VirtualKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+Shift")]
    [InlineData("Ctrl+S+D")]
    [InlineData("Ctrl+Banana")]
    public void Rejects_invalid(string text) => Assert.False(Hotkey.TryParse(text, out _));
}

public class TextFitTests
{
    [Fact]
    public void Returns_max_when_it_fits() =>
        Assert.Equal(20, TextFit.LargestFitting(20, 8, _ => true));

    [Fact]
    public void Returns_min_when_nothing_fits() =>
        Assert.Equal(8, TextFit.LargestFitting(20, 8, _ => false));

    [Fact]
    public void Finds_largest_size_that_fits()
    {
        // giả lập: chữ vừa khi cỡ ≤ 13.5
        Assert.Equal(13.5, TextFit.LargestFitting(20, 8, s => s <= 13.5));
        Assert.Equal(8.5, TextFit.LargestFitting(20, 8, s => s <= 8.7));
    }
}

public class ConfigTests
{
    [Fact]
    public void Unknown_display_mode_falls_back_to_default()
    {
        var cfg = new AppConfig { DisplayMode = "Nonsense" }.Normalize();
        Assert.Equal(DisplayModes.BelowRegion, cfg.DisplayMode);
        Assert.Equal(DisplayModes.ReplaceRegion, new AppConfig { DisplayMode = DisplayModes.ReplaceRegion }.Normalize().DisplayMode);
        Assert.False(DisplayModes.UsesOverlay(DisplayModes.WindowOnly));
    }

    [Fact]
    public void Round_trips_and_normalizes()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sctrans-test-{Guid.NewGuid():N}.json");
        try
        {
            var cfg = new AppConfig { Region = new RegionRect(10, 20, 300, 80), TargetLanguage = "vi", ScanIntervalMs = 5 };
            ConfigStore.Save(cfg.Normalize(), path);
            var loaded = ConfigStore.Load(path);
            Assert.Equal(new RegionRect(10, 20, 300, 80), loaded.Region);
            Assert.Equal("vi", loaded.TargetLanguage);
            Assert.Equal(100, loaded.ScanIntervalMs); // bị kẹp về tối thiểu
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Corrupt_file_gives_defaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sctrans-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{ not json");
        try
        {
            Assert.Equal("en", ConfigStore.Load(path).TargetLanguage);
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".bad");
        }
    }
}
