# Building the iWinClip Shortcut (with QR pairing)

[Українською](shortcut.uk.md)

You only need this once. After that, share your shortcut with an iCloud link and other people just tap "Add Shortcut".

The shortcut reads its settings (address and token) from a small file, `iWinClip.json`, in the Shortcuts folder of iCloud Drive. If the file doesn't exist yet, it opens the camera so you can scan the QR code from the iWinClip window on your PC.

> **Before sharing:** the settings live in that file, not inside the shortcut, so the shortcut itself contains no address or token. It's safe to share.

## Shortcut 1: "iWinClip" (iPhone → PC)

Open **Shortcuts** → **+**, name it `iWinClip`, and add these actions in order:

1. **Get File from Folder**
   - Folder: **Shortcuts**
   - Path: `iWinClip.json`
   - Tap **>** and turn **Error If Not Found** off.
2. **If** → *File* → **has any value**
   - inside **If**: **Set Variable** → name `Config`, input *File*
   - inside **Otherwise**:
     1. **Scan QR or Barcode**
     2. **Save File** → input *QR/Barcode*; tap **>**: **Ask Where to Save** off, Destination: **Shortcuts**, Subpath `iWinClip.json`, **Overwrite If File Exists** on
     3. **Set Variable** → name `Config`, input *QR/Barcode*
3. **Get Dictionary from Input** → input *Config*
4. **Get Dictionary Value** → **Value** for key `url` → then **Set Variable** `URL`
5. **Get Dictionary Value** → **Value** for key `token` (input: *Dictionary* from step 3) → **Set Variable** `Token`
6. **Get Clipboard**
7. **Get Contents of URL**
   - URL: *URL* variable
   - **Method**: `POST`
   - **Headers**: `X-Token` → *Token* variable
   - **Request Body**: `File` → *Clipboard*
8. **Show Notification** → *Contents of URL*

Run it once: the camera opens, scan the QR code on the PC. From then on it just sends.

**Re-pair** (new PC, new token): delete `iWinClip.json` in Files → iCloud Drive → Shortcuts, and run the shortcut again.

## Shortcut 2: "iWinClip: from PC" (PC → iPhone, optional)

1. **Get File from Folder**: Folder **Shortcuts**, Path `iWinClip.json` (leave Error If Not Found on: run Shortcut 1 first)
2. **Get Dictionary from Input** → input *File*
3. **Get Dictionary Value** `url` → **Set Variable** `URL`
4. **Get Dictionary Value** `token` (input: *Dictionary*) → **Set Variable** `Token`
5. **Get Contents of URL**: *URL*, **Method** `GET`, **Headers** `X-Token` → *Token*
6. **Copy to Clipboard** → *Contents of URL*

## One tap

Settings → Accessibility → Touch → **Back Tap** → Double Tap → **iWinClip** (and Triple Tap → **iWinClip: from PC**).

## Share it

In Shortcuts, long-press the shortcut → **Share** → **Copy iCloud Link**, and put the link in the README so others can add it with one tap.

## What's in the QR code

```json
{"v":1,"url":"http://my-pc.local:8765/clip","ip":"http://192.168.0.10:8765/clip","token":"..."}
```

`url` uses the PC's name, so it survives IP changes. If names don't resolve on your network, use the key `ip` instead of `url` in step 4.
