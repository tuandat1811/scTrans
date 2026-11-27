using ScTrans.Core;

namespace ScTrans.Translation;

/// <summary>
/// Thử lần lượt các engine; engine nào lỗi thì tạm "nghỉ" một lúc để không gọi lại liên tục.
/// </summary>
public sealed class FallbackTranslator : ITranslator
{
    private readonly IReadOnlyList<ITranslator> _engines;
    private readonly TimeSpan _cooldown;
    private readonly Func<DateTime> _now;
    private readonly Dictionary<ITranslator, DateTime> _coolingUntil = new();

    public FallbackTranslator(IReadOnlyList<ITranslator> engines, TimeSpan? cooldown = null, Func<DateTime>? now = null)
    {
        if (engines.Count == 0) throw new ArgumentException("Cần ít nhất một engine", nameof(engines));
        _engines = engines;
        _cooldown = cooldown ?? TimeSpan.FromSeconds(60);
        _now = now ?? (() => DateTime.UtcNow);
    }

    public string Name => string.Join(" → ", _engines.Select(e => e.Name));

    public async Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken ct)
    {
        var errors = new List<string>();
        var now = _now();
        // Engine đang nghỉ được xếp xuống cuối chứ không bỏ hẳn: nếu tất cả đều lỗi vẫn thử lại.
        var ordered = _engines
            .OrderBy(e => _coolingUntil.TryGetValue(e, out var until) && until > now ? 1 : 0)
            .ToList();

        foreach (var engine in ordered)
        {
            try
            {
                var result = await engine.TranslateAsync(text, source, target, ct);
                _coolingUntil.Remove(engine);
                return result;
            }
            catch (TranslationException ex)
            {
                errors.Add(ex.Message);
                _coolingUntil[engine] = _now() + _cooldown;
                Log.Warn($"Engine {engine.Name} lỗi, thử engine khác: {ex.Message}");
            }
        }
        throw new TranslationException(string.Join("; ", errors));
    }
}
