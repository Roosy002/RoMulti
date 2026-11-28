using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace RoMulti;

/// <summary>
/// Opens Roblox's own login page in an embedded browser with a throw-away profile.
/// The user signs in themselves; once the .ROBLOSECURITY cookie appears we take it and close.
/// </summary>
internal sealed class LoginForm : Form
{
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly Label _info = new()
    {
        Dock = DockStyle.Top, Height = 28, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0),
        Text = "Roblox hesabınıza giriş yapın. Giriş tamamlanınca pencere otomatik kapanır."
    };
    private readonly System.Windows.Forms.Timer _poll = new() { Interval = 1000 };
    private readonly string _profileDir = Path.Combine(Path.GetTempPath(), "RoMulti_login_" + Guid.NewGuid().ToString("N"));
    private bool _done;

    public string Cookie { get; private set; }
    public RobloxUser User { get; private set; }

    public LoginForm()
    {
        Text = "RoMulti - Hesap Ekle";
        Font = Theme.Font;
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { }
        Width = 520; Height = 720;
        StartPosition = FormStartPosition.CenterParent;
        Controls.Add(_web);
        Controls.Add(_info);
        Load += async (_, _) => await InitAsync();
        _poll.Tick += async (_, _) => await CheckCookieAsync();
    }

    private async Task InitAsync()
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, _profileDir);
            await _web.EnsureCoreWebView2Async(env);
            _web.CoreWebView2.Settings.AreDevToolsEnabled = false;
            _web.CoreWebView2.Navigate("https://www.roblox.com/login");
            _poll.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Gömülü tarayıcı açılamadı (WebView2 Runtime gerekli):\n" + ex.Message, "RoMulti");
            Close();
        }
    }

    private async Task CheckCookieAsync()
    {
        if (_done || _web.CoreWebView2 == null) return;
        var cookies = await _web.CoreWebView2.CookieManager.GetCookiesAsync("https://www.roblox.com");
        var sec = cookies.FirstOrDefault(c => c.Name == ".ROBLOSECURITY");
        if (sec == null || string.IsNullOrEmpty(sec.Value)) return;

        _done = true;
        _poll.Stop();
        _info.Text = "Giriş algılandı, hesap doğrulanıyor...";
        try
        {
            var user = await RobloxApi.GetUserAsync(sec.Value);
            if (user == null) { _done = false; _poll.Start(); return; }
            Cookie = sec.Value;
            User = user;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            _info.Text = "Doğrulama hatası: " + ex.Message;
            _done = false;
            _poll.Start();
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _poll.Stop();
        // Do NOT log out here: logging out would invalidate the cookie we just saved.
        _web.Dispose();
        string dir = _profileDir;
        Task.Run(async () =>
        {
            for (int i = 0; i < 10; i++)
            {
                try { if (Directory.Exists(dir)) Directory.Delete(dir, true); return; }
                catch { await Task.Delay(1000); }
            }
        });
        base.OnFormClosed(e);
    }
}
