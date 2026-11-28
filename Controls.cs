using System.ComponentModel;
using System.Runtime.InteropServices;

namespace RoMulti;

/// <summary>Base for custom-painted controls: double buffered, DPI helper, repaints on theme change.</summary>
internal abstract class GControl : Control
{
    protected GControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Theme.Changed += OnThemeChanged;
    }

    protected int S(float v) => (int)Math.Round(v * DeviceDpi / 96f);
    private void OnThemeChanged() { if (!IsDisposed) Invalidate(); }

    protected override void Dispose(bool disposing)
    {
        Theme.Changed -= OnThemeChanged;
        base.Dispose(disposing);
    }

    protected static void Txt(Graphics g, string text, Font f, Rectangle r, Color c, TextFormatFlags extra = 0) =>
        TextRenderer.DrawText(g, text, f, r, c, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | extra);
}

/// <summary>Label (normal / bold / link) that scales with the inherited font.</summary>
internal sealed class GLabel : GControl
{
    private bool _bold, _link;
    private float _scale = 1f;
    private Color? _color;
    public bool Bold { get => _bold; set { _bold = value; Fit(); } }
    public bool Link { get => _link; set { _link = value; Cursor = value ? Cursors.Hand : Cursors.Default; Fit(); } }
    public float FontScale { get => _scale; set { _scale = value; Fit(); } }
    public Color? Color { get => _color; set { _color = value; Invalidate(); } }
    public bool AutoFit { get; set; } = true;
    public TextFormatFlags Align { get; set; } = TextFormatFlags.Left;
    public bool Wrap { get; set; }

    public GLabel() { TabStop = false; }

    private Font DrawFont => Theme.Styled(Font, (_bold ? FontStyle.Bold : 0) | (_link ? FontStyle.Underline : 0), _scale);

    private void Fit()
    {
        if (AutoFit && !Wrap)
        {
            var sz = TextRenderer.MeasureText(Text ?? "", DrawFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            Size = new Size(sz.Width + 2, Math.Max(sz.Height + 2, S(14)));
        }
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Fit(); }
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { base.ScaleControl(factor, specified); Fit(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var c = _color ?? (Enabled ? (_link ? Theme.Link : Theme.Text) : Theme.TextDisabled);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | Align |
                    (Wrap ? TextFormatFlags.WordBreak : TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, Text, DrawFont, ClientRectangle, c, flags);
    }
}

/// <summary>White→light-gray gradient button with blue hover/press, as in the Lua GUI.</summary>
internal sealed class GButton : GControl
{
    private bool _hover, _down;
    public bool Bold { get; set; }
    public bool Accent { get; set; }   // primary action: accent gradient, white text
    public bool Danger { get; set; }   // close button: red hover

    public GButton() { Cursor = Cursors.Hand; Size = new Size(110, 22); }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Prepare(g);
        var r = ClientRectangle;
        Color fg = Enabled ? Theme.Text : Theme.TextDisabled;
        if (!Enabled) Theme.Box(g, r, Color.FromArgb(248, 248, 248), Color.FromArgb(238, 238, 238), Theme.Group, S(3));
        else if (Danger && _hover) { Theme.Box(g, r, Color.FromArgb(240, 70, 80), Theme.CloseHover, Color.FromArgb(180, 10, 25), S(3)); fg = Theme.White; }
        else if (Accent)
        {
            var top = Theme.AccentGradTop; var bot = Theme.AccentGradBot;
            if (_down) (top, bot) = (bot, Theme.AccentBot);
            else if (_hover) top = Theme.Lerp(top, Theme.White, 0.25f);
            Theme.Box(g, r, top, bot, Theme.AccentBorder, S(3));
            fg = Theme.White;
        }
        else if (_down) Theme.Box(g, r, Color.FromArgb(214, 230, 248), Color.FromArgb(196, 218, 244), Color.FromArgb(100, 150, 210), S(3));
        else if (_hover) Theme.Box(g, r, Theme.White, Color.FromArgb(232, 241, 252), Color.FromArgb(120, 165, 220), S(3));
        else Theme.Box(g, r, Theme.BtnTop, Theme.BtnBot, Theme.BtnBorder, S(3));

        var f = Bold || Accent ? Theme.Bold(Font) : Font;
        Txt(g, Text, f, r, fg, TextFormatFlags.HorizontalCenter);
    }
}

/// <summary>Accent-gradient checkbox with tick.</summary>
internal sealed class GCheck : GControl
{
    private bool _checked;
    public event EventHandler CheckedChanged;
    public bool Checked
    {
        get => _checked;
        set { if (_checked == value) return; _checked = value; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); }
    }

