using System.Diagnostics;

namespace RoMulti;

internal sealed class MainForm : Form
{
    private const string Version = "v1.1.0";
    private const string RepoUrl = "https://github.com/Roosy002/RoMulti";
    private const int WinW = 660, WinH = 440;

    private readonly Singleton _singleton = new();
    private readonly Settings _settings = Settings.Load();
    private readonly AccountStore _store = AccountStore.Load();
    private readonly Dictionary<int, string> _labels = new();   // PID -> label (account name)

    private readonly GTitleBar _title = new() { Text = "RoMulti" };
    private readonly GTabs _tabs = new();
    private readonly GList _accounts = new() { CheckColumn = true };
    private readonly GList _instances = new();
    private readonly GInput _placeId = new() { Numeric = true, Placeholder = "ör. 920587237" };
    private readonly GInput _jobId = new() { Placeholder = "opsiyonel" };
    private readonly GSpin _delay = new() { Minimum = 0, Maximum = 120 };
    private readonly GButton _joinBtn = new() { Text = "▶ Oyuna Gir (F1)", Accent = true };
    private readonly GInput _status = new();
    private readonly GLabel _multiState = new() { Bold = true, FontScale = 1.15f };
    private readonly GButton _multiToggle = new() { Bold = true };
    private readonly GDropdown _prio = new();
    private readonly GLabel _emptyHint = new() { Text = "Henüz hesap yok — sağdaki '+ Giriş Yaparak Ekle' ile ekle." };

