using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MyRobloxLauncher;

/// <summary>
/// A login window showing the real Roblox login page in Microsoft's WebView2 browser.
/// You log in yourself (captcha and 2-step verification work as normal).
/// Each time it opens it uses a brand-new, empty, temporary browser profile,
/// so no other account's session can mix in. The profile folder is deleted afterwards.
///
/// When the .ROBLOSECURITY cookie appears, it is kept in memory (FoundCookie)
/// and the window closes. Saving it encrypted is done by MainForm.
/// </summary>
public class LoginForm : Form
{
    /// <summary>The cookie found after login, or null if you closed the window first.</summary>
    public string? FoundCookie { get; private set; }

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly string _profileFolder = Path.Combine(
        Path.GetTempPath(), "MyRobloxLauncher-login-" + Guid.NewGuid().ToString("N"));
    private readonly System.Windows.Forms.Timer _cookieCheck = new() { Interval = 1000 };
    private int _browserProcessId;

    public LoginForm()
    {
        Text = "Log in to Roblox";
        Width = 1000;
        Height = 760;
        StartPosition = FormStartPosition.CenterParent;
        Controls.Add(_web);

        Load += async (_, _) => await StartBrowserAsync();
        _cookieCheck.Tick += async (_, _) => await CheckForCookieAsync();
    }

    private async Task StartBrowserAsync()
    {
        try
        {
            // Fresh, empty profile in a new temp folder.
            var env = await CoreWebView2Environment.CreateAsync(null, _profileFolder);
            await _web.EnsureCoreWebView2Async(env);
            _browserProcessId = (int)_web.CoreWebView2.BrowserProcessId;

            var settings = _web.CoreWebView2.Settings;
            settings.IsPasswordAutosaveEnabled = false; // the browser never stores your password
            settings.IsGeneralAutofillEnabled = false;

            // Keep the main page on https://*.roblox.com. (Roblox's page itself still loads
            // its own pictures, scripts and captcha as a normal browser would.)
            _web.CoreWebView2.NavigationStarting += (_, e) =>
            {
                if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || !RobloxHttp.IsAllowed(uri))
                    e.Cancel = true;
            };
            // No pop-up windows.
            _web.CoreWebView2.NewWindowRequested += (_, e) => e.Handled = true;

            _web.CoreWebView2.Navigate("https://www.roblox.com/login");
            _cookieCheck.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "Could not open the login window. Make sure the Microsoft Edge WebView2 Runtime is installed.\n\n" + ex.Message,
                "Login", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    /// <summary>Looks once a second for the .ROBLOSECURITY cookie.</summary>
    private async Task CheckForCookieAsync()
    {
        if (_web.CoreWebView2 == null || FoundCookie != null) return;

        var cookies = await _web.CoreWebView2.CookieManager.GetCookiesAsync("https://www.roblox.com");
        var auth = cookies.FirstOrDefault(c => c.Name == ".ROBLOSECURITY" && !string.IsNullOrEmpty(c.Value));
        if (auth == null) return;

        FoundCookie = auth.Value;
        _cookieCheck.Stop();
        DialogResult = DialogResult.OK;
        Close();
    }

    /// <summary>When the window closes: shut the browser down, then delete the temporary profile.</summary>
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _cookieCheck.Stop();
        _cookieCheck.Dispose();
        _web.Dispose();

        // Wait (up to 5 s) for the browser process to exit so its files are unlocked.
        try
        {
            if (_browserProcessId != 0)
                Process.GetProcessById(_browserProcessId).WaitForExit(5000);
        }
        catch (ArgumentException) { /* already exited */ }

        DeleteProfileFolder();
        base.OnFormClosed(e);
    }

    private void DeleteProfileFolder()
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                if (Directory.Exists(_profileFolder)) Directory.Delete(_profileFolder, recursive: true);
                return;
            }
            catch (IOException) { Thread.Sleep(300); }
            catch (UnauthorizedAccessException) { Thread.Sleep(300); }
        }
        // If it still cannot be deleted, MainForm removes leftovers at the next start.
    }

    /// <summary>Deletes any temporary login profiles left over from an earlier run.</summary>
    public static void CleanUpOldProfiles()
    {
        foreach (var dir in Directory.GetDirectories(Path.GetTempPath(), "MyRobloxLauncher-login-*"))
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* still in use, try next time */ }
        }
    }
}
