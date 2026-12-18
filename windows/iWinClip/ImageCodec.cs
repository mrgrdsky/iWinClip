using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace IWinClip
{
    /// <summary>Runs work on one background STA thread: WPF imaging refuses MTA thread-pool threads.</summary>
    static class StaWorker
    {
        static readonly BlockingCollection<Action> Queue = new BlockingCollection<Action>();

        static StaWorker()
        {
            var t = new Thread(() => { foreach (var a in Queue.GetConsumingEnumerable()) a(); })
            {
                IsBackground = true,
                Name = "iWinClip image worker",
            };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        public static Task<T> Run<T>(Func<T> fn)
        {
            var tcs = new TaskCompletionSource<T>();
            Queue.Add(() =>
            {
                try { tcs.SetResult(fn()); }
                catch (Exception e) { tcs.SetException(e); }
            });
            return tcs.Task;
        }
    }

    /// <summary>Image decoding with Windows' own codecs (PNG, JPEG, GIF, BMP, TIFF, WebP, HEIC...). Call on StaWorker.</summary>
    static class ImageCodec
    {
        /// <summary>Returns CF_DIB bytes, plus PNG bytes if the image has transparency.</summary>
        public static (byte[] dib, byte[] png) ForClipboard(byte[] data, bool isPng)
        {
            var decoder = BitmapDecoder.Create(new MemoryStream(data), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            BitmapFrame frame = decoder.Frames[0];
            BitmapSource src = frame;

            // Camera photos store rotation in metadata instead of rotating pixels.
            int angle = Orientation(frame) switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 };
            if (angle != 0) src = new TransformedBitmap(src, new RotateTransform(angle));

            byte[] png = null;
            if (HasAlpha(frame))
            {
                // PNG keeps transparency (browsers, Office, Discord, Telegram)...
                png = isPng && angle == 0 ? data : Encode(new PngBitmapEncoder(), new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0));
                // ...and the plain bitmap gets a white background instead of black.
                int w = src.PixelWidth, h = src.PixelHeight;
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));
                    dc.DrawImage(src, new Rect(0, 0, w, h));
                }
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(visual);
                src = rtb;
            }

            // Uncompressed bitmap: fast even for 24 MP photos (PNG encoding would take seconds).
            byte[] bmp = Encode(new BmpBitmapEncoder(), new FormatConvertedBitmap(src, PixelFormats.Bgr24, null, 0));
            return (bmp.Skip(14).ToArray(), png); // CF_DIB = .bmp without its 14-byte file header
        }

        /// <summary>CF_DIB from the clipboard -> PNG file bytes.</summary>
        public static byte[] DibToPng(byte[] dib)
        {
            int headerSize = BitConverter.ToInt32(dib, 0);
            int bitCount = BitConverter.ToInt16(dib, 14);
            int compression = headerSize >= 20 ? BitConverter.ToInt32(dib, 16) : 0;
            int colorsUsed = headerSize >= 36 ? BitConverter.ToInt32(dib, 32) : 0;
            int colors = colorsUsed != 0 ? colorsUsed : (bitCount <= 8 ? 1 << bitCount : 0);
            int masks = headerSize == 40 ? (compression == 3 ? 12 : compression == 6 ? 16 : 0) : 0;
            int offset = 14 + headerSize + masks + colors * 4;

            var file = new byte[14 + dib.Length];
            file[0] = (byte)'B'; file[1] = (byte)'M';
            BitConverter.GetBytes(file.Length).CopyTo(file, 2);
            BitConverter.GetBytes(offset).CopyTo(file, 10);
            Buffer.BlockCopy(dib, 0, file, 14, dib.Length);

            var frame = BitmapDecoder.Create(new MemoryStream(file), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            return Encode(new PngBitmapEncoder(), frame);
        }

        static byte[] Encode(BitmapEncoder encoder, BitmapSource src)
        {
            encoder.Frames.Add(BitmapFrame.Create(src));
            var ms = new MemoryStream();
            encoder.Save(ms);
            return ms.ToArray();
        }

        static int Orientation(BitmapFrame frame)
        {
            if (!(frame.Metadata is BitmapMetadata md)) return 1;
            foreach (var q in new[] { "System.Photo.Orientation", "/app1/ifd/{ushort=274}", "/ifd/{ushort=274}" })
            {
                try
                {
                    var v = md.GetQuery(q);
                    if (v != null) return Convert.ToInt32(v);
                }
                catch { }
            }
            return 1;
        }

        static bool HasAlpha(BitmapFrame f)
        {
            var pf = f.Format;
            if (pf == PixelFormats.Bgra32 || pf == PixelFormats.Pbgra32 || pf == PixelFormats.Rgba64 ||
                pf == PixelFormats.Prgba64 || pf == PixelFormats.Rgba128Float || pf == PixelFormats.Prgba128Float)
                return true;
            return f.Palette != null && f.Palette.Colors.Any(c => c.A < 255);
        }
    }
}
