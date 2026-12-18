# Building the iWinClip shortcut

[Українською](shortcut.uk.md)

You don't have to build anything: the ready-made shortcuts are [iWinClip](https://www.icloud.com/shortcuts/9b74a13798fc443a9b366dfb710abfd2) and [iWinClipGet](https://www.icloud.com/shortcuts/0163a9776e53464b9d0673f916df5282). This page is for building or checking them yourself.

The shortcut has no address or token inside. It keeps them in a small file, `iWinClip.txt`, in the Shortcuts folder of iCloud Drive. To fill that file, you point the iPhone camera at the QR code in the iWinClip window on your PC: the code opens Shortcuts and runs iWinClip with the settings.

> **Name it exactly `iWinClip` and don't rename it.** The QR code runs the shortcut by this name. If you already have a shortcut with that name, rename the old one first.

## Shortcut 1: "iWinClip" (iPhone → PC)

Open **Shortcuts** → **+**, name it `iWinClip`.

**Input settings.** Tap the **ⓘ** (Details) button at the bottom and turn on **Show in Share Sheet**. A line *Receive … input from …* appears at the top of the shortcut:
- tap the input types and leave only **Text**;
- tap *If there's no input* and choose **Continue**.

If the **If** action below shows no condition, tap *Shortcut Input* in it and set **Type** to **Text**.

Back Tap runs the shortcut with no input, so this must be **Continue**.

Then add these actions in order:

1. **If** → *Shortcut Input* → **has any value**

   *Inside If (this is the pairing, from the QR code):*
   1. **Get Dictionary from Input** → input *Shortcut Input*
   2. **Get Dictionary Value** → **Value** for key `t`
   3. **If** *Dictionary Value* → **does not have any value** → **Show Alert** `This isn't an iWinClip code` → **Stop This Shortcut** → **End If**
   4. **Get Dictionary Value** → **Value** for key `u` (input: *Dictionary*)
   5. **Show Alert**: `Connect to` *Dictionary Value*`?` with **Show Cancel Button** on. Tapping Cancel stops the shortcut.
   6. **Save File** (the one with the document icon, not "Save … as" with a *Global* switch) → input *Shortcut Input*; tap **>**: **Ask Where to Save** off, Destination **Shortcuts**, Subpath `iWinClip.txt`, **Overwrite If File Exists** on. iOS saves text as `.txt`, so keep that extension.
   7. **Show Notification** `iWinClip connected`
   8. **Stop This Shortcut**

   *Otherwise:* leave empty. **End If**.

2. **Get File from Folder**: Folder **Shortcuts**, Path `iWinClip.txt`; tap **>** and turn **Error If Not Found** off
3. **If** *File* → **does not have any value** → **Show Alert** `Open iWinClip on your PC and scan the QR code with the iPhone camera` → **Stop This Shortcut** → **End If**
4. **Get Dictionary from Input** → input *File*
5. **Get Dictionary Value** → key `u` → **Set Variable** `URL`
6. **Get Dictionary Value** → key `t` (input: *Dictionary*) → **Set Variable** `Token`
7. **Get Clipboard**
8. **Get Contents of URL**: URL *URL*; **Method** `POST`; **Headers** `X-Token` → *Token*; **Request Body** `File` → *Clipboard* (if the PC answers `empty`, this File field is blank)
9. **Show Notification** → *Contents of URL*

**Why the confirmation in step 1.5 matters:** anyone can make a QR code that runs a shortcut named iWinClip. Without the question, a stranger's code could quietly change the address, and your next Back Tap would send your clipboard to them.

## Shortcut 2: "iWinClipGet" (PC → iPhone, optional)

1. **Get File from Folder**: Folder **Shortcuts**, Path `iWinClip.txt`
2. **Get Dictionary from Input** → input *File*
3. **Get Dictionary Value** `u` → **Set Variable** `URL`
4. **Get Dictionary Value** `t` (input: *Dictionary*) → **Set Variable** `Token`
5. **Get Contents of URL**: *URL*, **Method** `GET`, **Headers** `X-Token` → *Token*
6. **Copy to Clipboard** → *Contents of URL*
7. **If** *Contents of URL* → tap it, choose **File Size** → **has any value** → **Show Notification** `Copied from the PC`
8. **Otherwise** → **Show Notification** `Nothing to copy` → **End If**

## Connect and use

1. On the PC, open iWinClip (click its icon next to the clock).
2. Point the iPhone **Camera** at the QR code and tap the yellow **Shortcuts** link. Confirm **Connect**.
3. Settings → Accessibility → Touch → **Back Tap** → Double Tap → **iWinClip** (and Triple Tap → **iWinClipGet**).

The first time, iOS may ask to let the shortcut access the file and connect to your PC: allow both.

**Reconnect** (new PC, new token): scan the QR code again.

## Share it

Long-press the shortcut → **Share** → **Copy iCloud Link**. Before sharing, check that no action contains your address or token: with this design they only live in `iWinClip.txt`, which isn't shared.

## What's in the QR code

```
shortcuts://run-shortcut?name=iWinClip&input=text&text={"v":1,"u":"http://my-pc.local:8765/clip","t":"..."}
```

(URL-encoded.) `u` is the PC's address by name, so it keeps working when the IP changes; `t` is the token.

## If the camera doesn't offer to open the code

Use the **Code Scanner** in Control Center instead of the Camera app: it opens the same link.
