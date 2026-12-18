using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace IWinClip
{
    /// <summary>Win32 clipboard. Works from any thread (no STA needed), same approach as the Python version.</summary>
    static class NativeClipboard
    {
        public const uint CF_BITMAP = 2, CF_DIB = 8, CF_UNICODETEXT = 13, CF_HDROP = 15;
        public static readonly uint CF_PNG = RegisterClipboardFormat("PNG");
        static readonly uint CF_PREFERRED_DROPEFFECT = RegisterClipboardFormat("Preferred DropEffect");
        const uint GMEM_MOVEABLE = 0x0002;
        static readonly object Gate = new object();

        [DllImport("user32", SetLastError = true)] static extern bool OpenClipboard(IntPtr hWnd);
        [DllImport("user32", SetLastError = true)] static extern bool CloseClipboard();
        [DllImport("user32", SetLastError = true)] static extern bool EmptyClipboard();
        [DllImport("user32", SetLastError = true)] static extern IntPtr SetClipboardData(uint format, IntPtr hMem);
        [DllImport("user32", SetLastError = true)] static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32")] static extern bool IsClipboardFormatAvailable(uint format);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
        [DllImport("kernel32", SetLastError = true)] static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [DllImport("kernel32", SetLastError = true)] static extern IntPtr GlobalLock(IntPtr hMem);
        [DllImport("kernel32", SetLastError = true)] static extern bool GlobalUnlock(IntPtr hMem);
        [DllImport("kernel32", SetLastError = true)] static extern IntPtr GlobalFree(IntPtr hMem);
        [DllImport("kernel32", SetLastError = true)] static extern UIntPtr GlobalSize(IntPtr hMem);
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern uint DragQueryFile(IntPtr hDrop, uint file, StringBuilder buf, uint size);

        static void Open()
        {
            // Another app may hold the clipboard for a moment: retry.
            for (int i = 0; i < 40; i++)
            {
                if (OpenClipboard(IntPtr.Zero)) return;
                Thread.Sleep(50);
            }
            throw new IOException("Could not open the clipboard");
        }

        public static void SetFormats(IList<(uint format, byte[] data)> items)
        {
            lock (Gate)
            {
                Open();
                try
                {
                    EmptyClipboard();
                    foreach (var (format, data) in items)
                    {
                        IntPtr h = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)data.Length);
                        if (h == IntPtr.Zero) throw new OutOfMemoryException("GlobalAlloc failed");
                        IntPtr p = GlobalLock(h);
                        Marshal.Copy(data, 0, p, data.Length);
                        GlobalUnlock(h);
                        if (SetClipboardData(format, h) == IntPtr.Zero)
                        {
                            GlobalFree(h);
                            throw new IOException($"SetClipboardData failed ({Marshal.GetLastWin32Error()})");
                        }
                    }
                }
                finally { CloseClipboard(); }
            }
        }

        public static void SetText(string text) =>
            SetFormats(new[] { (CF_UNICODETEXT, Encoding.Unicode.GetBytes(text + "\0")) });

        /// <summary>Files on the clipboard: Ctrl+V in Explorer, Telegram, mail pastes them.</summary>
        public static void SetFiles(IEnumerable<string> paths)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(20); w.Write(0); w.Write(0); w.Write(0); w.Write(1); // DROPFILES, wide chars
            w.Write(Encoding.Unicode.GetBytes(string.Join("\0", paths) + "\0\0"));
            SetFormats(new[]
            {
                (CF_HDROP, ms.ToArray()),
                (CF_PREFERRED_DROPEFFECT, BitConverter.GetBytes(1)), // copy, not move
            });
        }

        public static bool Has(uint format) => IsClipboardFormatAvailable(format);

        public static byte[] GetBytes(uint format)
        {
            lock (Gate)
            {
                Open();
                try
                {
                    IntPtr h = GetClipboardData(format);
                    if (h == IntPtr.Zero) return null;
                    int size = (int)GlobalSize(h).ToUInt64();
                    IntPtr p = GlobalLock(h);
                    if (p == IntPtr.Zero) return null;
                    try
                    {
                        var data = new byte[size];
                        Marshal.Copy(p, data, 0, size);
                        return data;
                    }
                    finally { GlobalUnlock(h); }
                }
                finally { CloseClipboard(); }
            }
        }

        public static string GetText()
        {
            var data = GetBytes(CF_UNICODETEXT);
            if (data == null) return "";
            string s = Encoding.Unicode.GetString(data);
            int nul = s.IndexOf('\0');
            return nul >= 0 ? s.Substring(0, nul) : s;
        }

        public static List<string> GetFiles()
        {
            var files = new List<string>();
            lock (Gate)
            {
                Open();
                try
                {
                    IntPtr h = GetClipboardData(CF_HDROP);
                    if (h == IntPtr.Zero) return files;
                    uint count = DragQueryFile(h, 0xFFFFFFFF, null, 0);
                    for (uint i = 0; i < count; i++)
                    {
                        uint len = DragQueryFile(h, i, null, 0) + 1;
                        var sb = new StringBuilder((int)len);
                        DragQueryFile(h, i, sb, len);
                        files.Add(sb.ToString());
                    }
                }
                finally { CloseClipboard(); }
            }
            return files;
        }

        /// <summary>"text", "image", "files" or null. Text wins, like on the Python side.</summary>
        public static string Kind()
        {
            if (Has(CF_UNICODETEXT)) return "text";
            if (Has(CF_PNG) || Has(CF_DIB) || Has(CF_BITMAP)) return "image";
            if (Has(CF_HDROP)) return "files";
            return null;
        }
    }
}
