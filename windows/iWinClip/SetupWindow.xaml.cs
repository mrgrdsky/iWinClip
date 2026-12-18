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
        QrKind shown = QrKind.Connect;
        // A pairing code lasts 10 minutes: show a fresh one well before that while the window is open.
        readonly System.Windows.Threading.DispatcherTimer qrRefresh =
            new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(4) };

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
            PhonesLabel.Text = S.Phones;
            BuildPhones();
            cfg.DevicesChanged += OnDevicesChanged;
            Closed += (s, e) => { cfg.DevicesChanged -= OnDevicesChanged; qrRefresh.Stop(); };
            qrRefresh.Tick += (s, e) => { if (shown == QrKind.Connect) ShowQr(QrKind.Connect); };
            qrRefresh.Start();
            Autostart.IsChecked = TrayApp.AutostartEnabled;
            Autostart.Click += (s, e) => { TrayApp.SetAutostart(Autostart.IsChecked == true); Autostart.IsChecked = TrayApp.AutostartEnabled; };
            Activated += (s, e) =>
            {
                Autostart.IsChecked = TrayApp.AutostartEnabled; // tray menu may have changed it
                BuildPhones(); // "last used" times
            };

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

        // After a pairing: the old code is used up, so show a new one, and list the new phone.
        void OnDevicesChanged() => Dispatcher.BeginInvoke((Action)(() =>
        {
            BuildPhones();
            if (shown == QrKind.Connect) ShowQr(QrKind.Connect);
        }));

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
            shown = kind;
            Qr.Source = MakeQr(kind == QrKind.Shortcut ? cfg.ShortcutLink
                             : kind == QrKind.GetShortcut ? cfg.GetShortcutLink
                             : cfg.PairingUrl(cfg.NewPairCode()));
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
            // Every phone gets its own token by scanning the QR; a manual setup asks for one.
            var create = new Button { Content = S.NewToken, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 2) };
            create.SetResourceReference(StyleProperty, "PillButton");
            create.Click += (s, e) =>
            {
                var dev = cfg.AddDevice(S.ManualDevice);
                ManualPanel.Children.Remove(create);
                AddValue(S.Token, dev.Token);
            };
            ManualPanel.Children.Add(create);
        }

        void BuildPhones()
        {
            var list = cfg.Devices;
            PhonesList.Children.Clear();
            var vis = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            PhonesLabel.Visibility = PhonesCard.Visibility = vis;
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0)
                {
                    var sep = new Border();
                    sep.SetResourceReference(StyleProperty, "RowSeparator");
                    PhonesList.Children.Add(sep);
                }
                PhonesList.Children.Add(PhoneRow(list[i]));
            }
        }

        UIElement PhoneRow(Device dev)
        {
            var row = new DockPanel { Margin = new Thickness(14, 8, 12, 8), Background = Brushes.Transparent };

            // × first; clicking it turns it into a red "Disconnect" that has to be clicked again.
            var x = new IconView { Data = Icons.Close, Width = 10, Height = 10, Thickness = 2.4 };
            x.SetResourceReference(IconView.StrokeProperty, "Secondary");
            var ask = new Button { Content = x, Width = 22, Height = 22, ToolTip = S.DisconnectHint, VerticalAlignment = VerticalAlignment.Center };
            ask.SetResourceReference(StyleProperty, "CircleButton");
            var confirm = new Button { Content = S.Disconnect, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            confirm.SetResourceReference(StyleProperty, "DangerPill");
            ask.Click += (s, e) => { ask.Visibility = Visibility.Collapsed; confirm.Visibility = Visibility.Visible; };
            confirm.Click += (s, e) => cfg.RemoveDevice(dev.Id);
            row.MouseLeave += (s, e) => { confirm.Visibility = Visibility.Collapsed; ask.Visibility = Visibility.Visible; };
            var right = new Grid();
            right.Children.Add(ask);
            right.Children.Add(confirm);
            DockPanel.SetDock(right, Dock.Right);
            row.Children.Add(right);

            var icon = new IconView { Data = Icons.Phone, Width = 18, Height = 18, Margin = new Thickness(3, 0, 15, 0), VerticalAlignment = VerticalAlignment.Center };
            icon.SetResourceReference(IconView.StrokeProperty, "Secondary");
            row.Children.Add(icon);

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var name = new TextBlock { Text = dev.Legacy ? S.EarlierPhones : dev.Name, TextTrimming = TextTrimming.CharacterEllipsis };
            name.SetResourceReference(StyleProperty, "Body");
            var seen = new TextBlock { Text = S.LastUsed(dev.LastSeen), FontSize = 12 };
            seen.SetResourceReference(StyleProperty, "Caption");
            text.Children.Add(name);
            text.Children.Add(seen);
            row.Children.Add(text);
            return row;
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
