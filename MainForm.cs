namespace MyRobloxLauncher;

/// <summary>
/// The main window: account list, Add / Remove / Play buttons,
/// a box for the game link or Place ID, and the multiple-windows option.
/// Cookies are never shown here.
/// </summary>
public class MainForm : Form
{
    private readonly ListView _list = new()
    {
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        HideSelection = false,
        Dock = DockStyle.Fill,
    };
    private readonly ImageList _avatars = new() { ImageSize = new Size(48, 48), ColorDepth = ColorDepth.Depth32Bit };
    private readonly TextBox _gameBox = new() { Width = 360, PlaceholderText = "Game link or Place ID" };
    private readonly Button _addButton = new() { Text = "Add account", AutoSize = true };
    private readonly Button _removeButton = new() { Text = "Remove account", AutoSize = true };
    private readonly Button _playButton = new() { Text = "Play", AutoSize = true };
    private readonly CheckBox _multiBox = new() { Text = "Allow more than one Roblox window", AutoSize = true };

    public MainForm()
    {
        Text = "My Roblox Launcher";
        Width = 620;
        Height = 480;
        StartPosition = FormStartPosition.CenterScreen;

        _list.SmallImageList = _avatars;
        _list.Columns.Add("Username", 220);
        _list.Columns.Add("Display name", 200);
        _list.Columns.Add("Status", 140);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
        buttons.Controls.AddRange(new Control[] { _addButton, _removeButton });

        var playRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
        playRow.Controls.AddRange(new Control[] { _gameBox, _playButton, _multiBox });
        _multiBox.Margin = new Padding(3, 6, 3, 3);

        Controls.Add(_list);
        Controls.Add(buttons);
        Controls.Add(playRow);

        _addButton.Click += async (_, _) => await AddAccountAsync();
        _removeButton.Click += (_, _) => RemoveAccount();
        _playButton.Click += async (_, _) => await PlayAsync();
        _multiBox.CheckedChanged += (_, _) => ToggleMultiInstance();
        Load += async (_, _) => await RefreshListAsync();
        FormClosed += (_, _) => MultiInstance.TurnOff();
    }

    private Account? SelectedAccount => _list.SelectedItems.Count == 1 ? (Account)_list.SelectedItems[0].Tag! : null;

    /// <summary>Reloads the account list and checks, for each account, that its saved login still works.</summary>
    private async Task RefreshListAsync()
    {
        _list.Items.Clear();
        _avatars.Images.Clear();

        foreach (var account in AccountStore.Load())
        {
            var item = new ListViewItem(new[] { account.Username, account.DisplayName, "Checking..." })
            {
                Tag = account,
                ImageKey = account.UserId.ToString(),
            };
            _list.Items.Add(item);
        }

        // Work on a copy, because the list can change while we wait for Roblox to answer.
        foreach (var item in _list.Items.Cast<ListViewItem>().ToList())
        {
            if (item.ListView == null) continue; // removed meanwhile
            var account = (Account)item.Tag!;

            var avatar = await RobloxApi.GetAvatarAsync(account.UserId);
            if (avatar != null) _avatars.Images.Add(account.UserId.ToString(), avatar);

            try
            {
                string? cookie = AccountStore.GetCookie(account.UserId);
                bool ok = cookie != null && await RobloxApi.GetAccountAsync(cookie) != null;
                item.SubItems[2].Text = ok ? "Ready" : "Signed out - add again";
            }
            catch
            {
                item.SubItems[2].Text = "Could not check";
            }
        }
    }

    private async Task AddAccountAsync()
    {
        string? cookie;
        using (var login = new LoginForm())
        {
            login.ShowDialog(this);
            cookie = login.FoundCookie;
        }
        if (cookie == null) return; // window closed without logging in

        try
        {
            var account = await RobloxApi.GetAccountAsync(cookie);
            if (account == null)
            {
                MessageBox.Show(this, "Roblox did not accept the login. Please try again.", "Add account");
                return;
            }
            AccountStore.Save(account, cookie);
            await RefreshListAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not add the account: " + ex.Message, "Add account");
        }
    }

    private void RemoveAccount()
    {
        var account = SelectedAccount;
        if (account == null) { MessageBox.Show(this, "Pick an account first.", "Remove account"); return; }

        if (MessageBox.Show(this, $"Remove {account.Username} from this launcher?\n(Your Roblox account itself is not changed.)",
                "Remove account", MessageBoxButtons.YesNo) != DialogResult.Yes) return;

        AccountStore.Remove(account.UserId);
        _list.SelectedItems[0].Remove();
    }

    private async Task PlayAsync()
    {
        var account = SelectedAccount;
        if (account == null) { MessageBox.Show(this, "Pick an account first.", "Play"); return; }

        long? placeId = RobloxApi.ParsePlaceId(_gameBox.Text);
        if (placeId == null)
        {
            MessageBox.Show(this, "Paste a game link (https://www.roblox.com/games/...) or a Place ID number.", "Play");
            return;
        }

        _playButton.Enabled = false;
        try
        {
            string? cookie = AccountStore.GetCookie(account.UserId);
            if (cookie == null) { MessageBox.Show(this, "No saved login for this account. Add it again.", "Play"); return; }

            string ticket = await RobloxApi.GetAuthTicketAsync(cookie);
            RobloxApi.LaunchGame(ticket, placeId.Value);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not start Roblox: " + ex.Message, "Play");
        }
        finally
        {
            _playButton.Enabled = true;
        }
    }

    private void ToggleMultiInstance()
    {
        if (_multiBox.Checked)
        {
            if (!MultiInstance.TurnOn())
            {
                MessageBox.Show(this, "Close every Roblox window first, then tick this box again.", "Multiple windows");
                _multiBox.Checked = false;
            }
        }
        else
        {
            MultiInstance.TurnOff();
        }
    }
}
