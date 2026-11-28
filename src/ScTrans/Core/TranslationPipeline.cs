using ScTrans.Translation;

namespace ScTrans.Core;

public sealed record OverlayUpdate(
    string Original,
    string Translated,
    string? SourceLanguage,
    string TargetLanguage,
    string? Engine,
    bool SkippedSameLanguage)
{
    public bool IsEmpty => Original.Length == 0 && Translated.Length == 0;
    public static OverlayUpdate Empty(string target) => new("", "", null, target, null, false);

    /// <summary>Nhãn ngắn như "ja → en · Google" hoặc "en · không cần dịch".</summary>
    public string Describe() => SkippedSameLanguage
        ? $"{SourceLanguage ?? "?"} · không cần dịch"
        : $"{SourceLanguage ?? "?"} → {TargetLanguage}" + (Engine is null ? "" : $" · {Engine}");
}

/// <summary>
/// Vòng lặp: chụp → so sánh ảnh → OCR → chờ text ổn định → phát hiện ngôn ngữ → dịch → báo overlay.
/// Mọi bước chạy trên luồng nền; sự kiện được phát trên luồng nền (UI tự Dispatcher).
/// </summary>
public sealed class TranslationPipeline : IDisposable
{
    private readonly Func<AppConfig> _getConfig;
    private readonly OcrService _ocr;
    private readonly ChangeDetector _detector = new();
    private readonly SemaphoreSlim _busy = new(1, 1);
    private ITranslator _translator;

    private CancellationTokenSource? _cts;
    private Task? _loop;

    // Trạng thái ổn định text
    private string? _pending;
    private int _stableCount;
    private string? _lastSource;
    private bool _overlayHasContent;
    private DateTime _lastTranslateCall = DateTime.MinValue;
    private DateTime _errorBackoffUntil = DateTime.MinValue;
    private bool _blackReported;

    public event Action<OverlayUpdate>? Updated;
    /// <summary>(thông điệp, là lỗi?) — thông điệp null nghĩa là xoá trạng thái.</summary>
    public event Action<string?, bool>? StatusChanged;
    public event Action<bool>? RunningChanged;

    public TranslationPipeline(Func<AppConfig> getConfig, OcrService ocr, ITranslator translator)
    {
        _getConfig = getConfig;
        _ocr = ocr;
        _translator = translator;
    }

    public bool IsRunning => _loop is { IsCompleted: false };

    public void SetTranslator(ITranslator translator) => _translator = translator;

    /// <summary>Gọi khi đổi vùng/ngôn ngữ: quên text cũ để dịch lại từ đầu.</summary>
    public void ResetState()
    {
        _detector.Reset();
        _pending = null;
        _stableCount = 0;
        _lastSource = null;
        _blackReported = false;
        _errorBackoffUntil = DateTime.MinValue;
    }

    public void Start()
    {
        if (IsRunning) return;
        ResetState();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _loop = Task.Run(() => LoopAsync(ct), ct);
        Log.Info("Bắt đầu theo dõi");
        RunningChanged?.Invoke(true);
        StatusChanged?.Invoke(null, false);
    }

    public void Stop()
    {
        if (_cts is null) return;
        _cts.Cancel();
        _cts.Dispose();
        _cts = null;
        _loop = null;
        Log.Info("Dừng theo dõi");
        RunningChanged?.Invoke(false);
    }

