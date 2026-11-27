using System.Windows.Forms;
using ScTrans.Core;

namespace ScTrans.Native;

public readonly record struct Hotkey(uint Modifiers, uint VirtualKey)
{
    public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8, MOD_NOREPEAT = 0x4000;

    /// <summary>Phân tích chuỗi kiểu "Ctrl+Shift+S", "Alt+F1", "Ctrl+Alt+1".</summary>
    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        uint mods = 0;
        Keys? key = null;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl" or "control": mods |= MOD_CONTROL; break;
                case "shift": mods |= MOD_SHIFT; break;
                case "alt": mods |= MOD_ALT; break;
                case "win" or "windows": mods |= MOD_WIN; break;
                default:
                    if (key is not null) return false;
                    var name = raw.Length == 1 && char.IsDigit(raw[0]) ? "D" + raw : raw;
                    if (!Enum.TryParse<Keys>(name, ignoreCase: true, out var k) || k == Keys.None) return false;
                    key = k;
                    break;
            }
        }
        if (key is null) return false;
        hotkey = new Hotkey(mods, (uint)key.Value);
        return true;
    }
}

/// <summary>Phím tắt toàn cục qua RegisterHotKey, nhận WM_HOTKEY bằng cửa sổ message-only.</summary>
public sealed class HotkeyManager : NativeWindow, IDisposable
{
    private readonly Dictionary<int, Action> _actions = new();
    private int _nextId = 1;

    public HotkeyManager()
    {
        CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
    }

    /// <summary>Đăng ký; trả false nếu chuỗi sai hoặc phím đã bị ứng dụng khác chiếm.</summary>
    public bool Register(string text, Action action)
    {
        if (!Hotkey.TryParse(text, out var hk))
        {
            Log.Warn($"Phím tắt không hợp lệ: '{text}'");
            return false;
        }
        int id = _nextId++;
        if (!Win32.RegisterHotKey(Handle, id, hk.Modifiers | Hotkey.MOD_NOREPEAT, hk.VirtualKey))
        {
            Log.Warn($"Không đăng ký được phím tắt '{text}' (có thể bị ứng dụng khác dùng)");
            return false;
        }
        _actions[id] = action;
        return true;
    }

    public void UnregisterAll()
    {
        foreach (var id in _actions.Keys) Win32.UnregisterHotKey(Handle, id);
        _actions.Clear();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Win32.WM_HOTKEY && _actions.TryGetValue(m.WParam.ToInt32(), out var action))
        {
            try { action(); }
            catch (Exception ex) { Log.Error("Lỗi khi xử lý phím tắt", ex); }
            return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        UnregisterAll();
        DestroyHandle();
    }
}
