"""iWinClip: receives text, images and files from an iPhone Shortcut over Wi-Fi
and puts them on the Windows clipboard.

POST /clip  (body = text/image/file, header X-Token)  -> sets the PC clipboard
GET  /clip  (header X-Token)                          -> returns the PC clipboard (PC -> iPhone)

Standard library only. Run with pythonw.exe for no console window.
"""

import ctypes
import ctypes.wintypes as wt
import json
import logging
import mimetypes
import secrets
import struct
import subprocess
import tempfile
import time
import uuid
from datetime import datetime
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

HERE = Path(__file__).resolve().parent
CONFIG_PATH = HERE / "config.json"
LOG_PATH = HERE / "iwinclip.log"
IMAGE_HELPER = HERE / "clip_image.ps1"
MAX_BYTES = 100 * 1024 * 1024
CREATE_NO_WINDOW = 0x08000000

logging.basicConfig(
    filename=LOG_PATH,
    level=logging.INFO,
    format="%(asctime)s %(levelname)s %(message)s",
)


def load_config():
    if CONFIG_PATH.exists():
        cfg = json.loads(CONFIG_PATH.read_text(encoding="utf-8"))
    else:
        cfg = {}
    changed = False
    if not cfg.get("token"):
        cfg["token"] = secrets.token_urlsafe(16)
        changed = True
    if not cfg.get("port"):
        cfg["port"] = 8765
        changed = True
    if changed:
        CONFIG_PATH.write_text(json.dumps(cfg, indent=2), encoding="utf-8")
    return cfg


# --- Windows clipboard via ctypes ---------------------------------------------

CF_UNICODETEXT = 13
GMEM_MOVEABLE = 0x0002

user32 = ctypes.WinDLL("user32", use_last_error=True)
kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)

user32.OpenClipboard.argtypes = [wt.HWND]
user32.OpenClipboard.restype = wt.BOOL
user32.CloseClipboard.restype = wt.BOOL
user32.EmptyClipboard.restype = wt.BOOL
user32.SetClipboardData.argtypes = [wt.UINT, wt.HANDLE]
user32.SetClipboardData.restype = wt.HANDLE
user32.GetClipboardData.argtypes = [wt.UINT]
user32.GetClipboardData.restype = wt.HANDLE
kernel32.GlobalAlloc.argtypes = [wt.UINT, ctypes.c_size_t]
kernel32.GlobalAlloc.restype = wt.HGLOBAL
kernel32.GlobalLock.argtypes = [wt.HGLOBAL]
kernel32.GlobalLock.restype = wt.LPVOID
kernel32.GlobalUnlock.argtypes = [wt.HGLOBAL]
kernel32.GlobalUnlock.restype = wt.BOOL
kernel32.GlobalFree.argtypes = [wt.HGLOBAL]
kernel32.GlobalFree.restype = wt.HGLOBAL


def _open_clipboard():
    # Another app may hold the clipboard briefly; retry.
    for _ in range(20):
        if user32.OpenClipboard(None):
            return
        time.sleep(0.05)
    raise OSError("Could not open clipboard")


CF_BITMAP = 2
CF_DIB = 8
CF_HDROP = 15
DROPEFFECT_COPY = 1

user32.IsClipboardFormatAvailable.argtypes = [wt.UINT]
user32.IsClipboardFormatAvailable.restype = wt.BOOL
user32.RegisterClipboardFormatW.argtypes = [wt.LPCWSTR]
user32.RegisterClipboardFormatW.restype = wt.UINT
shell32 = ctypes.WinDLL("shell32", use_last_error=True)
shell32.DragQueryFileW.argtypes = [wt.HANDLE, wt.UINT, wt.LPWSTR, wt.UINT]
shell32.DragQueryFileW.restype = wt.UINT

CF_PNG = user32.RegisterClipboardFormatW("PNG")
CF_PREFERRED_DROPEFFECT = user32.RegisterClipboardFormatW("Preferred DropEffect")


def _set_clipboard_formats(items):
    """items: list of (format id, bytes). Replaces the clipboard contents."""
    _open_clipboard()
    try:
        user32.EmptyClipboard()
        for fmt, data in items:
            handle = kernel32.GlobalAlloc(GMEM_MOVEABLE, len(data))
            if not handle:
                raise ctypes.WinError(ctypes.get_last_error())
            ptr = kernel32.GlobalLock(handle)
            ctypes.memmove(ptr, data, len(data))
            kernel32.GlobalUnlock(handle)
            if not user32.SetClipboardData(fmt, handle):
                kernel32.GlobalFree(handle)
                raise ctypes.WinError(ctypes.get_last_error())
    finally:
        user32.CloseClipboard()


