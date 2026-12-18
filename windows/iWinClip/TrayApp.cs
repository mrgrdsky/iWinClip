using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace IWinClip
{
    /// <summary>Icon next to the clock; owns the server and the setup window.</summary>
    sealed class TrayApp : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string AppName = "iWinClip";

        readonly Config cfg;
        readonly ClipServer server;
        readonly NotifyIcon icon;
        readonly Control ui; // to get back onto the UI thread
        readonly string error;
        SetupForm setup;

        public TrayApp()
        {
            ui = new Control();
            ui.CreateControl();

            cfg = Config.Load();
            server = new ClipServer(cfg);
            try { server.Start(); }
            catch (System.Net.Sockets.SocketException e)
            {
                error = S.PortBusy(cfg.Port);
                Log.Error("cannot start server", e);
            }

            var menu = new ContextMenuStrip();
            var status = new ToolStripMenuItem(error ?? S.Running(cfg.HostUrl.Replace("/clip", ""))) { Enabled = false };
            var connect = new ToolStripMenuItem(S.ConnectIphone, null, (s, e) => ShowSetup()) { Enabled = error == null };
            connect.Font = new Font(connect.Font, FontStyle.Bold);
            var autostart = new ToolStripMenuItem(S.StartWithWindows) { Checked = AutostartEnabled };
            autostart.Click += (s, e) => { SetAutostart(!AutostartEnabled); autostart.Checked = AutostartEnabled; };
            menu.Items.AddRange(new ToolStripItem[]
            {
                status,
                new ToolStripSeparator(),
                connect,
                new ToolStripMenuItem(S.OpenFiles, null, (s, e) => Open(cfg.FilesDir)),
                autostart,
                new ToolStripMenuItem(S.OpenLog, null, (s, e) => Open(Log.LogPath)),
                new ToolStripSeparator(),
                new ToolStripMenuItem(S.Quit, null, (s, e) => Quit()),
            });

            icon = new NotifyIcon
            {
                Icon = LoadIcon(),
                Text = AppName,
                ContextMenuStrip = menu,
                Visible = true,
            };
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left && error == null) ShowSetup(); };
            server.Received += kind => ui.BeginInvoke((Action)(() =>
                icon.ShowBalloonTip(1500, AppName, S.Received(kind), ToolTipIcon.None)));

            // A second launch of the exe signals us to show the window.
            var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
            new Thread(() =>
            {
                while (showEvent.WaitOne()) ui.BeginInvoke((Action)ShowSetup);
            }) { IsBackground = true }.Start();

            if (error != null)
                icon.ShowBalloonTip(5000, AppName, error, ToolTipIcon.Warning);
            else if (cfg.IsNew)
            {
                SetAutostart(true);
                autostart.Checked = true;
                ShowSetup();
            }
        }

        void ShowSetup()
        {
            if (error != null) { icon.ShowBalloonTip(5000, AppName, error, ToolTipIcon.Warning); return; }
            if (setup == null || setup.IsDisposed) setup = new SetupForm(cfg, icon.Icon);
            setup.Show();
            setup.WindowState = FormWindowState.Normal;
            setup.Activate();
        }

        static Icon LoadIcon()
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico");
            return s != null ? new Icon(s, SystemInformation.SmallIconSize) : SystemIcons.Application;
        }

        static void Open(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception e) { Log.Error("open failed: " + path, e); }
        }

        static bool AutostartEnabled
        {
            get
            {
                using var k = Registry.CurrentUser.OpenSubKey(RunKey);
                return k?.GetValue(AppName) != null;
            }
        }

        static void SetAutostart(bool on)
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) k.SetValue(AppName, $"\"{Application.ExecutablePath}\"");
            else k.DeleteValue(AppName, false);
        }

        void Quit()
        {
            server.Stop();
            icon.Visible = false;
            icon.Dispose();
            ExitThread();
        }
    }
}
