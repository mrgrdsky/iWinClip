using System.Drawing;
using System.IO;
using System.Windows.Forms;
using QRCoder;

namespace IWinClip
{
    /// <summary>Pairing window: QR code for the iPhone Shortcut, plus manual settings.</summary>
    sealed class SetupForm : Form
    {
        const int TextWidth = 440;

        public SetupForm(Config cfg, Icon appIcon)
        {
            Text = S.SetupTitle;
            Icon = appIcon;
            Font = new Font("Segoe UI", 10f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            BackColor = Color.White;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(20);

            var root = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, RowCount = 2, Dock = DockStyle.Fill };

            var qr = new PictureBox
            {
                Image = MakeQr(cfg.PairingJson),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(280, 280),
                Margin = new Padding(0, 0, 24, 0),
            };

            var right = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
            right.Controls.Add(new Label
            {
                Text = S.SetupHeading,
                Font = new Font("Segoe UI Semibold", 14f),
                AutoSize = true,
                MaximumSize = new Size(TextWidth, 0),
                Margin = new Padding(0, 0, 0, 12),
            });
            right.Controls.Add(new Label
            {
                Text = S.SetupSteps,
                AutoSize = true,
                MaximumSize = new Size(TextWidth, 0),
            });

            var manual = new GroupBox
            {
                Text = S.Manual,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 20, 0, 0),
                Padding = new Padding(10, 6, 10, 10),
            };
            var fields = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Fill };
            AddField(fields, S.Address, cfg.HostUrl);
            AddField(fields, S.AddressIp, cfg.IpUrl);
            AddField(fields, S.Token, cfg.Token);
            manual.Controls.Add(fields);

            root.Controls.Add(qr, 0, 0);
            root.Controls.Add(right, 1, 0);
            root.Controls.Add(manual, 0, 1);
            root.SetColumnSpan(manual, 2);
            Controls.Add(root);

            Shown += (s, e) => ActiveControl = null; // no pre-selected text box
        }

        static void AddField(TableLayoutPanel t, string label, string value)
        {
            t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 12, 4) });
            t.Controls.Add(new TextBox
            {
                Text = value, ReadOnly = true, BackColor = Color.White, Width = 360,
                Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 8, 4),
            });
            var copy = new Button { Text = S.Copy, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 3, 0, 3) };
            copy.Click += (s, e) => { Clipboard.SetText(value); copy.Text = S.Copied; };
            t.Controls.Add(copy);
        }

        static Image MakeQr(string payload)
        {
            using var gen = new QRCodeGenerator();
            using var data = gen.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
            var png = new PngByteQRCode(data).GetGraphic(10);
            return Image.FromStream(new MemoryStream(png));
        }
    }
}
