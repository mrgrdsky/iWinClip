using System;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace IWinClip
{
    /// <summary>"Image received" card in the corner. Never takes focus from the app you're pasting into.</summary>
    partial class Toast : Window
    {
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) };

        public Toast()
        {
            InitializeComponent();
            timer.Tick += (s, e) => { timer.Stop(); Hide(); };
            SourceInitialized += (s, e) =>
            {
                NativeWin.MakeNoActivate(this);
                if (NativeWin.RoundCornersSupported)
                {
                    NativeWin.SetCorners(this, NativeWin.CornerRound);
                    Frame.BorderThickness = new Thickness(0);
                }
            };
        }

        public void ShowFor(string kind) =>
            Show(kind == "image" ? Icons.Photo : kind == "file" ? Icons.Doc : Icons.Text, S.ReceivedTitle(kind), S.PressCtrlV);

        public void ShowPaired(string phone) => Show(Icons.Phone, S.PhoneConnected, phone);

        void Show(string icon, string title, string sub)
        {
            Theme.Apply(Resources, false);
            KindIcon.Data = icon;
            TitleText.Text = title;
            SubText.Text = sub;

            if (!IsVisible) Show();
            UpdateLayout();
            var size = NativeWin.PixelSize(this);
            var area = Forms.Screen.PrimaryScreen.WorkingArea;
            int margin = (int)(16 * System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX);
            NativeWin.MoveTo(this, area.Right - size.Width - margin, area.Bottom - size.Height - margin);

            timer.Stop();
            timer.Start();
        }
    }
}
