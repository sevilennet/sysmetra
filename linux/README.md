# Sevilen Monitor for Linux

**Türkçe** · [English](#english)

![Sevilen Monitor](screenshots/main.png)

Birçok bilgisayar kasası ve sıvı soğutucu, üzerinde küçük bir USB durum ekranıyla gelir. Bu ekranları süren üretici yazılımları ("ARC Monitor", "CPU COOLER V4.0" vb.) yalnızca Windows'ta çalışır. Linux'ta bu ekranlar kararır ya da donup kalır.

**Sevilen Monitor** bu ekranları Linux'ta doğrudan sürer. Hiçbir Windows aracı, Wine ya da arka plan servisi gerekmez. Yanında cam görünümlü bir sistem izleme paneli ve güvenli bir fan kontrolü de sunar.

## Neler yapar?

### Ekranlar

| Ekran | USB kimliği | Gösterdikleri | Yenileme |
|---|---|---|---|
| Kasa segment ekranı (TM1721, "ARC Monitor" ailesi) | `5131:2007` | CPU ve GPU sıcaklığı, CPU ve GPU kullanımı, °C ya da °F | 200 ms |
| İşlemci soğutucu ekranı ("CPU COOLER V4.0" ailesi) | `AA88:8666` | CPU °C, GPU °C, CPU %, RAM %, anakart °C, GPU %, fan devri | 1 sn |

- Kasa ekranı için üç mod vardır:
  - **Otomatik:** sıcaklık ve kullanım arasında 5 saniyede bir geçer.
  - **Sıcaklık**
  - **Kullanım**
- Aynı ailelerden farklı kimlikli OEM cihazlar desteklenir. Kimliklerini **Hakkında** penceresine `VID:PID` olarak yazmanız yeterlidir. Aynı pencere bağlı tüm USB HID cihazlarını da listeler.
- Programdan çıkarken kasa ekranı bekleme düzenine alınır, böylece eski değerlerde donup kalmaz.

### İzleme paneli
- **CPU ve GPU kartları:**
  - Kullanım, sıcaklık ve güç (watt).
  - GPU'da ayrıca VRAM.
  - En çok işlemci ve ekran kartı kullanan 3 uygulama.
- **Bellek:** kullanım yüzdesi ve en çok RAM kullanan uygulamalar.
- **Fan, anakart sıcaklığı ve tahmini toplam tüketim.** Toplam, CPU + GPU + 45 W sabit paydan oluşan bir tahmindir; duvardan ölçüm değildir.
- **Diskler:** marka, model, boyut, sıcaklık (drivetemp/NVMe) ve doluluk.
- **Fanlar ve pompa:**
  - Anakarttaki her fan yuvası gerçek adıyla listelenir. ASUS kartlarda bu adlar "CPU Fan", "AIO Pump" gibidir.
  - Yuva adının üzerine çift tıklayarak kendi adınızı verebilirsiniz.

### Fan kontrolü (güvenlik öncelikli)
- Üç mod vardır:
  - **Otomatik:** BIOS eğrisi kullanılır. Her açılışta varsayılan budur.
  - **Manuel:** her fan için ayrı kaydırıcı.
  - **Turbo:** fanlar %100'de döner.
- Fanlar hiçbir koşulda **%35'in altına inmez**.
- **Pompaya asla dokunulmaz.** Pompa her zaman BIOS ayarında kalır.
- Manuel moddayken CPU **85 °C** ya da GPU **88 °C** olursa program kendiliğinden **Turbo**'ya geçer.
- Program kapanırken fanlar BIOS kontrolüne geri verilir.
- Program çökerse ya da elektrik kesilirse, fanların eski durumu `~/.local/state/sevilen-monitor/fan-restore.json` dosyasında saklıdır. Program bir sonraki açılışta bu durumu geri yükler.

### Masaüstü
- Sistem saatinin yanında küçük simgeyle çalışabilir.
- Oturum açılınca başlayabilir. Bunun için `~/.config/autostart` kullanılır.
- Tek kopya çalışır. Programı ikinci kez açarsanız var olan pencere öne gelir.
- Pencereyi kapatırken "arka planda çalışsın mı?" diye sorar. Pencere gizliyken animasyon ve arayüz işleri durur.
- 16 dil desteklenir. Bayrakla seçilir; Arapça için sağdan sola düzen vardır.
  - Desteklenen diller: Türkçe, English, Deutsch, Français, Español, Italiano, Português, Русский, العربية, 日本語, 한국어, 简体中文, 繁體中文, Nederlands, Polski, Čeština.

## Sensörler nereden okunur?

Hiçbir kapalı sürücü kullanılmaz. Değerler doğrudan Linux çekirdeğinden okunur:

| Değer | Kaynak |
|---|---|
| CPU sıcaklığı | `k10temp` (AMD, Tctl) / `coretemp` (Intel) |
| CPU kullanımı ve frekansı | `/proc/stat`, `cpufreq` |
| CPU gücü | RAPL enerji sayacı (`/sys/class/powercap`) |
| AMD GPU | `amdgpu`: kullanım, sıcaklık, güç, VRAM. Ticari ad `amdgpu.ids` tablosundan alınır |
| NVIDIA GPU | NVML (`libnvidia-ml.so.1`, sürücüyle gelir) |
| Anakart sıcaklığı ve fanlar | `hwmon`: `nct6775` (Nuvoton), `it87`, `f71882fg` vb. |
| Disk sıcaklığı | `drivetemp` (SATA), `nvme` |
| Uygulama bazlı GPU kullanımı | DRM `fdinfo` |

## Kurulum

### Arch Linux, CachyOS, Manjaro, EndeavourOS (AUR)

```sh
yay -S sevilen-monitor-bin      # hazır derlenmiş sürüm
# ya da
yay -S sevilen-monitor          # kaynaktan derler (.NET 10 SDK gerekir)
```

### Tüm dağıtımlar (hazır paket)

```sh
tar xf sevilen-monitor-1.0.0-linux-x64.tar.gz
cd sevilen-monitor-1.0.0
sh packaging/install-user.sh          # ~/.local altına kurar, yönetici gerekmez
```

İlk açılışta altta **"İzinleri kur"** düğmesi çıkarsa ona bir kez basın. Açılan pencerede yönetici şifrenizi girin. Bu adım:
- Ekranlar için bir udev kuralı kurar. Kural, oturumu açık kullanıcıya erişim verir (`uaccess`).
- `sevilen-monitor` grubunu oluşturur ve sizi bu gruba ekler. Fan PWM yazma ve RAPL okuma izni bu gruba verilir.
- Açılışta `nct6775` ve `drivetemp` modüllerini yükler.

Fan kontrolü ve CPU gücü için bir kez **oturumu kapatıp yeniden açın**. Grup üyeliği ancak yeni oturumda geçerli olur. Ekranlar bunu beklemeden hemen çalışır.

Kaldırmak için:

```sh
pkexec ~/.local/share/sevilen-monitor/packaging/sevilen-monitor-setup remove
rm -r ~/.local/share/sevilen-monitor ~/.local/bin/sevilen-monitor \
      ~/.local/share/applications/io.github.sevilennet.SevilenMonitor.desktop \
      ~/.config/sevilen-monitor ~/.config/autostart/sevilen-monitor.desktop
```

## Güvenlik ve gizlilik
- Program **root olarak çalışmaz** ve arka planda bir servis bırakmaz.
- Yönetici şifresi yalnızca "İzinleri kur" adımında sorulur. Şifreyi sistemin kendi penceresi (polkit/pkexec) sorar; program şifreyi hiç görmez.
- İnternete hiçbir veri göndermez. Telemetri yoktur.
- Ayarlar `~/.config/sevilen-monitor/settings.json` dosyasında tutulur.

## Komut satırı

| Parametre | Ne yapar |
|---|---|
| `--tray` | Pencere açmadan, sistem saatinin yanında başlar |
| `--dump` | Tüm sensörleri, fanları, diskleri ve HID cihazlarını yazdırıp çıkar. Hata bildirirken bunun çıktısını ekleyin |
| `--headless [--seconds=N]` | Arayüz olmadan yalnızca ekranlara veri gönderir. Sunucu ya da masaüstü olmayan sistemler içindir |

## Kaynaktan derleme

```sh
git clone https://github.com/sevilennet/sevilen-monitor
cd sevilen-monitor/linux/src
dotnet publish -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o out
./out/sevilen-monitor
```

Gereken araçlar: .NET 10 SDK. Arayüz Avalonia 12 ile yazılmıştır ve hem Wayland hem X11'de çalışır.

## Bilinen sınırlar
- Fan kontrolü için anakartın Super I/O yongasının çekirdekte yazılabilir sürücüsü olması gerekir: `nct6775`, `it87`, `f71882fg`, `w83627ehf`. Bazı dizüstü ve OEM kartlarda fanlar yalnızca izlenebilir.
- Intel CPU gücü RAPL ile okunur. Desteklemeyen sistemlerde değer "–" görünür.
- Ekranın neyi nasıl çizdiğine cihazın kendi yazılımı karar verir. Gönderilen veri, orijinal programların veri paketiyle birebir aynıdır.
- Flatpak/Flathub paketi henüz yok. Sandbox içinden fan yazmak (`/sys`) mümkün olmadığı için Flatpak sürümü yalnızca ekranları ve sensörleri destekleyebilir.

## Katkı
Hata bildirimleri, yeni ekran modelleri ve çeviriler memnuniyetle karşılanır. Elinizde farklı bir kasa ya da soğutucu ekranı varsa `sevilen-monitor --dump` çıktısını ve cihazın Windows yazılımının adını bir *issue* olarak gönderin.

## Lisans
[GPL-3.0-or-later](../LICENSE) · © 2026 Sevilen Media

---

<a name="english"></a>
# English

Many PC cases and AIO coolers ship with a small USB status screen. The vendor tools that drive them ("ARC Monitor", "CPU COOLER V4.0"…) are Windows-only, so on Linux these screens stay dark or frozen.

**Sevilen Monitor** drives these screens natively on Linux, with no Wine, no vendor tool and no background daemon. It also adds a glass-style system dashboard and safe fan control.

## Features
- **Case segment display**, `5131:2007`:
  - Shows CPU and GPU temperature and usage, in °C or °F.
  - Modes: Auto (switches every 5 s), Temperature or Usage.
  - Refreshes every 200 ms.
- **CPU cooler display**, `AA88:8666`:
  - Shows CPU and GPU temperature, CPU and GPU usage, RAM, motherboard temperature and fan rpm.
  - Refreshes once per second.
- **Other OEM units of the same families:** enter their `VID:PID` in the About window.
- **Dashboard:**
  - CPU and GPU usage, temperature, power and VRAM, plus the top 3 apps.
  - Memory, fans, motherboard temperature and an estimated total power draw.
  - Disks with brand, model, size, temperature and usage.
- **Fan control: Auto (BIOS), Manual (per-fan sliders) and Turbo.**
  - Fans never go below **35%**.
  - **The pump is never touched.**
  - In Manual mode the app switches to Turbo automatically at CPU 85 °C or GPU 88 °C.
  - Fans go back to BIOS control on exit, and are restored after a crash.
- **Desktop integration:**
  - Tray icon, start at login and single instance.
  - Asks before closing.
  - 16 languages, including right-to-left Arabic.
- **No root process and no telemetry.** All sensors come from the kernel: `k10temp`/`coretemp`, RAPL, `amdgpu`, NVML, `hwmon` (`nct6775`, `it87`…), `drivetemp`, DRM `fdinfo`.

## Install
- **Arch-based (AUR):** `yay -S sevilen-monitor-bin`, or `sevilen-monitor` to build from source.
- **Any distro:**
  1. Extract the release tarball.
  2. Run `sh packaging/install-user.sh`.

On first start, click **"Set up permissions"** once if the button appears, and enter your admin password in the system (polkit) dialog. This step:
- Installs a udev rule (`uaccess` for the displays).
- Creates the `sevilen-monitor` group, which gets fan PWM write and RAPL read access.
- Loads `nct6775` and `drivetemp` at boot.

Log out and back in once to enable fan control and CPU power.

## Command line
- `--tray`: start hidden in the tray.
- `--dump`: print every sensor, fan, disk and HID device. Please attach this when reporting issues.
- `--headless [--seconds=N]`: drive the displays without a GUI.

## Build
```sh
cd linux/src
dotnet publish -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o out
```
Requires the .NET 10 SDK. The UI uses Avalonia 12 and runs on Wayland and X11.

## License
[GPL-3.0-or-later](../LICENSE) · © 2026 Sevilen Media
