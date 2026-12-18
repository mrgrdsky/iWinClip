using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace IWinClip
{
    /// <summary>A paired phone (or a manual setup) with its own token.</summary>
    public sealed class Device
    {
        public string Id, Name, Token;
        public DateTime Created;
        public DateTime? LastSeen;
        /// <summary>The single shared token of earlier versions, kept so phones paired before keep working.</summary>
        public bool Legacy;
    }

    /// <summary>%APPDATA%\iWinClip\config.json. Unknown keys are kept when it's saved.</summary>
    public sealed class Config
    {
        public static readonly string DataDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "iWinClip");
        public static readonly string ConfigPath = Path.Combine(DataDir, "config.json");

        public int Port = 8765;
        public string SaveDir;
        public bool IsNew;

        readonly object gate = new object();
        readonly List<Device> devices = new List<Device>();
        Dictionary<string, object> raw;

        /// <summary>Raised (on a server thread, or the UI thread) when a phone is added, removed or renamed.</summary>
        public event Action DevicesChanged;

        public static Config Load()
        {
            Directory.CreateDirectory(DataDir);
            var cfg = new Config();
            var json = new JavaScriptSerializer();
            Dictionary<string, object> raw = null;
            if (File.Exists(ConfigPath))
            {
                try { raw = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(ConfigPath)); }
                catch (Exception e)
                {
                    Log.Error("config.json is invalid, saved a copy as config.json.bad and using defaults", e);
                    try { File.Copy(ConfigPath, ConfigPath + ".bad", true); } catch { }
                }
            }
            else cfg.IsNew = true;

            raw ??= new Dictionary<string, object>();
            cfg.raw = raw;
            bool changed = false;

            if (raw.TryGetValue("devices", out var dv) && dv is System.Collections.IEnumerable list)
                foreach (var item in list)
                    if (item is Dictionary<string, object> m && m.TryGetValue("token", out var tk) && tk is string tks && tks.Length > 0)
                        cfg.devices.Add(new Device
                        {
                            Id = m.TryGetValue("id", out var id) && id is string ids ? ids : NewId(),
                            Name = m.TryGetValue("name", out var n) && n is string ns ? ns : "",
                            Token = tks,
                            Legacy = m.TryGetValue("legacy", out var lg) && lg is bool lgb && lgb,
                            Created = ParseTime(m, "created") ?? DateTime.Now,
                            LastSeen = ParseTime(m, "last_seen"),
                        });
            // Earlier versions had one "token" for every phone: keep it as one entry, so nothing breaks.
            if (raw.TryGetValue("token", out var t) && t is string ts && ts.Length > 0)
            {
                if (!cfg.devices.Exists(x => x.Token == ts))
                    cfg.devices.Insert(0, new Device { Id = NewId(), Name = "", Token = ts, Legacy = true, Created = DateTime.Now });
                raw.Remove("token");
                changed = true;
            }
            if (raw.TryGetValue("port", out var p) && p is int pi && pi > 0) cfg.Port = pi;
            else { raw["port"] = cfg.Port; changed = true; }
            if (raw.TryGetValue("save_dir", out var d) && d is string ds && ds.Length > 0) cfg.SaveDir = ds;
            if (raw.TryGetValue("theme", out var th) && th is string ths) Theme.Override = ths.ToLowerInvariant();
            if (raw.TryGetValue("shortcut_link", out var sl) && sl is string sls && sls.StartsWith("https://")) cfg.ShortcutLink = sls;
            if (raw.TryGetValue("get_shortcut_link", out var gl) && gl is string gls && gls.StartsWith("https://")) cfg.GetShortcutLink = gls;

            if (changed) cfg.Save();
            return cfg;
        }

        static DateTime? ParseTime(Dictionary<string, object> m, string key) =>
            m.TryGetValue(key, out var v) && v is string s &&
            DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d.ToLocalTime() : (DateTime?)null;

        void Save()
        {
            lock (gate)
            {
                raw["devices"] = devices.ConvertAll(x =>
                {
                    var m = new Dictionary<string, object>
                    {
                        ["id"] = x.Id, ["name"] = x.Name, ["token"] = x.Token,
                        ["created"] = x.Created.ToUniversalTime().ToString("o"),
                    };
                    if (x.LastSeen != null) m["last_seen"] = x.LastSeen.Value.ToUniversalTime().ToString("o");
                    if (x.Legacy) m["legacy"] = true;
                    return m;
                });
                try
                {
                    string tmp = ConfigPath + ".tmp";
                    File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(raw));
                    if (File.Exists(ConfigPath)) File.Replace(tmp, ConfigPath, null);
                    else File.Move(tmp, ConfigPath);
                }
                catch (Exception e) { Log.Error("cannot save config.json", e); }
            }
        }

        // --- Phones and tokens ----------------------------------------------------------

        public List<Device> Devices { get { lock (gate) return new List<Device>(devices); } }

        /// <summary>The phone this token belongs to, or null. Compares every token in constant time.</summary>
        public Device FindByToken(string given)
        {
            var a = Encoding.UTF8.GetBytes(given ?? "");
            Device found = null;
            lock (gate)
                foreach (var dev in devices)
                {
                    var b = Encoding.UTF8.GetBytes(dev.Token);
                    int diff = a.Length ^ b.Length;
                    for (int i = 0; i < Math.Min(a.Length, b.Length); i++) diff |= a[i] ^ b[i];
                    if (diff == 0) found = dev;
                }
            return found;
        }

        /// <summary>
        /// Adds a phone with a new token. Pairing the same phone again (same, non-generic name)
        /// replaces its old entry, so the old token stops working.
        /// </summary>
        public Device AddDevice(string name)
        {
            var dev = new Device { Id = NewId(), Name = name, Token = NewToken(), Created = DateTime.Now };
            lock (gate)
            {
                devices.RemoveAll(x => !x.Legacy && x.Name == name && !IsGenericName(name));
                devices.Add(dev);
            }
            Save();
            DevicesChanged?.Invoke();
            return dev;
        }

        public void RemoveDevice(string id)
        {
            lock (gate) devices.RemoveAll(x => x.Id == id);
            Save();
            DevicesChanged?.Invoke();
        }

        /// <summary>Remembers when a phone was last seen; saved at most once a minute per phone.</summary>
        public void Touch(Device dev)
        {
            var now = DateTime.Now;
            bool save;
            lock (gate)
            {
                save = dev.LastSeen == null || (now - dev.LastSeen.Value).TotalMinutes >= 1;
                dev.LastSeen = now;
            }
            if (save) Save();
        }

        /// <summary>"iPhone" or "iPad": what recent iOS reports instead of the phone's own name.</summary>
        public static bool IsGenericName(string name) =>
            Regex.IsMatch(name ?? "", @"^(iPhone|iPad)( · .*)?$", RegexOptions.IgnoreCase);

        // --- One-time pairing codes ------------------------------------------------------

        /// <summary>How long a pairing QR code stays valid.</summary>
        public static readonly TimeSpan PairCodeLife = TimeSpan.FromMinutes(10);
        readonly Dictionary<string, DateTime> pairCodes = new Dictionary<string, DateTime>();

        /// <summary>A new code for the pairing QR. It works once, for PairCodeLife.</summary>
        public string NewPairCode()
        {
            string code = NewToken();
            lock (gate)
            {
                var now = DateTime.UtcNow;
                foreach (var old in new List<string>(pairCodes.Keys)) if (pairCodes[old] < now) pairCodes.Remove(old);
                pairCodes[code] = now + PairCodeLife;
            }
            return code;
        }

        /// <summary>Uses up a pairing code: true only once, and only before it expires.</summary>
        public bool TakePairCode(string code)
        {
            lock (gate)
            {
                if (code == null || !pairCodes.TryGetValue(code, out var until)) return false;
                pairCodes.Remove(code);
                return until >= DateTime.UtcNow;
            }
        }

        static string NewId() => NewToken().Substring(0, 8);

        static string NewToken()
        {
            var bytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public string FilesDir
        {
            get
            {
                string dir = SaveDir ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "iWinClip");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public string HostName => Dns.GetHostName().ToLowerInvariant() + ".local";
        public string HostUrl => $"http://{HostName}:{Port}/clip";
        public string IpUrl => $"http://{LocalIp()}:{Port}/clip";

        /// <summary>Name of the iPhone shortcut. The pairing QR runs it by this exact name.</summary>
        public const string ShortcutName = "iWinClip";

        /// <summary>
        /// iCloud link of the ready-made, clean iWinClip shortcut (no address or token inside).
        /// Empty until it's published; "shortcut_link" in config.json overrides it.
        /// </summary>
        public const string DefaultShortcutLink = "https://www.icloud.com/shortcuts/aa713d401cff4265b99a3948f9b9ecbc";
        public string ShortcutLink = DefaultShortcutLink;

        /// <summary>iCloud link of iWinClipGet (PC → iPhone); "get_shortcut_link" overrides it.</summary>
        public const string DefaultGetShortcutLink = "https://www.icloud.com/shortcuts/e553a1584ca64fa49bf8f985c4765ac7";
        public string GetShortcutLink = DefaultGetShortcutLink;

        /// <summary>
        /// What the pairing QR gives the shortcut: where to pair, with a one-time code in the address.
        /// No token: the shortcut POSTs to this address and saves the reply (SettingsJson) instead.
        /// </summary>
        public string PairingJson(string code) =>
            new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                ["v"] = 2, ["p"] = $"http://{HostName}:{Port}/pair/{code}",
            });

        /// <summary>The reply to a successful pairing, saved by the shortcut as iWinClip.txt.</summary>
        public string SettingsJson(Device dev) =>
            new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                ["v"] = 2, ["u"] = HostUrl, ["t"] = dev.Token,
            });

        /// <summary>Scanned with the iPhone camera: opens Shortcuts and runs iWinClip with the pairing data as input.</summary>
        public string PairingUrl(string code) =>
            "shortcuts://run-shortcut?name=" + Uri.EscapeDataString(ShortcutName) +
            "&input=text&text=" + Uri.EscapeDataString(PairingJson(code));

        static string LocalIp()
        {
            try
            {
                using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                s.Connect("10.255.255.255", 1); // no packet is sent; picks the LAN interface
                return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
            }
            catch { return "127.0.0.1"; }
        }
    }

    static class Log
    {
        public static readonly string LogPath = Path.Combine(Config.DataDir, "iwinclip.log");
        static readonly object Gate = new object();

        public static void Info(string msg) => Write("INFO", msg);
        public static void Warn(string msg) => Write("WARNING", msg);
        public static void Error(string msg, Exception e = null) => Write("ERROR", e == null ? msg : $"{msg}: {e}");

        static void Write(string level, string msg)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Config.DataDir);
                    var fi = new FileInfo(LogPath);
                    if (fi.Exists && fi.Length > 2_000_000) fi.Delete(); // keep it small
                    File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} {msg}{Environment.NewLine}");
                }
            }
            catch { }
        }
    }
}
