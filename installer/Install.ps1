# SysMetra kurulumu. Yönetici hakkı ister (Program Files + görev zamanlayıcı).
$ErrorActionPreference = 'Stop'
$id = [Security.Principal.WindowsIdentity]::GetCurrent()
if (-not ([Security.Principal.WindowsPrincipal]$id).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process powershell -Verb RunAs -Wait -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    exit
}
Add-Type -AssemblyName System.Windows.Forms
$src     = Split-Path -Parent $PSCommandPath
$dir     = Join-Path $env:ProgramFiles 'SysMetra'
$exe     = Join-Path $dir 'SysMetra.exe'
$version = (Get-Content (Join-Path $src 'VERSION') -ErrorAction SilentlyContinue | Select-Object -First 1)
if (-not $version) { $version = '1.0.0' }

try {
    # Yalnızca kendi uygulamamızın çalışan örneğini kapat (güncelleme için)
    Get-Process SysMetra -ErrorAction SilentlyContinue | ForEach-Object { [void]$_.CloseMainWindow(); Start-Sleep -Seconds 2 }
    Get-Process SysMetra -ErrorAction SilentlyContinue | Stop-Process -Force

    # Eski adla (Sevilen Monitor) kurulmuş sürümü kaldır; kullanıcı ayarları programın ilk açılışında taşınır
    Get-Process SevilenMonitor -ErrorAction SilentlyContinue | ForEach-Object { [void]$_.CloseMainWindow(); Start-Sleep -Seconds 2 }
    Get-Process SevilenMonitor -ErrorAction SilentlyContinue | Stop-Process -Force
    'SevilenMonitor', 'SevilenMonitorOpen' | ForEach-Object { Unregister-ScheduledTask -TaskName $_ -Confirm:$false -ErrorAction SilentlyContinue }
    Remove-Item (Join-Path $env:ProgramFiles 'Sevilen Monitor') -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\Sevilen Monitor.lnk') -Force -ErrorAction SilentlyContinue
    Remove-Item 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SevilenMonitor' -Recurse -Force -ErrorAction SilentlyContinue

    New-Item -ItemType Directory -Force $dir | Out-Null
    Copy-Item (Join-Path $src 'SysMetra.exe') $exe -Force
    Copy-Item (Join-Path $src 'Uninstall.ps1') (Join-Path $dir 'Uninstall.ps1') -Force

    # Başlat menüsü kısayolu
    $lnk = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\SysMetra.lnk'
    $sh = New-Object -ComObject WScript.Shell
    # Kısayol, yüksek yetkili "SysMetra" görevini çalıştırır: elle açarken de UAC sorusu çıkmaz.
    $s = $sh.CreateShortcut($lnk)
    $s.TargetPath = Join-Path $env:SystemRoot 'System32\schtasks.exe'
    $s.Arguments = '/run /tn "SysMetraOpen"'
    $s.IconLocation = "$exe,0"; $s.WindowStyle = 7; $s.WorkingDirectory = $dir; $s.Description = 'SysMetra'; $s.Save()

    # Programlar ve Özellikler kaydı
    $k = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SysMetra'
    New-Item -Path $k -Force | Out-Null
    $size = [int]((Get-Item $exe).Length / 1KB)
    $vals = @{
        DisplayName = 'SysMetra'; DisplayVersion = $version; Publisher = 'Sevilen'
        InstallLocation = $dir; DisplayIcon = $exe; EstimatedSize = $size
        UninstallString = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$dir\Uninstall.ps1`""
    }
    foreach ($n in $vals.Keys) { New-ItemProperty -Path $k -Name $n -Value $vals[$n] -Force | Out-Null }
    New-ItemProperty -Path $k -Name NoModify -Value 1 -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $k -Name NoRepair -Value 1 -PropertyType DWord -Force | Out-Null

    # Windows açılışında UAC sormadan başlat (en yüksek ayrıcalıklı görev). Uygulama içindeki anahtardan kapatılabilir.
    $act = New-ScheduledTaskAction -Execute $exe -Argument '--tray' -WorkingDirectory $dir
    $trg = New-ScheduledTaskTrigger -AtLogOn -User "$env:USERDOMAIN\$env:USERNAME"
    $pri = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Highest
    $set = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero)
    Register-ScheduledTask -TaskName 'SysMetra' -Action $act -Trigger $trg -Principal $pri -Settings $set -Force | Out-Null
    # Başlat menüsü kısayolu için tetikleyicisiz görev: elle açarken pencere görünür, UAC sorulmaz
    $act2 = New-ScheduledTaskAction -Execute $exe -WorkingDirectory $dir
    Register-ScheduledTask -TaskName 'SysMetraOpen' -Action $act2 -Principal $pri -Settings $set -Force | Out-Null

    [void][Windows.Forms.MessageBox]::Show("Kurulum tamamlandı.`n`nBaşlat menüsünden 'SysMetra' ile açabilirsiniz.`n`nNot: Eski 'ARC Monitor' ve 'CPU COOLER' yazılımları açıkken SysMetra ekranlara veri göndermez (çakışmayı önlemek için).", 'SysMetra', 'OK', 'Information')
}
catch {
    [void][Windows.Forms.MessageBox]::Show("Kurulum başarısız:`n$($_.Exception.Message)", 'SysMetra', 'OK', 'Error')
    exit 1
}
