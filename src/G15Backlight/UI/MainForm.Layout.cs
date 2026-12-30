using G15Backlight.Models;
using static G15Backlight.UI.Ink;

namespace G15Backlight.UI;

public sealed partial class MainForm
{
    private readonly KeyboardPreview _preview = new();
    private readonly StudioSlider _brightness = new() { AccessibleName = "灯光亮度" };
    private readonly StudioSlider _speed = new() { Minimum = 1, Maximum = 5, AccessibleName = "灯效速度" };
    private readonly List<(Control Control, Rectangle Bounds)> _positions = [];
    private readonly List<Control> _editor = [];
    private readonly List<StudioButton> _swatches = [];
    private readonly ToolTip _tips = new() { InitialDelay = 350 };
    private StudioButton _applyButton = null!, _saveStartupButton = null!, _reverse = null!,
        _uniform = null!, _split = null!, _power = null!, _startupButton = null!;
    private BacklightSettings _draft = new();
    private bool _autoStart, _connected, _problem;
    private string _notice = "正在连接键盘…", _hotkeyStatus = "Fn + F5";
    private float _zoom = 1;
    private Point _origin;
    private static readonly string[] ZoneNames = ["左侧", "中左", "中右", "右侧"];
    private static readonly string[] Speeds = ["很慢", "慢", "标准", "快", "很快"];

    private void InitializeComponent()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        BackColor = Page;
        ForeColor = White;
        StartPosition = FormStartPosition.CenterScreen;
        Text = "G15 键盘背光";
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        var scale = Math.Min(DeviceDpi / 96f, Math.Min((area.Width - 36) / 992f, (area.Height - 64) / 712f));
        MinimumSize = new Size(Math.Min(area.Width, 785), Math.Min(area.Height, 594));
        ClientSize = new Size((int)(992 * scale), (int)(712 * scale));
        ResizeRedraw = true;

        Place(_preview, 26, 76, 940, 194);
        _preview.IsLit = () => _reactive.IsLit;
        _preview.ZoneClicked += i => ChooseColor(i);
        _power = ActionButton("背光开关", 843, 20, 123, 38, (g, hover) =>
        {
            var on = _draft.IsEnabled;
            Box(g, hover ? Raised : Surface, 0, 0, 123, 38, 19);
            TextAt(g, on ? "已开启" : "已关闭", 14, 0, 61, 38, 13, White, true);
            Box(g, on ? Mint : Muted, 74, 9, 38, 20, 10);
            Dot(g, Page, on ? 102 : 84, 19, 7);
        }, async () => await ApplyFromUiAsync(true));

        for (int i = 0; i < StudioLibrary.Items.Length; i++)
        {
            var item = StudioLibrary.Items[i];
            var card = ActionButton(item.Name, 26 + i % 3 * 194, 329 + i / 3 * 70, 183, 59,
                (g, hover) => StudioLibrary.Card(g, item.Effect, item.Name, Hex(item.Tint),
                    _draft.Effect == item.Effect, hover),
                async () =>
                {
                    Edit(_draft with { Effect = item.Effect, IsEnabled = true,
                        BrightnessPercent = _draft.BrightnessPercent == 0 ? 30 : _draft.BrightnessPercent });
                    await ApplyFromUiAsync(false);
                });
            card.MouseEnter += (_, _) =>
            {
                if (card.Enabled && _pendingOperationCount == 0 && item.Effect != _draft.Effect)
                    _preview.ShowEffect(_draft with { Effect = item.Effect, IsEnabled = true,
                        BrightnessPercent = _draft.BrightnessPercent == 0 ? 30 : _draft.BrightnessPercent }, audition: true);
            };
            card.MouseLeave += (_, _) => { if (!_preview.IsDisposed) _preview.ShowEffect(_draft); };
            card.AccessibleDescription = item.Hint + "。点击即应用并保存到本机。";
        }

