using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MyRobloxLauncher;

/// <summary>A saved account. The cookie itself is NOT stored here.</summary>
public class Account
{
    public long UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
}

/// <summary>
/// Saves accounts in %AppData%\MyRobloxLauncher:
///   accounts.json      - user id, username, display name (no secrets)
///   cookies\{id}.bin   - the cookie, encrypted with Windows DPAPI (CurrentUser)
/// DPAPI means only your Windows user on this PC can decrypt the cookie files.
/// The cookie is never written to disk unencrypted.
/// </summary>
public static class AccountStore
{
    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyRobloxLauncher");

    private static string ListFile => Path.Combine(Folder, "accounts.json");
    private static string CookieFolder => Path.Combine(Folder, "cookies");
    private static string CookieFile(long userId) => Path.Combine(CookieFolder, userId + ".bin");

    public static List<Account> Load()
    {
        if (!File.Exists(ListFile)) return new List<Account>();
        return JsonSerializer.Deserialize<List<Account>>(File.ReadAllText(ListFile)) ?? new List<Account>();
    }

    private static void SaveList(List<Account> accounts)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(ListFile, JsonSerializer.Serialize(accounts, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Adds the account (or replaces it if it is already saved) and stores its encrypted cookie.</summary>
    public static void Save(Account account, string cookie)
    {
        Directory.CreateDirectory(CookieFolder);
        byte[] encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(cookie), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(CookieFile(account.UserId), encrypted);

        var accounts = Load();
        accounts.RemoveAll(a => a.UserId == account.UserId);
        accounts.Add(account);
        SaveList(accounts);
    }

    /// <summary>Decrypts and returns the cookie, or null if there is none.</summary>
    public static string? GetCookie(long userId)
    {
        string file = CookieFile(userId);
        if (!File.Exists(file)) return null;
        byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(plain);
    }

    /// <summary>Deletes the account and its cookie file.</summary>
    public static void Remove(long userId)
    {
        string file = CookieFile(userId);
        if (File.Exists(file)) File.Delete(file);

        var accounts = Load();
        accounts.RemoveAll(a => a.UserId == userId);
        SaveList(accounts);
    }
}
