# My Roblox Launcher

A small Windows app to switch between your own Roblox accounts.

## What you need

- Windows 10 or 11
- .NET 8 SDK (to build): `winget install Microsoft.DotNet.SDK.8`
- Microsoft Edge WebView2 Runtime (already on Windows 11)
- The Roblox player installed normally from roblox.com

## Build and run

From this folder:

```
dotnet build -c Release
dotnet run -c Release
```

The program ends up in `bin\Release\net8.0-windows\MyRobloxLauncher.exe`.

## How to use

1. **Add account**: a login window opens on roblox.com. Log in as usual. When the login is done the window closes by itself and the account appears in the list.
2. **Play**: pick an account, paste a game link (`https://www.roblox.com/games/1818/...`) or a Place ID, and click Play.
3. **Allow more than one Roblox window**: tick this *before* any Roblox window is open. Untick (or close the app) to go back to normal. Roblox updates may stop this from working.
4. **Remove account**: deletes the saved login for that account from this PC. Your Roblox account itself is not changed. (To sign that session out everywhere, use "Log out of all other sessions" in Roblox's security settings.)

## Where your data is

`%AppData%\MyRobloxLauncher`

- `accounts.json`: user id, username, display name. No secrets.
- `cookies\<userId>.bin`: the login cookie, encrypted with Windows DPAPI (CurrentUser). Only your Windows user on this PC can decrypt it.

Login windows use a new temporary browser profile in `%TEMP%\MyRobloxLauncher-login-*`, deleted when the window closes (or at the next start if Windows still had it locked).

## Files

| File | What it does |
|---|---|
| `RobloxHttp.cs` | The only code that makes web requests. Refuses anything that is not HTTPS to `*.roblox.com` (plus avatar pictures from `*.rbxcdn.com`, without any cookie). |
| `AccountStore.cs` | Saves/loads accounts, encrypts cookies with DPAPI. |
| `RobloxApi.cs` | The Roblox calls: who am I, avatar, launch ticket, start Roblox. |
| `LoginForm.cs` | WebView2 login window with a temporary profile. |
| `MultiInstance.cs` | The "more than one window" option. |
| `MainForm.cs` | The main window. |

## Every web address the app contacts

Made by this app (all through `RobloxHttp.cs`):

| Address | Why | Sends your cookie? |
|---|---|---|
| `https://users.roblox.com/v1/users/authenticated` | Find out which account a login belongs to and check it still works | Yes |
| `https://auth.roblox.com/v1/authentication-ticket` | Get a one-time launch ticket when you press Play | Yes |
| `https://thumbnails.roblox.com/v1/users/avatar-headshot?...` | Get the address of the avatar picture | No |
| `https://tr.rbxcdn.com/...` (Roblox's image CDN) | Download the avatar picture | No |

Not made by this app's code, but caused by it:

- **Login window** (`https://www.roblox.com/login`): it is a real browser page, so Roblox's page loads its own files (images, scripts, the captcha) the same way Edge or Chrome would. The window refuses to go to any main page outside `https://*.roblox.com` and blocks pop-ups.
- **Roblox player**: after Play, the Roblox player you installed opens `https://www.roblox.com/Game/PlaceLauncher.ashx?...` and its own game servers, just as when you press Play on the website.
