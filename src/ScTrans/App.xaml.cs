using System.Diagnostics;
using System.Windows;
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
        _pipeline.Updated += u => Dispatcher.BeginInvoke(() => _overlay.ShowUpdate(u));
        _pipeline.StatusChanged += (msg, err) => Dispatcher.BeginInvoke(() => _overlay.ShowStatus(msg, err));
        _pipeline.RunningChanged += _ => Dispatcher.BeginInvoke(RefreshTray);

        _tray = new TrayIcon();
        _tray.SelectRegionClicked += SelectRegion;
        _tray.ToggleMonitoringClicked += ToggleMonitoring;
        _tray.TranslateOnceClicked += TranslateOnce;
        _tray.ToggleOverlayClicked += ToggleOverlay;
        _tray.ToggleClickThroughClicked += () => UpdateConfig(c => c.ClickThrough = !c.ClickThrough);
        _tray.TargetLanguageClicked += code => UpdateConfig(c => c.TargetLanguage = code);
        _tray.SettingsClicked += OpenSettings;
        _tray.OpenLogsClicked += () =>
        {
            Directory.CreateDirectory(AppPaths.LogDir);
            Process.Start(new ProcessStartInfo("explorer.exe", AppPaths.LogDir) { UseShellExecute = true });
        };
        _tray.ExitClicked += () => Shutdown();

        _hotkeys = new HotkeyManager();
        RegisterHotkeys();

        if (_ocr.AvailableLanguages.Count == 0)
            _tray.Notify("scTrans", "Windows chưa cài bộ OCR nào. Hãy cài gói ngôn ngữ (xem Cài đặt).", isError: true);

        if (Config.Region is null)
            _tray.Notify("scTrans", $"Nhấn {Config.HotkeySelectRegion} để chọn vùng màn hình cần dịch.");
        else if (Config.AutoStartMonitoring)
            _pipeline.Start();

        RefreshTray();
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
        _pipeline.Stop();
        try
        {
            var region = RegionSelectorForm.SelectRegion();
            if (region is not null)
            {
                Log.Info($"Vùng mới: {region}");
                UpdateConfig(c => c.Region = region);
                _overlay.ShowUpdate(OverlayUpdate.Empty(Config.TargetLanguage));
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
            RefreshTray();
        }
    }

    private void ToggleMonitoring()
    {
        if (_pipeline.IsRunning)
        {
            _pipeline.Stop();
            _overlay.ShowStatus("⏸ Tạm dừng theo dõi", false);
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
        await _pipeline.TranslateOnceAsync();
    }

    private void ToggleOverlay()
    {
        _overlay.SetUserHidden(!_overlay.UserHidden);
        RefreshTray();
    }

    private void OnOverlayMoved(int x, int y) => UpdateConfig(c =>
    {
        c.OverlayX = x;
        c.OverlayY = y;
        c.OverlayPosition = OverlayPositions.Floating;
    });

    private void OpenSettings()
    {
        if (_settings is not null) { _settings.Activate(); return; }
        _settings = new SettingsWindow(Config, _ocr.AvailableLanguagesText) { Icon = null };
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
        RefreshTray();
    }

    private void RefreshTray() => _tray?.Refresh(Config, _pipeline?.IsRunning == true, _overlay?.UserHidden == true);

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Info("Thoát scTrans");
        _pipeline?.Dispose();
        _hotkeys?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
