"""iWinClip: receives text from an iPhone Shortcut over Wi-Fi and puts it on the Windows clipboard.

POST /clip  (body = text, header X-Token)  -> sets the PC clipboard
GET  /clip  (header X-Token)               -> returns the PC clipboard (PC -> iPhone)

Standard library only. Run with pythonw.exe for no console window.
"""

import ctypes
import ctypes.wintypes as wt
import json
import logging
import secrets
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

HERE = Path(__file__).resolve().parent
CONFIG_PATH = HERE / "config.json"
LOG_PATH = HERE / "iwinclip.log"
MAX_BYTES = 5 * 1024 * 1024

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


def set_clipboard(text: str):
    data = text.encode("utf-16-le") + b"\x00\x00"
    _open_clipboard()
    try:
        user32.EmptyClipboard()
        handle = kernel32.GlobalAlloc(GMEM_MOVEABLE, len(data))
        if not handle:
            raise ctypes.WinError(ctypes.get_last_error())
        ptr = kernel32.GlobalLock(handle)
        ctypes.memmove(ptr, data, len(data))
        kernel32.GlobalUnlock(handle)
        if not user32.SetClipboardData(CF_UNICODETEXT, handle):
            kernel32.GlobalFree(handle)
            raise ctypes.WinError(ctypes.get_last_error())
    finally:
        user32.CloseClipboard()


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

    def _reply(self, code, body=""):
        payload = body.encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "text/plain; charset=utf-8")
        self.send_header("Content-Length", str(len(payload)))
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
        text = self.rfile.read(length).decode("utf-8", errors="replace")
        text = normalize_incoming(text)
        try:
            set_clipboard(text)
        except OSError as e:
            logging.error("clipboard write failed: %s", e)
            return self._reply(500, "clipboard busy")
        logging.info("set clipboard from %s (%d chars)", self.client_address[0], len(text))
        self._reply(200, "ok")

    def do_GET(self):
        if self.path == "/ping":
            return self._reply(200, "iWinClip ok")
        if self.path != "/clip":
            return self._reply(404, "not found")
        if not self._authorized():
            logging.warning("rejected GET from %s (bad token)", self.client_address[0])
            return self._reply(401, "bad token")
        try:
            text = get_clipboard()
        except OSError as e:
            logging.error("clipboard read failed: %s", e)
            return self._reply(500, "clipboard busy")
        logging.info("sent clipboard to %s (%d chars)", self.client_address[0], len(text))
        self._reply(200, text)

    def log_message(self, fmt, *args):
        pass  # handled by logging above


def main():
    port = CONFIG["port"]
    httpd = ThreadingHTTPServer(("0.0.0.0", port), Handler)
    logging.info("listening on port %d", port)
    httpd.serve_forever()


if __name__ == "__main__":
    main()
