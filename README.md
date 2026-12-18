# iWinClip

**Universal Clipboard for iPhone → Windows.** Copy on your iPhone, tap the back of the phone twice, press Ctrl+V on your PC.

[Українською](README.uk.md)

- No app to install on the iPhone: it uses the built-in **Shortcuts** app.
- No dependencies on Windows: one Python file, standard library only.
- Works both ways: PC → iPhone too.
- Plain text, emoji and any language. Rich text from iOS is converted to plain text automatically.

## How it works

```
iPhone                          Windows PC
Copy text                       server.py (runs in background)
Back Tap → Shortcut  ──HTTP──▶  puts text on the clipboard
                                Ctrl+V ✔
```

A tiny HTTP server on your PC listens on your local network. An iPhone Shortcut reads the clipboard and sends it to the server, which puts it on the Windows clipboard. Requests need a secret token.

> **Why not fully automatic like on a Mac?** iOS doesn't let any third-party app read the clipboard in the background. One tap (Back Tap, the Action button or a widget) is the closest you can get.

## Requirements

- Windows 10/11
- [Python 3.8+](https://www.python.org/downloads/) (`python` and `pythonw` on PATH)
- iPhone and PC on the same Wi-Fi network (or see [Tailscale](#outside-your-home-network))

## 1. Install on Windows

Download or clone this repo, then in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

The installer:
- creates `config.json` with a random secret token;
- adds a firewall rule for TCP port 8765 on **private** networks (you'll see one UAC prompt);
- starts the server at login (a shortcut in your Startup folder, no console window);
- starts the server now and prints the **URL** and **token** for the iPhone.

If it warns that your network is **Public**, switch it to Private: Settings → Network & Internet → Wi-Fi → your network → Network profile type → Private.

Check it from the iPhone: open `http://<your-pc-name>.local:8765/ping` in Safari. You should see `iWinClip ok`.

## 2. iPhone Shortcut: "To PC"

Open **Shortcuts** → **+** → add these actions:

1. **Get Clipboard**
2. **Get Contents of URL**
   - URL: the one the installer printed, e.g. `http://my-pc.local:8765/clip`
   - Tap **>** to expand:
   - **Method**: `POST`
   - **Headers**: add `X-Token` → your token
   - **Request Body**: `File` → pick the **Clipboard** variable
3. *(optional)* **Show Notification**: `Sent to PC`

## 3. Run it with one tap

**Back Tap:** Settings → Accessibility → Touch → Back Tap → Double Tap → your shortcut.

Other options: the Action button (iPhone 15 Pro and newer), a Shortcuts widget on the Home Screen, or Control Center.

## 4. Optional: PC → iPhone

Make a second shortcut, "From PC":

1. **Get Contents of URL**: same URL, **Method** `GET`, **Headers** `X-Token` → your token
2. **Copy to Clipboard**

Put it on Back Tap → Triple Tap.

## Tips

- **Use the PC name, not the IP.** `http://<your-pc-name>.local:8765/clip` keeps working when the IP changes. Windows announces its name on the network via mDNS. If it doesn't resolve on your network, use the IP address the installer printed.
- <a id="outside-your-home-network"></a>**Outside your home network:** install [Tailscale](https://tailscale.com) on both devices and use the PC's Tailscale address in the URL.
- **Log:** `iwinclip.log` next to `server.py`.
- **New token:** delete `token` from `config.json` and run `install.ps1` again.
- **Port:** change `port` in `config.json`, then run `install.ps1` again.
- **Uninstall:** `powershell -ExecutionPolicy Bypass -File .\uninstall.ps1`

## API

| Request | Header | Body | Result |
|---|---|---|---|
| `POST /clip` | `X-Token` | text (UTF-8 or RTF) | sets the PC clipboard |
| `GET /clip` | `X-Token` | — | returns the PC clipboard as text |
| `GET /ping` | — | — | `iWinClip ok` |

## Security

- Traffic on your local network is **not encrypted** (plain HTTP). Anyone on the same network who can see it could read what you send. Use it on networks you trust, or through Tailscale, which encrypts traffic.
- Without the token the server rejects every request.
- The firewall rule only opens the port on private networks.

## Limitations

- Text only, no images or files (yet).
- Windows only on the PC side.

## License

[MIT](LICENSE)
