using Microsoft.Win32;
using DiscordRPC;
using System.Diagnostics;
namespace VirtualBoxDiscordPresence;

public partial class Form1 : Form
{
    private readonly NotifyIcon trayIcon;
    private string selectedImageKey = "newvboxlogo";
    private readonly System.Windows.Forms.Timer refreshTimer;
    private const string StartupRunKey =
        @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValueName = "VirtualBoxDiscordPresence";
    private static readonly string SettingsFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "VirtualBoxDiscordPresence");
    private static readonly string LogoPreferencePath =
        Path.Combine(SettingsFolder, "logo.txt");
    private readonly DiscordRpcClient discord;

    public Form1()
    {
        InitializeComponent();
        LoadLogoPreference();
        discord = new DiscordRpcClient("1579630524035633162");
        discord.Initialize();
        var menu = new ContextMenuStrip();
        var startupOption = new ToolStripMenuItem("Open at startup")
        {
            CheckOnClick = true,
            Checked = IsStartupEnabled()
        };

        startupOption.Click += (sender, e) =>
        {
            var requestedState = startupOption.Checked;

            try
            {
                SetStartupEnabled(requestedState);
            }
            catch (Exception ex)
            {
                startupOption.Checked = !requestedState;


                MessageBox.Show(
                    $"could not change startup setting. please make a github issue with the error message below:\n\n{ex}",
                    "VirtualBox Presence startup error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                
            }
        };
        
        menu.Items.Add(startupOption);
        var iconMenu = new ToolStripMenuItem("Discord activity icon");
        var newLogoOption = new ToolStripMenuItem("New VirtualBox logo")
        {
            Checked = selectedImageKey == "newvboxlogo"
        };
        var oldLogoOption = new ToolStripMenuItem("Old VirtualBox logo")
        {
            Checked = selectedImageKey == "oldvboxlogo"
        };

        iconMenu.DropDownItems.Add(newLogoOption);
        iconMenu.DropDownItems.Add(oldLogoOption);

        newLogoOption.Click += (sender, e) =>
        {
            selectedImageKey = "newvboxlogo";
            newLogoOption.Checked = true;
            oldLogoOption.Checked = false;
            SaveLogoPreference();
            UpdateVmTooltip();
        };

        oldLogoOption.Click += (sender, e) =>
        {
            selectedImageKey = "oldvboxlogo";
            SaveLogoPreference();
            newLogoOption.Checked = false;
            oldLogoOption.Checked = true;
            UpdateVmTooltip();
        };

        menu.Items.Add(iconMenu);
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add("Exit", null, (sender, e) => Application.Exit());

        trayIcon = new NotifyIcon
        {
            Icon = new Icon(Path.Combine(AppContext.BaseDirectory, "tray-icon.ico")),
            Text = "VirtualBox Discord Presence",
            ContextMenuStrip = menu,
            Visible = true
        };

        UpdateVmTooltip();
        refreshTimer = new System.Windows.Forms.Timer();
        refreshTimer.Interval = 5000;
        refreshTimer.Tick += (sender, e) => UpdateVmTooltip();
        refreshTimer.Start();

        ShowInTaskbar = false;
        WindowState = FormWindowState.Minimized;
        Shown += (sender, e) => Hide();
        FormClosed += (sender, e) =>
        {
            refreshTimer.Dispose();
            trayIcon.Dispose();
            discord.Dispose();
        };
    }

    private void UpdateVmTooltip()
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = @"C:\Program Files\Oracle\VirtualBox\VBoxManage.exe",
            Arguments = "list runningvms",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
            RedirectStandardError = true,
        };

        using var process = Process.Start(startInfo);
        if (process is null)
            return;
        

        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        var firstLine = output
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();
        
        if (firstLine is null)
        {
            trayIcon.Text = "there is currently no VirtualBox VM running!";
            discord.ClearPresence();
            return;
        }

        var brace = firstLine.IndexOf('{');
        var namePart = brace >= 0 ? firstLine[..brace] : firstLine;
        var vmName = namePart.Trim().Trim('"').Trim('\'');
        discord.SetPresence(new RichPresence
        {
            Details = vmName,
            State = "Running",
            Assets = new Assets
            {
                LargeImageKey = selectedImageKey,
                LargeImageText = "Oracle VirtualBox"
            }
        });

        var tooltip = $"VirtualBox: {vmName} (Running)";
        trayIcon.Text = tooltip.Length <= 63 ? tooltip : tooltip[..63];
    }

    private void LoadLogoPreference()
    {
        if (!File.Exists(LogoPreferencePath))
            return;
        
        var savedChoice = File.ReadAllText(LogoPreferencePath).Trim();

        if (savedChoice == "newvboxlogo" || savedChoice == "oldvboxlogo")
            selectedImageKey = savedChoice;
    }

    private void SaveLogoPreference()
    {
       Directory.CreateDirectory(SettingsFolder);
       File.WriteAllText(LogoPreferencePath, selectedImageKey);
    }

    private static bool IsStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRunKey);
            var savedPath = key?.GetValue(StartupValueName) as string;
            var appPath = $"\"{Application.ExecutablePath}\"";

            return string.Equals(
                savedPath,
                appPath,
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"could not check startup setting. please make a github issue with the error message below:\n\n{ex}",
                "VirtualBox Presence startup error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return false;
        }
    }
    private static void SetStartupEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(StartupRunKey)
            ?? throw new InvalidOperationException("something happened when trying to access the registry key for startup. please make a github issue with the error message below:\n\n" +
                "Registry.CurrentUser.CreateSubKey returned null");
            
            if (enabled)
                key.SetValue(StartupValueName, $"\"{Application.ExecutablePath}\"");
            else
                key.DeleteValue(StartupValueName, false);
            
    }
}
