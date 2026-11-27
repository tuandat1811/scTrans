using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ScTrans.Core;
using ScTrans.Native;

namespace ScTrans.UI;

/// <summary>Viền màu quanh vùng theo dõi, hiện chớp nhoáng sau khi chọn. Click xuyên qua, không bị chụp.</summary>
public sealed class RegionBorderWindow : Window
{
    private readonly DispatcherTimer _timer = new();
    private IntPtr _hwnd;

    public RegionBorderWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Content = new System.Windows.Controls.Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x00, 0xAA, 0xFF)),
            BorderThickness = new Thickness(2),
        };
        _timer.Tick += (_, _) => { _timer.Stop(); Hide(); };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        Win32.AddExStyle(_hwnd, Win32.WS_EX_TRANSPARENT | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE, true);
        Win32.ExcludeFromCapture(_hwnd);
    }

    public void Flash(RegionRect region, TimeSpan duration)
    {
        Show();
        const int pad = 3; // viền nằm ngoài vùng để không lọt vào ảnh chụp
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, region.X - pad, region.Y - pad,
            region.Width + pad * 2, region.Height + pad * 2, Win32.SWP_NOACTIVATE);
        _timer.Interval = duration;
        _timer.Stop();
        _timer.Start();
    }
}