        _uniform = Segment("统一", 792, 297, 72, () => _draft.Mode == LightingMode.Uniform,
            () => Edit(_draft with { Mode = LightingMode.Uniform }));
        _split = Segment("四区", 868, 297, 76, () => _draft.Mode == LightingMode.PerZone,
            () => Edit(_draft with { Mode = LightingMode.PerZone }));
        for (var i = 0; i < 4; i++)
        {
            int zone = i;
            var button = ActionButton(ZoneNames[i] + "颜色", 641 + i * 77, 340, 72, 50, (g, hover) =>
            {
                bool uniform = _draft.Mode == LightingMode.Uniform;
                var c = uniform ? _draft.UniformColor : _draft.ZoneColors[zone];
                var width = uniform ? 303 : 72;
                Box(g, Raised, 1, 1, width - 2, 48, 8, hover ? Accent : Line);
                Box(g, ColorOf(c), 7, 7, width - 14, 17, 5);
                TextAt(g, uniform ? c.ToHex() + "    ·    点击换色" : ZoneNames[zone],
                    0, 24, width, 24, 12, White, false, StringAlignment.Center);
            }, () => ChooseColor(_draft.Mode == LightingMode.Uniform ? -1 : zone), Surface);
            _swatches.Add(button);
        }

        Place(_brightness, 641, 426, 303, 25);
        _brightness.Changed += value => Edit(_draft with { BrightnessPercent = value });
        Place(_speed, 641, 485, 303, 25);
        _speed.Changed += value => Edit(_draft with { EffectSpeed = value });
        _reverse = ActionButton("切换灯效方向", 641, 528, 303, 49, (g, hover) =>
        {
            string direction = _draft.Effect == LightingEffect.Spectrum
                ? (_draft.ReverseDirection ? "反向循环" : "正向循环")
                : (_draft.ReverseDirection ? "←    从右向左" : "从左向右    →");
            Box(g, hover ? Hex(0x34394D) : Raised, 1, 1, 301, 47, 9, Line);
            TextAt(g, "播放方向", 13, 0, 96, 49, 13, Muted);
            TextAt(g, direction, 105, 0, 181, 49, 14, White, true, StringAlignment.Far);
        }, () => Edit(_draft with { ReverseDirection = !_draft.ReverseDirection }), Surface);

