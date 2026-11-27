using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ScTrans.Core;
using ScTrans.Native;
using Screen = System.Windows.Forms.Screen;

namespace ScTrans.UI;

/// <summary>
/// Cửa sổ hiển thị bản dịch. Ba kiểu bố trí (theo <see cref="AppConfig.DisplayMode"/>):
/// thay thế (đè đúng lên vùng chọn), bên dưới vùng chọn, hoặc tự do. Ở chế độ "chỉ trong cửa sổ" thì luôn ẩn.
/// </summary>
public partial class OverlayWindow : Window
{
    private const double MinFontSize = 8;

    private IntPtr _hwnd;
    private AppConfig _config = new();
    private bool _hasContent;
    private bool _skipped;
    private bool _userHidden;
    private string? _status;
    private bool _statusIsError;
    private string? _label;
    private bool _positioning;

    /// <summary>Người dùng kéo overlay đến vị trí mới (pixel vật lý).</summary>
    public event Action<int, int>? MovedByUser;

    public OverlayWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => OnSizeChanged();
        MouseLeftButtonDown += OnMouseLeftButtonDown;
    }

    public bool UserHidden => _userHidden;

    private bool IsReplace => _config.DisplayMode == DisplayModes.ReplaceRegion && _config.Region is not null;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        Win32.AddExStyle(_hwnd, Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE, true);
        Win32.ExcludeFromCapture(_hwnd); // scTrans vẫn đọc được chữ gốc nằm dưới overlay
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

        if (IsReplace)
        {
            SizeToContent = SizeToContent.Manual;
            Root.Background = ParseBrush(config.ReplaceBackground, new SolidColorBrush(Color.FromArgb(0xF2, 0x14, 0x14, 0x14)));
            Root.CornerRadius = new CornerRadius(3);
            Root.Padding = new Thickness(6, 3, 6, 3);
            ContentPanel.VerticalAlignment = VerticalAlignment.Center;
            TranslatedText.TextAlignment = TextAlignment.Center;
            StatusText.TextAlignment = TextAlignment.Center;
        }
        else
        {
            SizeToContent = SizeToContent.Height;
            Root.Background = ParseBrush(config.OverlayBackground, new SolidColorBrush(Color.FromArgb(0xC8, 0x10, 0x10, 0x10)));
            Root.CornerRadius = new CornerRadius(6);
            Root.Padding = new Thickness(12, 8, 12, 8);
            ContentPanel.VerticalAlignment = VerticalAlignment.Top;
            TranslatedText.TextAlignment = TextAlignment.Left;
            StatusText.TextAlignment = TextAlignment.Left;
        }

        Cursor = config.ClickThrough ? null : Cursors.SizeAll;
        ApplyClickThrough();
        RenderContent();
        UpdateVisibility();
        Reposition();
    }

    public void ShowUpdate(OverlayUpdate update)
    {
        _hasContent = !update.IsEmpty;
        _skipped = update.SkippedSameLanguage;
        TranslatedText.Text = update.Translated;
        OriginalText.Text = update.Original;
        _label = update.IsEmpty ? null
            : update.SkippedSameLanguage
                ? $"{update.SourceLanguage ?? "?"} (không cần dịch)"
                : $"{update.SourceLanguage ?? "?"} → {update.TargetLanguage}" + (update.Engine is null ? "" : $" · {update.Engine}");
        RenderContent();
        UpdateVisibility();
        if (Log.DebugEnabled && ShouldShow()) DumpSnapshot();
    }

    /// <summary>
    /// Chế độ --debug: lưu ảnh overlay vào thư mục log. Overlay không xuất hiện trong ảnh chụp màn hình
    /// (cố ý, để không bị OCR lại), nên đây là cách duy nhất để xem nó trông thế nào khi gỡ lỗi.
    /// </summary>
    private void DumpSnapshot()
    {
        Dispatcher.BeginInvoke(() =>
        {
            try
            {
                if (ActualWidth < 1 || ActualHeight < 1) return;
                var dpi = VisualTreeHelper.GetDpi(this);
                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
                    (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY),
                    dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
                rtb.Render(Root);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                Directory.CreateDirectory(AppPaths.LogDir);
                using var fs = File.Create(Path.Combine(AppPaths.LogDir, "overlay-last.png"));
                encoder.Save(fs);
            }
            catch (Exception ex)
            {
                Log.Debug("Không lưu được ảnh overlay: " + ex.Message);
            }
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>Thông báo trạng thái/lỗi; null để xoá.</summary>
    public void ShowStatus(string? message, bool isError)
    {
        _status = message;
        _statusIsError = isError;
        RenderContent();
        UpdateVisibility();
    }

    public void SetUserHidden(bool hidden)
    {
        _userHidden = hidden;
        UpdateVisibility();
    }

    private void RenderContent()
    {
        TranslatedText.Visibility = _hasContent ? Visibility.Visible : Visibility.Collapsed;
        OriginalText.Visibility = _hasContent && !IsReplace && _config.ShowOriginal && !_skipped
            ? Visibility.Visible : Visibility.Collapsed;

        // Chế độ thay thế: chỉ báo lỗi (nhãn ngôn ngữ chiếm chỗ của bản dịch).
        if (_status is not null && (!IsReplace || _statusIsError)) SetStatusLine(_status, _statusIsError);
        else if (!IsReplace && _hasContent && _config.ShowLanguageLabel && _label is not null) SetStatusLine(_label, false);
        else StatusText.Visibility = Visibility.Collapsed;

        if (IsReplace) FitTextToRegion();
        else TranslatedText.FontSize = _config.OverlayFontSize;
    }

    private void SetStatusLine(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.Foreground = isError ? new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x80)) : new SolidColorBrush(Color.FromRgb(0xAA, 0xAA, 0xAA));
        StatusText.Visibility = Visibility.Visible;
    }

    private bool ShouldShow()
    {
        if (_userHidden || !DisplayModes.UsesOverlay(_config.DisplayMode)) return false;
        // Thay thế: chỉ che vùng khi có bản dịch thật; text đã ở ngôn ngữ đích thì để nguyên màn hình gốc.
        if (IsReplace) return _hasContent && !_skipped;
        return _hasContent || _status is not null;
    }

    private void UpdateVisibility()
    {
        bool show = ShouldShow();
        if (show && !IsVisible) { Show(); Reposition(); }
        else if (!show && IsVisible) Hide();
    }

    private void ApplyClickThrough()
    {
        if (_hwnd != IntPtr.Zero) Win32.AddExStyle(_hwnd, Win32.WS_EX_TRANSPARENT, _config.ClickThrough);
    }

    private void OnSizeChanged()
    {
        if (_positioning) return;
        if (IsReplace) FitTextToRegion();
        else Reposition();
    }

    /// <summary>Đặt overlay theo chế độ hiển thị (mọi toạ độ là pixel vật lý).</summary>
    public void Reposition()
    {
        if (_hwnd == IntPtr.Zero || _positioning) return;
        _positioning = true;
        try
        {
            var region = _config.Region;
            if (IsReplace && region is not null) PlaceOverRegion(region);
            else if (_config.DisplayMode == DisplayModes.Floating || region is null) PlaceFloating(region);
            else PlaceBelowRegion(region);
        }
        finally
        {
            _positioning = false;
        }
        if (IsReplace) FitTextToRegion();
    }

    private void PlaceOverRegion(RegionRect r)
    {
        const uint flags = Win32.SWP_NOACTIVATE;
        // Gọi hai lần: lần đầu có thể làm WPF đổi DPI (sang màn hình khác) và tự co giãn cửa sổ.
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, flags);
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, flags);
    }

    private void PlaceFloating(RegionRect? region)
    {
        int widthPx = Math.Max(_config.OverlayMinWidth, region?.Width ?? 0);
        SetWidthPx(widthPx);
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, _config.OverlayX, _config.OverlayY, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
    }

    private void PlaceBelowRegion(RegionRect region)
    {
        var screen = Screen.FromRectangle(new System.Drawing.Rectangle(region.X, region.Y, region.Width, region.Height));
        var work = screen.WorkingArea;
        int width = Math.Min(Math.Max(region.Width, _config.OverlayMinWidth), work.Width);
        int x = Math.Clamp(region.X + (region.Width - width) / 2, work.Left, work.Right - width);

        // Đưa cửa sổ về đúng màn hình trước để WPF nhận DPI của màn hình đó.
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, x, region.Bottom + 4, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        SetWidthPx(width);
        UpdateLayout();

        Win32.GetWindowRect(_hwnd, out var rect);
        int heightPx = rect.Bottom - rect.Top;
        int y = region.Bottom + 4;
        if (y + heightPx > work.Bottom) y = Math.Max(work.Top, region.Y - heightPx - 4);
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, x, y, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
    }

    private void SetWidthPx(int widthPx)
    {
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double dip = widthPx / (scale <= 0 ? 1 : scale);
        if (Math.Abs(Width - dip) > 0.5) Width = dip;
    }

    /// <summary>Chế độ thay thế: chọn cỡ chữ lớn nhất (≤ cỡ chữ cấu hình) để bản dịch vừa khung vùng chọn.</summary>
    private void FitTextToRegion()
    {
        if (!_hasContent || ActualWidth <= 0 || ActualHeight <= 0) return;
        var pad = Root.Padding;
        double availW = ActualWidth - pad.Left - pad.Right - 2;
        double availH = ActualHeight - pad.Top - pad.Bottom;
        if (StatusText.Visibility == Visibility.Visible)
        {
            StatusText.Measure(new Size(availW, double.PositiveInfinity));
            availH -= StatusText.DesiredSize.Height + StatusText.Margin.Top;
        }
        if (availW <= 0 || availH <= 0) return;

        var typeface = new Typeface(TranslatedText.FontFamily, TranslatedText.FontStyle, TranslatedText.FontWeight, TranslatedText.FontStretch);
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        string text = TranslatedText.Text;

        TranslatedText.FontSize = TextFit.LargestFitting(_config.OverlayFontSize, MinFontSize, size =>
        {
            var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                typeface, size, Brushes.White, pixelsPerDip)
            {
                MaxTextWidth = availW,
                TextAlignment = TextAlignment.Center,
            };
            return ft.Height <= availH && ft.WidthIncludingTrailingWhitespace <= availW + 0.5;
        });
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
