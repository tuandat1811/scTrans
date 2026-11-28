namespace ScTrans.Core;

public static class AppPaths
{
    /// <summary>Thư mục dữ liệu; biến môi trường SCTRANS_DATA_DIR ghi đè (test dùng để không đụng dữ liệu thật).</summary>
    public static string DataDir { get; } =
        Environment.GetEnvironmentVariable("SCTRANS_DATA_DIR") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "scTrans");

    public static string ConfigFile => Path.Combine(DataDir, "config.json");
    public static string LogDir => Path.Combine(DataDir, "logs");
}
