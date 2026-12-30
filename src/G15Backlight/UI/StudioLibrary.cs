using G15Backlight.Models;
using static G15Backlight.UI.Ink;

namespace G15Backlight.UI;

internal static class StudioLibrary
{
    public static readonly (LightingEffect Effect, string Name, string Hint, int Tint)[] Items =
    [
        (LightingEffect.Static, "常亮", "持续点亮选定的颜色", 0x85CAFF),
        (LightingEffect.Breathing, "呼吸", "四区同步渐亮、渐暗", 0xBAA2FF),
        (LightingEffect.Chase, "跑马灯", "亮点依次扫过四区", 0x66E7D6),
        (LightingEffect.Wave, "彩虹波", "彩色波浪横穿键盘", 0xFF8FC2),
        (LightingEffect.Spectrum, "光谱循环", "整盘同步渐变换色", 0xE0BA76),
        (LightingEffect.Ripple, "涟漪", "从中间向两侧扩散", 0x81ACFF),
        (LightingEffect.Bounce, "往返扫描", "亮光在两端之间折返", 0xFFAD76),
        (LightingEffect.Comet, "彗星", "亮点拖着渐暗的尾迹", 0x85E4FD),
        (LightingEffect.Alternate, "交替", "奇偶灯区轮流亮起", 0xABD77B),
        (LightingEffect.Heartbeat, "心跳", "一强一弱，两次脉动", 0xFE8095),
        (LightingEffect.Aurora, "极光", "青绿与蓝紫交织流动", 0x67EFC8),
        (LightingEffect.Reactive, "按键唤醒", "停手后自动熄灭", 0xFFD47E)
    ];
    public static string Name(LightingEffect effect) => Items.First(i => i.Effect == effect).Name;
    public static string Hint(LightingEffect effect) => Items.First(i => i.Effect == effect).Hint;

    public static void Card(Graphics g, LightingEffect effect, string name, Color tint, bool selected, bool hover)
    {
        Box(g, selected ? Hex(0x302B4B) : hover ? Hex(0x292D40) : Surface,
            1, 1, 181, 57, 10, selected ? Accent : hover ? Muted : Line, selected ? 1.6f : 1);
        TextAt(g, name, 58, 0, 104, 59, 15, White, true);
        if (selected)
        {
            Dot(g, Accent, 164, 29, 8);
            using var check = new Pen(Page, 1.8f);
            g.DrawLines(check, new Point[] { new(160, 29), new(163, 32), new(168, 26) });
        }

        g.TranslateTransform(29, 29);
        using var pen = new Pen(tint, 2.1f) { StartCap = System.Drawing.Drawing2D.LineCap.Round,
            EndCap = System.Drawing.Drawing2D.LineCap.Round, LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
        switch (effect)
        {
            case LightingEffect.Static:
                g.DrawEllipse(pen, -6, -6, 12, 12);
                for (int i = 0; i < 8; i++) { g.DrawLine(pen, 10, 0, 13, 0); g.RotateTransform(45); }
                break;
            case LightingEffect.Breathing:
                g.DrawEllipse(pen, -6, -6, 12, 12);
                pen.Color = Color.FromArgb(130, tint);
                g.DrawEllipse(pen, -11, -11, 22, 22);
                Dot(g, tint, 0, 0, 2);
                break;
            case LightingEffect.Chase:
                for (int i = -1; i <= 1; i++)
                {
                    pen.Color = Color.FromArgb(170 + 80 * i, tint);
                    g.DrawLines(pen, new Point[] { new(i * 8 - 3, -6), new(i * 8 + 3, 0), new(i * 8 - 3, 6) });
                }
                break;
            case LightingEffect.Wave:
            case LightingEffect.Aurora:
                int[] palette = effect == LightingEffect.Wave ? [0xFF799F, 0xFFC16F, 0x66EDCB, 0x8B90FF] :
                    [0x4BD3FD, 0x67EFC8, 0x68A1FF, 0xB28BFF];
                for (int i = 0; i < 4; i++)
                {
                    var h = effect == LightingEffect.Wave ? new[] { 10, 18, 13, 21 }[i] : 22 - 4 * i;
                    Box(g, Hex(palette[i]), -12 + i * 7, -h / 2f, 4.5f, h, 2);
                }
                break;
            case LightingEffect.Spectrum:
                int[] hues = [0xFF7495, 0xFFB060, 0xFAD962, 0x5EE6BA, 0x5DCAFF, 0xAE8BFF];
                for (int i = 0; i < 6; i++) { pen.Color = Hex(hues[i]); pen.Width = 4; g.DrawArc(pen, -10, -10, 20, 20, 60 * i, 44); }
                break;
            case LightingEffect.Ripple:
                Dot(g, tint, 0, 0, 2.5f);
                foreach (int r in new[] { 7, 12 })
                    foreach (int start in new[] { -55, 125 }) g.DrawArc(pen, -r, -r, r * 2, r * 2, start, 110);
                break;
            case LightingEffect.Bounce:
                for (int i = 0; i < 2; i++)
                {
                    g.DrawLines(pen, new Point[] { new(-10,-4), new(10,-4), new(5,-9) });
                    g.RotateTransform(180);
                }
                break;
            case LightingEffect.Comet:
                for (int i = 0; i < 4; i++) Dot(g, Color.FromArgb(65 + i * 62, tint), i * 7 - 11, 6 - i * 4, 1.4f + i);
                break;
            case LightingEffect.Alternate:
                for (int i = 0; i < 4; i++) Box(g, Color.FromArgb(i % 2 == 0 ? 245 : 75, tint), -12 + i * 7, -8, 4, 16, 2);
                break;
            case LightingEffect.Heartbeat:
                g.DrawLines(pen, new Point[] { new(-13,0), new(-7,0), new(-3,-10), new(2,10), new(6,0), new(13,0) });
                break;
            case LightingEffect.Reactive:
                Box(g, Color.Transparent, -11, -4, 22, 14, 4, tint, 2);
                g.DrawLine(pen,-4,5,4,5);
                for (int i = -1; i <= 1; i++) g.DrawLine(pen, i * 5, -8, i * 8, -12);
                break;
        }
    }
}
