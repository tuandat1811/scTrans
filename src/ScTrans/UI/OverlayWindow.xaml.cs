using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ScTrans.Core;
using ScTrans.Native;
using Screen = System.Windows.Forms.Screen;

namespace ScTrans.UI;

public partial class OverlayWindow : Window
{
    private IntPtr _hwnd;
    private AppConfig _config = new();
    private bool _hasContent;
    private bool _userHidden;
    private string? _status;

    /// <summary>Người dùng kéo overlay đến vị trí mới (pixel vật lý).</summary>
    public event Action<int, int>? MovedByUser;

    public OverlayWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Reposition();
        MouseLeftButtonDown += OnMouseLeftButtonDown;
    }

    public bool UserHidden => _userHidden;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        Win32.AddExStyle(_hwnd, Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE, true);
        Win32.ExcludeFromCapture(_hwnd);
        ApplyClickThrough();
    }

    /// <summary>Tạo HWND sớm (chưa hiện) để có thể định vị bằng pixel vật lý.</summary>
    public void EnsureHandle() => new WindowInteropHelper(this).EnsureHandle();

    public void ApplyConfig(AppConfig config)
    {
        _config = config;
        var family = new FontFamily(config.OverlayFontFamily);
        TranslatedText.FontFamily = family;
        TranslatedText.FontSize = config.OverlayFontSize;
        OriginalText.FontFamily = family;
        OriginalText.FontSize = Math.Max(10, config.OverlayFontSize * 0.7);
        TranslatedText.Foreground = ParseBrush(config.OverlayTextColor, Brushes.White);
        Root.Background = ParseBrush(config.OverlayBackground, new SolidColorBrush(Color.FromArgb(0xC8, 0x10, 0x10, 0x10)));
        if (!config.ShowOriginal) OriginalText.Visibility = Visibility.Collapsed;
        Cursor = config.ClickThrough ? null : Cursors.SizeAll;
        ApplyClickThrough();
        Reposition();
    }

    public void ShowUpdate(OverlayUpdate update)
    {
        if (update.IsEmpty)
        {
            _hasContent = false;
            TranslatedText.Text = "";
            OriginalText.Text = "";
        }
        else
        {
            _hasContent = true;
            TranslatedText.Text = update.Translated;
            OriginalText.Text = update.Original;
            OriginalText.Visibility = _config.ShowOriginal && !update.SkippedSameLanguage ? Visibility.Visible : Visibility.Collapsed;
            _label = update.SkippedSameLanguage
                ? $"{update.SourceLanguage ?? "?"} (không cần dịch)"
                : $"{update.SourceLanguage ?? "?"} → {update.TargetLanguage}" + (update.Engine is null ? "" : $" · {update.Engine}");
        }
        RenderStatusLine();
        UpdateVisibility();
    }

    /// <summary>Thông báo trạng thái/lỗi; null để xoá.</summary>
    public void ShowStatus(string? message, bool isError)
    {
        _status = message;
        _statusIsError = isError;
        RenderStatusLine();
        UpdateVisibility();
    }

    private string? _label;
    private bool _statusIsError;

    private void RenderStatusLine()
    {
        if (_status is not null) SetStatusLine(_status, _statusIsError);
        else if (_hasContent && _config.ShowLanguageLabel && _label is not null) SetStatusLine(_label, false);
        else StatusText.Visibility = Visibility.Collapsed;
    }

    public void SetUserHidden(bool hidden)
    {
        _userHidden = hidden;
        UpdateVisibility();
    }

    private void SetStatusLine(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.Foreground = isError ? new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x80)) : new SolidColorBrush(Color.FromRgb(0xAA, 0xAA, 0xAA));
        StatusText.Visibility = Visibility.Visible;
    }

    private void UpdateVisibility()
    {
        bool shouldShow = !_userHidden && (_hasContent || _status is not null);
        if (!_hasContent) TranslatedText.Visibility = Visibility.Collapsed;
        else TranslatedText.Visibility = Visibility.Visible;

        if (shouldShow && !IsVisible) { Show(); Reposition(); }
        else if (!shouldShow && IsVisible) Hide();
    }

    private void ApplyClickThrough()
    {
        if (_hwnd != IntPtr.Zero) Win32.AddExStyle(_hwnd, Win32.WS_EX_TRANSPARENT, _config.ClickThrough);
    }

    /// <summary>Đặt overlay ngay dưới vùng theo dõi (hoặc trên nếu hết chỗ), hoặc ở vị trí tự do.</summary>
    public void Reposition()
    {
        if (_hwnd == IntPtr.Zero) return;
        var region = _config.Region;
        double dpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;

        if (_config.OverlayPosition == OverlayPositions.Floating || region is null)
        {
            int widthPx = Math.Max(_config.OverlayMinWidth, region?.Width ?? 0);
            SetWidthPx(widthPx, dpiScale);
            Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, _config.OverlayX, _config.OverlayY, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            return;
        }

        var screen = Screen.FromRectangle(new System.Drawing.Rectangle(region.X, region.Y, region.Width, region.Height));
        var work = screen.WorkingArea;
        int width = Math.Min(Math.Max(region.Width, _config.OverlayMinWidth), work.Width);
        int x = Math.Clamp(region.X + (region.Width - width) / 2, work.Left, work.Right - width);

        // Đưa cửa sổ về đúng màn hình trước để WPF nhận DPI của màn hình đó.
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, x, region.Bottom + 4, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        dpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        SetWidthPx(width, dpiScale);

        Win32.GetWindowRect(_hwnd, out var rect);
        int heightPx = rect.Bottom - rect.Top;
        int y = region.Bottom + 4;
        if (y + heightPx > work.Bottom) y = Math.Max(work.Top, region.Y - heightPx - 4);
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, x, y, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
    }

    private void SetWidthPx(int widthPx, double dpiScale)
    {
        double dip = widthPx / (dpiScale <= 0 ? 1 : dpiScale);
        if (Math.Abs(Width - dip) > 0.5) Width = dip;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_config.ClickThrough) return;
        try { DragMove(); } catch (InvalidOperationException) { return; }
        Win32.GetWindowRect(_hwnd, out var rect);
        MovedByUser?.Invoke(rect.Left, rect.Top);
    }

    private static Brush ParseBrush(string? value, Brush fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(value) && ColorConverter.ConvertFromString(value) is Color c)
                return new SolidColorBrush(c);
        }
        catch (FormatException) { }
        return fallback;
    }
}
