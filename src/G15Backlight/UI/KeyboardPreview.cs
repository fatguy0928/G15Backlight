using System.Drawing.Drawing2D;
using G15Backlight.Models;
using static G15Backlight.UI.Ink;

namespace G15Backlight.UI;

internal sealed class KeyboardPreview : Control
{
    private readonly System.Windows.Forms.Timer _animation = new() { Interval = 50 };
    private BacklightSettings _settings = new();
    private LightPattern _pattern = new(new());
    private long _origin = Environment.TickCount64;
    private bool _audition;
    public float Zoom { get; set; } = 1;
    public Func<bool>? IsLit { get; set; }
    public event Action<int>? ZoneClicked;

    public KeyboardPreview()
    {
        DoubleBuffered = true;
        BackColor = Page;
        Cursor = Cursors.Hand;
        AccessibleName = "灯效模拟预览，点击键盘区域选择颜色";
        _animation.Tick += (_, _) => Invalidate();
    }

    public void ShowEffect(BacklightSettings value, bool audition = false)
    {
        _audition = audition;
        if (_settings.Effect != value.Effect || value.EffectSpeed != _settings.EffectSpeed || _settings.IsEnabled != value.IsEnabled)
            _origin = Environment.TickCount64;
        _settings = value;
        _pattern = new(value);
        Cursor = LightPattern.UsesPalette(value.Effect) ? Cursors.Default : Cursors.Hand;
        SetAnimation();
        Invalidate();
    }

    public void SetAnimation() => _animation.Enabled = Visible && FindForm()?.WindowState != FormWindowState.Minimized &&
        _settings.IsEnabled && _settings.Effect != LightingEffect.Static;

    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); SetAnimation(); }
    protected override void Dispose(bool disposing)
    {
        if (disposing) _animation.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        var x = e.X / Zoom - 234;
        if (x >= 0 && x <= 682 && e.Button == MouseButtons.Left && !LightPattern.UsesPalette(_settings.Effect))
            ZoneClicked?.Invoke(ZoneFor(x));
    }

    private static int ZoneFor(float x) => x < 180 ? 0 : x < 360 ? 1 : x < 540 ? 2 : 3;

    private static readonly string[][] Rows =
    [
        ["Esc","F1","F2","F3","F4","F5","F6","F7","F8","F9","F10","F11","F12","Ins","Del"],
        ["`","1","2","3","4","5","6","7","8","9","0","-","=","←"],
        ["Tab","Q","W","E","R","T","Y","U","I","O","P","[","]","\\"],
        ["Caps","A","S","D","F","G","H","J","K","L",";","'","Enter"],
        ["Shift","Z","X","C","V","B","N","M",",",".","/","Shift","↑"],
        ["Ctrl","Fn","Win","Alt","","Alt","Ctrl","←","↓","→"]
    ];
    private static readonly string[][] Num =
    [
        ["Home","End","PgUp","PgDn"], ["Num","/","×","−"], ["7","8","9","+"],
        ["4","5","6"], ["1","2","3","↵"], ["0","."]
    ];

    private static float Units(int row, int index) => (row, index) switch
    {
        (1, 13) => 2, (2, 0 or 13) => 1.5f, (3, 0) => 1.75f, (3, 12) => 2.25f,
        (4, 0) => 2.25f, (4, 11) => 1.75f,
        (5, 0 or 3 or 5 or 6) => 1.25f, (5, 4) => 5, _ => 1
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Prepare(g);
        g.ScaleTransform(Zoom, Zoom);
        var ms = Environment.TickCount64 - _origin;
        var effect = _settings.Effect;
        var reactive = effect == LightingEffect.Reactive;
        var lit = _settings.IsEnabled && _settings.BrightnessPercent > 0 &&
            (!reactive || (_audition ? ms % 3000 < 1500 : IsLit?.Invoke() == true));
        var colors = new Color[4];
        for (int i = 0; i < colors.Length; i++)
        {
            var sample = LightPattern.Scale(_pattern.Sample(i, _audition ? ms * Math.Max(1, _pattern.Duration / 650) : ms),
                lit ? _settings.BrightnessPercent : 0);
            colors[i] = ColorOf(sample);
        }
        Box(g, Hex(0x171927), 1, 1, 938, 192, 17, Line);
        TextAt(g, _audition ? "●   试览 · 点击应用" : "●   动态预览", 24, 23, 196, 22, 12, Accent, true);
        TextAt(g, StudioLibrary.Name(effect), 22, 51, 202, 45, 27, White, true);
        var hint = !_settings.IsEnabled ? "背光已关闭" :
            reactive && !_audition ? (lit ? "检测到键盘活动" : "按任意键点亮整盘") : StudioLibrary.Hint(effect);
        TextAt(g, hint, 24, 99, 202, 23, 13, Muted);
        for (int i = 0; i < 4; i++)
            Box(g, colors[i], 26 + i * 40, 146, 35, 6, 3, Color.FromArgb(35, White));

        g.TranslateTransform(234, 18);
        Box(g, Hex(0x0C0F17), -8, -6, 696, 166, 11, Hex(0x393F52));
        for (int zone = 0; zone < 4; zone++)
        {
            var x = zone * 180;
            var width = zone == 3 ? 140 : 180;
            using var glow = new LinearGradientBrush(new Rectangle(x, -3, width, 160),
                Color.FromArgb(18, colors[zone]), Color.FromArgb(50, colors[zone]), 90f);
            g.FillRectangle(glow, x, -2, width, 156);
        }
        using var keyFont = new Font("Segoe UI", 9.4f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var keyFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        for (int row = 0; row < 6; row++)
        {
            float x = 0;
            for (int col = 0; col < Rows[row].Length; col++)
            {
                var span = Units(row, col) * 35.6f;
                Key(Rows[row][col], x, row * 26, span, 26);
                x += span;
            }
            x = 540;
            for (int col = 0; col < Num[row].Length; col++)
            {
                var span = row == 5 && col == 0 ? 71 : 35.5f;
                Key(Num[row][col], x, row * 26, span, col == 3 && row is 2 or 4 ? 52 : 26);
                x += span;
            }
        }

        void Key(string legend, float x, float y, float width, float height)
        {
            var c = colors[ZoneFor(x + width / 2)];
            var intensity = Math.Max(c.R, Math.Max(c.G, c.B));
            var edge = Color.FromArgb(50 + c.R * 3 / 4, 55 + c.G * 3 / 4, 73 + c.B * 2 / 3);
            var face = Color.FromArgb(24 + c.R / 6, 27 + c.G / 6, 39 + c.B / 6);
            Box(g, face, x + 1, y + 1, width - 4, height - 4, 4, edge, 1.1f);
            if (legend.Length == 0)
            {
                Box(g, edge, x + width * .22f, y + 14, width * .56f, 2, 1);
                return;
            }
            using var keyBrush = new SolidBrush(intensity < 15 ? Hex(0x707890) :
                Color.FromArgb(125 + c.R / 2, 125 + c.G / 2, 125 + c.B / 2));
            g.DrawString(legend, keyFont, keyBrush, new RectangleF(x, y, width - 2, height - 2), keyFormat);
        }
    }
}
