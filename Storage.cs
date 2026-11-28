using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RoMulti;

internal static class AppPaths
{
    public static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RoMulti");
}

internal sealed class Settings
{
    public bool EnableOnStart { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public string LastPlaceId { get; set; } = "";
    public string LastJobId { get; set; } = "";
    public int LaunchDelaySeconds { get; set; } = 8;
    public string Theme { get; set; } = "MacLion3";
    public bool AlwaysOnTop { get; set; }
    public bool AutoDoubleInstance { get; set; }

    private static string FilePath => Path.Combine(AppPaths.Dir, "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings(); }
        catch { return new Settings(); }
    }

    public void Save()
    {
        try { Directory.CreateDirectory(AppPaths.Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(this)); } catch { }
    }
}

internal sealed class Account
{
    public long UserId { get; set; }
    public string Name { get; set; }
    public string DisplayName { get; set; }
    public string Note { get; set; } = "";
    public bool Selected { get; set; }
    public DateTime Added { get; set; } = DateTime.Now;
    public DateTime? LastUsed { get; set; }

    /// <summary>.ROBLOSECURITY, encrypted with Windows DPAPI (only this Windows user can decrypt it).</summary>
    public string EncryptedCookie { get; set; }

    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("RoMulti.v1");

    public void SetCookie(string cookie) =>
        EncryptedCookie = Convert.ToBase64String(
            ProtectedData.Protect(Encoding.UTF8.GetBytes(cookie), Entropy, DataProtectionScope.CurrentUser));

    public string GetCookie() =>
        Encoding.UTF8.GetString(
            ProtectedData.Unprotect(Convert.FromBase64String(EncryptedCookie), Entropy, DataProtectionScope.CurrentUser));

    public override string ToString() => DisplayName == Name ? Name : $"{DisplayName} (@{Name})";
}

internal sealed class AccountStore
{
    private static string FilePath => Path.Combine(AppPaths.Dir, "accounts.json");
    public List<Account> Accounts { get; private set; } = new();

    public static AccountStore Load()
    {
        var s = new AccountStore();
        try { s.Accounts = JsonSerializer.Deserialize<List<Account>>(File.ReadAllText(FilePath)) ?? new(); } catch { }
        return s;
    }

    public void Save()
    {
        Directory.CreateDirectory(AppPaths.Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(Accounts, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Adds or updates (same UserId) an account.</summary>
    public Account Upsert(RobloxUser user, string cookie)
    {
        var acc = Accounts.FirstOrDefault(a => a.UserId == user.Id);
        if (acc == null) { acc = new Account { UserId = user.Id }; Accounts.Add(acc); }
        acc.Name = user.Name;
        acc.DisplayName = user.DisplayName;
        acc.SetCookie(cookie);
        Save();
        return acc;
    }
}
