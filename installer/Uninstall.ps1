# SysMetra kaldırma.
$ErrorActionPreference = 'SilentlyContinue'
$id = [Security.Principal.WindowsIdentity]::GetCurrent()
if (-not ([Security.Principal.WindowsPrincipal]$id).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process powershell -Verb RunAs -Wait -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    exit
}
$dir = Split-Path -Parent $PSCommandPath
Get-Process SysMetra | ForEach-Object { [void]$_.CloseMainWindow(); Start-Sleep -Seconds 2 }
Get-Process SysMetra | Stop-Process -Force
Unregister-ScheduledTask -TaskName 'SysMetra' -Confirm:$false -ErrorAction SilentlyContinue
Unregister-ScheduledTask -TaskName 'SysMetraOpen' -Confirm:$false -ErrorAction SilentlyContinue
Remove-Item (Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\SysMetra.lnk') -Force
Remove-Item 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SysMetra' -Recurse -Force
# Kullanıcı ayarları (%AppData%\SysMetra) bilerek silinmez.
# Klasörü, bu betik kapandıktan sonra sil.
Start-Process cmd.exe -WindowStyle Hidden -ArgumentList "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q `"$dir`""