    private void CenterHint() =>
        _emptyHint.Location = new Point((_accounts.ClientSize.Width - _emptyHint.Width) / 2, _accounts.ClientSize.Height / 2 - _emptyHint.Height);
    private readonly NotifyIcon _tray = new() { Text = "RoMulti", Visible = true };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 2000 };
    private readonly ToolStripMenuItem _trayToggle = new();
    private bool _exiting, _launching;

    public MainForm()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.Font;
        Text = "RoMulti";
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Theme.Bg;
        ClientSize = new Size(WinW, WinH);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        Theme.Set(_settings.Theme);
        TopMost = _settings.AlwaysOnTop;

        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { }
        _tray.Icon = Icon ?? SystemIcons.Application;

        BuildChrome();
        BuildAccountsPage(_tabs.AddPage("Hesaplar"));
        BuildInstancesPage(_tabs.AddPage("Pencereler"));
        BuildSettingsPage(_tabs.AddPage("Ayarlar"));
        BuildBottom();
        BuildTray();
        ResumeLayout(false);

        if (_settings.EnableOnStart || _settings.AutoDoubleInstance) _singleton.Enable();
        if (_settings.AutoDoubleInstance && _singleton.IsPartial)
        {
            int n = Singleton.CloseHandlesInRoblox(out _);
            _singleton.Disable(); _singleton.Enable();
            Log(_singleton.IsActive ? $"Otomatik çift instance: açık Roblox'un kilidi kaldırıldı ({n})." : "Otomatik çift instance başarısız — ⚡ butonunu dene.");
        }
        UpdateStatus();
        if (string.IsNullOrEmpty(_status.Text)) Log("RoMulti hazır.");

        _timer.Tick += (_, _) => RefreshInstances();
        _timer.Start();

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F1) { JoinChecked(); e.Handled = true; }
            if (e.KeyCode == Keys.F3) { KillAll(); e.Handled = true; }
        };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x20000;   // CS_DROPSHADOW
            cp.Style |= 0x20000;        // WS_MINIMIZEBOX (taskbar minimize/restore)
            return cp;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        _accounts.ApplyDpi();
        var tabArg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--tab="));
        if (tabArg != null && int.TryParse(tabArg[6..], out int ti)) _tabs.SelectedIndex = ti;
        _instances.ApplyDpi();
        RefreshAccounts();
        RefreshInstances();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // --shot=path.png : render the window to a PNG and exit (used for README screenshots / UI checks)
        var shot = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--shot="));
        if (shot == null) return;
        await Task.Delay(1500);
        using var bmp = new Bitmap(Width, Height);
        DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
        bmp.Save(shot[7..], System.Drawing.Imaging.ImageFormat.Png);
        _exiting = true;
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.WindowBorder);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    // ======================= Layout helpers =======================
    private static GLabel L(Control parent, string text, int x, int y, bool bold = false)
    {
        var l = new GLabel { Text = text, Bold = bold, Location = new Point(x, y) };
        parent.Controls.Add(l);
        return l;
    }

    private static GButton B(Control parent, string text, int x, int y, int w, int h, Action onClick, bool accent = false)
    {
        var b = new GButton { Text = text, Bounds = new Rectangle(x, y, w, h), Accent = accent };
        b.Click += (_, _) => onClick();
        parent.Controls.Add(b);
        return b;
    }

    private static GGroup G(Control parent, string title, int x, int y, int w, int h)
    {
        var g = new GGroup { Title = title, Bounds = new Rectangle(x, y, w, h) };
        parent.Controls.Add(g);
        return g;
    }

    private static T Put<T>(Control parent, T c, int x, int y, int w, int h) where T : Control
    {
        c.Bounds = new Rectangle(x, y, w, h);
        parent.Controls.Add(c);
        return c;
    }

    private static GButton Help(Control parent, int x, int y, string title, string text)
    {
        var b = new GButton { Text = "?", Bold = true, Bounds = new Rectangle(x, y, 14, 17) };
        b.Click += (_, _) => GDialog.Info(parent.FindForm(), title, text);
        parent.Controls.Add(b);
        return b;
    }

    // ======================= Chrome =======================
    private void BuildChrome()
    {
        Put(this, _title, 1, 1, WinW - 2, 30);
        _title.MinButton.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _title.CloseButton.Click += (_, _) => Close();
        _title.PillClick += (_, _) => { if (_singleton.IsPartial) DoubleInstance(); else ToggleMulti(); };
        Put(this, _tabs, 2, 31, WinW - 4, 344);
    }

    private void BuildBottom()
    {
        int y1 = 382, y2 = 410;
        L(this, "Place ID:", 8, y1 + 3, true);
        _placeId.Text = _settings.LastPlaceId;
        Put(this, _placeId, 64, y1, 96, 20);
        L(this, "Job ID:", 170, y1 + 3, true);
        _jobId.Text = _settings.LastJobId;
        Put(this, _jobId, 216, y1, 196, 20);
        Help(this, 416, y1 + 1, "Job ID", "Belirli bir sunucuya (arkadaşının sunucusu gibi) girmek için o sunucunun JobId'sini yaz.\nBoş bırakırsan Roblox uygun bir sunucu seçer.");
        L(this, "Bekleme:", 444, y1 + 3, true);
        _delay.Value = Math.Clamp(_settings.LaunchDelaySeconds, 0, 120);
        Put(this, _delay, 500, y1, 44, 20);
        L(this, "sn", 548, y1 + 3);
        Help(this, 566, y1 + 1, "Bekleme", "Seçili hesaplar sırayla açılır. İki hesap arasında bu kadar saniye beklenir.\nBilgisayarın yavaşsa süreyi artır (8-15 sn önerilir).");
        var ver = L(this, Version, 0, y1 + 3);
        ver.Color = Theme.TextDisabled;
        ver.Location = new Point(WinW - 10 - ver.Width, y1 + 3);

        _joinBtn.Bounds = new Rectangle(8, y2, 120, 24);
        _joinBtn.Click += (_, _) => JoinChecked();
        Controls.Add(_joinBtn);
        B(this, "Tümünü Kapat (F3)", 132, y2, 112, 24, KillAll);
        var dbl = B(this, "⚡ Çift Instance Aç", 248, y2, 122, 24, DoubleInstance);
        dbl.Bold = true;
        L(this, "Status:", 378, y2 + 5, true);
        _status.Inner.ReadOnly = true;
        _status.Inner.BackColor = Theme.White;
        _status.Inner.TabStop = false;
        Put(this, _status, 424, y2 + 2, WinW - 432, 20);
    }

    // ======================= Pages =======================
    private void BuildAccountsPage(Panel page)
    {
        var g = G(page, "Hesaplar", 4, 2, 476, 316);
        _accounts.AddColumn("✓", 24);
        _accounts.AddColumn("Hesap", 138);
        _accounts.AddColumn("Kullanıcı ID", 86);
        _accounts.AddColumn("Not", 82);
        _accounts.AddColumn("Son Giriş", 66);
        _accounts.AddColumn("Durum", 56);
        _accounts.IsChecked = it => ((Account)it.Tag).Selected;
        _accounts.CheckToggled += it =>
        {
            var a = (Account)it.Tag;
            a.Selected = !a.Selected;
            _store.Save();
            _accounts.Invalidate(it.Bounds);
            UpdateJoinText();
        };
        _accounts.DoubleClick += (_, _) => EditNote();
        _emptyHint.Color = Theme.TextDisabled;
        _emptyHint.BackColor = Theme.White;
        _accounts.Controls.Add(_emptyHint);
        _accounts.Resize += (_, _) => CenterHint();
        Put(g, _accounts.Bordered(), 8, 16, 460, 292);

        var menu = Theme.Menu();
        menu.Items.Add("▶  Sadece bu hesapla gir", null, (_, _) => { var a = SelectedAccounts().ToList(); if (a.Count > 0) _ = JoinAsync(a); });
        menu.Items.Add("Profilini tarayıcıda aç", null, (_, _) =>
        {
            foreach (var a in SelectedAccounts())
                Process.Start(new ProcessStartInfo($"https://www.roblox.com/users/{a.UserId}/profile") { UseShellExecute = true });
        });
        menu.Items.Add("Doğrula", null, (_, _) => _ = ValidateAsync());
        menu.Items.Add("Not Ekle...", null, (_, _) => EditNote());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sil", null, (_, _) => DeleteSelected());
        _accounts.ContextMenuStrip = menu;

        var a = G(page, "Hesap İşlemleri", 484, 2, 166, 316);
        int y = 18, step = 26;
        B(a, "+ Giriş Yaparak Ekle", 10, y, 146, 22, AddAccountByLogin, accent: true); y += step;
        B(a, "+ Cookie ile Ekle", 10, y, 146, 22, AddAccountByCookie); y += step + 8;
        B(a, "Doğrula", 10, y, 70, 22, () => _ = ValidateAsync());
        B(a, "Not Ekle", 86, y, 70, 22, EditNote); y += step;
        B(a, "Tümü", 10, y, 70, 22, () => SetAllChecked(true));
        B(a, "Hiçbiri", 86, y, 70, 22, () => SetAllChecked(false)); y += step;
        B(a, "Seçiliyi Sil", 10, y, 146, 22, DeleteSelected); y += step + 8;

        Put(a, new GInfo
        {
            Text = "✓ işaretli hesaplar 'Oyuna Gir' ile sırayla oyuna girer."
        }, 8, y, 150, 58);
        y += 64;
        Put(a, new GInfo
        {
            Text = "Cookie'ler Windows DPAPI ile şifreli saklanır."
        }, 8, y, 150, 50);
    }

    private void BuildInstancesPage(Panel page)
    {
        var g = G(page, "Açık Roblox Pencereleri", 4, 2, 476, 316);
        _instances.AddColumn("PID", 58);
        _instances.AddColumn("Hesap / Etiket", 132);
        _instances.AddColumn("Pencere Başlığı", 128);
        _instances.AddColumn("RAM", 70);
        _instances.AddColumn("Öncelik", 68);
        _instances.DoubleClick += (_, _) => ForSelected(FocusInstance);
        Put(g, _instances.Bordered(), 8, 16, 460, 292);

        var menu = Theme.Menu();
        menu.Items.Add("Öne Getir", null, (_, _) => ForSelected(FocusInstance));
        menu.Items.Add("Küçült", null, (_, _) => ForSelected(p => Native.ShowWindow(p.MainWindowHandle, Native.SW_MINIMIZE)));
        menu.Items.Add("Etiket Ver...", null, (_, _) => LabelSelected());
        menu.Items.Add("RAM Temizle", null, (_, _) => ForSelected(p => Native.EmptyWorkingSet(p.Handle)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Kapat", null, (_, _) => ForSelected(p => p.Kill()));
        _instances.ContextMenuStrip = menu;

        var a = G(page, "İşlemler", 484, 2, 166, 316);
        int y = 18, step = 26;
        B(a, "Öne Getir", 10, y, 70, 22, () => ForSelected(FocusInstance));
        B(a, "Küçült", 86, y, 70, 22, () => ForSelected(p => Native.ShowWindow(p.MainWindowHandle, Native.SW_MINIMIZE))); y += step;
        B(a, "Etiket Ver", 10, y, 70, 22, LabelSelected);
        B(a, "Kapat", 86, y, 70, 22, () => ForSelected(p => p.Kill())); y += step + 4;

        L(a, "Öncelik:", 10, y + 3);
        _prio.Items.AddRange(new[] { "Düşük", "Normalin Altı", "Normal", "Yüksek" });
        _prio.Value = "Normal";
        _prio.SelectedChanged += (_, _) =>
        {
            var cls = _prio.Value switch
            {
                "Düşük" => ProcessPriorityClass.Idle,
                "Normalin Altı" => ProcessPriorityClass.BelowNormal,
                "Yüksek" => ProcessPriorityClass.AboveNormal,
                _ => ProcessPriorityClass.Normal
            };
            ForSelected(p => p.PriorityClass = cls);
        };
        Put(a, _prio, 60, y, 96, 20); y += step + 8;

        B(a, "+ Boş Roblox Aç", 10, y, 146, 22, LaunchEmpty); y += step;
        B(a, "Pencereleri Diz", 10, y, 146, 22, TileWindows); y += step;
        B(a, "Tümünde RAM Temizle", 10, y, 146, 22, TrimAll); y += step;
        B(a, "Tümünü Kapat", 10, y, 146, 22, KillAll); y += step + 10;

        Put(a, new GInfo { Text = "Çift tık: pencereyi öne getirir. Hesapla açılan pencereler otomatik etiketlenir." }, 8, y, 150, 66);
    }

    private void BuildSettingsPage(Panel page)
    {
        // MULTI-INSTANCE
        var m = G(page, "MULTI-INSTANCE", 4, 2, 322, 150);
        Put(m, _multiState, 10, 18, 300, 18);
        _multiState.AutoFit = true;
        _multiToggle.Click += (_, _) => ToggleMulti();
        Put(m, _multiToggle, 10, 42, 120, 22);
        B(m, "⚡ Çift Instance Aç", 136, 42, 150, 22, DoubleInstance);
        Help(m, 292, 44, "Çift Instance Aç",
            "Roblox, RoMulti'den önce açıldıysa kilidi o tutar ve ikinci pencere açılmaz.\n" +
            "Bu buton açık Roblox'un içindeki kilidi kapatır; Roblox açık kalır.\n" +
            "Sorun olursa tüm Roblox'ları kapatıp RoMulti'yi yeniden aç.");
        Put(m, new GInfo
        {
            Text = "En sağlıklısı: önce RoMulti'yi aç, sonra Roblox'ları başlat. Başlıktaki yeşil etikete tıklayarak da aç/kapat yapabilirsin."
        }, 10, 74, 302, 66);

        // GUI / GENEL
        var s = G(page, "GUI Ayarları", 330, 2, 320, 150);
        L(s, "GUI Theme:", 10, 21);
        var theme = new GDropdown();
        theme.Items.AddRange(Theme.Themes.Select(t => t.Name));
        theme.Value = Theme.ThemeName;
        theme.SelectedChanged += (_, _) =>
        {
            Theme.Set(theme.Value);
            _settings.Theme = theme.Value; _settings.Save();
            Invalidate(true);
        };
        Put(s, theme, 80, 18, 100, 20);

        var onTop = new GCheck { Text = "Always On Top", Checked = _settings.AlwaysOnTop, Location = new Point(10, 42) };
        onTop.CheckedChanged += (_, _) => { TopMost = onTop.Checked; _settings.AlwaysOnTop = onTop.Checked; _settings.Save(); };
        s.Controls.Add(onTop);
        var start = new GCheck { Text = "Açılışta multi-instance aktif", Checked = _settings.EnableOnStart, Location = new Point(10, 61) };
        start.CheckedChanged += (_, _) => { _settings.EnableOnStart = start.Checked; _settings.Save(); };
        s.Controls.Add(start);
        var tray = new GCheck { Text = "Kapatınca sistem tepsisine küçült", Checked = _settings.MinimizeToTray, Location = new Point(10, 80) };
        tray.CheckedChanged += (_, _) => { _settings.MinimizeToTray = tray.Checked; _settings.Save(); };
        s.Controls.Add(tray);
        var auto = new GCheck { Text = "Roblox açıksa otomatik çift instance", Checked = _settings.AutoDoubleInstance, Location = new Point(10, 99) };
        auto.CheckedChanged += (_, _) => { _settings.AutoDoubleInstance = auto.Checked; _settings.Save(); };
        s.Controls.Add(auto);
        B(s, "Veri Klasörünü Aç", 10, 121, 130, 22, () =>
        {
            Directory.CreateDirectory(AppPaths.Dir);
            Process.Start(new ProcessStartInfo(AppPaths.Dir) { UseShellExecute = true });
        });

        // HAKKINDA
        var h = G(page, "Hakkında", 4, 156, 646, 162);
        var big = L(h, "RoMulti " + Version, 10, 18, true);
        big.FontScale = 1.25f;
        L(h, "Roblox multi-instance ve çoklu hesap yöneticisi. Açık kaynak, MIT lisansı.", 10, 40);
        var gh = L(h, RepoUrl, 10, 57);
        gh.Link = true;
        gh.Click += (_, _) => Process.Start(new ProcessStartInfo(RepoUrl) { UseShellExecute = true });

        L(h, "Yöntemler:", 10, 78, true);
        L(h, "•  Multi-instance: ROBLOX_singletonEvent / Mutex kilidini önceden tutma (MultiBloxy, Fliktem)", 18, 95);
        L(h, "•  Düzelt: çalışan Roblox'taki kilit handle'ını kapatma (Clayell / handle.exe yöntemi)", 18, 111);
        L(h, "•  Hesapla giriş: auth ticket → roblox-player: protokolü (Roblox Account Manager)", 18, 127);
        var warn = L(h, "Roblox ile bağlantılı değildir. Roblox bir güncellemeyle multi-instance'ı engelleyebilir.", 10, 144);
        warn.Color = Theme.TextDisabled;
    }

    private void BuildTray()
    {
        var m = Theme.Menu();
        _trayToggle.Click += (_, _) => ToggleMulti();
        m.Items.Add(_trayToggle);
        m.Items.Add("⚡ Çift instance aç (Roblox açıkken)", null, (_, _) => { ShowMain(); DoubleInstance(); });
        m.Items.Add("▶ Seçili hesaplarla gir", null, (_, _) => JoinChecked());
        m.Items.Add("Tümünü Kapat", null, (_, _) => KillAll());
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Pencereyi Göster", null, (_, _) => ShowMain());
        m.Items.Add("Çıkış", null, (_, _) => { _exiting = true; Close(); });
        _tray.ContextMenuStrip = m;
        _tray.DoubleClick += (_, _) => ShowMain();
    }

    private void ShowMain() { Show(); WindowState = FormWindowState.Normal; Activate(); }

    private void Log(string text)
    {
        _status.Text = text;
        _status.Inner.SelectionStart = 0;
    }

    // ======================= Multi-instance =======================
    private void ToggleMulti()
    {
        if (_singleton.IsActive) { _singleton.Disable(); UpdateStatus(); Log("Multi-instance kapatıldı."); return; }
        EnsureMulti(askUser: true);
    }

    private bool EnsureMulti(bool askUser)
    {
        string err = _singleton.Enable();
        if (err != null && askUser)
        {
            int r = GDialog.Ask(this, "Multi-Instance",
                "Açık bir Roblox kilidi tutuyor, multi-instance tam aktif değil.\n\n" +
                "Düzelt: açık Roblox'taki kilidi kapatır (Roblox açık kalır).\n" +
                "Hepsini Kapat: tüm Roblox'ları kapatıp tekrar dener.",
                DlgIcon.Warning, "Düzelt", "Hepsini Kapat", "Vazgeç");
            if (r == 0) FixRunning(silent: true);
            else if (r == 1) { KillAll(); Thread.Sleep(800); _singleton.Enable(); }
        }
        UpdateStatus();
        if (_singleton.IsActive) Log("Multi-instance aktif.");
        return _singleton.IsActive;
    }

    /// <summary>Enables multi-instance even while a Roblox window is already open (closes its lock handle, keeps the game running).</summary>
    private void DoubleInstance()
    {
        int running = Process.GetProcessesByName("RobloxPlayerBeta").Length;
        string err = null, enableErr;
        int closed = 0;
        if (running > 0) closed = Singleton.CloseHandlesInRoblox(out err);
        _singleton.Disable();
        enableErr = _singleton.Enable();
        UpdateStatus();

        if (enableErr == null)
        {
            string msg = running > 0
                ? $"Açık Roblox'taki kilit kaldırıldı ({closed} handle). Oyunun açık kalmaya devam ediyor.\n\nArtık ikinci (üçüncü...) Roblox'u açabilirsin."
                : "Açık Roblox yok; multi-instance aktif.\n\nArtık istediğin kadar Roblox açabilirsin.";
            Log(running > 0 ? $"Çift instance aktif — açık Roblox'un kilidi kaldırıldı ({closed} handle)." : "Multi-instance aktif.");
            if (GDialog.Ask(this, "Çift Instance", msg, DlgIcon.Info, "+ Yeni Roblox Aç", "Tamam") == 0) LaunchEmpty();
        }
        else
        {
            Log("Çift instance açılamadı: " + (err ?? enableErr));
            GDialog.Info(this, "Çift Instance",
                "Açık Roblox'un kilidi kaldırılamadı.\n\n" + (err != null ? "Detay: " + err + "\n" : "") + "Kilit: " + enableErr +
                "\n\nÇözüm: RoMulti'yi sağ tık → Yönetici olarak çalıştır ile aç ve tekrar dene. Olmazsa Roblox'u kapat, önce RoMulti'yi aç.",
                DlgIcon.Warning);
        }
    }

    private void FixRunning(bool silent)
    {
        int n = Singleton.CloseHandlesInRoblox(out string err);
        _singleton.Disable();
        string enableErr = _singleton.Enable();
        UpdateStatus();
        string msg = $"Roblox içinde {n} kilit handle'ı kapatıldı.";
        if (err != null) msg += "\nUyarı: " + err;
        if (enableErr != null) msg += "\nKilit hâlâ alınamadı: " + enableErr;
        Log(msg.Replace("\n", "  "));
        if (!silent || enableErr != null)
            GDialog.Info(this, "Düzelt", msg, enableErr == null ? DlgIcon.Info : DlgIcon.Warning);
    }

    private void UpdateStatus()
    {
        bool on = _singleton.IsActive;
        string pill; Color c;
        if (_singleton.IsPartial) { pill = "MULTI: KISMEN"; c = Theme.Orange; _multiState.Text = "● Kısmen aktif — açık Roblox kilidi tutuyor"; }
        else if (on) { pill = "MULTI: AKTİF"; c = Theme.Green; _multiState.Text = "● Multi-instance AKTİF"; }
        else { pill = "MULTI: KAPALI"; c = Theme.Red; _multiState.Text = "● Multi-instance KAPALI"; }
        _multiState.Color = c;
        _title.Refresh(pill, c);
        _multiToggle.Text = on ? "Multi'yi Kapat" : "Multi'yi Aç";
        _trayToggle.Text = on ? "Multi-instance: AÇIK (kapat)" : "Multi-instance: KAPALI (aç)";
        _tray.Text = "RoMulti - " + pill;
    }

    // ======================= Accounts =======================
    private IEnumerable<Account> SelectedAccounts() =>
        _accounts.SelectedItems.Cast<ListViewItem>().Select(i => (Account)i.Tag);

    private readonly Dictionary<long, (string Text, Color Color)> _accStatus = new();

    private void RefreshAccounts()
    {
        _accounts.BeginUpdate();
        _accounts.Items.Clear();
        foreach (var a in _store.Accounts)
        {
            var it = new ListViewItem(new[]
            {
                "", a.ToString(), a.UserId.ToString(), a.Note ?? "", a.LastUsed?.ToString("dd.MM HH:mm") ?? "-", ""
            }) { Tag = a, UseItemStyleForSubItems = false };
            if (_accStatus.TryGetValue(a.UserId, out var st)) { it.SubItems[5].Text = st.Text; it.SubItems[5].ForeColor = st.Color; }
            _accounts.Items.Add(it);
        }
        _accounts.EndUpdate();
        _emptyHint.Visible = _store.Accounts.Count == 0;
        CenterHint();
        UpdateJoinText();
    }

    private void UpdateJoinText()
    {
        int n = _store.Accounts.Count(a => a.Selected);
        _joinBtn.Text = n > 0 ? $"▶ Oyuna Gir ({n}) F1" : "▶ Oyuna Gir (F1)";
    }

    private void SetAllChecked(bool value)
    {
        foreach (var a in _store.Accounts) a.Selected = value;
        _store.Save();
        RefreshAccounts();
    }

    private void AddAccountByLogin()
    {
        using var f = new LoginForm();
        if (f.ShowDialog(this) != DialogResult.OK) return;
        var acc = _store.Upsert(f.User, f.Cookie);
        acc.Selected = true; _store.Save();
        _accStatus[acc.UserId] = ("✓ Geçerli", Theme.Green);
        RefreshAccounts();
        Log($"Hesap eklendi: {acc}");
    }

    private async void AddAccountByCookie()
    {
        string cookie = GDialog.Prompt(this, "Cookie ile Ekle",
            ".ROBLOSECURITY cookie değerini yapıştır.\nUYARI: Bu değer hesabına tam erişim verir, kimseyle paylaşma.",
            "", multiline: true);
        if (string.IsNullOrWhiteSpace(cookie)) return;
        cookie = cookie.Trim();
        if (cookie.StartsWith(".ROBLOSECURITY=")) cookie = cookie[".ROBLOSECURITY=".Length..];

        Log("Cookie doğrulanıyor...");
        try
        {
            var user = await RobloxApi.GetUserAsync(cookie);
            if (user == null) { GDialog.Info(this, "Cookie", "Cookie geçersiz veya süresi dolmuş.", DlgIcon.Error); Log("Geçersiz cookie."); return; }
            var acc = _store.Upsert(user, cookie);
            acc.Selected = true; _store.Save();
            _accStatus[acc.UserId] = ("✓ Geçerli", Theme.Green);
            RefreshAccounts();
            Log($"Hesap eklendi: {acc}");
        }
        catch (Exception ex) { GDialog.Info(this, "Cookie", "Doğrulama hatası: " + ex.Message, DlgIcon.Error); }
    }

    private async Task ValidateAsync()
    {
        var list = SelectedAccounts().ToList();
        if (list.Count == 0) list = _store.Accounts.ToList();
        if (list.Count == 0) { Log("Doğrulanacak hesap yok."); return; }
        Log($"{list.Count} hesap doğrulanıyor...");
        int ok = 0;
        foreach (var a in list)
        {
            try
            {
                var u = await RobloxApi.GetUserAsync(a.GetCookie());
                if (u == null) _accStatus[a.UserId] = ("✗ Geçersiz", Theme.Red);
                else { _accStatus[a.UserId] = ("✓ Geçerli", Theme.Green); a.Name = u.Name; a.DisplayName = u.DisplayName; ok++; }
            }
            catch { _accStatus[a.UserId] = ("? Hata", Theme.Orange); }
        }
        _store.Save();
        RefreshAccounts();
        Log($"Doğrulama bitti: {ok}/{list.Count} geçerli.");
    }

    private void EditNote()
    {
        var a = SelectedAccounts().FirstOrDefault();
        if (a == null) { Log("Önce listeden bir hesap seç."); return; }
        string note = GDialog.Prompt(this, "Not Ekle", $"{a} için not:", a.Note ?? "");
        if (note == null) return;
        a.Note = note.Trim(); _store.Save();
        RefreshAccounts();
    }

    private void DeleteSelected()
    {
        var list = SelectedAccounts().ToList();
        if (list.Count == 0) { Log("Silmek için listeden hesap seç."); return; }
        if (GDialog.Ask(this, "Sil", $"{list.Count} hesap RoMulti'den silinsin mi?\nRoblox hesabın silinmez, sadece bu listeden kaldırılır.",
                DlgIcon.Question, "Sil", "Vazgeç") != 0) return;
        foreach (var a in list) _store.Accounts.Remove(a);
        _store.Save();
        RefreshAccounts();
        Log($"{list.Count} hesap silindi.");
    }

    // ======================= Joining =======================
    private void JoinChecked()
    {
        var acc = _store.Accounts.Where(a => a.Selected).ToList();
        if (acc.Count == 0)
        {
            GDialog.Info(this, "Oyuna Gir", "Önce 'Hesaplar' sekmesinde girecek hesapları işaretle (✓).");
            return;
        }
        _ = JoinAsync(acc);
    }

    private async Task JoinAsync(List<Account> accounts)
    {
        if (_launching) return;
        if (!long.TryParse(_placeId.Text.Trim(), out long placeId))
        {
            GDialog.Info(this, "Place ID", "Geçerli bir Place ID gir.\nOyun linkindeki sayıdır: roblox.com/games/123456789/...", DlgIcon.Warning);
            return;
        }
        string jobId = _jobId.Text.Trim();
        _settings.LastPlaceId = placeId.ToString();
        _settings.LastJobId = jobId;
        _settings.LaunchDelaySeconds = _delay.Value;
        _settings.Save();

        if (accounts.Count > 1 && !EnsureMulti(askUser: true))
        {
            if (GDialog.Ask(this, "Multi-Instance", "Multi-instance tam aktif değil; sadece son açılan pencere kalabilir.\nYine de devam edilsin mi?",
                    DlgIcon.Warning, "Devam", "Vazgeç") != 0) return;
        }

        _launching = true;
        _joinBtn.Enabled = false;
        try
        {
            for (int i = 0; i < accounts.Count; i++)
            {
                var a = accounts[i];
                Log($"({i + 1}/{accounts.Count}) {a} oyuna giriyor...");
                var before = Process.GetProcessesByName("RobloxPlayerBeta").Select(p => p.Id).ToHashSet();
                try
                {
                    await RobloxApi.LaunchAsync(a.GetCookie(), placeId, jobId);
                    a.LastUsed = DateTime.Now; _store.Save();
                    _ = TagNewInstanceAsync(before, a.Name);
                }
                catch (Exception ex)
                {
                    Log($"{a}: {ex.Message}");
                    _accStatus[a.UserId] = ("✗ Hata", Theme.Red);
                    GDialog.Info(this, "Başlatılamadı", $"{a} başlatılamadı:\n{ex.Message}", DlgIcon.Warning);
                    continue;
                }
                if (i < accounts.Count - 1 && _delay.Value > 0)
                {
                    for (int s = _delay.Value; s > 0; s--)
                    {
                        Log($"({i + 1}/{accounts.Count}) {a} başlatıldı — sıradaki hesap {s} sn sonra...");
                        await Task.Delay(1000);
                    }
                }
            }
            Log($"{accounts.Count} hesap için başlatma gönderildi.");
        }
        finally
        {
            _launching = false;
            _joinBtn.Enabled = true;
            RefreshAccounts();
        }
    }

    private async Task TagNewInstanceAsync(HashSet<int> before, string name)
    {
        for (int t = 0; t < 40; t++)
        {
            await Task.Delay(500);
            var fresh = Process.GetProcessesByName("RobloxPlayerBeta").FirstOrDefault(p => !before.Contains(p.Id) && !_labels.ContainsKey(p.Id));
            if (fresh != null) { _labels[fresh.Id] = name; RefreshInstances(); return; }
        }
    }

    private void LaunchEmpty()
    {
        string exe = FindPlayerExe();
        try
        {
            if (exe != null) Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
            else Process.Start(new ProcessStartInfo("roblox://") { UseShellExecute = true });
            Log("Boş Roblox penceresi açılıyor...");
        }
        catch (Exception ex) { GDialog.Info(this, "Roblox", "Roblox başlatılamadı: " + ex.Message, DlgIcon.Error); }
    }

    private static string FindPlayerExe()
    {
        var roots = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "Versions"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Roblox", "Versions"),
        };
        return roots.Where(Directory.Exists)
            .SelectMany(Directory.GetDirectories)
            .Select(d => Path.Combine(d, "RobloxPlayerBeta.exe"))
            .Where(File.Exists)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    // ======================= Instances =======================
    private static Process[] GetRoblox() =>
        Process.GetProcessesByName("RobloxPlayerBeta").OrderBy(SafeStart).ToArray();

    private static DateTime SafeStart(Process p)
    {
        try { return p.StartTime; } catch { return DateTime.MaxValue; }
    }

    private static string PrioName(Process p)
    {
        try
        {
            return p.PriorityClass switch
            {
                ProcessPriorityClass.Idle => "Düşük",
                ProcessPriorityClass.BelowNormal => "Normal Altı",
                ProcessPriorityClass.AboveNormal => "Yüksek",
                ProcessPriorityClass.High => "Çok Yüksek",
                _ => "Normal"
            };
        }
        catch { return "?"; }
    }

    /// <summary>Updates rows in place (no flicker, keeps selection/scroll).</summary>
    private void RefreshInstances()
    {
        var procs = GetRoblox();
        var alive = procs.Select(p => p.Id).ToHashSet();
        foreach (var dead in _labels.Keys.Where(k => !alive.Contains(k)).ToList()) _labels.Remove(dead);

        var rows = new List<string[]>();
        int idx = 1;
        foreach (var p in procs)
        {
            bool labeled = _labels.TryGetValue(p.Id, out var label);
            if (!labeled) label = $"Roblox #{idx}";
            IntPtr hwnd = p.MainWindowHandle;
            if (hwnd != IntPtr.Zero && labeled)
            {
                string want = $"Roblox - {label}";
                if (Native.GetTitle(hwnd) != want) Native.SetWindowText(hwnd, want);
            }
            rows.Add(new[]
            {
                p.Id.ToString(), label, hwnd == IntPtr.Zero ? "(yükleniyor)" : Native.GetTitle(hwnd),
                $"{p.WorkingSet64 / (1024 * 1024)} MB", PrioName(p)
            });
            idx++;
        }

        bool sameSet = _instances.Items.Count == rows.Count &&
                       _instances.Items.Cast<ListViewItem>().Select(i => i.Text).SequenceEqual(rows.Select(r => r[0]));
        if (sameSet)
        {
            for (int i = 0; i < rows.Count; i++)
                for (int c = 1; c < rows[i].Length; c++)
                    if (_instances.Items[i].SubItems[c].Text != rows[i][c]) _instances.Items[i].SubItems[c].Text = rows[i][c];
        }
        else
        {
            var selected = _instances.SelectedItems.Cast<ListViewItem>().Select(i => i.Text).ToHashSet();
            _instances.BeginUpdate();
            _instances.Items.Clear();
            foreach (var r in rows)
                _instances.Items.Add(new ListViewItem(r) { Tag = int.Parse(r[0]), Selected = selected.Contains(r[0]) });
            _instances.EndUpdate();
        }
        _title.Text = $"RoMulti  —  {procs.Length} pencere · {_store.Accounts.Count} hesap";
        _title.Invalidate();
    }

    private void ForSelected(Action<Process> action)
    {
        if (_instances.SelectedItems.Count == 0) { Log("Önce 'Pencereler' listesinden bir pencere seç."); return; }
        foreach (ListViewItem it in _instances.SelectedItems)
        {
            try { action(Process.GetProcessById((int)it.Tag)); }
            catch (Exception ex) { Debug.WriteLine(ex); }
        }
        RefreshInstances();
    }

    private void FocusInstance(Process p)
    {
        IntPtr h = p.MainWindowHandle;
        if (h == IntPtr.Zero) return;
        if (Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_RESTORE);
        Native.SetForegroundWindow(h);
    }

    private void LabelSelected()
    {
        if (_instances.SelectedItems.Count == 0) { Log("Önce bir pencere seç."); return; }
        int pid = (int)_instances.SelectedItems[0].Tag;
        string current = _labels.TryGetValue(pid, out var l) ? l : "";
        string input = GDialog.Prompt(this, "Etiket Ver", "Bu pencere için etiket (ör. hesap adı):", current);
        if (input == null) return;
        if (string.IsNullOrWhiteSpace(input)) _labels.Remove(pid); else _labels[pid] = input.Trim();
        RefreshInstances();
    }

    private void TileWindows()
    {
        var wins = GetRoblox().Select(p => p.MainWindowHandle).Where(h => h != IntPtr.Zero).ToArray();
        if (wins.Length == 0) { Log("Dizilecek Roblox penceresi yok."); return; }
        var area = Screen.FromControl(this).WorkingArea;
        int cols = (int)Math.Ceiling(Math.Sqrt(wins.Length));
        int rows = (int)Math.Ceiling(wins.Length / (double)cols);
        int w = area.Width / cols, h = area.Height / rows;
        for (int i = 0; i < wins.Length; i++)
        {
            Native.ShowWindow(wins[i], Native.SW_RESTORE);
            Native.MoveWindow(wins[i], area.Left + (i % cols) * w, area.Top + (i / cols) * h, w, h, true);
        }
        Log($"{wins.Length} pencere dizildi.");
    }

    private void TrimAll()
    {
        var all = GetRoblox();
        foreach (var p in all) { try { Native.EmptyWorkingSet(p.Handle); } catch { } }
        RefreshInstances();
        Log($"{all.Length} pencerede RAM temizlendi.");
    }

    private void KillAll()
    {
        var all = GetRoblox();
        foreach (var p in all) { try { p.Kill(); } catch { } }
        RefreshInstances();
        Log(all.Length > 0 ? $"{all.Length} Roblox penceresi kapatıldı." : "Açık Roblox yok.");
    }

    // ======================= Lifetime =======================
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_exiting && _settings.MinimizeToTray && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            _tray.ShowBalloonTip(1500, "RoMulti", "Tepside çalışmaya devam ediyor.", ToolTipIcon.Info);
            return;
        }
        _timer.Stop();
        _singleton.Disable();
        _tray.Visible = false;
        _tray.Dispose();
        base.OnFormClosing(e);
    }
}
