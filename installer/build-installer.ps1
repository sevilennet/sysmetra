# Kurulum dosyasını üretir:  dist\SevilenMonitor-Kurulum-<sürüm>.exe
#   1) dotnet publish  (kendi içinde .NET çalışma zamanı olan tek dosya, win-x64)
#   2) IExpress ile kendi kendine açılan kurulum paketi
param([string]$DotnetDir = "$env:USERPROFILE\.dotnet")
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$env:DOTNET_ROOT = $DotnetDir; $env:Path = "$DotnetDir;$env:Path"; $env:DOTNET_CLI_TELEMETRY_OPTOUT = 1
$version = ([xml](Get-Content "$root\SevilenMonitor.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$pub  = "$root\dist\publish"
$stage = "$root\dist\stage"
Remove-Item $pub, $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $pub, $stage | Out-Null

dotnet publish "$root\SevilenMonitor.csproj" -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=None -o $pub
if ($LASTEXITCODE -ne 0) { throw "publish başarısız" }

Copy-Item "$pub\SevilenMonitor.exe" $stage
Copy-Item "$PSScriptRoot\Install.ps1", "$PSScriptRoot\Uninstall.ps1", "$PSScriptRoot\setup.cmd" $stage
Set-Content "$stage\VERSION" $version

$outExe = "$root\dist\SevilenMonitor-Kurulum-$version.exe"
Remove-Item $outExe -Force -ErrorAction SilentlyContinue
$files = Get-ChildItem $stage -File
$fileLines = ($files | ForEach-Object { "%FILE$([array]::IndexOf($files.Name, $_.Name))%=" }) -join "`r`n"
$strLines  = ($files | ForEach-Object { "FILE$([array]::IndexOf($files.Name, $_.Name))=`"$($_.Name)`"" }) -join "`r`n"
$srcLines  = ($files | ForEach-Object { "%FILE$([array]::IndexOf($files.Name, $_.Name))%=" }) -join "`r`n"
$sed = @"
[Version]
Class=IEXPRESS
SEDVersion=3
[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=0
HideExtractAnimation=1
UseLongFileName=1
InsideCompressed=0
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=N
InstallPrompt=%InstallPrompt%
DisplayLicense=%DisplayLicense%
FinishMessage=%FinishMessage%
TargetName=%TargetName%
FriendlyName=%FriendlyName%
AppLaunched=%AppLaunched%
PostInstallCmd=%PostInstallCmd%
AdminQuietInstCmd=%AdminQuietInstCmd%
UserQuietInstCmd=%UserQuietInstCmd%
SourceFiles=SourceFiles
[Strings]
InstallPrompt=
DisplayLicense=
FinishMessage=
TargetName=$outExe
FriendlyName=Sevilen Monitor Kurulum $version
AppLaunched=cmd /c setup.cmd
PostInstallCmd=<None>
AdminQuietInstCmd=
UserQuietInstCmd=
$strLines
[SourceFiles]
SourceFiles0=$stage\
[SourceFiles0]
$srcLines
"@
Set-Content "$root\dist\setup.sed" $sed -Encoding ASCII
# Start-Process ile çağrıldığında IExpress exit 1 döndürüyordu; cmd /c ile sorunsuz çalışır.
cmd /c "iexpress.exe /N /Q `"$root\dist\setup.sed`""
# IExpress kendi alt sürecini başlatıp hemen dönebilir: dosya oluşana ve boyutu sabitlenene kadar bekle.
$last = -1
for ($i = 0; $i -lt 180; $i++) {
    if (Test-Path $outExe) {
        $len = (Get-Item $outExe).Length
        if ($len -gt 0 -and $len -eq $last) { break }
        $last = $len
    }
    Start-Sleep 1
}
if (-not (Test-Path $outExe)) { throw "IExpress kurulum dosyasını üretemedi" }
Get-Item $outExe | Select-Object FullName, @{n='MB';e={[math]::Round($_.Length/1MB,1)}}