def set_clipboard(text: str):
    _set_clipboard_formats([(CF_UNICODETEXT, text.encode("utf-16-le") + b"\x00\x00")])


def set_clipboard_files(paths):
    """Put files on the clipboard so Ctrl+V in Explorer, Telegram etc. pastes them."""
    header = struct.pack("<IiiII", 20, 0, 0, 0, 1)  # DROPFILES, wide chars
    names = ("\0".join(str(p) for p in paths) + "\0\0").encode("utf-16-le")
    _set_clipboard_formats([
        (CF_HDROP, header + names),
        (CF_PREFERRED_DROPEFFECT, struct.pack("<I", DROPEFFECT_COPY)),
    ])


def get_clipboard() -> str:
    _open_clipboard()
    try:
        handle = user32.GetClipboardData(CF_UNICODETEXT)
        if not handle:
            return ""
        ptr = kernel32.GlobalLock(handle)
        try:
            return ctypes.wstring_at(ptr)
        finally:
            kernel32.GlobalUnlock(handle)
    finally:
        user32.CloseClipboard()


def get_clipboard_files():
    _open_clipboard()
    try:
        handle = user32.GetClipboardData(CF_HDROP)
        if not handle:
            return []
        count = shell32.DragQueryFileW(handle, 0xFFFFFFFF, None, 0)
        files = []
        for i in range(count):
            size = shell32.DragQueryFileW(handle, i, None, 0) + 1
            buf = ctypes.create_unicode_buffer(size)
            shell32.DragQueryFileW(handle, i, buf, size)
            files.append(Path(buf.value))
        return files
    finally:
        user32.CloseClipboard()


def clipboard_kind():
    if user32.IsClipboardFormatAvailable(CF_UNICODETEXT):
        return "text"
    if any(user32.IsClipboardFormatAvailable(f) for f in (CF_PNG, CF_DIB, CF_BITMAP)):
        return "image"
    if user32.IsClipboardFormatAvailable(CF_HDROP):
        return "files"
    return None


# --- Images (decoded by Windows' own codecs through a PowerShell helper) -------------

def _run_image_helper(*args):
    result = subprocess.run(
        ["powershell", "-NoProfile", "-NonInteractive", "-STA", "-ExecutionPolicy", "Bypass",
         "-File", str(IMAGE_HELPER), *map(str, args)],
        capture_output=True, timeout=60, creationflags=CREATE_NO_WINDOW,
    )
    return result.returncode, result.stderr.decode("utf-8", errors="replace").strip()


def set_clipboard_image(data: bytes, ext: str) -> bool:
    base = Path(tempfile.gettempdir()) / f"iwinclip-{uuid.uuid4().hex}"
    src, bmp, png = base.with_suffix(ext), base.with_suffix(".bmp"), base.with_suffix(".png")
    if ext in (".bmp", ".png"):
        src = base.with_name(base.name + "-in" + ext)
    src.write_bytes(data)
    try:
        code, err = _run_image_helper("set", src, base)
        if code != 0 or not bmp.exists():
            logging.warning("image decode failed (%s): %s", ext, err[-500:])
            return False
        # CF_DIB is the .bmp file without its 14-byte file header.
        formats = [(CF_DIB, bmp.read_bytes()[14:])]
        if ext == ".png":
            formats.append((CF_PNG, data))  # original PNG, no re-encoding
        elif png.exists():
            formats.append((CF_PNG, png.read_bytes()))
        _set_clipboard_formats(formats)
        return True
    finally:
        for p in (src, bmp, png):
            p.unlink(missing_ok=True)


def get_clipboard_image_png():
    tmp = Path(tempfile.gettempdir()) / f"iwinclip-{uuid.uuid4().hex}.png"
    try:
        code, err = _run_image_helper("get", tmp)
        if code == 0 and tmp.exists():
            return tmp.read_bytes()
        if code not in (0, 2):
            logging.warning("image read failed: %s", err[-500:])
        return None
    finally:
        tmp.unlink(missing_ok=True)


# --- Incoming data: what is it? -------------------------------------------------------

IMAGE_EXTS = {".png", ".jpg", ".gif", ".bmp", ".webp", ".heic", ".avif", ".tiff"}
_HEIC_BRANDS = {b"heic", b"heix", b"hevc", b"hevx", b"heim", b"heis", b"hevm", b"hevs", b"mif1", b"msf1"}


