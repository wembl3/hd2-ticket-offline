using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("HD2 Offline Ticket Reader")]
[assembly: AssemblyDescription("Zero-network Steamworks AppTicket (553850) reader for Helldivers 2")]
[assembly: AssemblyProduct("HD2 Ticket Reader (Offline)")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

internal static class SteamNative
{
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool SetDllDirectory(string lpPathName);

    [DllImport("steam_api64.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int SteamAPI_InitFlat(byte[] pszInternalCheckInterfaceVersions);

    [DllImport("steam_api64.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int SteamAPI_Init();

    [DllImport("steam_api64.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void SteamAPI_Shutdown();

    [DllImport("steam_api64.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void SteamAPI_RunCallbacks();

    [DllImport("steam_api64.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr SteamAPI_SteamUser_v023();

    [DllImport("steam_api64.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr SteamAPI_SteamUser_v021();

    [DllImport("steam_api64.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern uint SteamAPI_ISteamUser_GetAuthSessionTicket(
        IntPtr self, byte[] pTicket, int cbMaxTicket, out uint pcbTicket, IntPtr pSteamNetworkingIdentity);

    public static string ReadAuthTicketHex(string gameBin)
    {
        Environment.CurrentDirectory = gameBin;
        File.WriteAllText(Path.Combine(gameBin, "steam_appid.txt"), "553850", Encoding.ASCII);
        SetDllDirectory(gameBin);

        int rc;
        try { rc = SteamAPI_InitFlat(new byte[1024]); }
        catch (EntryPointNotFoundException) { rc = (SteamAPI_Init() != 0) ? 0 : 1; }
        if (rc != 0)
            throw new InvalidOperationException("SteamAPI init failed (rc=" + rc + "). Make sure Steam is running.");

        IntPtr user;
        try { user = SteamAPI_SteamUser_v023(); }
        catch (EntryPointNotFoundException) { user = SteamAPI_SteamUser_v021(); }
        if (user == IntPtr.Zero)
            throw new InvalidOperationException("SteamUser interface unavailable.");

        byte[] ticketBuf = new byte[2048];
        uint ticketLen;
        uint handle = SteamAPI_ISteamUser_GetAuthSessionTicket(user, ticketBuf, ticketBuf.Length, out ticketLen, IntPtr.Zero);
        try { for (int i = 0; i < 6 && ticketLen == 0; i++) { SteamAPI_RunCallbacks(); Thread.Sleep(100); } } catch { }
        if (handle == 0 || ticketLen == 0)
            throw new InvalidOperationException("GetAuthSessionTicket failed (len=" + ticketLen + ").");

        var sb = new StringBuilder((int)ticketLen * 2);
        for (int i = 0; i < ticketLen; i++) sb.Append(ticketBuf[i].ToString("X2"));
        return sb.ToString();
    }
}

internal sealed class ReaderWindow : Form
{
    private readonly Label _titleLabel;
    private readonly Label _bodyLabel;
    private readonly TextBox _ticketBox;
    private readonly Button _copyBtn;
    private readonly Button _closeBtn;
    private Process _child;
    private string _gameBin;
    private bool _hadAppId = true;

    public ReaderWindow()
    {
        Text = "HD2 Offline Ticket Reader (Zero Network)";
        ClientSize = new Size(520, 275);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(18, 24, 36);
        ForeColor = Color.FromArgb(236, 240, 248);

        _titleLabel = new Label
        {
            Text = "Reading Steam AppTicket (553850)...",
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(245, 197, 24),
            Location = new Point(20, 18),
            Size = new Size(480, 26)
        };
        _bodyLabel = new Label
        {
            Text = "Locating Helldivers 2 (steam_api64.dll) locally. This program makes zero network requests.",
            Font = new Font("Segoe UI", 9.2f),
            ForeColor = Color.FromArgb(203, 213, 225),
            Location = new Point(20, 50),
            Size = new Size(480, 44)
        };
        _ticketBox = new TextBox
        {
            ReadOnly = true,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(10, 14, 23),
            ForeColor = Color.FromArgb(110, 231, 183),
            Font = new Font("Consolas", 8.5f),
            Location = new Point(20, 102),
            Size = new Size(480, 105),
            Text = "Waiting for Steam..."
        };
        _copyBtn = new Button
        {
            Text = "Copy Ticket",
            Enabled = false,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(14, 116, 144),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Location = new Point(20, 222),
            Size = new Size(150, 34)
        };
        _copyBtn.FlatAppearance.BorderColor = Color.FromArgb(34, 211, 238);
        _copyBtn.Click += delegate
        {
            if (!string.IsNullOrEmpty(_ticketBox.Text))
            {
                Clipboard.SetText(_ticketBox.Text);
                _bodyLabel.Text = "Copied! Paste the token on the order page, wait until delivery starts, then click Close.";
            }
        };
        _closeBtn = new Button
        {
            Text = "Close & Free Steam",
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Location = new Point(340, 222),
            Size = new Size(160, 34)
        };
        _closeBtn.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
        _closeBtn.Click += delegate { Close(); };

        Controls.AddRange(new Control[] { _titleLabel, _bodyLabel, _ticketBox, _copyBtn, _closeBtn });
        Shown += delegate { new Thread(ReadFlow) { IsBackground = true }.Start(); };
        FormClosing += delegate { StopChild(); };
    }

    private void StopChild()
    {
        if (_child != null)
        {
            try { _child.StandardInput.WriteLine("DONE"); _child.WaitForExit(1500); } catch { }
            try { if (!_child.HasExited) _child.Kill(); } catch { }
            _child = null;
        }
        Program.CleanupAppId(_gameBin, _hadAppId);
    }

    private void ReadFlow()
    {
        try
        {
            _gameBin = Program.FindGameBin();
            if (_gameBin == null)
                throw new InvalidOperationException("Helldivers 2 (steam_api64.dll) not found. Make sure the game is installed and Steam is running.");

            _hadAppId = File.Exists(Path.Combine(_gameBin, "steam_appid.txt"));
            var psi = new ProcessStartInfo
            {
                FileName = Assembly.GetExecutingAssembly().Location,
                Arguments = "--ticket \"" + _gameBin + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardInput = true
            };
            _child = Process.Start(psi);
            string ticketHex = null;
            string childErr = null;
            while (!_child.StandardOutput.EndOfStream)
            {
                string line = _child.StandardOutput.ReadLine();
                if (line != null && line.StartsWith("TICKET:", StringComparison.Ordinal))
                {
                    ticketHex = line.Substring(7).Trim();
                    break;
                }
                if (line != null && line.StartsWith("ERR:", StringComparison.Ordinal))
                {
                    childErr = line.Substring(4).Trim();
                    break;
                }
            }
            if (!string.IsNullOrEmpty(childErr))
                throw new InvalidOperationException(childErr);
            if (string.IsNullOrEmpty(ticketHex))
                throw new InvalidOperationException("SteamAPI returned an empty ticket.");

            BeginInvoke((Action)delegate
            {
                _ticketBox.Text = ticketHex;
                _copyBtn.Enabled = true;
                try { Clipboard.SetText(ticketHex); } catch { }
                _titleLabel.Text = "AppTicket Ready & Copied to Clipboard!";
                _titleLabel.ForeColor = Color.FromArgb(52, 211, 153);
                _bodyLabel.Text = "Paste the token into the order page on hd2.mophie.tech. Keep this window open until delivery starts, then click Close.";
            });
        }
        catch (Exception ex)
        {
            StopChild();
            BeginInvoke((Action)delegate
            {
                _titleLabel.Text = "Failed to Read AppTicket";
                _titleLabel.ForeColor = Color.FromArgb(248, 113, 113);
                _ticketBox.Text = ex.Message;
                _bodyLabel.Text = "Ensure Steam is running and signed in, Helldivers 2 is installed, and the game itself is closed.";
            });
        }
    }
}

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--ticket")
            return RunTicketChild(args[1]);

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new ReaderWindow());
        return 0;
    }

    private static int RunTicketChild(string gameBin)
    {
        try
        {
            string ticket = SteamNative.ReadAuthTicketHex(gameBin);
            Console.Out.WriteLine("TICKET:" + ticket);
            Console.Out.Flush();
            Console.In.ReadLine();
            try { SteamNative.SteamAPI_Shutdown(); } catch { }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Out.WriteLine("ERR:" + ex.Message);
            Console.Out.Flush();
            return 1;
        }
    }

    public static void CleanupAppId(string gameBin, bool hadAppId)
    {
        try
        {
            if (!hadAppId && !string.IsNullOrEmpty(gameBin))
            {
                string f = Path.Combine(gameBin, "steam_appid.txt");
                if (File.Exists(f)) File.Delete(f);
            }
        }
        catch { }
    }

    public static string FindGameBin()
    {
        string steamPath = null;
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
            if (key != null) steamPath = key.GetValue("SteamPath") as string;
        if (string.IsNullOrEmpty(steamPath)) steamPath = @"C:\Program Files (x86)\Steam";

        var libs = new List<string> { steamPath };
        string vdf = Path.Combine(steamPath, @"steamapps\libraryfolders.vdf");
        if (File.Exists(vdf))
        {
            foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        }

        foreach (string lib in libs)
        {
            string bin = Path.Combine(lib, @"steamapps\common\Helldivers 2\bin");
            if (File.Exists(Path.Combine(bin, "steam_api64.dll")))
                return bin;
        }
        return null;
    }
}
