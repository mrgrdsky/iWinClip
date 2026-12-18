# iWinClip

**Universal Clipboard for iPhone → Windows.** Copy on your iPhone, tap the back of the phone twice, press Ctrl+V on your PC.

[Українською](README.uk.md)

- **Text, images and files.** Photos (including HEIC), screenshots and pictures paste as images. Videos, PDFs and other files are saved to `Downloads\iWinClip` and pasted as files.
- **Works both ways:** PC → iPhone too.
- **Nothing to install on the iPhone:** it uses the built-in **Shortcuts** app.
- **One small app on Windows** (about 230 KB), no installer, no runtime to download. Lives next to the clock.
- **Pair by QR code:** no typing addresses or passwords.
- Any language and emoji. Rich text from iOS is converted to plain text automatically.

## How it works

```
iPhone                          Windows PC
Copy something                  iWinClip (next to the clock)
Back Tap → Shortcut  ──Wi-Fi──▶ puts it on the clipboard
                                Ctrl+V ✔
```

iWinClip listens on your local network. An iPhone Shortcut reads the clipboard and sends it to the PC, which puts it on the Windows clipboard. Each iPhone gets its own secret token when you scan the QR code; requests without one are rejected.

| You copied on iPhone | On the PC clipboard |
|---|---|
| Text | Text |
| Photo, screenshot, picture (JPEG, PNG, HEIC, GIF, WebP) | Image: pastes into Telegram, Discord, Word, Paint, browsers. PNG transparency is kept. |
| Video, PDF, any other file | A file saved in `Downloads\iWinClip`: pastes into Explorer, Telegram, email |

> **Why not fully automatic like on a Mac?** iOS doesn't let any third-party app read the clipboard in the background. One tap (Back Tap, the Action button or a widget) is the closest you can get.

## Setup

**You need:** Windows 10 or 11, and the iPhone and PC on the same Wi-Fi.

1. **Windows:** download `iWinClip.exe` from [Releases](../../releases) and run it.
   - Windows may show "Windows protected your PC" because the app isn't signed: click **More info → Run anyway**.
   - If Windows asks whether to allow network access, allow it on **private** networks.
   - A window with a QR code opens, and iWinClip appears next to the clock. It starts with Windows from now on (you can turn that off in its menu).
2. **iPhone:** add the shortcuts: scan **Shortcut** (and, for PC → iPhone, **From PC**) in the iWinClip window with the Camera, or open these links on the iPhone:
   - [iWinClip](https://www.icloud.com/shortcuts/9b74a13798fc443a9b366dfb710abfd2): iPhone → PC
   - [iWinClipGet](https://www.icloud.com/shortcuts/0163a9776e53464b9d0673f916df5282): PC → iPhone (optional)

   Keep the name **iWinClip**: the pairing code runs the shortcut by that name. Then switch to **Connect**, point the iPhone **Camera** at the code and confirm: that's the whole pairing. (Prefer to build them yourself? See [docs/shortcut.md](docs/shortcut.md).)
3. **One tap:** Settings → Accessibility → Touch → **Back Tap** → Double Tap → **iWinClip**.

Copy something on the iPhone, tap the back twice, press Ctrl+V on the PC.

If the network is marked **Public** in Windows, the iPhone can't connect. Switch it to Private: Settings → Network & Internet → Wi-Fi → your network → Network profile type → Private.

## The tray menu

Left-click the iWinClip icon next to the clock to open the pairing window (QR code, connected iPhones, settings, and the address and a token for a hand-built shortcut under **Manual setup**). Right-click for the menu:

- **Connect iPhone…**: the pairing window.
- **Received files**: `Downloads\iWinClip`.
- **Start with Windows**: on by default.
- **Open log**, **Quit iWinClip**.

When something arrives, a small card in the corner tells you what it was. The app follows the Windows light or dark theme.

## Tips

- **Check the connection:** open `http://<your-pc-name>.local:8765/ping` in Safari on the iPhone. You should see `iWinClip ok`.
- **The PC name, not the IP:** the QR code uses `<your-pc-name>.local`, which keeps working when the IP changes. If it doesn't work on your network, use the IP address shown in the pairing window.
- <a id="outside-your-home-network"></a>**Outside your home network:** install [Tailscale](https://tailscale.com) on both devices and use the PC's Tailscale address.
- **Settings file:** `%APPDATA%\iWinClip\config.json` (`port`, `save_dir`, `devices`, and `theme`: `"light"` or `"dark"` to override Windows). Restart iWinClip after editing it. To cut off a phone, disconnect it in the iWinClip window instead.
- **Log:** `%APPDATA%\iWinClip\iwinclip.log`.
- **Speed:** text and ordinary photos are instant. A full-size 24 MP HEIC photo takes ~3 s, because Windows decodes HEIC slowly.
- **HEIC needs codecs:** the free *HEIF Image Extensions* and *HEVC Video Extensions* from the Microsoft Store (often preinstalled). Without them a HEIC photo arrives as a file instead of an image.
- **Uninstall:** in the menu, turn off **Start with Windows**, then **Quit**. Delete `iWinClip.exe` and `%APPDATA%\iWinClip`.

## Python script version

Prefer a script to an app? [`server.py`](server.py) does the same with Python's standard library only (no tray, no QR code). Set it up with:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

It adds a firewall rule (one UAC prompt), starts at login, and prints the URL and token. `uninstall.ps1` removes it. Build the shortcut by hand with that URL and token, or put them in an `iWinClip.txt` file (`{"u":"<URL>","t":"<token>"}`) as described in [docs/shortcut.md](docs/shortcut.md).

The script keeps one shared token for every phone and can't pair by QR code or disconnect a single phone. Don't run it together with the app: both use `config.json`, and the app moves that token into its list of phones.

## Building from source

Needs the [.NET SDK](https://dotnet.microsoft.com/download) (any recent version). The app targets .NET Framework 4.8, which is built into Windows 10/11.

```powershell
dotnet build windows\iWinClip -c Release
```

The result is a single file: `windows\iWinClip\bin\Release\net48\iWinClip.exe`.

## API

| Request | Header | Body | Result |
|---|---|---|---|
| `POST /clip` | `X-Token` | text (UTF-8 or RTF), image or any file, up to 100 MB | sets the PC clipboard; replies with a short message for the notification, in the iPhone's language (`Accept-Language`). The Python server replies `ok: text`, `ok: image` or `ok: file <name>` |
| `GET /clip` | `X-Token` | — | returns the PC clipboard: text, `image/png`, or the first copied file |
| `GET /ping` | — | — | `iWinClip ok` |
| `POST /pair/<code>` | one-time code from the QR | JSON `{"name": "<phone name>"}` | `{"v":2,"u":"<clip URL>","t":"<token for this phone>"}`; 403 if the code is used or older than 10 minutes. App only |

## Security

- Traffic on your local network is **not encrypted** (plain HTTP). Anyone on the same network who can see it could read what you send. Use it on networks you trust, or through Tailscale, which encrypts traffic.
- Without a token the server rejects every request. The QR code has no token, only a one-time code that works once, for 10 minutes; still, don't show it on stream while it's valid.
- Lost a phone? Disconnect it in the iWinClip window: its token stops working, the others keep theirs.

## Limitations

- One item at a time: copying several photos sends only what Shortcuts puts on the clipboard.
- Windows only on the PC side.

## License

[MIT](LICENSE). Uses [QRCoder](https://github.com/codebude/QRCoder) (MIT).
