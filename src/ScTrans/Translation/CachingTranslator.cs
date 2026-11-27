namespace ScTrans.Translation;

/// <summary>Cache LRU trong bộ nhớ: không gọi lại API cho text đã dịch.</summary>
public sealed class CachingTranslator(ITranslator inner, int capacity = 500) : ITranslator
{
    private readonly LinkedList<(string Key, TranslationResult Value)> _order = new();
    private readonly Dictionary<string, LinkedListNode<(string Key, TranslationResult Value)>> _map = new();
    private readonly object _gate = new();

    public string Name => inner.Name;
    public int Count { get { lock (_gate) return _map.Count; } }

    public async Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken ct)
    {
        var key = $"{source}\u001F{target}\u001F{text}";
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var node))
            {
                _order.Remove(node);
                _order.AddFirst(node);
                return node.Value.Value;
            }
        }

        var result = await inner.TranslateAsync(text, source, target, ct);

        lock (_gate)
        {
            if (!_map.ContainsKey(key))
            {
                _map[key] = _order.AddFirst((key, result));
                while (_map.Count > capacity)
                {
                    var last = _order.Last!;
                    _order.RemoveLast();
                    _map.Remove(last.Value.Key);
                }
            }
        }
        return result;
    }
}
