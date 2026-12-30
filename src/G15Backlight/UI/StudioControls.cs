using System.Drawing.Drawing2D;
using System.Drawing.Text;
using G15Backlight.Models;

namespace G15Backlight.UI;

internal static class Ink
{
    public static readonly Color Page = Hex(0x0E1017), Surface = Hex(0x191C27), Raised = Hex(0x242837),
        Line = Hex(0x303546), Muted = Hex(0xA0A9BF), White = Hex(0xF3F5FF), Accent = Hex(0xB2A0FF),
        Mint = Hex(0x63E5BD), Error = Hex(0xFF908D);

    internal static Color Hex(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));
    internal static Color ColorOf(RgbColor value) => Color.FromArgb(value.Red, value.Green, value.Blue);

    public static void Prepare(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    public static void Box(Graphics g, Color fill, float x, float y, float w, float h, float radius,
        Color? edge = null, float thickness = 1)
    {
        if (w <= 0 || h <= 0) return;
        var d = Math.Min(2 * radius, Math.Min(w, h));
        using var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (edge.HasValue)
        {
            using var pen = new Pen(edge.Value, thickness);
            g.DrawPath(pen, path);
        }
    }

    public static void Dot(Graphics g, Color c, float x, float y, float r)
    {
        using var brush = new SolidBrush(c);
        g.FillEllipse(brush, x - r, y - r, 2 * r, 2 * r);
    }

    public static void TextAt(Graphics g, string text, float x, float y, float w, float h, float size,
        Color color, bool bold = false, StringAlignment align = StringAlignment.Near, string face = "Microsoft YaHei UI")
    {
        using var font = new Font(face, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var format = new StringFormat { Alignment = align, LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(text, font, brush, new RectangleF(x, y, w, h), format);
    }
}

internal sealed class StudioButton : Button
{
    public Action<Graphics, bool>? Draw { get; init; }
    public float Zoom { get; set; } = 1;
    private bool _hover;

    public StudioButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Ink.Page;
        UseVisualStyleBackColor = false;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        Ink.Prepare(g);
        g.ScaleTransform(Zoom, Zoom);
        var state = g.Save();
        Draw?.Invoke(g, Enabled && _hover);
        g.Restore(state);
        if (Focused && ShowFocusCues)
            Ink.Box(g, Color.Transparent, 1, 1, Width / Zoom - 2, Height / Zoom - 2, 7, Ink.White);
        if (!Enabled)
        {
            using var brush = new SolidBrush(Color.FromArgb(135, BackColor));
            g.FillRectangle(brush, 0, 0, Width / Zoom, Height / Zoom);
        }
    }
}

internal sealed class StudioSlider : Control
{
    public int Minimum { get; set; }
    public int Maximum { get; set; } = 100;
    public float Zoom { get; set; } = 1;
    public int Value { get; set; }
    public event Action<int>? Changed;

    public StudioSlider()
    {
        SetStyle(ControlStyles.Selectable | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.Slider;
        BackColor = Ink.Surface;
        Cursor = Cursors.Hand;
    }

    protected override bool IsInputKey(Keys key) =>
        key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(key);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var value = e.KeyCode switch
        {
            Keys.Home => Minimum, Keys.End => Maximum,
            Keys.Left or Keys.Down => Value - 1, Keys.Right or Keys.Up => Value + 1, _ => Value
        };
        Set(value);
    }

    private void Set(int value)
    {
        value = Math.Clamp(value, Minimum, Maximum);
        if (value != Value) Changed?.Invoke(value);
    }

    private void MoveTo(int x) => Set(Minimum + (int)Math.Round(
        (x / Zoom - 8) / (Width / Zoom - 16) * (Maximum - Minimum)));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) { Focus(); Capture = true; MoveTo(e.X); }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Capture && e.Button == MouseButtons.Left) MoveTo(e.X);
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Ink.Prepare(g);
        g.ScaleTransform(Zoom, Zoom);
        var span = Width / Zoom - 16;
        var x = span * (Value - Minimum) / (Maximum - Minimum);
        var accent = Enabled ? Ink.Accent : Ink.Line;
        Ink.Box(g, Ink.Line, 8, 10, span, 5, 2.5f);
        Ink.Box(g, accent, 8, 10, x, 5, 2.5f);
        if (Maximum == 5)
            for (int i = 0; i < 5; i++) Ink.Dot(g, i < Value && Enabled ? Ink.Accent : Ink.Muted,
                8 + span * i / 4, 12.5f, 3);
        Ink.Dot(g, accent, x + 8, 12.5f, Focused ? 9 : 7);
        Ink.Dot(g, Enabled ? Ink.White : Ink.Muted, x + 8, 12.5f, 4);
    }
}
