# iWinClip installer: firewall rule, autostart at login, start now, show the settings for the iPhone.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$server = Join-Path $here 'server.py'
$pythonw = (Get-Command pythonw -ErrorAction Stop).Source

# 1. Create config.json (token + port) if missing
$python = (Get-Command python -ErrorAction Stop).Source
& $python -c "import sys; sys.path.insert(0, r'$here'); import server" | Out-Null
$cfg = Get-Content (Join-Path $here 'config.json') -Raw | ConvertFrom-Json
$port = $cfg.port

# 2. Firewall rule (needs admin once; private networks only)
$ruleName = 'iWinClip'
if (-not (Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue)) {
    Write-Host "Adding firewall rule (a UAC prompt will appear)..."
    $cmd = "New-NetFirewallRule -DisplayName '$ruleName' -Direction Inbound -Protocol TCP -LocalPort $port -Action Allow -Profile Private"
    Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile', '-Command', $cmd
}

# 3. Autostart: shortcut in the Startup folder
$startup = [Environment]::GetFolderPath('Startup')
$lnkPath = Join-Path $startup 'iWinClip.lnk'
$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut($lnkPath)
$lnk.TargetPath = $pythonw
$lnk.Arguments = "`"$server`""
$lnk.WorkingDirectory = $here
$lnk.Save()

# 4. (Re)start the server now
Get-CimInstance Win32_Process -Filter "Name='pythonw.exe'" |
    Where-Object { $_.CommandLine -like "*iWinClip*server.py*" } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
Start-Process $pythonw -ArgumentList "`"$server`"" -WorkingDirectory $here -WindowStyle Hidden

# 5. Warn if Wi-Fi is marked Public (firewall rule only covers Private)
$public = Get-NetConnectionProfile | Where-Object { $_.NetworkCategory -eq 'Public' }
if ($public) {
    Write-Warning "Network '$($public.Name -join ', ')' is set to Public. Switch it to Private in Settings > Network & Internet > Wi-Fi > (your network), or the iPhone can't connect."
}

# 6. Show what to enter in the Shortcut
$ips = Get-NetIPAddress -AddressFamily IPv4 |
    Where-Object { $_.PrefixOrigin -in 'Dhcp', 'Manual' -and $_.IPAddress -notlike '169.254*' } |
    Select-Object -ExpandProperty IPAddress
$hostName = $env:COMPUTERNAME.ToLower()
Write-Host ""
Write-Host "iWinClip is running." -ForegroundColor Green
Write-Host "  URL:   http://${hostName}.local:$port/clip   (recommended: survives IP changes)" -ForegroundColor Cyan
foreach ($ip in $ips) { Write-Host "  or:    http://${ip}:$port/clip" -ForegroundColor DarkCyan }
Write-Host "  Token: $($cfg.token)" -ForegroundColor Cyan
Write-Host "Put these into the iPhone Shortcut (see README.md)."
