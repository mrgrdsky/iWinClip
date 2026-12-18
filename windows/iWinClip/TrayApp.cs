using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace IWinClip
{
    /// <summary>Icon next to the clock; owns the server, the pairing window, the menu and the toast.</summary>
    sealed class TrayApp
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string AppName = "iWinClip";

        readonly Config cfg;
        readonly ClipServer server;
        readonly Forms.NotifyIcon icon;
        readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
        readonly string error;
        readonly Toast toast = new Toast();
        SetupWindow setup;
        TrayMenu menu;

        public TrayApp(string[] args)
        {
            cfg = Config.Load();
            server = new ClipServer(cfg);
            try { server.Start(); }
            catch (System.Net.Sockets.SocketException e)
            {
                error = S.PortBusy(cfg.Port);
                Log.Error("cannot start server", e);
            }

            icon = new Forms.NotifyIcon { Icon = LoadIcon(), Text = AppName, Visible = true };
            icon.MouseUp += (s, e) =>
            {
                if (e.Button == Forms.MouseButtons.Left) ShowSetup();
                else if (e.Button == Forms.MouseButtons.Right) ShowMenu();
            };
            server.Received += kind => ui.BeginInvoke((Action)(() => toast.ShowFor(kind)));
            server.Paired += name => ui.BeginInvoke((Action)(() => toast.ShowPaired(name)));

            // A second launch of the exe signals us to show the window.
            var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
            new Thread(() => { while (showEvent.WaitOne()) ui.BeginInvoke((Action)ShowSetup); }) { IsBackground = true }.Start();

            if (error != null)
                icon.ShowBalloonTip(5000, AppName, error, Forms.ToolTipIcon.Warning);
            else if (cfg.IsNew)
            {
                SetAutostart(true);
                ShowSetup();
            }

            // Debug switches for screenshots: --show-setup --show-menu --show-toast
            foreach (var a in args)
            {
                if (a == "--show-setup") ShowSetup();
                if (a == "--show-menu") ui.BeginInvoke((Action)(() => ShowMenu(stayOpen: true)), DispatcherPriority.ApplicationIdle);
                if (a == "--show-toast") ui.BeginInvoke((Action)(() => toast.ShowFor("image")), DispatcherPriority.ApplicationIdle);
                if (a == "--show-paired") ui.BeginInvoke((Action)(() => toast.ShowPaired("iPhone · 18 Dec 15:40")), DispatcherPriority.ApplicationIdle);
            }
        }

        string Status => error ?? S.Ready(cfg.HostName);

        void ShowSetup()
        {
            if (setup == null)
            {
                setup = new SetupWindow(cfg, error);
                setup.Closed += (s, e) => setup = null;
            }
            setup.Show();
            if (setup.WindowState == System.Windows.WindowState.Minimized) setup.WindowState = System.Windows.WindowState.Normal;
            setup.Activate();
        }

        void ShowMenu() => ShowMenu(false);

        void ShowMenu(bool stayOpen)
        {
            menu?.Close();
            menu = new TrayMenu(Status, error == null, ShowSetup, () => Open(cfg.FilesDir), () => Open(Log.LogPath), Quit) { StayOpen = stayOpen };
            menu.Closed += (s, e) => menu = null;
            menu.ShowAtCursor();
        }

        void Quit()
        {
            server.Stop();
            icon.Visible = false;
            icon.Dispose();
            System.Windows.Application.Current.Shutdown();
        }

        // --- Shared helpers -------------------------------------------------------------

        static Stream IconStream() => Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico");

        static System.Drawing.Icon LoadIcon()
        {
            using var s = IconStream();
            return s != null ? new System.Drawing.Icon(s, Forms.SystemInformation.SmallIconSize) : System.Drawing.SystemIcons.Application;
        }

        static ImageSource appIconImage;
        public static ImageSource AppIconImage
        {
            get
            {
                if (appIconImage != null) return appIconImage;
                using var s = IconStream();
                if (s == null) return null;
                var frames = BitmapDecoder.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
                BitmapFrame best = frames[0];
                foreach (var f in frames) if (f.PixelWidth > best.PixelWidth) best = f;
                best.Freeze();
                return appIconImage = best;
            }
        }

        public static void Open(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception e) { Log.Error("open failed: " + path, e); }
        }

        public static bool AutostartEnabled
        {
            get
            {
                using var k = Registry.CurrentUser.OpenSubKey(RunKey);
                return k?.GetValue(AppName) != null;
            }
        }

        public static void SetAutostart(bool on)
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) k.SetValue(AppName, $"\"{Forms.Application.ExecutablePath}\"");
            else k.DeleteValue(AppName, false);
        }
    }
}