    public GCheck() { Cursor = Cursors.Hand; }

    private void Fit()
    {
        var sz = TextRenderer.MeasureText(Text ?? "", Font, Size.Empty, TextFormatFlags.NoPadding);
        Size = new Size(S(17) + sz.Width + 2, Math.Max(S(16), sz.Height + 2));
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Fit(); }
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { base.ScaleControl(factor, specified); Fit(); }
    protected override void OnClick(EventArgs e) { if (Enabled) Checked = !Checked; base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Prepare(g);
        int b = S(13);
        Theme.CheckBox(g, new Rectangle(0, (Height - b) / 2, b, b), _checked, !Enabled);
        Txt(g, Text, Font, new Rectangle(S(17), 0, Width - S(17), Height), Enabled ? Theme.Text : Theme.TextDisabled, TextFormatFlags.NoPadding);
    }
}

/// <summary>Group box with rounded light border and bold uppercase title.</summary>
internal sealed class GGroup : Panel
{
    public string Title { get; set; }

    public GGroup()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
    }

    private int S(float v) => (int)Math.Round(v * DeviceDpi / 96f);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Prepare(g);
        var f = Theme.Styled(Font, FontStyle.Bold, 0.92f);
        int top = S(7);
        using (var path = Theme.Round(new RectangleF(0.5f, top + 0.5f, Width - 1f, Height - top - 1f), S(3)))
        using (var pen = new Pen(Theme.Group))
            g.DrawPath(pen, path);
        var t = " " + (Title ?? "").ToUpper(new System.Globalization.CultureInfo("tr-TR")) + " ";
        var sz = TextRenderer.MeasureText(t, f, Size.Empty, TextFormatFlags.NoPadding);
        var tr = new Rectangle(S(6), 0, sz.Width, S(14));
        using (var bg = new SolidBrush(Theme.Bg)) g.FillRectangle(bg, tr);
        TextRenderer.DrawText(g, t, f, tr, Theme.Text, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
    }
}

