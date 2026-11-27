using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ScTrans.Core;

namespace ScTrans.UI;

public sealed record HistoryItem(DateTime Time, string Original, string Translated, string? Source, string Target, string? Engine)
{
    public string Meta =>
        $"{Time:HH:mm:ss}  ·  {Source ?? "?"} → {Target}" + (Engine is null ? "" : $"  ·  {Engine}");
}

/// <summary>Cửa sổ điều khiển chính. Mọi hành động được chuyển lên App qua sự kiện.</summary>
public partial class MainWindow : Window
{
    private const int MaxHistory = 200;
    private readonly ObservableCollection<HistoryItem> _history = new();
    private bool _updating;
    private bool _allowClose;
    private bool _hideNoticeShown;

    public event Action? SelectRegionRequested;
    public event Action? ShowRegionRequested;
    public event Action? ToggleMonitoringRequested;
    public event Action? TranslateOnceRequested;
    public event Action? ToggleOverlayRequested;
    public event Action<string, string>? LanguagesChanged;
    public event Action<string>? EngineChanged;
    public event Action<string>? DisplayModeChanged;
    public event Action? SettingsRequested;
    public event Action? OpenLogsRequested;
    public event Action? ExitRequested;
    /// <summary>Lần đầu cửa sổ được ẩn xuống khay.</summary>
    public event Action? HiddenToTray;

    public MainWindow()
    {
        InitializeComponent();
        SourceLang.ItemsSource = new[] { new LanguageInfo(LanguageCodes.Auto, "Tự động phát hiện") }
            .Concat(LanguageCodes.Supported).ToList();
        TargetLang.ItemsSource = LanguageCodes.Supported;
        Engine.ItemsSource = EngineOptions;
        DisplayMode.ItemsSource = DisplayModes.Labels;
        HistoryList.ItemsSource = _history;
        _history.CollectionChanged += (_, _) => UpdateHistoryHeader();
        UpdateHistoryHeader();
    }

    public static IReadOnlyDictionary<string, string> EngineOptions { get; } = new Dictionary<string, string>
    {
        [TranslatorModes.GoogleThenMyMemory] = "Google → MyMemory dự phòng",
        [TranslatorModes.GoogleOnly] = "Chỉ Google Dịch",
        [TranslatorModes.MyMemoryOnly] = "Chỉ MyMemory",
    };

    /// <summary>Đồng bộ giao diện với cấu hình và trạng thái hiện tại.</summary>
    public void SetState(AppConfig cfg, bool monitoring, bool overlayHidden)
    {
        _updating = true;
        try
        {
            SourceLang.SelectedValue = cfg.SourceLanguage;
            TargetLang.SelectedValue = cfg.TargetLanguage;
            Engine.SelectedValue = cfg.TranslatorMode;
            DisplayMode.SelectedValue = cfg.DisplayMode;
        }
        finally
        {
            _updating = false;
        }

        if (cfg.Region is { } r)
        {
            RegionText.Text = $"{r.Width} × {r.Height} px";
            RegionDetail.Text = $"Vị trí ({r.X}, {r.Y}) trên màn hình";
            SelectRegionButton.Content = "Chọn lại";
            ShowRegionButton.IsEnabled = true;
        }
        else
        {
            RegionText.Text = "Chưa chọn vùng";
            RegionDetail.Text = "Chọn phần màn hình có phụ đề hoặc hộp thoại";
            SelectRegionButton.Content = "Chọn vùng";
            ShowRegionButton.IsEnabled = false;
        }

        ToggleButton.Content = IconLabel(monitoring ? "" : "", monitoring ? "Dừng theo dõi" : "Bắt đầu theo dõi");
        StatusPillText.Text = monitoring ? "Đang theo dõi" : "Tạm dừng";
        var fg = (Brush)FindResource(monitoring ? "SuccessBrush" : "MutedBrush");
        StatusPillText.Foreground = fg;
        StatusDot.Fill = fg;
        StatusPill.Background = (Brush)FindResource(monitoring ? "SuccessBgBrush" : "IdleBgBrush");

        OverlayButton.Content = overlayHidden ? "Hiện overlay" : "Ẩn overlay";
        OverlayButton.IsEnabled = DisplayModes.UsesOverlay(cfg.DisplayMode);
        HotkeyHint.Text = $"{cfg.HotkeySelectRegion} chọn vùng  ·  {cfg.HotkeyToggleMonitoring} bật/tắt  ·  " +
                          $"{cfg.HotkeyTranslateOnce} dịch ngay  ·  {cfg.HotkeyToggleOverlay} ẩn overlay";
    }

