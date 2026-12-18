using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Shapes;
using Forms = System.Windows.Forms;

namespace IWinClip
{
    /// <summary>Menu next to the clock, drawn by us (the standard Windows menu can't look like this).</summary>
    partial class TrayMenu : Window
    {
        bool closing;
        public bool StayOpen; // debug: screenshots without a real tray click

        public TrayMenu(string status, bool ok, Action connect, Action files, Action log, Action quit)
        {
            InitializeComponent();
            StatusText.Text = status;
            if (!ok) StatusDot.SetResourceReference(Shape.FillProperty, "Red");
            ConnectText.Text = S.ConnectIphone;
            FilesText.Text = S.ReceivedFiles;
            AutostartText.Text = S.StartWithWindows;
            LogText.Text = S.OpenLog;
            QuitText.Text = S.Quit;
            ConnectItem.IsEnabled = ok;
            UpdateCheck();

            ConnectItem.Click += (s, e) => Run(connect);
            FilesItem.Click += (s, e) => Run(files);
            LogItem.Click += (s, e) => Run(log);
            QuitItem.Click += (s, e) => Run(quit);
            AutostartItem.Click += (s, e) => { TrayApp.SetAutostart(!TrayApp.AutostartEnabled); UpdateCheck(); };

            Deactivated += (s, e) => { if (!StayOpen) SafeClose(); };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) SafeClose(); };

            SourceInitialized += (s, e) =>
            {
                Theme.Apply(Resources, false);
                NativeWin.MakeToolWindow(this);
                if (NativeWin.RoundCornersSupported)
                {
                    NativeWin.SetCorners(this, NativeWin.CornerRoundSmall);
                    Frame.BorderThickness = new Thickness(0); // Windows 11 draws its own border and shadow
                }
            };
        }

        void UpdateCheck() =>
            AutostartCheck.Visibility = TrayApp.AutostartEnabled ? Visibility.Visible : Visibility.Hidden;

        void Run(Action a)
        {
            SafeClose();
            a();
        }

        void SafeClose()
        {
            if (closing) return;
            closing = true;
            Close();
        }

        /// <summary>Opens next to the mouse pointer, kept inside the screen.</summary>
        public void ShowAtCursor()
        {
            var cursor = Forms.Cursor.Position;
            Show();
            UpdateLayout();
            var size = NativeWin.PixelSize(this);
            var area = Forms.Screen.FromPoint(cursor).WorkingArea;
            int x = Math.Max(area.Left, Math.Min(cursor.X - size.Width, area.Right - size.Width));
            int y = cursor.Y - size.Height;
            if (y < area.Top) y = cursor.Y;
            y = Math.Max(area.Top, Math.Min(y, area.Bottom - size.Height));
            NativeWin.MoveTo(this, x, y);
            NativeWin.SetForegroundWindow(NativeWin.Handle(this));
            Activate();
        }
    }
}