def sniff(data: bytes, content_type: str):
    """Returns (kind, extension): kind is 'text', 'image' or 'file'."""
    head = data[:32]
    if head.startswith(b"\x89PNG\r\n\x1a\n"):
        return "image", ".png"
    if head.startswith(b"\xff\xd8\xff"):
        return "image", ".jpg"
    if head.startswith((b"GIF87a", b"GIF89a")):
        return "image", ".gif"
    if head.startswith(b"BM"):
        return "image", ".bmp"
    if head.startswith(b"RIFF") and head[8:12] == b"WEBP":
        return "image", ".webp"
    if head.startswith((b"II*\x00", b"MM\x00*")):
        return "image", ".tiff"
    if head[4:8] == b"ftyp":
        brand = head[8:12]
        if brand in _HEIC_BRANDS:
            return "image", ".heic"
        if brand in (b"avif", b"avis"):
            return "image", ".avif"
        if brand == b"qt  ":
            return "file", ".mov"
        return "file", ".mp4"
    if head.startswith(b"%PDF"):
        return "file", ".pdf"
    if head.startswith(b"PK\x03\x04"):
        return "file", ".zip"
    if b"\x00" not in data[:8192]:
        try:
            data.decode("utf-8")
            return "text", ""
        except UnicodeDecodeError:
            pass
    mime = (content_type or "").split(";")[0].strip()
    ext = mimetypes.guess_extension(mime) if mime else None
    return "file", ext or ".bin"


def downloads_dir() -> Path:
    if CONFIG.get("save_dir"):
        d = Path(CONFIG["save_dir"])
    else:
        d = Path.home() / "Downloads" / "iWinClip"
    d.mkdir(parents=True, exist_ok=True)
    return d


def save_file(data: bytes, ext: str) -> Path:
    name = datetime.now().strftime("iwinclip-%Y%m%d-%H%M%S")
    path = downloads_dir() / f"{name}{ext}"
    n = 1
    while path.exists():
        path = path.with_name(f"{name}-{n}{ext}")
        n += 1
    path.write_bytes(data)
    return path


# --- RTF -> plain text ------------------------------------------------------------
# iOS Shortcuts sends rich text (RTF) when the copied text had formatting.

_RTF_SKIP_DESTINATIONS = {
    "fonttbl", "colortbl", "expandedcolortbl", "stylesheet", "info", "pict",
    "header", "footer", "footnote", "object", "listtable", "listoverridetable",
    "generator", "themedata", "datastore", "latentstyles",
}


def rtf_to_text(rtf: str) -> str:
    out = []
    stack = []
    skip = False
    uc = 1            # fallback chars to drop after \uN
    pending_drop = 0
    codepage = "cp1252"
    i, n = 0, len(rtf)

    def emit(s):
        nonlocal pending_drop
        if pending_drop > 0:
            pending_drop -= 1
            return
        if not skip:
            out.append(s)

    while i < n:
        c = rtf[i]
        if c == "{":
            stack.append((skip, uc))
            i += 1
        elif c == "}":
            if stack:
                skip, uc = stack.pop()
            i += 1
        elif c == "\\":
            i += 1
            if i >= n:
                break
            c = rtf[i]
            if c.isalpha():
                j = i
                while j < n and rtf[j].isalpha():
                    j += 1
                word = rtf[i:j]
                k = j
                if k < n and (rtf[k] == "-" or rtf[k].isdigit()):
                    k += 1
                    while k < n and rtf[k].isdigit():
                        k += 1
                param = int(rtf[j:k]) if k > j else None
                if k < n and rtf[k] == " ":
                    k += 1
                i = k
                if word in _RTF_SKIP_DESTINATIONS:
                    skip = True
                elif word in ("par", "line"):
                    emit("\n")
                elif word == "tab":
                    emit("\t")
                elif word == "uc" and param is not None:
                    uc = param
                elif word == "ansicpg" and param is not None:
                    codepage = f"cp{param}"
                elif word == "u" and param is not None:
                    if param < 0:
                        param += 65536
                    pending_drop = 0
                    if not skip:
                        out.append(chr(param))
                    pending_drop = uc
            elif c == "'":
                hexbyte = rtf[i + 1:i + 3]
                i += 3
                try:
                    emit(bytes([int(hexbyte, 16)]).decode(codepage, errors="replace"))
                except ValueError:
                    pass
            elif c == "*":
                skip = True
                i += 1
            elif c in "\r\n":
                emit("\n")
                i += 1
            elif c == "~":
                emit(" ")
                i += 1
            elif c == "_":
                emit("-")
                i += 1
            elif c == "-":
                i += 1
            else:  # \\ \{ \} and other escaped symbols
                emit(c)
                i += 1
        elif c in "\r\n":
            i += 1
        else:
            emit(c)
            i += 1

    text = "".join(out)
    # Join UTF-16 surrogate pairs (emoji) produced by \uN escapes.
    text = text.encode("utf-16-le", "surrogatepass").decode("utf-16-le", "replace")
    return text.strip("\n")


