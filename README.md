# SysMetra

**İndir / Download:** [Releases](https://github.com/sevilennet/sysmetra/releases/latest) · Web: <https://sevilen.net/software/SysMetra/> · Linux sürümü / Linux version: [linux/README.md](linux/README.md) · Lisans: GPL-3.0

Bilgisayar kasası ve işlemci soğutucusu ekranlarını tek programdan yöneten, sistem izleme paneli olan Windows uygulaması (.NET 8, WPF). Windows 10 (1809+) ve Windows 11 hedeflenir; Windows 10 henüz gerçek cihazda denenmedi.

## Özellikler
- **CPU ve GPU kartları:** kullanım, sıcaklık, watt; GPU'da VRAM; her kartın altında en yoğun 3 uygulama (RAM kartında da)
- **Tahmini toplam tüketim:** CPU + GPU + sabit pay (duvardan gerçek ölçüm değil)
- **Fanlar ve pompa:** tek kartta; Otomatik / Manuel / Turbo. Fanlar %35 altına inemez, açılışta her zaman Otomatik, CPU 85 °C / GPU 88 °C'de Manuel kendiliğinden Turbo'ya geçer, çıkışta fanlar otomatiğe döner
- **Diskler:** marka/model, sıcaklık, doluluk, (varsa) sağlık; SMART yalnızca açılışta bir kez okunur
- **Kasa ekranı** (USB HID 5131:2007) ve **soğutucu ekranı** (USB HID AA88:8666); farklı OEM kimlikleri Hakkında penceresinden girilebilir
- **Arka plan modu:** Windows girişinde pencere açmadan başlar, çarpıya basınca "arka planda çalışsın mı" diye sorar; pencere gizliyken animasyon ve arayüz işi durur, bellek geri verilir
- **Sıcaklık kaydı (kara kutu):** CPU/GPU sıcaklık, yük, watt ve tüm fan/pompa devirleri `%APPDATA%\SysMetra\logs\sicaklik-<tarih>.csv` dosyasına yazılır; 5 sn'de bir, CPU 80 °C ve üstündeyken her saniye. Her satır anında diske işlenir, 14 gün saklanır. Dosya `kapanis`, `windows kapaniyor` ya da `uyku` satırı olmadan bitiyorsa bilgisayar aniden kesilmiştir
- **16 dil**, bayrak seçici (sağdan sola Arapça dahil)
- Tek kopya çalışır; ikinci açış var olan pencereyi öne getirir

## Sensör katmanları (evrensel çalışma)
| Katman | Sürücü | Ne okur |
|---|---|---|
| Windows sayaçları / API | Yok | CPU/RAM kullanımı, GPU kullanımı, VRAM, süreç bazlı kullanım |
| NVIDIA NVML (nvml.dll) | Yok | GPU sıcaklık, watt, kullanım, VRAM (NVIDIA makinede denenmedi) |
| LibreHardwareMonitor | Var (yönetici) | CPU sıcaklık/watt, anakart, fan ve kontrol, disk SMART, AMD/Intel GPU |

LibreHardwareMonitor açılamazsa (sürücü yok, yönetici yok) program "Sınırlı mod" ile çalışmaya devam eder; okunamayan değerler "–" gösterilir. Test için `--nodriver`.

## Komut satırı
`--tray` pencere açmadan başla · `--multi` tek kopya denetimini atla · `--about` · `--closedialog` · `--nodriver` · `--autoquit=N` (N sn sonra kapan) · `--dump=<dosya>` (fan/kontrol/VRAM sensör dökümü)

## Derleme
```
dotnet build -c Release
powershell -File installer\build-installer.ps1   # dist\SysMetra-Kurulum-<sürüm>.exe
```
Windows girişinde `SysMetra` görevi (`--tray`), Başlat menüsü için `SysMetraOpen` görevi kurulur; ikisi de en yüksek ayrıcalıkla çalışır, UAC sormaz.

## Bilinen sınırlar
- Microsoft Store (MSIX) paketi sürücü ve yönetici hakkı kuralları nedeniyle şimdilik uygun değil.
- AMD ekran kartında sürücüsüz sıcaklık/watt yolu yok (yalnızca LibreHardwareMonitor ile).
- Sıvı soğutma pompası, anakart fan yuvalarından biri olarak görünür; ad vermek için henüz arayüz yok.
