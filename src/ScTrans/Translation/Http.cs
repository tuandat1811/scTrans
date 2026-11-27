using System.Net;

namespace ScTrans.Translation;

internal static class Http
{
    public static HttpClient Client { get; } = Create();

    private static HttpClient Create()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(6) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36");
        return client;
    }

    public static async Task<string> ReadOrThrowAsync(HttpResponseMessage resp, string engine, CancellationToken ct)
    {
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            var reason = resp.StatusCode == HttpStatusCode.TooManyRequests ? "bị giới hạn tần suất (429)" : $"HTTP {(int)resp.StatusCode}";
            throw new TranslationException($"{engine}: {reason}");
        }
        return body;
    }
}
