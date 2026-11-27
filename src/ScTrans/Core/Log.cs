using System.Text;

namespace ScTrans.Core;

/// <summary>Logger file đơn giản, xoay vòng theo ngày, giữ 7 ngày.</summary>
public static class Log
{
    private static readonly object Gate = new();
    public static bool DebugEnabled { get; set; }

    public static void Debug(string message) { if (DebugEnabled) Write("DEBUG", message); }
    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message}: {ex}");

    public static void CleanupOldFiles()
    {
        try
        {
            if (!Directory.Exists(AppPaths.LogDir)) return;
            foreach (var f in Directory.GetFiles(AppPaths.LogDir, "scTrans-*.log"))
                if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-7)) File.Delete(f);
        }
        catch { /* bỏ qua */ }
    }

    private static void Write(string level, string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
        System.Diagnostics.Debug.Write(line);
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.LogDir);
                File.AppendAllText(Path.Combine(AppPaths.LogDir, $"scTrans-{DateTime.Now:yyyyMMdd}.log"), line, Encoding.UTF8);
            }
            catch { /* không để lỗi log làm sập app */ }
        }
    }
}
