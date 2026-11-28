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
/// Mọi bước chạy trên luồng nền và tuần tự (qua <see cref="_busy"/>); sự kiện được phát trên luồng nền.
/// </summary>
public sealed class TranslationPipeline : IDisposable
{
    private static readonly TimeSpan ErrorRetryDelay = TimeSpan.FromSeconds(2);

    private readonly Func<AppConfig> _getConfig;
    private readonly OcrService _ocr;
    private readonly ChangeDetector _detector = new();
    private readonly TextStabilizer _stabilizer = new();
    private readonly SemaphoreSlim _busy = new(1, 1);
    private volatile ITranslator _translator;

    private CancellationTokenSource? _cts;
    private Task? _loop;

    // Đổi vùng/ngôn ngữ từ luồng UI chỉ đánh dấu; việc xoá trạng thái làm trên luồng xử lý (trong _busy).
    // _generation tăng mỗi lần reset để bỏ kết quả dịch đang chạy dở của cấu hình cũ.
    private int _generation;
    private int _resetPending;

    private DateTime _lastTranslateCall = DateTime.MinValue;
    private DateTime _errorBackoffUntil = DateTime.MinValue;
    private bool _blackReported;
    private string? _lastLoopError;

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

    /// <summary>Gọi khi đổi vùng/ngôn ngữ/engine: quên text cũ để dịch lại từ đầu. An toàn khi gọi từ luồng bất kỳ.</summary>
    public void ResetState()
    {
        Interlocked.Increment(ref _generation);
        Volatile.Write(ref _resetPending, 1);
    }

    private void ApplyPendingReset()
    {
        if (Interlocked.Exchange(ref _resetPending, 0) == 0) return;
        _detector.Reset();
        _stabilizer.Reset();
        _blackReported = false;
        _errorBackoffUntil = DateTime.MinValue;
        _lastLoopError = null;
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
        // Vòng lặp cũ có thể đang dịch dở: tăng generation để kết quả đó bị bỏ.
        ResetState();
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
            ApplyPendingReset();
            cfg = _getConfig();
            if (cfg.Region is null) return;
            int generation = Volatile.Read(ref _generation);
            StatusChanged?.Invoke("Đang dịch…", false);
            using var bmp = ScreenCapture.Capture(cfg.Region, maskOwnWindows: true);
            var ocr = await _ocr.RecognizeAsync(bmp, cfg.SourceLanguage, cfg.OcrUpscale);
            var text = ocr.Text.Trim();
            if (text.Length == 0) { StatusChanged?.Invoke("Không tìm thấy chữ trong vùng", false); return; }
            _stabilizer.Force(text, cfg.StableFrames);
            await TranslateAndPublishAsync(text, cfg, generation, force: true, CancellationToken.None);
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
            var started = DateTime.UtcNow;
            var interval = TimeSpan.FromMilliseconds(_getConfig().ScanIntervalMs);
            try
            {
                await _busy.WaitAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            try
            {
                ApplyPendingReset();
                var cfg = _getConfig(); // đọc sau khi chờ để không dùng cấu hình đã cũ
                interval = TimeSpan.FromMilliseconds(cfg.ScanIntervalMs);
                await TickAsync(cfg, ct).ConfigureAwait(false);
                if (_lastLoopError is not null)
                {
                    _lastLoopError = null;
                    StatusChanged?.Invoke(null, false);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Lỗi lặp lại mỗi lần quét (vd màn hình khoá, UAC) chỉ ghi log một lần và chờ lâu hơn.
                if (ex.Message != _lastLoopError)
                {
                    _lastLoopError = ex.Message;
                    Log.Error("Lỗi trong vòng lặp theo dõi", ex);
                    StatusChanged?.Invoke("Lỗi: " + ex.Message, true);
                }
                interval = ErrorRetryDelay;
            }
            finally
            {
                _busy.Release();
            }

            var delay = interval - (DateTime.UtcNow - started);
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

        int generation = Volatile.Read(ref _generation);
        using var bmp = ScreenCapture.Capture(cfg.Region, maskOwnWindows: true);
        var frame = _detector.Analyze(bmp);

        if (frame.IsBlack != _blackReported)
        {
            _blackReported = frame.IsBlack;
            StatusChanged?.Invoke(frame.IsBlack
                ? "Vùng chụp toàn màu đen (nội dung có DRM hoặc game fullscreen exclusive?)"
                : null, frame.IsBlack);
        }

        string? ocrText = null;
        if (frame.Changed)
        {
            var ocr = await _ocr.RecognizeAsync(bmp, cfg.SourceLanguage, cfg.OcrUpscale, ct).ConfigureAwait(false);
            ocrText = ocr.Text.Trim();
            Log.Debug($"OCR[{ocr.RecognizerTag}]: {ocrText}");
        }

        switch (_stabilizer.Observe(ocrText, cfg.StableFrames, cfg.SimilarityThreshold, cfg.ClearOverlayWhenNoText))
        {
            case StabilizerDecision.Clear:
                Updated?.Invoke(OverlayUpdate.Empty(cfg.TargetLanguage));
                break;
            case StabilizerDecision.Translate when DateTime.UtcNow >= _errorBackoffUntil:
                await TranslateAndPublishAsync(_stabilizer.Pending!, cfg, generation, force: false, ct).ConfigureAwait(false);
                break;
        }
    }

    private async Task TranslateAndPublishAsync(string text, AppConfig cfg, int generation, bool force, CancellationToken ct)
    {
        var target = cfg.TargetLanguage;
        var detected = cfg.SourceLanguage != LanguageCodes.Auto ? cfg.SourceLanguage : LanguageDetector.Detect(text);

        if (LanguageCodes.SameLanguage(detected, target))
        {
            Publish(new OverlayUpdate(text, text, detected, target, null, true), text, generation);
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
            if (Publish(new OverlayUpdate(text, result.Text, src, target, result.Engine, LanguageCodes.SameLanguage(src, target)), text, generation))
                StatusChanged?.Invoke(null, false);
        }
        catch (TranslationException ex)
        {
            _errorBackoffUntil = DateTime.UtcNow.AddSeconds(3);
            Log.Warn("Dịch thất bại: " + ex.Message);
            StatusChanged?.Invoke("Lỗi dịch: " + ex.Message, true);
        }
    }

    /// <summary>Phát bản dịch, trừ khi vùng/ngôn ngữ đã đổi trong lúc đang dịch.</summary>
    private bool Publish(OverlayUpdate update, string source, int generation)
    {
        if (generation != Volatile.Read(ref _generation))
        {
            Log.Debug("Bỏ bản dịch của cấu hình cũ: " + update.Original);
            return false;
        }
        _stabilizer.MarkPublished(source);
        Log.Debug($"Dịch [{update.SourceLanguage}→{update.TargetLanguage}] {update.Original} => {update.Translated}");
        Updated?.Invoke(update);
        return true;
    }

    public void Dispose()
    {
        Stop();
        _busy.Dispose();
    }
}
