using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

namespace IWinClip
{
    /// <summary>%APPDATA%\iWinClip\config.json: same format as the Python script version.</summary>
    public sealed class Config
    {
        public static readonly string DataDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "iWinClip");
        public static readonly string ConfigPath = Path.Combine(DataDir, "config.json");

        public string Token;
        public int Port = 8765;
        public string SaveDir;
        public bool IsNew;

        public static Config Load()
        {
            Directory.CreateDirectory(DataDir);
            var cfg = new Config();
            var json = new JavaScriptSerializer();
            Dictionary<string, object> raw = null;
            if (File.Exists(ConfigPath))
            {
                try { raw = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(ConfigPath)); }
                catch (Exception e) { Log.Error("config.json is invalid, keeping it and using defaults", e); }
            }
            else cfg.IsNew = true;

            raw ??= new Dictionary<string, object>();
            bool changed = false;
            if (raw.TryGetValue("token", out var t) && t is string ts && ts.Length > 0) cfg.Token = ts;
            else { cfg.Token = NewToken(); raw["token"] = cfg.Token; changed = true; }
            if (raw.TryGetValue("port", out var p) && p is int pi && pi > 0) cfg.Port = pi;
            else { raw["port"] = cfg.Port; changed = true; }
            if (raw.TryGetValue("save_dir", out var d) && d is string ds && ds.Length > 0) cfg.SaveDir = ds;
            if (raw.TryGetValue("theme", out var th) && th is string ths) Theme.Override = ths.ToLowerInvariant();
            if (raw.TryGetValue("shortcut_link", out var sl) && sl is string sls && sls.StartsWith("https://")) cfg.ShortcutLink = sls;
            if (raw.TryGetValue("get_shortcut_link", out var gl) && gl is string gls && gls.StartsWith("https://")) cfg.GetShortcutLink = gls;

            if (changed) File.WriteAllText(ConfigPath, json.Serialize(raw));
            return cfg;
        }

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
        public const string DefaultShortcutLink = "https://www.icloud.com/shortcuts/d82c0a4e299d476c99a77f35e7ae7484";
        public string ShortcutLink = DefaultShortcutLink;

        /// <summary>iCloud link of iWinClipGet (PC → iPhone); "get_shortcut_link" overrides it.</summary>
        public const string DefaultGetShortcutLink = "https://www.icloud.com/shortcuts/1670955c31aa49f0bbf56913d9951bf1";
        public string GetShortcutLink = DefaultGetShortcutLink;

        /// <summary>Settings the shortcut saves: short keys keep the QR code small.</summary>
        public string PairingJson =>
            new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                ["v"] = 1, ["u"] = HostUrl, ["t"] = Token,
            });

        /// <summary>Scanned with the iPhone camera: opens Shortcuts and runs iWinClip with the settings as input.</summary>
        public string PairingUrl =>
            "shortcuts://run-shortcut?name=" + Uri.EscapeDataString(ShortcutName) +
            "&input=text&text=" + Uri.EscapeDataString(PairingJson);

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
