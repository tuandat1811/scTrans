using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using ScTrans.Core;
using ScTrans.Native;

namespace ScTrans.UI;

/// <summary>Icon ở khay hệ thống và menu chuột phải.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Icon _iconImage;
    private readonly ToolStripMenuItem _select = new();
    private readonly ToolStripMenuItem _monitor = new();
    private readonly ToolStripMenuItem _once = new();
    private readonly ToolStripMenuItem _overlay = new();
    private readonly ToolStripMenuItem _clickThrough = new("Click xuyên qua overlay");
    private readonly ToolStripMenuItem _target = new("Dịch sang");
    private readonly ToolStripMenuItem _display = new("Hiển thị bản dịch");

    public event Action? OpenClicked;
    public event Action? SelectRegionClicked;
    public event Action? ToggleMonitoringClicked;
    public event Action? TranslateOnceClicked;
    public event Action? ToggleOverlayClicked;
    public event Action? ToggleClickThroughClicked;
    public event Action<string>? TargetLanguageClicked;
    public event Action<string>? DisplayModeClicked;
    public event Action? SettingsClicked;
    public event Action? OpenLogsClicked;
    public event Action? ExitClicked;

    public TrayIcon()
    {
        _iconImage = CreateIcon();
        var menu = new ContextMenuStrip();
        _select.Click += (_, _) => SelectRegionClicked?.Invoke();
        _monitor.Click += (_, _) => ToggleMonitoringClicked?.Invoke();
        _once.Click += (_, _) => TranslateOnceClicked?.Invoke();
        _overlay.Click += (_, _) => ToggleOverlayClicked?.Invoke();
        _clickThrough.Click += (_, _) => ToggleClickThroughClicked?.Invoke();
        foreach (var lang in LanguageCodes.Supported)
        {
            var item = new ToolStripMenuItem(lang.DisplayName) { Tag = lang.Code };
            item.Click += (_, _) => TargetLanguageClicked?.Invoke(lang.Code);
            _target.DropDownItems.Add(item);
        }
        foreach (var (mode, label) in DisplayModes.Labels)
        {
            var item = new ToolStripMenuItem(label) { Tag = mode };
            item.Click += (_, _) => DisplayModeClicked?.Invoke(mode);
            _display.DropDownItems.Add(item);
        }

        var open = new ToolStripMenuItem("Mở scTrans", null, (_, _) => OpenClicked?.Invoke());
        open.Font = new Font(open.Font, FontStyle.Bold);
        menu.Items.AddRange(
        [
            open, new ToolStripSeparator(),
            _select, _monitor, _once, new ToolStripSeparator(),
            _display, _overlay, _clickThrough, _target, new ToolStripSeparator(),
            new ToolStripMenuItem("Cài đặt…", null, (_, _) => SettingsClicked?.Invoke()),
            new ToolStripMenuItem("Mở thư mục log", null, (_, _) => OpenLogsClicked?.Invoke()),
            new ToolStripMenuItem("Thoát", null, (_, _) => ExitClicked?.Invoke()),
        ]);

        _icon = new NotifyIcon
        {
            Icon = _iconImage,
            Text = "scTrans",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => OpenClicked?.Invoke();
    }

    public void Refresh(AppConfig cfg, bool monitoring, bool overlayHidden)
    {
        _select.Text = $"Chọn vùng ({cfg.HotkeySelectRegion})";
        _monitor.Text = (monitoring ? "Tắt theo dõi" : "Bật theo dõi") + $" ({cfg.HotkeyToggleMonitoring})";
        _monitor.Checked = monitoring;
        _once.Text = $"Dịch một lần ({cfg.HotkeyTranslateOnce})";
        _overlay.Text = (overlayHidden ? "Hiện overlay" : "Ẩn overlay") + $" ({cfg.HotkeyToggleOverlay})";
        _clickThrough.Checked = cfg.ClickThrough;
        bool usesOverlay = DisplayModes.UsesOverlay(cfg.DisplayMode);
        _overlay.Enabled = usesOverlay;
        _clickThrough.Enabled = usesOverlay;
        foreach (ToolStripMenuItem item in _display.DropDownItems)
            item.Checked = (string)item.Tag! == cfg.DisplayMode;
        foreach (ToolStripMenuItem item in _target.DropDownItems)
            item.Checked = (string)item.Tag! == cfg.TargetLanguage;
        _icon.Text = monitoring ? $"scTrans — đang theo dõi (→ {cfg.TargetLanguage})" : "scTrans — tạm dừng";
    }

    public void Notify(string title, string text, bool isError = false) =>
        _icon.ShowBalloonTip(4000, title, text, isError ? ToolTipIcon.Warning : ToolTipIcon.Info);

    public Icon IconImage => _iconImage;

    private static Icon CreateIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using var bg = new SolidBrush(Color.FromArgb(0, 120, 215));
            using var path = new GraphicsPath();
            path.AddArc(0, 0, 12, 12, 180, 90);
            path.AddArc(19, 0, 12, 12, 270, 90);
            path.AddArc(19, 19, 12, 12, 0, 90);
            path.AddArc(0, 19, 12, 12, 90, 90);
            path.CloseFigure();
            g.FillPath(bg, path);
            using var font = new Font("Microsoft YaHei", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("文", font, Brushes.White, new RectangleF(0, 1, 32, 32), fmt);
        }
        var hIcon = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(hIcon).Clone();
        Win32.DestroyIcon(hIcon);
        return icon;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _iconImage.Dispose();
    }
}
