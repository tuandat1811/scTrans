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
        if (e.Button == MouseButtons.Left) { _start = e.Location; _selection = Rectangle.Empty; }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_start is not { } s) { Invalidate(new Rectangle(e.X - 200, e.Y - 60, 400, 120)); return; }
        var old = _selection;
        _selection = Rectangle.FromLTRB(Math.Min(s.X, e.X), Math.Min(s.Y, e.Y), Math.Max(s.X, e.X), Math.Max(s.Y, e.Y));
        var dirty = Rectangle.Union(old, _selection);
        dirty.Inflate(160, 40);
        Invalidate(dirty);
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
            var label = $"{_selection.Width} × {_selection.Height}";
            DrawLabel(g, label, new Point(_selection.X, Math.Max(0, _selection.Y - 26)));
        }
        else if (_start is null)
        {
            var cursor = PointToClient(Cursor.Position);
            DrawLabel(g, "Kéo chuột để chọn vùng cần dịch  •  Esc / chuột phải để huỷ", new Point(cursor.X + 16, cursor.Y + 16));
        }
    }

    private static void DrawLabel(Graphics g, string text, Point at)
    {
        using var font = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
        var size = g.MeasureString(text, font);
        var rect = new RectangleF(at.X, at.Y, size.Width + 10, size.Height + 4);
        using var bg = new SolidBrush(Color.FromArgb(220, 20, 20, 20));
        g.FillRectangle(bg, rect);
        g.DrawString(text, font, Brushes.White, rect.X + 5, rect.Y + 2);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _screenshot.Dispose();
        base.Dispose(disposing);
    }
}
