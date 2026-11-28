namespace RoMulti;

internal enum DlgIcon { Info, Warning, Error, Question }

/// <summary>Natro-style message box: light title row, round icon, gray footer with buttons.</summary>
internal sealed class GDialog : Form
{
    private int _result = -1;
    private GInput _input;

    private GDialog(string title, string text, DlgIcon icon, string[] buttons, string inputValue, bool multiline)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.Font;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = Theme.White;
        KeyPreview = true;
        Text = title;

        const int w = 340;
        int textW = w - 76;
        float dpi;
        using (var sg = Graphics.FromHwnd(IntPtr.Zero)) dpi = sg.DpiY / 96f;
        var tsz = TextRenderer.MeasureText(text, Theme.Font, new Size((int)(textW * dpi), 4000), TextFormatFlags.WordBreak);
        int bodyH = Math.Max((int)(tsz.Height / dpi) + 6, 34);
        int inputH = inputValue == null ? 0 : (multiline ? 96 : 22) + 10;
        int h = 30 + 14 + bodyH + inputH + 14 + 40;
        ClientSize = new Size(w, h);

        var bar = new GTitleBar { Text = title, Dock = DockStyle.Top, Height = 30, BackColor = Color.FromArgb(245, 245, 245) };
        bar.MinButton.Visible = false;
        bar.CloseButton.Click += (_, _) => { _result = -1; Close(); };
        Controls.Add(bar);

        var iconBox = new IconBox(icon) { Location = new Point(16, 44), Size = new Size(32, 32) };
        Controls.Add(iconBox);
        Controls.Add(new GLabel { Text = text, Wrap = true, AutoFit = false, Location = new Point(60, 44), Size = new Size(textW, bodyH) });

        if (inputValue != null)
        {
            _input = new GInput { Location = new Point(60, 44 + bodyH + 6), Size = new Size(textW, multiline ? 96 : 22), Multiline = multiline, Text = inputValue };
            Controls.Add(_input);
        }

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 40, BackColor = Theme.Bg };
        Controls.Add(footer);
        int x = w - 12;
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            int idx = i;
            int bw = Math.Max(76, TextRenderer.MeasureText(buttons[i], Theme.Bold(Theme.Font)).Width + 16);
            x -= bw;
            var b = new GButton { Text = buttons[i], Bounds = new Rectangle(x, 9, bw, 22), Accent = i == 0 };
            b.Click += (_, _) => { _result = idx; Close(); };
            footer.Controls.Add(b);
            x -= 6;
        }
        ResumeLayout(false);

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) { _result = -1; Close(); }
            if (e.KeyCode == Keys.Enter && !(multiline && _input != null)) { _result = 0; Close(); }
        };
        Shown += (_, _) => _input?.Inner.Focus();
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } // CS_DROPSHADOW
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Color.FromArgb(100, 100, 100));
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    private static int Run(IWin32Window owner, GDialog d)
    {
        if (owner == null || (owner is Form f && !f.Visible)) d.StartPosition = FormStartPosition.CenterScreen;
        d.ShowDialog(owner);
        return d._result;
    }

    public static void Info(IWin32Window owner, string title, string text, DlgIcon icon = DlgIcon.Info)
    {
        using var d = new GDialog(title, text, icon, new[] { "OK" }, null, false);
        Run(owner, d);
    }

    /// <summary>Returns the index of the clicked button (0 = first/primary), or -1 if closed.</summary>
    public static int Ask(IWin32Window owner, string title, string text, DlgIcon icon, params string[] buttons)
    {
        using var d = new GDialog(title, text, icon, buttons, null, false);
        return Run(owner, d);
    }

    public static string Prompt(IWin32Window owner, string title, string text, string value, bool multiline = false)
    {
        using var d = new GDialog(title, text, DlgIcon.Question, new[] { "OK", "İptal" }, value ?? "", multiline);
        return Run(owner, d) == 0 ? d._input.Text : null;
    }

    private sealed class IconBox : GControl
    {
        private readonly DlgIcon _icon;
        public IconBox(DlgIcon icon) { _icon = icon; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Prepare(e.Graphics);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            switch (_icon)
            {
                case DlgIcon.Warning: Theme.InfoCircle(e.Graphics, r, "!", Color.FromArgb(255, 200, 70), Color.FromArgb(225, 140, 0)); break;
                case DlgIcon.Error: Theme.InfoCircle(e.Graphics, r, "✕", Color.FromArgb(245, 100, 100), Color.FromArgb(200, 30, 30)); break;
                case DlgIcon.Question: Theme.InfoCircle(e.Graphics, r, "?"); break;
                default: Theme.InfoCircle(e.Graphics, r, "i"); break;
            }
        }
    }
}