    public void AddUpdate(OverlayUpdate update)
    {
        if (update.IsEmpty) return;

        LatestTranslated.Text = update.Translated;
        LatestTranslated.Foreground = (Brush)FindResource("TextBrush");
        bool showOriginal = !update.SkippedSameLanguage && update.Original != update.Translated;
        LatestOriginal.Text = update.Original;
        LatestOriginal.Visibility = showOriginal ? Visibility.Visible : Visibility.Collapsed;
        LatestMeta.Text = update.SkippedSameLanguage
            ? $"{update.SourceLanguage ?? "?"} · không cần dịch"
            : $"{update.SourceLanguage ?? "?"} → {update.TargetLanguage}" + (update.Engine is null ? "" : $" · {update.Engine}");

        if (_history.Count > 0 && _history[0].Original == update.Original && _history[0].Target == update.TargetLanguage)
            return;
        _history.Insert(0, new HistoryItem(DateTime.Now, update.Original, update.Translated,
            update.SourceLanguage, update.TargetLanguage, update.Engine));
        while (_history.Count > MaxHistory) _history.RemoveAt(_history.Count - 1);
    }

    public void SetStatus(string? message, bool isError)
    {
        if (message is null)
        {
            StatusLine.Visibility = Visibility.Collapsed;
            return;
        }
        StatusLine.Text = message;
        StatusLine.Foreground = (Brush)FindResource(isError ? "ErrorBrush" : "MutedBrush");
        StatusLine.Visibility = Visibility.Visible;
    }

    public void ShowAndActivate()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>Cho phép đóng thật (khi thoát app).</summary>
    public void CloseForExit()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            // Đóng cửa sổ chỉ ẩn xuống khay; app vẫn tiếp tục dịch.
            e.Cancel = true;
            Hide();
            if (!_hideNoticeShown)
            {
                _hideNoticeShown = true;
                HiddenToTray?.Invoke();
            }
        }
        base.OnClosing(e);
    }

    /// <summary>Nội dung nút gồm icon (font Segoe MDL2 Assets có sẵn trong Windows 10/11) và chữ.</summary>
    private static StackPanel IconLabel(string glyph, string text)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(new TextBlock
        {
            Text = glyph,
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 1, 8, 0),
        });
        panel.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return panel;
    }

    private void UpdateHistoryHeader()
    {
        HistoryTitle.Text = _history.Count == 0 ? "LỊCH SỬ" : $"LỊCH SỬ ({_history.Count})";
        HistoryEmpty.Visibility = _history.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSelectRegion(object sender, RoutedEventArgs e) => SelectRegionRequested?.Invoke();
    private void OnShowRegion(object sender, RoutedEventArgs e) => ShowRegionRequested?.Invoke();
    private void OnToggleMonitoring(object sender, RoutedEventArgs e) => ToggleMonitoringRequested?.Invoke();
    private void OnTranslateOnce(object sender, RoutedEventArgs e) => TranslateOnceRequested?.Invoke();
    private void OnToggleOverlay(object sender, RoutedEventArgs e) => ToggleOverlayRequested?.Invoke();
    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();
    private void OnOpenLogs(object sender, RoutedEventArgs e) => OpenLogsRequested?.Invoke();
    private void OnExit(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();
    private void OnClearHistory(object sender, RoutedEventArgs e) => _history.Clear();

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || SourceLang.SelectedValue is not string src || TargetLang.SelectedValue is not string tgt) return;
        LanguagesChanged?.Invoke(src, tgt);
    }

    private void OnEngineChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || Engine.SelectedValue is not string mode) return;
        EngineChanged?.Invoke(mode);
    }

    private void OnDisplayModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || DisplayMode.SelectedValue is not string mode) return;
        DisplayModeChanged?.Invoke(mode);
    }

    private void OnCopyTranslation(object sender, RoutedEventArgs e) => CopySelected(h => h.Translated);
    private void OnCopyOriginal(object sender, RoutedEventArgs e) => CopySelected(h => h.Original);

    private void CopySelected(Func<HistoryItem, string> pick)
    {
        if (HistoryList.SelectedItem is not HistoryItem item) return;
        try { Clipboard.SetText(pick(item)); }
        catch (System.Runtime.InteropServices.COMException) { /* clipboard đang bị app khác giữ */ }
    }
}