    /// <summary>Chụp và dịch ngay, bỏ qua kiểm tra ổn định/trùng lặp.</summary>
    public async Task TranslateOnceAsync()
    {
        var cfg = _getConfig();
        if (cfg.Region is null) { StatusChanged?.Invoke("Chưa chọn vùng — nhấn " + cfg.HotkeySelectRegion, true); return; }
        await _busy.WaitAsync();
        try
        {
            StatusChanged?.Invoke("Đang dịch…", false);
            using var bmp = ScreenCapture.Capture(cfg.Region, maskOwnWindows: true);
            var ocr = await _ocr.RecognizeAsync(bmp, cfg.SourceLanguage, cfg.OcrUpscale);
            var text = ocr.Text.Trim();
            if (text.Length == 0) { StatusChanged?.Invoke("Không tìm thấy chữ trong vùng", false); return; }
            _pending = text;
            _stableCount = cfg.StableFrames;
            await TranslateAndPublishAsync(text, cfg, force: true, CancellationToken.None);
        }
        catch (Exception ex)
        {
            Log.Error("Dịch một lần thất bại", ex);
            StatusChanged?.Invoke("Lỗi: " + ex.Message, true);
        }
        finally
        {
            _busy.Release();
        }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var cfg = _getConfig();
            var started = DateTime.UtcNow;
            await _busy.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await TickAsync(cfg, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Log.Error("Lỗi trong vòng lặp theo dõi", ex);
                StatusChanged?.Invoke("Lỗi: " + ex.Message, true);
            }
            finally
            {
                _busy.Release();
            }

            var elapsed = DateTime.UtcNow - started;
            var delay = TimeSpan.FromMilliseconds(cfg.ScanIntervalMs) - elapsed;
            try { await Task.Delay(delay > TimeSpan.Zero ? delay : TimeSpan.FromMilliseconds(20), ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task TickAsync(AppConfig cfg, CancellationToken ct)
    {
        if (cfg.Region is null)
        {
            StatusChanged?.Invoke("Chưa chọn vùng — nhấn " + cfg.HotkeySelectRegion, true);
            return;
        }

        using var bmp = ScreenCapture.Capture(cfg.Region, maskOwnWindows: true);
        var frame = _detector.Analyze(bmp);

        if (frame.IsBlack)
        {
            if (!_blackReported)
            {
                _blackReported = true;
                StatusChanged?.Invoke("Vùng chụp toàn màu đen (nội dung có DRM hoặc game fullscreen exclusive?)", true);
            }
        }
        else if (_blackReported)
        {
            _blackReported = false;
            StatusChanged?.Invoke(null, false);
        }

        if (frame.Changed)
        {
            var ocr = await _ocr.RecognizeAsync(bmp, cfg.SourceLanguage, cfg.OcrUpscale, ct).ConfigureAwait(false);
            var text = ocr.Text.Trim();
            if (_pending is not null && TextUtil.Similarity(text, _pending) >= cfg.SimilarityThreshold)
            {
                _stableCount++;
                _pending = text; // giữ bản OCR mới nhất
            }
            else
            {
                _pending = text;
                _stableCount = 1;
            }
            Log.Debug($"OCR[{ocr.RecognizerTag}] stable={_stableCount}: {text}");
        }
        else if (_pending is not null)
        {
            _stableCount++;
        }

        if (_pending is null || _stableCount < cfg.StableFrames) return;
        _stableCount = Math.Min(_stableCount, 1000);

        if (_pending.Length == 0)
        {
            if (cfg.ClearOverlayWhenNoText && _overlayHasContent)
            {
                _overlayHasContent = false;
                _lastSource = "";
                Updated?.Invoke(OverlayUpdate.Empty(cfg.TargetLanguage));
            }
            return;
        }

        if (_lastSource is not null && TextUtil.Similarity(_pending, _lastSource) >= cfg.SimilarityThreshold) return;
        if (DateTime.UtcNow < _errorBackoffUntil) return;

        await TranslateAndPublishAsync(_pending, cfg, force: false, ct).ConfigureAwait(false);
    }

    private async Task TranslateAndPublishAsync(string text, AppConfig cfg, bool force, CancellationToken ct)
    {
        var target = cfg.TargetLanguage;
        var detected = cfg.SourceLanguage != LanguageCodes.Auto ? cfg.SourceLanguage : LanguageDetector.Detect(text);

        if (LanguageCodes.SameLanguage(detected, target))
        {
            Publish(new OverlayUpdate(text, text, detected, target, null, true), text);
            return;
        }

        var wait = _lastTranslateCall + TimeSpan.FromMilliseconds(cfg.MinTranslateIntervalMs) - DateTime.UtcNow;
        if (wait > TimeSpan.Zero && !force) await Task.Delay(wait, ct).ConfigureAwait(false);
        _lastTranslateCall = DateTime.UtcNow;

        try
        {
            // Ở chế độ auto vẫn gửi "auto": engine phát hiện nguồn chính xác hơn heuristic.
            var result = await _translator.TranslateAsync(text, cfg.SourceLanguage, target, ct).ConfigureAwait(false);
            _errorBackoffUntil = DateTime.MinValue;
            var src = result.DetectedSource ?? (detected == LanguageCodes.Auto ? null : detected);
            Publish(new OverlayUpdate(text, result.Text, src, target, result.Engine, LanguageCodes.SameLanguage(src, target)), text);
            StatusChanged?.Invoke(null, false);
        }
        catch (TranslationException ex)
        {
            _errorBackoffUntil = DateTime.UtcNow.AddSeconds(3);
            Log.Warn("Dịch thất bại: " + ex.Message);
            StatusChanged?.Invoke("Lỗi dịch: " + ex.Message, true);
        }
    }

    private void Publish(OverlayUpdate update, string source)
    {
        _lastSource = source;
        _overlayHasContent = true;
        Log.Debug($"Dịch [{update.SourceLanguage}→{update.TargetLanguage}] {update.Original} => {update.Translated}");
        Updated?.Invoke(update);
    }

    public void Dispose()
    {
        Stop();
        _busy.Dispose();
    }
}