def normalize_incoming(text: str) -> str:
    if text.lstrip().startswith("{\\rtf"):
        return rtf_to_text(text)
    return text


# --- HTTP ------------------------------------------------------------------------

CONFIG = load_config()


class Handler(BaseHTTPRequestHandler):
    server_version = "iWinClip/1.0"

    def _authorized(self):
        token = self.headers.get("X-Token", "")
        return secrets.compare_digest(token, CONFIG["token"])

    def _reply(self, code, body="", content_type="text/plain; charset=utf-8", filename=None):
        payload = body.encode("utf-8") if isinstance(body, str) else body
        self.send_response(code)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(payload)))
        if filename:
            ascii_name = filename.encode("ascii", "replace").decode().replace('"', "")
            self.send_header("Content-Disposition", f'attachment; filename="{ascii_name}"')
        self.end_headers()
        self.wfile.write(payload)

    def do_POST(self):
        if self.path != "/clip":
            return self._reply(404, "not found")
        if not self._authorized():
            logging.warning("rejected POST from %s (bad token)", self.client_address[0])
            return self._reply(401, "bad token")
        length = int(self.headers.get("Content-Length", 0))
        if length <= 0 or length > MAX_BYTES:
            return self._reply(400, "empty or too large")
        data = self.rfile.read(length)
        kind, ext = sniff(data, self.headers.get("Content-Type", ""))
        who = self.client_address[0]
        try:
            if kind == "text":
                text = normalize_incoming(data.decode("utf-8"))
                set_clipboard(text)
                logging.info("set text from %s (%d chars)", who, len(text))
                return self._reply(200, "ok: text")
            if kind == "image" and set_clipboard_image(data, ext):
                logging.info("set image from %s (%s, %d bytes)", who, ext, len(data))
                return self._reply(200, "ok: image")
            # Video, PDF, other files, or an image Windows couldn't decode: save and copy as a file.
            path = save_file(data, ext)
            set_clipboard_files([path])
            logging.info("saved file from %s: %s (%d bytes)", who, path, len(data))
            return self._reply(200, f"ok: file {path.name}")
        except OSError as e:
            logging.error("clipboard write failed: %s", e)
            return self._reply(500, "clipboard busy")

    def do_GET(self):
        if self.path == "/ping":
            return self._reply(200, "iWinClip ok")
        if self.path != "/clip":
            return self._reply(404, "not found")
        if not self._authorized():
            logging.warning("rejected GET from %s (bad token)", self.client_address[0])
            return self._reply(401, "bad token")
        who = self.client_address[0]
        try:
            kind = clipboard_kind()
            if kind == "text":
                text = get_clipboard()
                logging.info("sent text to %s (%d chars)", who, len(text))
                return self._reply(200, text)
            if kind == "image":
                png = get_clipboard_image_png()
                if png:
                    logging.info("sent image to %s (%d bytes)", who, len(png))
                    return self._reply(200, png, "image/png", "clipboard.png")
            if kind == "files":
                files = [f for f in get_clipboard_files() if f.is_file()]
                if files:
                    f = files[0]  # Shortcuts handles one file per response
                    if f.stat().st_size > MAX_BYTES:
                        return self._reply(413, "file too large")
                    mime = mimetypes.guess_type(f.name)[0] or "application/octet-stream"
                    logging.info("sent file to %s: %s", who, f)
                    return self._reply(200, f.read_bytes(), mime, f.name)
        except OSError as e:
            logging.error("clipboard read failed: %s", e)
            return self._reply(500, "clipboard busy")
        logging.info("sent empty clipboard to %s", who)
        self._reply(200, "")

    def log_message(self, fmt, *args):
        pass  # handled by logging above


def main():
    port = CONFIG["port"]
    httpd = ThreadingHTTPServer(("0.0.0.0", port), Handler)
    logging.info("listening on port %d", port)
    httpd.serve_forever()


if __name__ == "__main__":
    main()
