# iWinClip image helper. Called by server.py.
#   set <file> <outbase>  decode any image Windows can read (PNG, JPEG, GIF, BMP, WebP, HEIC...) and write
#                         <outbase>.bmp (for the clipboard bitmap) and, if the image has transparency, <outbase>.png
#   get <file>            save the image on the clipboard as PNG (exit code 2 if there is none)
param(
    [Parameter(Mandatory)][ValidateSet('set', 'get')][string]$Mode,
    [Parameter(Mandatory)][string]$Path,
    [string]$OutBase
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase, System.Windows.Forms, System.Drawing

function Get-Orientation($frame) {
    foreach ($q in 'System.Photo.Orientation', '/app1/ifd/{ushort=274}', '/ifd/{ushort=274}') {
        try {
            $v = $frame.Metadata.GetQuery($q)
            if ($v) { return [int]$v }
        } catch {}
    }
    return 1
}

function Save-Encoded($encoder, $source, $file) {
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($source))
    $out = [IO.File]::Create($file)
    try { $encoder.Save($out) } finally { $out.Close() }
}

if ($Mode -eq 'set') {
    $in = New-Object IO.MemoryStream(, [IO.File]::ReadAllBytes($Path))
    $decoder = [Windows.Media.Imaging.BitmapDecoder]::Create(
        $in, [Windows.Media.Imaging.BitmapCreateOptions]::None, [Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
    $frame = $decoder.Frames[0]
    [Windows.Media.Imaging.BitmapSource]$src = $frame

    # Camera photos store rotation in metadata instead of rotating pixels.
    $angle = switch (Get-Orientation $frame) { 3 { 180 } 6 { 90 } 8 { 270 } default { 0 } }
    if ($angle) {
        $src = New-Object Windows.Media.Imaging.TransformedBitmap($src, (New-Object Windows.Media.RotateTransform($angle)))
    }

    $pf = [Windows.Media.PixelFormats]
    $hasAlpha = $frame.Format -in @($pf::Bgra32, $pf::Pbgra32, $pf::Rgba64, $pf::Prgba64, $pf::Rgba128Float, $pf::Prgba128Float)
    if (-not $hasAlpha -and $frame.Palette) {
        $hasAlpha = [bool]($frame.Palette.Colors | Where-Object { $_.A -lt 255 } | Select-Object -First 1)
    }

    if ($hasAlpha) {
        # PNG keeps transparency (browsers, Office, Discord, Telegram)...
        $rgba = New-Object Windows.Media.Imaging.FormatConvertedBitmap($src, $pf::Bgra32, $null, 0)
        Save-Encoded (New-Object Windows.Media.Imaging.PngBitmapEncoder) $rgba "$OutBase.png"
        # ...and the plain bitmap gets a white background instead of black.
        $w = $src.PixelWidth; $h = $src.PixelHeight
        $visual = New-Object Windows.Media.DrawingVisual
        $dc = $visual.RenderOpen()
        $dc.DrawRectangle([Windows.Media.Brushes]::White, $null, (New-Object Windows.Rect(0, 0, $w, $h)))
        $dc.DrawImage($rgba, (New-Object Windows.Rect(0, 0, $w, $h)))
        $dc.Close()
        $rtb = New-Object Windows.Media.Imaging.RenderTargetBitmap($w, $h, 96, 96, $pf::Pbgra32)
        $rtb.Render($visual)
        $src = $rtb
    }

    # Uncompressed bitmap: fast even for 24 MP photos (PNG encoding would take seconds).
    $rgb = New-Object Windows.Media.Imaging.FormatConvertedBitmap($src, $pf::Bgr24, $null, 0)
    Save-Encoded (New-Object Windows.Media.Imaging.BmpBitmapEncoder) $rgb "$OutBase.bmp"
    exit 0
}

# get
if ([Windows.Forms.Clipboard]::ContainsData('PNG')) {
    $s = [Windows.Forms.Clipboard]::GetData('PNG')
    $out = [IO.File]::Create($Path)
    try { $s.CopyTo($out) } finally { $out.Close() }
    exit 0
}
if ([Windows.Forms.Clipboard]::ContainsImage()) {
    [Windows.Forms.Clipboard]::GetImage().Save($Path, [Drawing.Imaging.ImageFormat]::Png)
    exit 0
}
exit 2
