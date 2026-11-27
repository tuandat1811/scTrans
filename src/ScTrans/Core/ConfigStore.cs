using System.Text.Json;

namespace ScTrans.Core;

public static class ConfigStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static AppConfig Load(string? path = null)
    {
        path ??= AppPaths.ConfigFile;
        try
        {
            if (!File.Exists(path)) return new AppConfig();
            var json = File.ReadAllText(path);
            return (JsonSerializer.Deserialize<AppConfig>(json, Options) ?? new AppConfig()).Normalize();
        }
        catch (Exception ex)
        {
            Log.Error("Không đọc được config, dùng mặc định", ex);
            try { File.Copy(path, path + ".bad", overwrite: true); } catch { /* bỏ qua */ }
            return new AppConfig();
        }
    }

    public static void Save(AppConfig config, string? path = null)
    {
        path ??= AppPaths.ConfigFile;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(config, Options));
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Error("Không lưu được config", ex);
        }
    }
}
