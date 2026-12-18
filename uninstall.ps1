# Removes iWinClip autostart, stops the server, removes the firewall rule.
Remove-Item (Join-Path ([Environment]::GetFolderPath('Startup')) 'iWinClip.lnk') -ErrorAction SilentlyContinue
Get-CimInstance Win32_Process -Filter "Name='pythonw.exe'" |
    Where-Object { $_.CommandLine -like "*iWinClip*server.py*" } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
if (Get-NetFirewallRule -DisplayName 'iWinClip' -ErrorAction SilentlyContinue) {
    Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile', '-Command', "Remove-NetFirewallRule -DisplayName 'iWinClip'"
}
Write-Host "iWinClip removed. (config.json and the folder are left in place.)"
