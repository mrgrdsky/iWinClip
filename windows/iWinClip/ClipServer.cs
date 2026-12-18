using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace IWinClip
{
    /// <summary>
    /// Minimal HTTP server on a plain TcpListener (HttpListener would need admin rights to listen on the network).
    ///   POST /clip  body = text / image / file, header X-Token -> sets the PC clipboard
    ///   GET  /clip  header X-Token                            -> returns the PC clipboard
    ///   GET  /ping                                            -> "iWinClip ok"
    ///   POST /pair/<one-time code>  body = {"name": phone name}    -> settings JSON with this phone's token
    /// </summary>
    sealed class ClipServer
    {
        const int MaxBody = 100 * 1024 * 1024;
        const int MaxHeader = 32 * 1024;
        static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        readonly Config cfg;
        readonly TcpListener listener;
        public event Action<string> Received;
        /// <summary>A phone was paired: its name.</summary>
        public event Action<string> Paired;

        public ClipServer(Config cfg)
        {
            this.cfg = cfg;
            listener = new TcpListener(IPAddress.Any, cfg.Port) { ExclusiveAddressUse = true };
        }

        /// <summary>Throws SocketException if the port is taken.</summary>
        public void Start()
        {
            listener.Start();
            Task.Run(AcceptLoop);
            Log.Info($"iWinClip {Version} listening on port {cfg.Port}");
        }

        public void Stop()
        {
            try { listener.Stop(); } catch { }
        }

        public static string Version =>
            typeof(ClipServer).Assembly.GetName().Version.ToString(3);

        async Task AcceptLoop()
        {
            while (true)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(); }
                catch (ObjectDisposedException) { return; }
                catch (SocketException) { return; }
                _ = Task.Run(() => HandleClient(client));
            }
        }

        // --- HTTP plumbing ---------------------------------------------------------------

        sealed class Request
        {
            public string Method, Path, Client;
            public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public byte[] Body = new byte[0];
            public string Header(string name) => Headers.TryGetValue(name, out var v) ? v : "";
        }

        sealed class Response
        {
            public int Status = 200;
            public byte[] Body = new byte[0];
            public string ContentType = "text/plain; charset=utf-8";
            public string FileName;
            public static Response Text(int status, string text) =>
                new Response { Status = status, Body = Encoding.UTF8.GetBytes(text) };
        }

        async Task HandleClient(TcpClient client)
        {
            using (client)
            {
                client.ReceiveTimeout = 30000;
                client.SendTimeout = 30000;
                var stream = client.GetStream();
                Response resp;
                try
                {
                    var req = await ReadRequest(stream, ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString());
                    if (req == null) return;
                    resp = await Route(req);
                }
                catch (HttpError e) { resp = Response.Text(e.Status, e.Message); }
                catch (Exception e)
                {
                    Log.Error("request failed", e);
                    resp = Response.Text(500, "server error");
                }
                try { await WriteResponse(stream, resp); } catch { }
            }
        }

        sealed class HttpError : Exception
        {
            public readonly int Status;
            public HttpError(int status, string msg) : base(msg) { Status = status; }
        }

        static async Task<Request> ReadRequest(NetworkStream stream, string client)
        {
            // Headers: read until CRLFCRLF.
            var head = new List<byte>(1024);
            var one = new byte[1];
            while (true)
            {
                int r = await stream.ReadAsync(one, 0, 1);
                if (r == 0) return null;
                head.Add(one[0]);
                int c = head.Count;
                if (c >= 4 && head[c - 4] == '\r' && head[c - 3] == '\n' && head[c - 2] == '\r' && head[c - 1] == '\n') break;
                if (c > MaxHeader) throw new HttpError(431, "headers too large");
            }
            var lines = Encoding.ASCII.GetString(head.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
            var first = lines[0].Split(' ');
            if (first.Length < 2) throw new HttpError(400, "bad request");
            var req = new Request { Method = first[0].ToUpperInvariant(), Path = first[1], Client = client };
            foreach (var line in lines.Skip(1))
            {
                int colon = line.IndexOf(':');
                if (colon > 0) req.Headers[line.Substring(0, colon).Trim()] = line.Substring(colon + 1).Trim();
            }

            if (req.Header("Expect").Equals("100-continue", StringComparison.OrdinalIgnoreCase))
            {
                var cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                await stream.WriteAsync(cont, 0, cont.Length);
            }

            if (req.Header("Transfer-Encoding").IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
                req.Body = await ReadChunked(stream);
            else if (long.TryParse(req.Header("Content-Length"), out long len) && len > 0)
            {
                if (len > MaxBody) throw new HttpError(413, "too large (max 100 MB)");
                req.Body = await ReadExactly(stream, (int)len);
            }
            return req;
        }

        static async Task<byte[]> ReadExactly(NetworkStream stream, int len)
        {
            var buf = new byte[len];
            int got = 0;
            while (got < len)
            {
                int r = await stream.ReadAsync(buf, got, len - got);
                if (r == 0) throw new HttpError(400, "connection closed early");
                got += r;
            }
            return buf;
        }

        static async Task<string> ReadLine(NetworkStream stream)
        {
            var sb = new StringBuilder();
            var one = new byte[1];
            while (true)
            {
                if (await stream.ReadAsync(one, 0, 1) == 0) throw new HttpError(400, "connection closed early");
                if (one[0] == '\n') return sb.ToString().TrimEnd('\r');
                sb.Append((char)one[0]);
                if (sb.Length > 1024) throw new HttpError(400, "bad chunk");
            }
        }

        static async Task<byte[]> ReadChunked(NetworkStream stream)
        {
            var body = new MemoryStream();
            while (true)
            {
                string sizeLine = (await ReadLine(stream)).Split(';')[0].Trim();
                int size = Convert.ToInt32(sizeLine, 16);
                if (size == 0)
                {
                    while ((await ReadLine(stream)).Length > 0) { } // trailers
                    return body.ToArray();
                }
                if (body.Length + size > MaxBody) throw new HttpError(413, "too large (max 100 MB)");
                var chunk = await ReadExactly(stream, size);
                body.Write(chunk, 0, chunk.Length);
                await ReadLine(stream);
            }
        }

        static async Task WriteResponse(NetworkStream stream, Response r)
        {
            string reason = r.Status switch
            {
                200 => "OK", 400 => "Bad Request", 401 => "Unauthorized", 403 => "Forbidden", 404 => "Not Found",
                413 => "Payload Too Large", 431 => "Request Header Fields Too Large", _ => "Error",
            };
            var sb = new StringBuilder();
            sb.Append($"HTTP/1.1 {r.Status} {reason}\r\n");
            sb.Append($"Content-Type: {r.ContentType}\r\n");
            sb.Append($"Content-Length: {r.Body.Length}\r\n");
            if (r.FileName != null)
            {
                string ascii = new string(r.FileName.Select(ch => ch < 128 && ch != '"' ? ch : '_').ToArray());
                sb.Append($"Content-Disposition: attachment; filename=\"{ascii}\"; filename*=UTF-8''{Uri.EscapeDataString(r.FileName)}\r\n");
            }
            sb.Append("Server: iWinClip\r\nConnection: close\r\n\r\n");
            var head = Encoding.ASCII.GetBytes(sb.ToString());
            await stream.WriteAsync(head, 0, head.Length);
            await stream.WriteAsync(r.Body, 0, r.Body.Length);
        }

        // --- Routes ----------------------------------------------------------------------

        async Task<Response> Route(Request req)
        {
            if (req.Method == "GET" && req.Path == "/ping") return Response.Text(200, "iWinClip ok");
            if (req.Method == "POST" && req.Path.StartsWith("/pair/")) return Pair(req);
            if (req.Path != "/clip") return Response.Text(404, "not found");
            var device = cfg.FindByToken(req.Header("X-Token"));
            if (device == null)
            {
                Log.Warn($"rejected {req.Method} from {req.Client} (bad token)");
                return Response.Text(401, Say(req, "Wrong token: scan the QR code on your PC again",
                                                   "Невірний токен: відскануй QR-код на ПК ще раз"));
            }
            cfg.Touch(device);
            if (req.Method == "POST") return await Receive(req);
            if (req.Method == "GET") return await Send(req);
            return Response.Text(404, "not found");
        }

        /// <summary>
        /// Message shown on the iPhone: in the phone's language (Accept-Language from Shortcuts),
        /// falling back to the PC's.
        /// </summary>
        static string Say(Request req, string en, string uk)
        {
            string lang = req.Header("Accept-Language").Trim().ToLowerInvariant();
            bool ukr = lang.Length > 0 ? lang.StartsWith("uk") : S.Uk;
            return ukr ? uk : en;
        }

        /// <summary>
        /// The pairing QR's shortcut calls this with the one-time code from the QR and the phone's name.
        /// The reply is exactly what the shortcut saves as iWinClip.txt.
        /// </summary>
        Response Pair(Request req)
        {
            string code = Uri.UnescapeDataString(req.Path.Substring("/pair/".Length));
            if (!cfg.TakePairCode(code))
            {
                Log.Warn($"rejected pairing from {req.Client} (old or used code)");
                return Response.Text(403, Say(req, "This code has expired: open iWinClip on your PC and scan the new code",
                                                   "Код застарів: відкрий iWinClip на ПК і відскануй новий код"));
            }
            string name = PhoneName(req.Body);
            var dev = cfg.AddDevice(name);
            Log.Info($"paired \"{name}\" from {req.Client}");
            Paired?.Invoke(name);
            // Plain text, not JSON: iOS names the saved file by type, and the shortcut reads iWinClip.txt.
            return Response.Text(200, cfg.SettingsJson(dev));
        }

        /// <summary>{"name": "..."} or plain text; recent iOS often says just "iPhone", so add the date.</summary>
        static string PhoneName(byte[] body)
        {
            string text = "";
            try { text = Encoding.UTF8.GetString(body).Trim(); } catch { }
            if (text.StartsWith("{"))
            {
                try
                {
                    var m = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(text);
                    text = m != null && m.TryGetValue("name", out var n) && n != null ? n.ToString().Trim() : "";
                }
                catch { text = ""; }
            }
            text = new string(text.Where(ch => !char.IsControl(ch)).ToArray());
            if (text.Length > 60) text = text.Substring(0, 60);
            if (text.Length == 0) text = "iPhone";
            if (Config.IsGenericName(text)) text += " · " + DateTime.Now.ToString("d MMM HH:mm", S.Culture);
            return text;
        }

        async Task<Response> Receive(Request req)
        {
            byte[] data = req.Body;
            if (data.Length == 0) return Response.Text(400, Say(req, "The clipboard is empty", "Буфер обміну порожній"));
            var (kind, ext) = Sniff(data, req.Header("Content-Type"));

            if (kind == "text")
            {
                string text = StrictUtf8.GetString(data);
                if (Rtf.IsRtf(text)) text = Rtf.ToText(text);
                NativeClipboard.SetText(text);
                Log.Info($"set text from {req.Client} ({text.Length} chars)");
                Received?.Invoke("text");
                return Response.Text(200, Say(req, "Text copied to PC", "Текст скопійовано на ПК"));
            }

            if (kind == "image")
            {
                try
                {
                    var (dib, png) = await StaWorker.Run(() => ImageCodec.ForClipboard(data, ext == ".png"));
                    var formats = new List<(uint, byte[])> { (NativeClipboard.CF_DIB, dib) };
                    if (png != null) formats.Add((NativeClipboard.CF_PNG, png));
                    NativeClipboard.SetFormats(formats);
                    Log.Info($"set image from {req.Client} ({ext}, {data.Length} bytes)");
                    Received?.Invoke("image");
                    return Response.Text(200, Say(req, "Image copied to PC", "Зображення скопійовано на ПК"));
                }
                catch (Exception e) when (!(e is IOException))
                {
                    // e.g. HEIC without the codec installed: deliver it as a file instead.
                    Log.Warn($"image decode failed ({ext}), saving as file: {e.Message}");
                }
            }

            string path = SaveFile(data, ext);
            NativeClipboard.SetFiles(new[] { path });
            Log.Info($"saved file from {req.Client}: {path} ({data.Length} bytes)");
            Received?.Invoke("file");
            string name = Path.GetFileName(path);
            return Response.Text(200, Say(req, "File copied to PC: " + name, "Файл скопійовано на ПК: " + name));
        }

        async Task<Response> Send(Request req)
        {
            switch (NativeClipboard.Kind())
            {
                case "text":
                    string text = NativeClipboard.GetText();
                    Log.Info($"sent text to {req.Client} ({text.Length} chars)");
                    return Response.Text(200, text);

                case "image":
                    byte[] png = NativeClipboard.GetBytes(NativeClipboard.CF_PNG);
                    if (png == null)
                    {
                        byte[] dib = NativeClipboard.GetBytes(NativeClipboard.CF_DIB);
                        if (dib != null) png = await StaWorker.Run(() => ImageCodec.DibToPng(dib));
                    }
                    if (png != null)
                    {
                        Log.Info($"sent image to {req.Client} ({png.Length} bytes)");
                        return new Response { Body = png, ContentType = "image/png", FileName = "clipboard.png" };
                    }
                    break;

                case "files":
                    string file = NativeClipboard.GetFiles().FirstOrDefault(File.Exists); // Shortcuts takes one file
                    if (file != null)
                    {
                        if (new FileInfo(file).Length > MaxBody)
                            return Response.Text(413, Say(req, "The file is too large (over 100 MB)", "Файл завеликий (понад 100 МБ)"));
                        Log.Info($"sent file to {req.Client}: {file}");
                        return new Response
                        {
                            Body = File.ReadAllBytes(file),
                            ContentType = System.Web.MimeMapping.GetMimeMapping(file),
                            FileName = Path.GetFileName(file),
                        };
                    }
                    break;
            }
            Log.Info($"sent empty clipboard to {req.Client}");
            return Response.Text(200, "");
        }

        // --- What did we receive? --------------------------------------------------------

        static readonly HashSet<string> HeicBrands = new HashSet<string>
            { "heic", "heix", "hevc", "hevx", "heim", "heis", "hevm", "hevs", "mif1", "msf1" };

        static bool StartsWith(byte[] d, params byte[] sig) => d.Length >= sig.Length && !sig.Where((b, i) => d[i] != b).Any();
        static bool StartsWith(byte[] d, string ascii) => StartsWith(d, Encoding.ASCII.GetBytes(ascii));

        public static (string kind, string ext) Sniff(byte[] d, string contentType)
        {
            if (StartsWith(d, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)) return ("image", ".png");
            if (StartsWith(d, 0xFF, 0xD8, 0xFF)) return ("image", ".jpg");
            if (StartsWith(d, "GIF87a") || StartsWith(d, "GIF89a")) return ("image", ".gif");
            if (StartsWith(d, "BM")) return ("image", ".bmp");
            if (StartsWith(d, "RIFF") && d.Length >= 12 && Encoding.ASCII.GetString(d, 8, 4) == "WEBP") return ("image", ".webp");
            if (StartsWith(d, 0x49, 0x49, 0x2A, 0x00) || StartsWith(d, 0x4D, 0x4D, 0x00, 0x2A)) return ("image", ".tiff");
            if (d.Length >= 12 && Encoding.ASCII.GetString(d, 4, 4) == "ftyp")
            {
                string brand = Encoding.ASCII.GetString(d, 8, 4);
                if (HeicBrands.Contains(brand)) return ("image", ".heic");
                if (brand == "avif" || brand == "avis") return ("image", ".avif");
                return brand == "qt  " ? ("file", ".mov") : ("file", ".mp4");
            }
            if (StartsWith(d, "%PDF")) return ("file", ".pdf");
            if (StartsWith(d, 0x50, 0x4B, 0x03, 0x04)) return ("file", ".zip");

            if (Array.IndexOf(d, (byte)0, 0, Math.Min(d.Length, 8192)) < 0)
            {
                try { StrictUtf8.GetString(d); return ("text", ""); }
                catch (DecoderFallbackException) { }
            }
            return ("file", ExtensionFor(contentType));
        }

        static string ExtensionFor(string contentType)
        {
            string mime = (contentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
            try
            {
                using var key = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"MIME\Database\Content Type\" + mime);
                if (key?.GetValue("Extension") is string ext && ext.StartsWith(".")) return ext;
            }
            catch { }
            return ".bin";
        }

        string SaveFile(byte[] data, string ext)
        {
            string name = "iwinclip-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string dir = cfg.FilesDir;
            string path = Path.Combine(dir, name + ext);
            for (int n = 1; File.Exists(path); n++) path = Path.Combine(dir, $"{name}-{n}{ext}");
            File.WriteAllBytes(path, data);
            return path;
        }
    }
}
