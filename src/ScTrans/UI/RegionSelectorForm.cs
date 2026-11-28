using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using ScTrans.Core;
using ScTrans.Native;

namespace ScTrans.UI;

/// <summary>
/// Màn hình chọn vùng kiểu Snipping Tool: phủ toàn bộ màn hình ảo bằng ảnh chụp làm tối,
/// kéo chuột để chọn. Mọi toạ độ là pixel vật lý.
/// </summary>
public sealed class RegionSelectorForm : Form
{
    private readonly Bitmap _screenshot;
    private readonly Rectangle _virtual;
    private Point? _start;
    private Rectangle _selection;
    private Rectangle _sizeLabelRect;
    private readonly Font _font = new("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);

    private const string Hint = "Kéo chuột để chọn vùng cần dịch  •  Esc / chuột phải để huỷ";

    public RegionRect? Result { get; private set; }

    private RegionSelectorForm()
    {
        _virtual = SystemInformation.VirtualScreen;
        _screenshot = ScreenCapture.Capture(new RegionRect(_virtual.X, _virtual.Y, _virtual.Width, _virtual.Height));

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        Cursor = Cursors.Cross;
        Bounds = _virtual;
        Text = "scTrans — chọn vùng";
    }

    /// <summary>Hiện màn hình chọn vùng; trả null nếu người dùng huỷ.</summary>
    public static RegionRect? SelectRegion()
    {
        using var form = new RegionSelectorForm();
        form.ShowDialog();
        return form.Result;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // Đặt lại kích thước bằng pixel vật lý phòng khi Windows co giãn theo DPI.
        Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, _virtual.X, _virtual.Y, _virtual.Width, _virtual.Height, 0);
        Activate();
    }

    protected override void WndProc(ref Message m)
    {
        // Không để WinForms tự đổi kích thước khi form nằm trên nhiều màn hình khác DPI.
        if (m.Msg == Win32.WM_DPICHANGED) { m.Result = IntPtr.Zero; return; }
        base.WndProc(ref m);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { Close(); return; }
        if (e.Button == MouseButtons.Left)
        {
            _start = e.Location;
            _selection = Rectangle.Empty;
            Invalidate(Inflated(HintRect())); // ẩn dòng hướng dẫn khi bắt đầu kéo
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_start is not { } s) return;
        var oldSelection = _selection;
        var oldLabel = _sizeLabelRect;
        _selection = Rectangle.FromLTRB(Math.Min(s.X, e.X), Math.Min(s.Y, e.Y), Math.Max(s.X, e.X), Math.Max(s.Y, e.Y));
        _sizeLabelRect = SizeLabelRect();
        // Vẽ lại đúng phần cũ + mới của khung chọn và nhãn kích thước, không để sót vệt.
        Invalidate(Inflated(Rectangle.Union(oldSelection, _selection)));
        if (!oldLabel.IsEmpty) Invalidate(Inflated(oldLabel));
        Invalidate(Inflated(_sizeLabelRect));
    }

    private static Rectangle Inflated(Rectangle r)
    {
        if (r.IsEmpty) return r;
        r.Inflate(4, 4);
        return r;
    }

    private Rectangle LabelRect(string text, Point at)
    {
        var size = TextRenderer.MeasureText(text, _font);
        return new Rectangle(at.X, at.Y, size.Width + 12, size.Height + 6);
    }

    private Rectangle SizeLabelRect()
    {
        if (_selection.IsEmpty) return Rectangle.Empty;
        var text = SizeText();
        var h = LabelRect(text, Point.Empty).Height;
        return LabelRect(text, new Point(_selection.X, Math.Max(0, _selection.Y - h - 4)));
    }

    private string SizeText() => $"{_selection.Width} × {_selection.Height}";

    /// <summary>Dòng hướng dẫn cố định ở giữa mép trên màn hình chính.</summary>
    private Rectangle HintRect()
    {
        var primary = Screen.PrimaryScreen?.Bounds ?? _virtual;
        var r = LabelRect(Hint, Point.Empty);
        return new Rectangle(primary.X - _virtual.X + (primary.Width - r.Width) / 2, primary.Y - _virtual.Y + 24, r.Width, r.Height);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || _start is null) return;
        _start = null;
        if (_selection.Width >= 10 && _selection.Height >= 10)
        {
            Result = new RegionRect(_selection.X + _virtual.X, _selection.Y + _virtual.Y, _selection.Width, _selection.Height);
            Close();
        }
        else
        {
            _selection = Rectangle.Empty;
            _sizeLabelRect = Rectangle.Empty;
            Invalidate();
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e) { /* vẽ toàn bộ trong OnPaint */ }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImage(_screenshot, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
        using (var dim = new SolidBrush(Color.FromArgb(130, 0, 0, 0)))
        using (var region = new Region(e.ClipRectangle))
        {
            if (!_selection.IsEmpty) region.Exclude(_selection);
            g.FillRegion(dim, region);
        }

        if (!_selection.IsEmpty)
        {
            using var pen = new Pen(Color.FromArgb(255, 0, 170, 255), 2) { Alignment = PenAlignment.Outset };
            g.DrawRectangle(pen, _selection);
            DrawLabel(g, SizeText(), SizeLabelRect());
        }
        else if (_start is null)
        {
            DrawLabel(g, Hint, HintRect());
        }
    }

    private void DrawLabel(Graphics g, string text, Rectangle rect)
    {
        using var bg = new SolidBrush(Color.FromArgb(230, 20, 20, 20));
        g.FillRectangle(bg, rect);
        TextRenderer.DrawText(g, text, _font, rect, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _screenshot.Dispose(); _font.Dispose(); }
        base.Dispose(disposing);
    }
}
