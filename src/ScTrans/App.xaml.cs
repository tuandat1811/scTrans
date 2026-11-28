using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using ScTrans.Core;
using ScTrans.Native;
using ScTrans.Translation;
using ScTrans.UI;

namespace ScTrans;

public partial class App : Application
{
    private Mutex? _singleInstance;
    private AppConfig _config = new();
    private OcrService _ocr = null!;
    private TranslationPipeline _pipeline = null!;
    private OverlayWindow _overlay = null!;
    private RegionBorderWindow _border = null!;
    private TrayIcon _tray = null!;
    private HotkeyManager _hotkeys = null!;
    private MainWindow _main = null!;
    private bool _selecting;
    private SettingsWindow? _settings;

    private AppConfig Config => Volatile.Read(ref _config);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(true, @"Local\scTrans.SingleInstance", out bool isNew);
        if (!isNew)
        {
            MessageBox.Show("scTrans đang chạy rồi (xem icon ở khay hệ thống).", "scTrans");
            Shutdown();
            return;
        }

        Log.DebugEnabled = e.Args.Contains("--debug");
        Log.CleanupOldFiles();
        Log.Info($"Khởi động scTrans {typeof(App).Assembly.GetName().Version}");
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error("Lỗi UI chưa xử lý", args.Exception);
            args.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Lỗi task chưa xử lý", args.Exception);
            args.SetObserved();
        };

        _config = ConfigStore.Load();
        _ocr = new OcrService();
        Log.Info("Bộ OCR có sẵn: " + _ocr.AvailableLanguagesText);

        _overlay = new OverlayWindow();
        _overlay.EnsureHandle();
        _overlay.ApplyConfig(Config);
        _overlay.MovedByUser += OnOverlayMoved;
        _border = new RegionBorderWindow();

        _pipeline = new TranslationPipeline(() => Config, _ocr, TranslatorFactory.Create(Config.TranslatorMode));
        _pipeline.Updated += u => Dispatcher.BeginInvoke(() =>
        {
            _overlay.ShowUpdate(u);
            _main.AddUpdate(u);
        });
        _pipeline.StatusChanged += (msg, err) => Dispatcher.BeginInvoke(() =>
        {
            _overlay.ShowStatus(msg, err);
            _main.SetStatus(msg, err);
        });
        _pipeline.RunningChanged += _ => Dispatcher.BeginInvoke(RefreshTray);

        _main = new MainWindow();
        _main.SelectRegionRequested += SelectRegion;
        _main.ShowRegionRequested += () => { if (Config.Region is { } r) _border.Flash(r, TimeSpan.FromSeconds(1.5)); };
        _main.ToggleMonitoringRequested += ToggleMonitoring;
        _main.TranslateOnceRequested += TranslateOnce;
        _main.ToggleOverlayRequested += ToggleOverlay;
        _main.LanguagesChanged += (src, tgt) => UpdateConfig(c => { c.SourceLanguage = src; c.TargetLanguage = tgt; });
        _main.EngineChanged += mode => UpdateConfig(c => c.TranslatorMode = mode);
        _main.DisplayModeChanged += SetDisplayMode;
        _main.SettingsRequested += OpenSettings;
        _main.OpenLogsRequested += OpenLogs;
        _main.ExitRequested += () => Shutdown();
        _main.HiddenToTray += () => _tray.Notify("scTrans vẫn đang chạy", "Mở lại từ icon 文 ở khay hệ thống. Chọn Thoát để tắt hẳn.");

        _tray = new TrayIcon();
        _tray.OpenClicked += () => _main.ShowAndActivate();
        _tray.SelectRegionClicked += SelectRegion;
        _tray.ToggleMonitoringClicked += ToggleMonitoring;
        _tray.TranslateOnceClicked += TranslateOnce;
        _tray.ToggleOverlayClicked += ToggleOverlay;
        _tray.ToggleClickThroughClicked += () => UpdateConfig(c => c.ClickThrough = !c.ClickThrough);
        _tray.TargetLanguageClicked += code => UpdateConfig(c => c.TargetLanguage = code);
        _tray.DisplayModeClicked += SetDisplayMode;
        _tray.SettingsClicked += OpenSettings;
        _tray.OpenLogsClicked += OpenLogs;
        _tray.ExitClicked += () => Shutdown();

        _hotkeys = new HotkeyManager();
        RegisterHotkeys();

        bool startHidden = Config.StartMinimized || e.Args.Contains("--minimized");
        if (!startHidden) _main.Show();

        if (_ocr.AvailableLanguages.Count == 0)
        {
            const string msg = "Windows chưa cài bộ OCR nào. Hãy cài gói ngôn ngữ (xem Cài đặt).";
            _tray.Notify("scTrans", msg, isError: true);
            _main.SetStatus(msg, true);
        }

        if (Config.Region is null && startHidden)
            _tray.Notify("scTrans", $"Nhấn {Config.HotkeySelectRegion} để chọn vùng màn hình cần dịch.");
        else if (Config.Region is not null && Config.AutoStartMonitoring)
            _pipeline.Start();

        RefreshTray();
    }

    private static void OpenLogs()
    {
        Directory.CreateDirectory(AppPaths.LogDir);
        Process.Start(new ProcessStartInfo("explorer.exe", AppPaths.LogDir) { UseShellExecute = true });
    }

    private void RegisterHotkeys()
    {
        _hotkeys.UnregisterAll();
        var cfg = Config;
        var failed = new List<string>();
        if (!_hotkeys.Register(cfg.HotkeySelectRegion, SelectRegion)) failed.Add(cfg.HotkeySelectRegion);
        if (!_hotkeys.Register(cfg.HotkeyToggleMonitoring, ToggleMonitoring)) failed.Add(cfg.HotkeyToggleMonitoring);
        if (!_hotkeys.Register(cfg.HotkeyTranslateOnce, TranslateOnce)) failed.Add(cfg.HotkeyTranslateOnce);
        if (!_hotkeys.Register(cfg.HotkeyToggleOverlay, ToggleOverlay)) failed.Add(cfg.HotkeyToggleOverlay);
        if (failed.Count > 0)
            _tray.Notify("Phím tắt bị trùng", "Không đăng ký được: " + string.Join(", ", failed) + ". Đổi trong Cài đặt.", isError: true);
    }

    private void SelectRegion()
    {
        if (_selecting) return;
        _selecting = true;
        bool wasRunning = _pipeline.IsRunning;
        bool mainWasVisible = _main.IsVisible;
        _pipeline.Stop();
        // Overlay nằm trên cùng sẽ che màn hình chọn vùng.
        _overlay.ShowUpdate(OverlayUpdate.Empty(Config.TargetLanguage));
        _overlay.ShowStatus(null, false);
        try
        {
            // Ẩn cửa sổ chính để nó không che màn hình cần chọn.
            if (mainWasVisible)
            {
                _main.Hide();
                Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
                Thread.Sleep(150); // chờ hiệu ứng ẩn cửa sổ của Windows
            }
            var region = RegionSelectorForm.SelectRegion();
            if (region is not null)
            {
                Log.Info($"Vùng mới: {region}");
                UpdateConfig(c => c.Region = region);
                _border.Flash(region, TimeSpan.FromSeconds(1.2));
                _pipeline.Start();
            }
            else if (wasRunning)
            {
                _pipeline.Start();
            }
        }
        finally
        {
            _selecting = false;
            if (mainWasVisible) _main.ShowAndActivate();
            RefreshTray();
        }
    }

    private void ToggleMonitoring()
    {
        if (_pipeline.IsRunning)
        {
            _pipeline.Stop();
            // Bản dịch cũ không còn khớp với màn hình (nhất là ở chế độ thay thế, nó sẽ che chữ mới).
            _overlay.ShowUpdate(OverlayUpdate.Empty(Config.TargetLanguage));
            _overlay.ShowStatus("Tạm dừng theo dõi", false);
        }
        else if (Config.Region is null)
        {
            SelectRegion();
        }
        else
        {
            _pipeline.Start();
        }
        RefreshTray();
    }

    private async void TranslateOnce()
    {
        if (Config.Region is null) { SelectRegion(); return; }
        if (_overlay.UserHidden) _overlay.SetUserHidden(false);
        if (Config.DisplayMode == DisplayModes.WindowOnly && !_main.IsVisible) _main.ShowAndActivate();
        await _pipeline.TranslateOnceAsync();
    }

    private void ToggleOverlay()
    {
        _overlay.SetUserHidden(!_overlay.UserHidden);
        RefreshTray();
    }

    private void SetDisplayMode(string mode)
    {
        UpdateConfig(c => c.DisplayMode = mode);
        // Chọn một chế độ overlay nghĩa là muốn thấy overlay.
        if (DisplayModes.UsesOverlay(mode) && _overlay.UserHidden) ToggleOverlay();
    }

    private void OnOverlayMoved(int x, int y) => UpdateConfig(c =>
    {
        c.OverlayX = x;
        c.OverlayY = y;
        c.DisplayMode = DisplayModes.Floating;
    });

    private void OpenSettings()
    {
        if (_settings is not null) { _settings.Activate(); return; }
        _settings = new SettingsWindow(Config, _ocr.AvailableLanguagesText);
        if (_main.IsVisible) _settings.Owner = _main;
        try
        {
            if (_settings.ShowDialog() == true && _settings.Result is { } updated)
                ApplyConfig(updated);
        }
        finally
        {
            _settings = null;
        }
    }

    private void UpdateConfig(Action<AppConfig> change)
    {
        var updated = Config.Clone();
        change(updated);
        ApplyConfig(updated.Normalize());
    }

    private void ApplyConfig(AppConfig updated)
    {
        var old = Config;
        Volatile.Write(ref _config, updated);
        ConfigStore.Save(updated);

        if (old.TranslatorMode != updated.TranslatorMode)
            _pipeline.SetTranslator(TranslatorFactory.Create(updated.TranslatorMode));
        if (old.TargetLanguage != updated.TargetLanguage || old.SourceLanguage != updated.SourceLanguage ||
            old.TranslatorMode != updated.TranslatorMode || old.Region != updated.Region)
            _pipeline.ResetState();
        if (old.HotkeySelectRegion != updated.HotkeySelectRegion || old.HotkeyToggleMonitoring != updated.HotkeyToggleMonitoring ||
            old.HotkeyTranslateOnce != updated.HotkeyTranslateOnce || old.HotkeyToggleOverlay != updated.HotkeyToggleOverlay)
            RegisterHotkeys();

        _overlay.ApplyConfig(updated);
        // Chế độ "chỉ trong cửa sổ" thì cửa sổ chính phải hiện để thấy bản dịch.
        if (updated.DisplayMode == DisplayModes.WindowOnly && old.DisplayMode != DisplayModes.WindowOnly)
            _main.ShowAndActivate();
        RefreshTray();
    }

    private void RefreshTray()
    {
        bool running = _pipeline?.IsRunning == true;
        bool overlayHidden = _overlay?.UserHidden == true;
        _tray?.Refresh(Config, running, overlayHidden);
        _main?.SetState(Config, running, overlayHidden);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Info("Thoát scTrans");
        _main?.CloseForExit();
        _pipeline?.Dispose();
        _hotkeys?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