/// <summary>Yellow info box with blue "i" circle.</summary>
internal sealed class GInfo : GControl
{
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Prepare(g);
        Theme.Box(g, ClientRectangle, Color.FromArgb(255, 252, 220), Color.FromArgb(255, 250, 210), Color.FromArgb(220, 200, 120), S(3));
        int c = S(20);
        Theme.InfoCircle(g, new Rectangle(S(6), (Height - c) / 2, c, c));
        var f = Theme.Styled(Font, FontStyle.Regular, 0.92f);
        TextRenderer.DrawText(g, Text, f, new Rectangle(S(32), S(3), Width - S(38), Height - S(6)), Theme.Text,
            TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>White text input with 1px gray border (wraps a borderless TextBox).</summary>
internal class GInput : GControl
{
    protected readonly TextBox Box = new() { BorderStyle = BorderStyle.None, BackColor = Theme.White };
    protected virtual int RightReserve => 0;

    public GInput()
    {
        BackColor = Theme.White;
        Controls.Add(Box);
        Box.TextChanged += (_, _) => OnTextChanged(EventArgs.Empty);
        Box.KeyDown += (_, e) => OnKeyDown(e);
        Size = new Size(100, 20);
        Cursor = Cursors.IBeam;
    }

    public override string Text { get => Box.Text; set => Box.Text = value; }
    public string Placeholder { get => Box.PlaceholderText; set => Box.PlaceholderText = value; }
    public bool Multiline { get => Box.Multiline; set { Box.Multiline = value; Box.ScrollBars = value ? ScrollBars.Vertical : ScrollBars.None; PerformLayout(); } }
    public bool Numeric { get; set; }
    public HorizontalAlignment TextAlign { get => Box.TextAlign; set => Box.TextAlign = value; }
    public TextBox Inner => Box;

    protected override void OnClick(EventArgs e) { Box.Focus(); base.OnClick(e); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int pad = S(4);
        if (Box.Multiline) Box.Bounds = new Rectangle(pad, S(3), Width - pad * 2 - RightReserve, Height - S(6));
        else
        {
            int h = Box.PreferredHeight;
            Box.Bounds = new Rectangle(pad, Math.Max(1, (Height - h) / 2 + 1), Width - pad - S(2) - RightReserve, h);
        }
    }

    protected override void OnCreateControl()
    {
        base.OnCreateControl();
        Box.KeyPress += (_, e) => { if (Numeric && !char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var b = new SolidBrush(Enabled ? Theme.White : Theme.Bg)) g.FillRectangle(b, ClientRectangle);
        using var pen = new Pen(Box.Focused ? Theme.AccentBorder : Theme.Border);
        g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Box.GotFocus += (_, _) => Invalidate();
        Box.LostFocus += (_, _) => Invalidate();
    }
}

/// <summary>Numeric box with accent up/down arrows.</summary>
internal sealed class GSpin : GInput
{
    public int Minimum { get; set; }
    public int Maximum { get; set; } = 100;
    public event EventHandler ValueChanged;
    protected override int RightReserve => S(15);

    public GSpin()
    {
        Numeric = true;
        TextAlign = HorizontalAlignment.Center;
        Box.Leave += (_, _) => Value = Value;
        Box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Up) { Value++; e.Handled = true; }
            if (e.KeyCode == Keys.Down) { Value--; e.Handled = true; }
        };
        Box.MouseWheel += (_, e) => Value += Math.Sign(e.Delta);
    }

    public int Value
    {
        get => int.TryParse(Box.Text, out var v) ? Math.Clamp(v, Minimum, Maximum) : Minimum;
        set
        {
            int v = Math.Clamp(value, Minimum, Maximum);
            if (Box.Text != v.ToString()) Box.Text = v.ToString();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private Rectangle ArrowRect => new(Width - S(15), 0, S(15), Height);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (ArrowRect.Contains(e.Location)) Value += e.Y < Height / 2 ? 1 : -1;
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Cursor = ArrowRect.Contains(e.Location) ? Cursors.Hand : Cursors.IBeam;
        base.OnMouseMove(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Prepare(g);
        var r = ArrowRect;
        Theme.AccentBox(g, r, S(2));
        Theme.Arrows(g, r, Theme.White);
    }
}

/// <summary>Dropdown: white gradient box + accent arrow block; opens a styled menu.</summary>
internal sealed class GDropdown : GControl
{
    private string _value;
    public List<string> Items { get; } = new();
    public event EventHandler SelectedChanged;

    public string Value
    {
        get => _value;
        set { if (_value == value) return; _value = value; Invalidate(); SelectedChanged?.Invoke(this, EventArgs.Empty); }
    }

    public GDropdown() { Cursor = Cursors.Hand; Size = new Size(90, 20); }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        var m = Theme.Menu();
        m.MinimumSize = new Size(Width, 0);
        foreach (var it in Items)
        {
            var item = new ToolStripMenuItem(it) { Checked = it == _value };
            item.Click += (_, _) => Value = it;
            m.Items.Add(item);
        }
        m.Closed += (_, _) => BeginInvoke(new Action(m.Dispose));
        m.Show(this, new Point(0, Height));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Prepare(g);
        Theme.Box(g, ClientRectangle, Theme.White, Color.FromArgb(242, 242, 242), Theme.BtnBorder, S(2));
        var ar = new Rectangle(Width - S(15), 0, S(15), Height);
        Theme.AccentBox(g, ar, S(2));
        Theme.Arrows(g, ar, Theme.White);
        Txt(g, _value ?? "", Font, new Rectangle(S(5), 0, Width - S(22), Height), Theme.Text);
    }
}

/// <summary>Natro-style tab strip with a bordered page panel.</summary>
internal sealed class GTabs : GControl
{
    private readonly List<(string Name, Panel Page)> _tabs = new();
    private int _sel;
    private int _hover = -1;
    public event EventHandler SelectedChanged;
    public int SelectedIndex
    {
        get => _sel;
        set
        {
            _sel = Math.Clamp(value, 0, _tabs.Count - 1);
            for (int i = 0; i < _tabs.Count; i++) _tabs[i].Page.Visible = i == _sel;
            Invalidate();
            SelectedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private int StripH => S(22);

    public GTabs() { BackColor = Theme.Bg; }

    public Panel AddPage(string name)
    {
        var p = new Panel { BackColor = Theme.Bg, Visible = _tabs.Count == 0 };
        _tabs.Add((name, p));
        Controls.Add(p);
        PerformLayout();
        return p;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        foreach (var t in _tabs) t.Page.Bounds = new Rectangle(1, StripH + 1, Width - 2, Height - StripH - 2);
    }

    private List<Rectangle> TabRects()
    {
        var list = new List<Rectangle>();
        int x = S(4);
        foreach (var t in _tabs)
        {
            int w = TextRenderer.MeasureText(t.Name, Font, Size.Empty, TextFormatFlags.NoPadding).Width + S(16);
            list.Add(new Rectangle(x, S(4), w, StripH - S(4)));
            x += w;
        }
        return list;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        var rs = TabRects();
        for (int i = 0; i < rs.Count; i++)
            if (rs[i].Contains(e.Location)) { SelectedIndex = i; break; }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var rs = TabRects();
        int h = rs.FindIndex(r => r.Contains(e.Location));
        if (h != _hover) { _hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var pen = new Pen(Theme.PanelBorder))
            g.DrawRectangle(pen, 0, StripH, Width - 1, Height - StripH - 1);
        var rs = TabRects();
        for (int i = 0; i < rs.Count; i++)
        {
            if (i == _sel) continue;
            var r = rs[i];
            using (var b = new SolidBrush(i == _hover ? Color.FromArgb(236, 242, 250) : Theme.TabOff)) g.FillRectangle(b, r);
            using (var pen = new Pen(Theme.TabBorder)) g.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height);
            Txt(g, _tabs[i].Name, Font, r, Theme.Text, TextFormatFlags.HorizontalCenter);
        }
        if (_sel < rs.Count)
        {
            var r = rs[_sel];
            var sr = new Rectangle(r.X - S(2), S(1), r.Width + S(4), StripH);
            using (var b = new SolidBrush(Theme.Bg)) g.FillRectangle(b, sr.X, sr.Y, sr.Width, sr.Height + 1);
            using (var pen = new Pen(Theme.TabBorder))
            {
                g.DrawLine(pen, sr.X, sr.Bottom, sr.X, sr.Y);
                g.DrawLine(pen, sr.X, sr.Y, sr.Right - 1, sr.Y);
                g.DrawLine(pen, sr.Right - 1, sr.Y, sr.Right - 1, sr.Bottom);
            }
            using (var acc = new SolidBrush(Theme.AccentBot)) g.FillRectangle(acc, sr.X + 1, sr.Y, sr.Width - 2, S(2));
            Txt(g, _tabs[_sel].Name, Theme.Bold(Font), new Rectangle(sr.X, sr.Y + S(1), sr.Width, sr.Height - S(1)), Theme.Text, TextFormatFlags.HorizontalCenter);
        }
    }
}

/// <summary>Owner-drawn ListView: gradient headers, zebra rows, accent selection, optional check column 0.</summary>
internal sealed class GList : ListView
{
    public bool CheckColumn { get; set; }
    public Func<ListViewItem, bool> IsChecked { get; set; }
    public event Action<ListViewItem> CheckToggled;
    private readonly List<int> _baseWidths = new();

    public GList()
    {
        View = View.Details; FullRowSelect = true; HideSelection = false; MultiSelect = true;
        BorderStyle = BorderStyle.None; OwnerDraw = true; HeaderStyle = ColumnHeaderStyle.Nonclickable;
        DoubleBuffered = true; BackColor = Theme.White;
        DrawColumnHeader += OnHeader;
        DrawItem += (_, e) => e.DrawDefault = false;
        DrawSubItem += OnSub;
        Theme.Changed += () => { if (!IsDisposed) Invalidate(); };
    }

    private int S(float v) => (int)Math.Round(v * DeviceDpi / 96f);

    public void AddColumn(string text, int width96)
    {
        Columns.Add(text, width96);
        _baseWidths.Add(width96);
    }

    /// <summary>Applies DPI to column widths and row height (call after handle creation).</summary>
    public void ApplyDpi()
    {
        for (int i = 0; i < Columns.Count && i < _baseWidths.Count; i++) Columns[i].Width = S(_baseWidths[i]);
        SmallImageList = new ImageList { ImageSize = new Size(1, S(19)) };
    }

    private void OnHeader(object s, DrawListViewColumnHeaderEventArgs e)
    {
        var g = e.Graphics;
        using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(e.Bounds, Theme.White, Theme.BtnBot, 90f)) g.FillRectangle(br, e.Bounds);
        using (var pen = new Pen(Theme.Group))
        {
            g.DrawLine(pen, e.Bounds.Right - 1, e.Bounds.Top + 3, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
            g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }
        var r = e.Bounds; r.X += S(4); r.Width -= S(6);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix |
                    (CheckColumn && e.ColumnIndex == 0 ? TextFormatFlags.HorizontalCenter : 0);
        TextRenderer.DrawText(g, e.Header.Text, Theme.Bold(Font), r, Theme.Text, flags);
    }

    private void OnSub(object s, DrawListViewSubItemEventArgs e)
    {
        var g = e.Graphics;
        bool sel = e.Item.Selected;
        Color bg = sel ? Theme.AccentLight : (e.ItemIndex % 2 == 0 ? Theme.White : Color.FromArgb(247, 247, 247));
        using (var b = new SolidBrush(bg)) g.FillRectangle(b, e.Bounds);
        if (sel)
            using (var pen = new Pen(Theme.Lerp(Theme.AccentTop, Theme.White, 0.1f)))
                g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

        if (CheckColumn && e.ColumnIndex == 0)
        {
            Theme.Prepare(g);
            int bx = S(13);
            var box = new Rectangle(e.Bounds.X + (e.Bounds.Width - bx) / 2, e.Bounds.Y + (e.Bounds.Height - bx) / 2, bx, bx);
            Theme.CheckBox(g, box, IsChecked?.Invoke(e.Item) ?? false, false);
            return;
        }
        var r = e.Bounds; r.X += S(4); r.Width -= S(6);
        var color = e.SubItem.ForeColor.IsEmpty || e.SubItem.ForeColor == ForeColor ? Theme.Text : e.SubItem.ForeColor;
        TextRenderer.DrawText(g, e.SubItem.Text, Font, r, color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (!CheckColumn || e.Button != MouseButtons.Left) return;
        var hit = HitTest(e.Location);
        if (hit.Item != null && hit.Item.SubItems.IndexOf(hit.SubItem) == 0) CheckToggled?.Invoke(hit.Item);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (CheckColumn && e.KeyCode == Keys.Space)
        {
            foreach (ListViewItem it in SelectedItems) CheckToggled?.Invoke(it);
            e.Handled = true;
        }
    }

    /// <summary>Wraps the list in a 1px bordered panel.</summary>
    public Panel Bordered()
    {
        var p = new Panel { BackColor = Theme.Border, Padding = new Padding(1) };
        Dock = DockStyle.Fill;
        p.Controls.Add(this);
        return p;
    }
}

/// <summary>White title bar: logo, title, status pill, minimize/close buttons; drags the window.</summary>
internal sealed class GTitleBar : GControl
{
    private Bitmap _logo;
    public readonly GButton MinButton = new() { Text = "─" };
    public readonly GButton CloseButton = new() { Text = "✕", Danger = true };
    public string Pill { get; set; } = "";
    public Color PillColor { get; set; } = Theme.Green;
    public event EventHandler PillClick;

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    public GTitleBar()
    {
        BackColor = Theme.White;
        Controls.Add(MinButton);
        Controls.Add(CloseButton);
    }

    private Rectangle PillRect
    {
        get
        {
            var f = Theme.Styled(Font, FontStyle.Bold, 0.9f);
            int w = TextRenderer.MeasureText(Pill, f, Size.Empty, TextFormatFlags.NoPadding).Width + S(26);
            return new Rectangle(MinButton.Left - S(8) - w, S(6), w, Height - S(12));
        }
    }

    public void Refresh(string pill, Color c) { Pill = pill; PillColor = c; Invalidate(); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int w = S(30), h = S(20), y = (Height - h) / 2;
        CloseButton.Bounds = new Rectangle(Width - S(6) - w, y, w, h);
        MinButton.Bounds = new Rectangle(CloseButton.Left - S(4) - w, y, w, h);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        if (PillRect.Contains(e.Location)) { PillClick?.Invoke(this, EventArgs.Empty); return; }
        ReleaseCapture();
        SendMessage(FindForm().Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN, HTCAPTION
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Cursor = PillRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        base.OnMouseMove(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Prepare(g);
        int ls = S(20);
        if (_logo == null || _logo.Width != ls) { _logo?.Dispose(); _logo = Theme.Logo(ls); }
        g.DrawImage(_logo, S(7), (Height - ls) / 2);
        Txt(g, Text, Font, new Rectangle(S(33), 0, S(200), Height), Theme.Text);

        if (!string.IsNullOrEmpty(Pill))
        {
            var r = PillRect;
            Theme.Box(g, r, Theme.Lerp(PillColor, Theme.White, 0.85f), Theme.Lerp(PillColor, Theme.White, 0.75f), Theme.Lerp(PillColor, Theme.White, 0.35f), r.Height / 2f);
            int d = S(7);
            using (var b = new SolidBrush(PillColor)) g.FillEllipse(b, r.X + S(8), r.Y + (r.Height - d) / 2, d, d);
            Txt(g, Pill, Theme.Styled(Font, FontStyle.Bold, 0.9f), new Rectangle(r.X + S(19), r.Y, r.Width - S(21), r.Height),
                Theme.Lerp(PillColor, Color.Black, 0.3f), TextFormatFlags.NoPadding);
        }
    }
}
