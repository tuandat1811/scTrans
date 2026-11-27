namespace ScTrans.Translation;

public sealed record TranslationResult(string Text, string? DetectedSource, string Engine);

public interface ITranslator
{
    string Name { get; }

    /// <param name="source">Mã nguồn hoặc "auto".</param>
    /// <param name="target">Mã đích (en, vi, ja, zh-CN…).</param>
    Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken ct);
}

public sealed class TranslationException(string message, Exception? inner = null) : Exception(message, inner);
