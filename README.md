# Sevilen Monitor

ARC Monitor ve CPU COOLER V4.0 yazılımlarının tek bir programda birleştirilmiş hâli (Windows, .NET 8, WPF).

- CPU/GPU sıcaklığı ve kullanımı, bellek, fan, CPU gücü, anakart sıcaklığı
- Tüm diskler ayrı ayrı: marka/model, sıcaklık, doluluk, (varsa) sağlık
- Kasa ekranı (USB HID 5131:2007) ve soğutucu ekranı (USB HID AA88:8666) tek program üzerinden
- Windows ile otomatik başlatma (en yüksek ayrıcalıklı zamanlanmış görev, UAC sormaz)
- 16 dil, bayrak seçici (Türkçe, English, Deutsch, Français, Español, Italiano, Português, Русский, العربية, 日本語, 한국어, 简体中文, 繁體中文, Nederlands, Polski, Čeština)

Eski ARC Monitor / CPU COOLER çalışırken bu program ekranlara veri göndermez (çakışmayı önlemek için).

## Derleme
```
dotnet build -c Release
powershell -File installer\build-installer.ps1   # dist\SevilenMonitor-Kurulum-<sürüm>.exe
```
Sensörler yönetici hakkı gerektirir (app.manifest). Sensör okuma: LibreHardwareMonitorLib.
