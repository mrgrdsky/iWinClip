using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using QRCoder;

namespace IWinClip
{
    /// <summary>Pairing window: QR code for the iPhone Shortcut, a few settings, manual setup values.</summary>
    partial class SetupWindow : Window
    {
        readonly Config cfg;
        readonly string error;
        bool glass;

        public SetupWindow(Config cfg, string error)
        {
            this.cfg = cfg;
            this.error = error;
            InitializeComponent();
            Title = S.WindowTitle;
            Icon = TrayApp.AppIconImage;
            FontFamily = (FontFamily)FindResource("UiFont");

            Heading.Text = S.Heading;
            Subheading.Text = S.Subheading;
            Step1.Text = S.Step1;
            Step2.Text = S.Step2;
            Step3.Text = S.Step3;
            AutostartLabel.Text = S.StartWithWindows;
            FilesLabel.Text = S.ReceivedFiles;
            ManualLabel.Text = S.Manual;
            DoneButton.Content = S.Done;

            AddSegment.Content = S.AddShortcut;
            GetSegment.Content = S.FromPc;
            ConnectSegment.Content = S.Connect;
            bool haveLink = !string.IsNullOrEmpty(cfg.ShortcutLink);
            if (haveLink)
            {
                Segments.Visibility = Visibility.Visible;
                Step1.Text = S.Step1Add;
                AddSegment.Checked += (s, e) => ShowQr(QrKind.Shortcut);
                ConnectSegment.Checked += (s, e) => ShowQr(QrKind.Connect);
                if (!string.IsNullOrEmpty(cfg.GetShortcutLink))
                {
                    GetSegment.Visibility = Visibility.Visible;
                    GetSegment.Checked += (s, e) => ShowQr(QrKind.GetShortcut);
                }
            }

            if (error == null)
            {
                ShowQr(QrKind.Connect);
                StatusText.Text = S.Ready(cfg.HostName);
            }
            else
            {
                StatusText.Text = error;
                StatusDot.SetResourceReference(Shape.FillProperty, "Red");
            }

            BuildManualPanel();
            Autostart.IsChecked = TrayApp.AutostartEnabled;
            Autostart.Click += (s, e) => { TrayApp.SetAutostart(Autostart.IsChecked == true); Autostart.IsChecked = TrayApp.AutostartEnabled; };
            Activated += (s, e) => Autostart.IsChecked = TrayApp.AutostartEnabled; // tray menu may have changed it

            CloseButton.Click += (s, e) => Close();
            DoneButton.Click += (s, e) => Close();
            // Step 1: with a shortcut link, show its QR; otherwise open the build guide.
            GuideButton.Click += (s, e) =>
            {
                if (haveLink) AddSegment.IsChecked = true;
                else TrayApp.Open(S.GuideUrl);
            };
            FilesButton.Click += (s, e) => TrayApp.Open(cfg.FilesDir);
            ManualButton.Click += (s, e) => ToggleManual();
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { } };

            SourceInitialized += (s, e) =>
            {
                NativeWin.HideSystemButtons(this);
                glass = NativeWin.TryMica(this);
                NativeWin.SetCorners(this, NativeWin.CornerRound);
                ApplyTheme();
            };
            // Growing (Manual setup) must not push the bottom under the taskbar.
            SizeChanged += (s, e) =>
            {
                var area = SystemParameters.WorkArea;
                if (Top + ActualHeight > area.Bottom - 8) Top = Math.Max(area.Top + 8, area.Bottom - 8 - ActualHeight);
            };
            Theme.Changed += OnThemeChanged;
            Closed += (s, e) => Theme.Changed -= OnThemeChanged;
        }

        void OnThemeChanged() => Dispatcher.BeginInvoke((Action)ApplyTheme);

        void ApplyTheme()
        {
            Theme.Apply(Resources, glass);
            NativeWin.SetDarkFrame(this, Theme.Dark);
        }

        enum QrKind { Shortcut, GetShortcut, Connect }

        void ShowQr(QrKind kind)
        {
            if (error != null) return;
            Qr.Source = MakeQr(kind == QrKind.Shortcut ? cfg.ShortcutLink
                             : kind == QrKind.GetShortcut ? cfg.GetShortcutLink
                             : cfg.PairingUrl);
            Subheading.Text = kind == QrKind.Shortcut ? S.SubheadingAdd
                            : kind == QrKind.GetShortcut ? S.SubheadingGet
                            : S.Subheading;
        }

        void ToggleManual()
        {
            bool open = ManualPanel.Visibility != Visibility.Visible;
            ManualPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            ChevronTurn.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(open ? 90 : 0, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase() });
            ManualButton.Tag = open ? null : "0,0,12,12";
        }

        void BuildManualPanel()
        {
            AddValue(S.Address, cfg.HostUrl);
            AddValue(S.AddressIp, cfg.IpUrl);
            AddValue(S.Token, cfg.Token);
        }

        void AddValue(string label, string value)
        {
            var caption = new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 2) };
            caption.SetResourceReference(StyleProperty, "Caption");

            var box = new TextBox { Text = value, VerticalAlignment = VerticalAlignment.Center };
            box.SetResourceReference(StyleProperty, "ValueBox");

            var icon = new IconView { Data = Icons.Copy, Width = 13, Height = 13, Thickness = 2 };
            icon.SetResourceReference(IconView.StrokeProperty, "Secondary");
            var copy = new Button { Content = icon, Width = 24, Height = 24, ToolTip = S.Copied, Margin = new Thickness(8, 0, 0, 0) };
            copy.SetResourceReference(StyleProperty, "CircleButton");
            copy.Click += (s, e) =>
            {
                try { NativeClipboard.SetText(value); } catch (Exception ex) { Log.Error("copy failed", ex); return; }
                icon.Data = Icons.Check;
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                t.Tick += (_, __) => { icon.Data = Icons.Copy; t.Stop(); };
                t.Start();
            };

            var row = new DockPanel();
            DockPanel.SetDock(copy, Dock.Right);
            row.Children.Add(copy);
            row.Children.Add(box);
            ManualPanel.Children.Add(caption);
            ManualPanel.Children.Add(row);
        }

        static BitmapSource MakeQr(string payload)
        {
            using var gen = new QRCodeGenerator();
            // ECC L keeps the code less dense: it's read off a screen, not printed.
            using var data = gen.CreateQrCode(payload, QRCodeGenerator.ECCLevel.L);
            byte[] png = new PngByteQRCode(data).GetGraphic(8, drawQuietZones: false);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = new MemoryStream(png);
            img.EndInit();
            img.Freeze();
            return img;
        }
    }
}
