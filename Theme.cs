using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace RoMulti;

/// <summary>Natro-Macro style light theme (Windows 10 look, Arial 12px, accent gradients).</summary>
internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(240, 240, 240);
    public static readonly Color White = Color.White;
    public static readonly Color Text = Color.Black;
    public static readonly Color TextDisabled = Color.FromArgb(150, 150, 150);
    public static readonly Color Border = Color.FromArgb(170, 170, 170);
    public static readonly Color BorderDark = Color.FromArgb(120, 120, 120);
    public static readonly Color Group = Color.FromArgb(210, 210, 210);
    public static readonly Color Link = Color.FromArgb(0, 102, 204);
    public static readonly Color BtnTop = Color.White;
    public static readonly Color BtnBot = Color.FromArgb(234, 234, 234);
    public static readonly Color BtnBorder = Color.FromArgb(172, 172, 172);
    public static readonly Color CloseHover = Color.FromArgb(232, 17, 35);
    public static readonly Color TabOff = Color.FromArgb(228, 228, 228);
    public static readonly Color TabBorder = Color.FromArgb(180, 180, 180);
    public static readonly Color PanelBorder = Color.FromArgb(190, 190, 190);
    public static readonly Color WindowBorder = Color.FromArgb(110, 110, 110);
    public static readonly Color Green = Color.FromArgb(30, 140, 50);
    public static readonly Color Orange = Color.FromArgb(215, 120, 0);
    public static readonly Color Red = Color.FromArgb(200, 30, 30);

    public static readonly (string Name, Color Top, Color Bot)[] Themes =
    {
        ("MacLion3", Color.FromArgb(160, 208, 250), Color.FromArgb(40, 115, 215)),
        ("Allure",   Color.FromArgb(250, 190, 220), Color.FromArgb(205, 60, 140)),
        ("BlueGray", Color.FromArgb(195, 208, 222), Color.FromArgb(90, 110, 135)),
        ("Concaved", Color.FromArgb(200, 235, 200), Color.FromArgb(60, 150, 70)),
        ("Default",  Color.FromArgb(230, 230, 230), Color.FromArgb(150, 150, 150)),
        ("Ember",    Color.FromArgb(255, 205, 150), Color.FromArgb(220, 100, 30)),
        ("Midnight", Color.FromArgb(150, 150, 205), Color.FromArgb(45, 45, 110)),
    };

    public static string ThemeName { get; private set; } = "MacLion3";
    public static Color AccentTop { get; private set; } = Themes[0].Top;
    public static Color AccentBot { get; private set; } = Themes[0].Bot;
    public static event Action Changed;

    public static void Set(string name)
    {
        var t = Themes.FirstOrDefault(x => x.Name == name);
        if (t.Name == null) return;
        ThemeName = t.Name; AccentTop = t.Top; AccentBot = t.Bot;
        Changed?.Invoke();
    }

    public static Color AccentGradTop => Lerp(AccentTop, White, 0.25f);
    public static Color AccentGradBot => Lerp(AccentBot, AccentTop, 0.3f);
    public static Color AccentBorder => Lerp(AccentBot, Color.Black, 0.1f);
    public static Color AccentLight => Lerp(AccentTop, White, 0.45f);

    public static Color Lerp(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    // ---------- Fonts ----------
    public static readonly Font Font = new("Arial", 9f, FontStyle.Regular, GraphicsUnit.Point);
    private static readonly Dictionary<(float, FontStyle), Font> FontCache = new();

    public static Font Styled(Font baseFont, FontStyle style, float scale = 1f)
    {
        var key = (baseFont.Size * scale, style);
        if (!FontCache.TryGetValue(key, out var f))
            FontCache[key] = f = new Font(baseFont.FontFamily, baseFont.Size * scale, style, baseFont.Unit);
        return f;
    }

    public static Font Bold(Font f) => Styled(f, FontStyle.Bold);

    // ---------- Drawing ----------
    public static void Prepare(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.PixelOffsetMode = PixelOffsetMode.Half;
    }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        if (rad <= 0) { p.AddRectangle(r); return p; }
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>Gradient fill + 1px border, like the Lua button/stroke combo.</summary>
    public static void Box(Graphics g, Rectangle r, Color top, Color bot, Color border, float radius)
    {
        if (r.Width <= 1 || r.Height <= 1) return;
        var rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
        using var path = Round(rf, radius);
        using (var br = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), top, bot, 90f))
            g.FillPath(br, path);
        using var pen = new Pen(border);
        g.DrawPath(pen, path);
    }

    public static void AccentBox(Graphics g, Rectangle r, float radius) =>
        Box(g, r, AccentGradTop, AccentGradBot, AccentBorder, radius);

    public static void Arrows(Graphics g, Rectangle r, Color color)
    {
        float cx = r.X + r.Width / 2f, h = r.Height;
        float aw = Math.Max(3f, r.Width * 0.28f), ah = Math.Max(2f, h * 0.14f);
        using var b = new SolidBrush(color);
        float y1 = r.Y + h * 0.22f, y2 = r.Y + h * 0.62f;
        g.FillPolygon(b, new[] { new PointF(cx - aw, y1 + ah), new PointF(cx + aw, y1 + ah), new PointF(cx, y1) });
        g.FillPolygon(b, new[] { new PointF(cx - aw, y2), new PointF(cx + aw, y2), new PointF(cx, y2 + ah) });
    }

    public static void CheckBox(Graphics g, Rectangle box, bool on, bool disabled)
    {
        if (on) AccentBox(g, box, 2);
        else Box(g, box, White, Color.FromArgb(236, 236, 236), disabled ? Border : BtnBorder, 2);
        if (!on) return;
        using var pen = new Pen(White, Math.Max(1.6f, box.Width / 6.5f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float x = box.X, y = box.Y, w = box.Width, h = box.Height;
        g.DrawLines(pen, new[] { new PointF(x + w * 0.24f, y + h * 0.52f), new PointF(x + w * 0.43f, y + h * 0.72f), new PointF(x + w * 0.77f, y + h * 0.3f) });
    }

    public static void InfoCircle(Graphics g, Rectangle r, string glyph = "i", Color? top = null, Color? bot = null)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(r);
        using (var br = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2),
                   top ?? Color.FromArgb(90, 160, 240), bot ?? Color.FromArgb(20, 90, 190), 90f))
            g.FillPath(br, path);
        using var f = new Font("Segoe UI", r.Height * 0.42f, FontStyle.Bold, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, glyph, f, r, White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    /// <summary>App logo: accent rounded square with two overlapping windows.</summary>
    public static Bitmap Logo(int size, Color? top = null, Color? bot = null)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        Prepare(g);
        float pad = size * 0.04f, rad = size * 0.22f;
        var rect = new RectangleF(pad, pad, size - pad * 2, size - pad * 2);
        using (var path = Round(rect, rad))
        using (var br = new LinearGradientBrush(rect, top ?? Color.FromArgb(120, 185, 250), bot ?? Color.FromArgb(30, 100, 210), 90f))
            g.FillPath(br, path);
        float u = size / 16f;
        var back = new RectangleF(u * 3.2f, u * 3.4f, u * 7.4f, u * 6f);
        var front = new RectangleF(u * 5.6f, u * 6.4f, u * 7.4f, u * 6f);
        using var pen = new Pen(White, Math.Max(1f, u * 1.1f));
        using (var p1 = Round(back, u)) g.DrawPath(pen, p1);
        using (var p2 = Round(front, u))
        using (var fill = new SolidBrush(Color.FromArgb(255, 255, 255)))
        {
            g.FillPath(fill, p2);
        }
        using (var bar = new SolidBrush(bot ?? Color.FromArgb(30, 100, 210)))
            g.FillRectangle(bar, front.X + u * 0.8f, front.Y + u * 0.9f, front.Width - u * 1.6f, u * 1.2f);
        return bmp;
    }

    // ---------- Menus ----------
    public static ContextMenuStrip Menu()
    {
        var m = new ContextMenuStrip { Font = Font, Renderer = new ToolStripProfessionalRenderer(new MenuColors()), ShowImageMargin = false };
        return m;
    }

    private sealed class MenuColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => AccentLight;
        public override Color MenuItemBorder => AccentBorder;
        public override Color MenuBorder => BorderDark;
        public override Color ToolStripDropDownBackground => White;
        public override Color ImageMarginGradientBegin => White;
        public override Color ImageMarginGradientMiddle => White;
        public override Color ImageMarginGradientEnd => White;
        public override Color SeparatorDark => Group;
        public override Color SeparatorLight => White;
        public override Color MenuItemSelectedGradientBegin => AccentLight;
        public override Color MenuItemSelectedGradientEnd => AccentLight;
        public override Color MenuItemPressedGradientBegin => AccentLight;
        public override Color MenuItemPressedGradientEnd => AccentLight;
    }
}