        _startupButton = ActionButton("登录自启", 26, 617, 137, 34, (g, hover) =>
        {
            Box(g, _autoStart ? Accent : Raised, 2, 8, 17, 17, 5, hover ? White : Accent);
            if (_autoStart)
            {
                using var pen = new Pen(Page, 2);
                g.DrawLines(pen, new Point[] { new(5,16), new(9,20), new(16,12) });
            }
            TextAt(g, "登录自启", 26, 0, 110, 34, 14, White);
        }, ToggleStartup);
        _saveStartupButton = ActionButton("保存为开机灯效", 614, 625, 158, 48, (g, hover) =>
        {
            Box(g, hover ? Raised : Surface, 1, 1, 156, 46, 10, Line);
            TextAt(g, "保存为开机灯效…", 0, 0, 158, 48, 14, White, false, StringAlignment.Center);
        }, async () => await SaveStartupAsync());
        _applyButton = ActionButton("应用更改", 784, 625, 182, 48, (g, hover) =>
        {
            Box(g, hover ? Hex(0xC7BAFF) : Accent, 0, 0, 182, 48, 10);
            TextAt(g, _pendingOperationCount > 0 ? "正在同步…" : "应用更改", 0, 0, 182, 48,
                16, Page, true, StringAlignment.Center);
        }, async () => await ApplyFromUiAsync(false));
        AcceptButton = _applyButton;
        ResumeLayout();
        Arrange();
    }

    private StudioButton Segment(string name, int x, int y, int width, Func<bool> selected, Action click) =>
        ActionButton(name, x, y, width, 30, (g, hover) =>
        {
            Box(g, selected() ? Hex(0x41385E) : hover ? Raised : Surface, 0, 0, width, 30, 7);
            TextAt(g, name, 0, 0, width, 30, 13, selected() ? Accent : Muted, true, StringAlignment.Center);
        }, click, Surface);

    private StudioButton ActionButton(string name, int x, int y, int w, int h,
        Action<Graphics, bool> draw, Action click, Color? background = null)
    {
        var button = new StudioButton { AccessibleName = name, Text = name, Draw = draw, BackColor = background ?? Page };
        button.Click += (_, _) => click();
        Place(button, x, y, w, h);
        return button;
    }

    private void Place(Control control, int x, int y, int w, int h)
    {
        _positions.Add((control, new Rectangle(x, y, w, h)));
        _editor.Add(control);
        Controls.Add(control);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_positions is { Count: > 0 } && WindowState != FormWindowState.Minimized) Arrange();
        if (_preview is { IsDisposed: false }) _preview.SetAnimation();
    }

    private void Arrange()
    {
        _zoom = Math.Clamp(Math.Min(ClientSize.Width / 992f, ClientSize.Height / 712f), .65f, 2.5f);
        _origin = new Point((int)((ClientSize.Width - 992 * _zoom) / 2), (int)((ClientSize.Height - 712 * _zoom) / 2));
        SuspendLayout();
        foreach (var (control, bounds) in _positions)
        {
            var w = bounds.Width;
            if (_swatches.Count > 0 && control == _swatches[0] && _draft.Mode == LightingMode.Uniform) w = 303;
            if (control is StudioButton button) button.Zoom = _zoom;
            if (control is StudioSlider slider) slider.Zoom = _zoom;
            control.SetBounds(_origin.X + (int)Math.Round(bounds.X * _zoom), _origin.Y + (int)Math.Round(bounds.Y * _zoom),
                (int)Math.Round(w * _zoom), (int)Math.Round(bounds.Height * _zoom));
        }
        _preview.Zoom = _zoom;
        ResumeLayout();
        Invalidate(true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Prepare(g);
        g.TranslateTransform(_origin.X, _origin.Y);
        g.ScaleTransform(_zoom, _zoom);
        Box(g, Hex(0x28253F), 26, 18, 47, 42, 12);
        TextAt(g, "G15", 26, 18, 47, 42, 18, Accent, true, StringAlignment.Center, "Segoe UI");
        TextAt(g, "键盘灯光", 85, 13, 155, 50, 23, White, true);
        TextAt(g, "DELL  G15  5511", 205, 17, 195, 47, 13, Muted, true, StringAlignment.Near, "Segoe UI");
        Dot(g, _connected ? Mint : Muted, 731, 39, 4);
        TextAt(g, _connected ? "设备已连接" : "等待连接", 740, 20, 98, 38, 13, Muted);
        TextAt(g, "灯效预设", 25, 281, 123, 40, 18, White, true);
        TextAt(g, "悬停预览   ·   点击应用", 315, 281, 283, 40, 13, Muted, false, StringAlignment.Far);

        Box(g, Surface, 619, 285, 347, 313, 14, Line);
        TextAt(g, "灯光调节", 638, 295, 153, 34, 17, White, true);
        if (LightPattern.UsesPalette(_draft.Effect))
        {
            var pattern = new LightPattern(_draft);
            for (int i = 0; i < 4; i++)
                Box(g, ColorOf(pattern.Zones[0][i]), 641 + i * 77, 345, 72, 17, 5);
            TextAt(g, "预设配色   ·   随灯效自动变换", 639, 364, 304, 26, 12, Muted);
        }
        bool reactive = _draft.Effect == LightingEffect.Reactive;
        bool still = _draft.Effect == LightingEffect.Static;
        TextAt(g, "亮度", 639, 400, 150, 25, 14, White);
        TextAt(g, $"{_draft.BrightnessPercent}%", 779, 400, 166, 25, 14, Accent, true, StringAlignment.Far);
        TextAt(g, reactive ? "停手后熄灭" : "速度", 639, 458, 159, 25, 14, still ? Muted : White);
        var speed = reactive ? $"{LightPattern.HoldSeconds(_draft.EffectSpeed)} 秒" :
            still ? "常亮" : Speeds[_draft.EffectSpeed - 1];
        TextAt(g, speed, 800, 458, 145, 25, 14, still ? Muted : Accent, true, StringAlignment.Far);

        if (!LightPattern.CanReverse(_draft.Effect))
        {
            var note = reactive ? "任意按键点亮整盘，需托盘常驻" :
                _draft.Mode == LightingMode.Uniform ? "点击键盘预览即可切换为分区调色" : "点击键盘或色块，单独修改该区颜色";
            TextAt(g, note, 640, 526, 310, 50, 13, Muted);
        }

        using var pen = new Pen(Line);
        g.DrawLine(pen, 26, 609, 966, 609);
        TextAt(g, _hotkeyStatus, 168, 616, 440, 35, 13, Muted);
        TextAt(g, _notice, 25, 650, 570, 37, 13, _problem ? Error : Mint);
    }
}
