using ScTrans.Translation;

namespace ScTrans.Tests;

public class TranslatorParsingTests
{
    [Fact]
    public void Parses_google_response()
    {
        const string json = """[[["Good morning. ","おはようございます。",null,null,10],["It's nice weather.","いい天気ですね。",null,null,10]],null,"ja",null,null,null,1,[],[["ja"],null,[1],["ja"]]]""";
        var r = GoogleFreeTranslator.Parse(json);
        Assert.Equal("Good morning. It's nice weather.", r.Text);
        Assert.Equal("ja", r.DetectedSource);
    }

    [Fact]
    public void Google_without_translation_throws() =>
        Assert.Throws<TranslationException>(() => GoogleFreeTranslator.Parse("[null,null,\"en\"]"));

    [Fact]
    public void Parses_mymemory_response()
    {
        const string json = """{"responseData":{"translatedText":"Good morning.","match":0.85,"detectedLanguage":"ja"},"quotaFinished":false,"responseDetails":"","responseStatus":200}""";
        var r = MyMemoryTranslator.Parse(json);
        Assert.Equal("Good morning.", r.Text);
        Assert.Equal("ja", r.DetectedSource);
    }

    [Fact]
    public void MyMemory_quota_error_throws()
    {
        const string json = """{"responseData":{"translatedText":"MYMEMORY WARNING: YOU USED ALL AVAILABLE FREE TRANSLATIONS FOR TODAY"},"quotaFinished":true,"responseStatus":429}""";
        var ex = Assert.Throws<TranslationException>(() => MyMemoryTranslator.Parse(json));
        Assert.Contains("hạn mức", ex.Message);
    }

    [Fact]
    public async Task MyMemory_rejects_too_long_text() =>
        await Assert.ThrowsAsync<TranslationException>(() =>
            new MyMemoryTranslator().TranslateAsync(new string('a', 600), "auto", "en", default));
}

public class TranslatorCompositionTests
{
    private sealed class FakeTranslator(string name, bool fail) : ITranslator
    {
        public int Calls;
        public string Name => name;
        public Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken ct)
        {
            Calls++;
            if (fail) throw new TranslationException($"{name} failed");
            return Task.FromResult(new TranslationResult($"{name}:{text}", "ja", name));
        }
    }

    [Fact]
    public async Task Cache_avoids_repeat_calls()
    {
        var fake = new FakeTranslator("A", false);
        var cache = new CachingTranslator(fake, capacity: 2);
        await cache.TranslateAsync("x", "auto", "en", default);
        await cache.TranslateAsync("x", "auto", "en", default);
        Assert.Equal(1, fake.Calls);
        await cache.TranslateAsync("x", "auto", "vi", default); // khác ngôn ngữ đích
        Assert.Equal(2, fake.Calls);
    }

    [Fact]
    public async Task Cache_evicts_least_recently_used()
    {
        var fake = new FakeTranslator("A", false);
        var cache = new CachingTranslator(fake, capacity: 2);
        await cache.TranslateAsync("1", "auto", "en", default);
        await cache.TranslateAsync("2", "auto", "en", default);
        await cache.TranslateAsync("3", "auto", "en", default); // đẩy "1" ra
        Assert.Equal(2, cache.Count);
        await cache.TranslateAsync("1", "auto", "en", default);
        Assert.Equal(4, fake.Calls);
    }

    [Fact]
    public async Task Fallback_uses_second_engine_and_cools_down_first()
    {
        var now = new DateTime(2026, 1, 1);
        var bad = new FakeTranslator("Bad", true);
        var good = new FakeTranslator("Good", false);
        var fb = new FallbackTranslator([bad, good], TimeSpan.FromSeconds(60), () => now);

        var r = await fb.TranslateAsync("x", "auto", "en", default);
        Assert.Equal("Good", r.Engine);

        // Trong lúc "Bad" đang nghỉ, gọi "Good" trước.
        await fb.TranslateAsync("y", "auto", "en", default);
        Assert.Equal(1, bad.Calls);

        now = now.AddSeconds(61);
        await fb.TranslateAsync("z", "auto", "en", default);
        Assert.Equal(2, bad.Calls);
    }

    [Fact]
    public async Task Fallback_throws_when_all_fail()
    {
        var fb = new FallbackTranslator([new FakeTranslator("A", true), new FakeTranslator("B", true)]);
        var ex = await Assert.ThrowsAsync<TranslationException>(() => fb.TranslateAsync("x", "auto", "en", default));
        Assert.Contains("A failed", ex.Message);
        Assert.Contains("B failed", ex.Message);
    }
}

/// <summary>Gọi engine thật qua mạng. Chạy: dotnet test --filter Category=Network</summary>
[Trait("Category", "Network")]
public class LiveTranslatorTests
{
    [Fact]
    public async Task Google_translates_japanese()
    {
        var r = await new GoogleFreeTranslator().TranslateAsync("おはようございます", "auto", "en", default);
        Assert.Contains("morning", r.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("ja", r.DetectedSource);
    }

    [Fact]
    public async Task MyMemory_translates_japanese()
    {
        var r = await new MyMemoryTranslator().TranslateAsync("おはようございます", "auto", "en", default);
        Assert.Contains("morning", r.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("ja", r.DetectedSource);
    }

    [Fact]
    public async Task Google_detects_chinese_with_ocr_noise()
    {
        var r = await new GoogleFreeTranslator().TranslateAsync("速个イ壬务非常危险，清小心", "auto", "en", default);
        Assert.Equal("zh-CN", r.DetectedSource);
    }

    [Fact]
    public async Task Google_translates_to_vietnamese()
    {
        var r = await new GoogleFreeTranslator().TranslateAsync("Thank you very much", "auto", "vi", default);
        Assert.Contains("cảm ơn", r.Text.Normalize().ToLowerInvariant());
    }
}
