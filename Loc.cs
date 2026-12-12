using System.ComponentModel;
using System.Globalization;

namespace SevilenMonitor;

/// <summary>
/// Arayüz dilleri. NetSivo uygulamasındaki 16 dilin tamamı: tr, en, de, fr, es, it, pt, ru, ar, ja, ko,
/// zh-CN, zh-TW, nl, pl, cs. XAML'den  {Binding [anahtar], Source={x:Static local:Loc.I}}  ile bağlanır.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler PropertyChanged;

    public static readonly (string Code, string Name)[] Languages =
    {
        ("tr", "Türkçe"), ("en", "English"), ("de", "Deutsch"), ("fr", "Français"), ("es", "Español"),
        ("it", "Italiano"), ("pt", "Português"), ("ru", "Русский"), ("ar", "العربية"), ("ja", "日本語"),
        ("ko", "한국어"), ("zh-CN", "简体中文"), ("zh-TW", "繁體中文"), ("nl", "Nederlands"), ("pl", "Polski"), ("cs", "Čeština"),
    };

    private static readonly string[] Keys =
    {
        "sensors_ok", "sensors_starting", "sensors_fail", "sensor_err",
        "t_cpu_temp", "t_gpu_temp", "t_cpu_load", "t_gpu_load", "t_mem", "t_fan", "t_power", "t_board", "t_disk_temp", "t_disk_used",
        "avg_clock", "no_sensor", "no_fan", "no_disk", "most_full",
        "case_display", "cooler_display", "case_desc", "cooler_desc",
        "mode_auto", "mode_temp", "mode_usage",
        "st_notfound", "st_ready", "st_connected", "st_connecting",
        "send_switch", "autostart_switch", "banner_managed", "banner_off", "banner_conflict", "language", "autostart_fail",
    };

    private static readonly Dictionary<string, string[]> Packs = new()
    {
        ["tr"] = new[] { "Sensörler çalışıyor", "Sensörler başlatılıyor…", "Sensörler açılamadı: {0}", "Sensör hatası: {0}",
            "CPU sıcaklığı", "GPU sıcaklığı", "CPU kullanımı", "GPU kullanımı", "Bellek", "Fan", "CPU gücü", "Anakart", "Disk sıcaklığı", "Disk doluluğu",
            "Ortalama {0} MHz", "Sensör okunamadı", "Fan sensörü yok", "Disk sıcaklığı okunamadı", "En dolu disk",
            "Kasa ekranı", "Soğutucu ekranı", "CPU ve GPU sıcaklığı / kullanımı", "CPU/GPU sıcaklığı, kullanım, bellek, fan ve güç",
            "Otomatik", "Sıcaklık", "Kullanım",
            "bulunamadı", "hazır (veri gönderilmiyor)", "bağlı · veri gönderiliyor", "bağlanıyor…",
            "Ekranlara veri gönder", "Windows ile başlat", "Ekranlar bu program tarafından yönetiliyor.", "Ekranlara veri gönderme kapalı",
            "“{0}” çalışıyor: çakışmayı önlemek için veri gönderilmiyor", "Dil", "Otomatik başlatma ayarlanamadı: {0}" },

        ["en"] = new[] { "Sensors running", "Starting sensors…", "Sensors failed to open: {0}", "Sensor error: {0}",
            "CPU temperature", "GPU temperature", "CPU usage", "GPU usage", "Memory", "Fan", "CPU power", "Motherboard", "Disk temperature", "Disk usage",
            "Average {0} MHz", "Sensor unreadable", "No fan sensor", "Disk temperature unreadable", "Fullest disk",
            "Case display", "Cooler display", "CPU & GPU temperature / usage", "CPU/GPU temperature, usage, memory, fan and power",
            "Auto", "Temperature", "Usage",
            "not found", "ready (not sending)", "connected · sending data", "connecting…",
            "Send data to displays", "Start with Windows", "The displays are managed by this program.", "Sending to displays is off",
            "“{0}” is running: not sending to avoid a conflict", "Language", "Could not set autostart: {0}" },

        ["de"] = new[] { "Sensoren aktiv", "Sensoren werden gestartet…", "Sensoren konnten nicht geöffnet werden: {0}", "Sensorfehler: {0}",
            "CPU-Temperatur", "GPU-Temperatur", "CPU-Auslastung", "GPU-Auslastung", "Speicher", "Lüfter", "CPU-Leistung", "Mainboard", "Datenträger-Temperatur", "Datenträger-Belegung",
            "Durchschnitt {0} MHz", "Sensor nicht lesbar", "Kein Lüftersensor", "Datenträger-Temperatur nicht lesbar", "Vollster Datenträger",
            "Gehäuse-Display", "Kühler-Display", "CPU- & GPU-Temperatur / Auslastung", "CPU-/GPU-Temperatur, Auslastung, Speicher, Lüfter und Leistung",
            "Automatisch", "Temperatur", "Auslastung",
            "nicht gefunden", "bereit (sendet nicht)", "verbunden · sendet Daten", "verbindet…",
            "Daten an Displays senden", "Mit Windows starten", "Die Displays werden von diesem Programm gesteuert.", "Senden an Displays ist aus",
            "„{0}“ läuft: Senden wird zur Konfliktvermeidung ausgesetzt", "Sprache", "Autostart konnte nicht eingerichtet werden: {0}" },

        ["fr"] = new[] { "Capteurs actifs", "Démarrage des capteurs…", "Impossible d’ouvrir les capteurs : {0}", "Erreur de capteur : {0}",
            "Température CPU", "Température GPU", "Utilisation CPU", "Utilisation GPU", "Mémoire", "Ventilateur", "Puissance CPU", "Carte mère", "Température disque", "Remplissage disque",
            "Moyenne {0} MHz", "Capteur illisible", "Aucun capteur de ventilateur", "Température du disque illisible", "Disque le plus plein",
            "Écran du boîtier", "Écran du refroidisseur", "Température / utilisation CPU et GPU", "Température CPU/GPU, utilisation, mémoire, ventilateur et puissance",
            "Auto", "Température", "Utilisation",
            "introuvable", "prêt (n’envoie pas)", "connecté · envoi des données", "connexion…",
            "Envoyer les données aux écrans", "Démarrer avec Windows", "Les écrans sont gérés par ce programme.", "L’envoi aux écrans est désactivé",
            "« {0} » est en cours d’exécution : envoi suspendu pour éviter un conflit", "Langue", "Impossible de configurer le démarrage automatique : {0}" },

        ["es"] = new[] { "Sensores activos", "Iniciando sensores…", "No se pudieron abrir los sensores: {0}", "Error del sensor: {0}",
            "Temperatura CPU", "Temperatura GPU", "Uso de CPU", "Uso de GPU", "Memoria", "Ventilador", "Potencia CPU", "Placa base", "Temperatura del disco", "Ocupación del disco",
            "Media {0} MHz", "Sensor ilegible", "Sin sensor de ventilador", "Temperatura del disco ilegible", "Disco más lleno",
            "Pantalla de la caja", "Pantalla del disipador", "Temperatura / uso de CPU y GPU", "Temperatura CPU/GPU, uso, memoria, ventilador y potencia",
            "Auto", "Temperatura", "Uso",
            "no encontrado", "listo (sin enviar)", "conectado · enviando datos", "conectando…",
            "Enviar datos a las pantallas", "Iniciar con Windows", "Las pantallas las gestiona este programa.", "El envío a las pantallas está desactivado",
            "«{0}» está en ejecución: no se envían datos para evitar conflictos", "Idioma", "No se pudo configurar el inicio automático: {0}" },

        ["it"] = new[] { "Sensori attivi", "Avvio dei sensori…", "Impossibile aprire i sensori: {0}", "Errore sensore: {0}",
            "Temperatura CPU", "Temperatura GPU", "Utilizzo CPU", "Utilizzo GPU", "Memoria", "Ventola", "Potenza CPU", "Scheda madre", "Temperatura disco", "Occupazione disco",
            "Media {0} MHz", "Sensore non leggibile", "Nessun sensore ventola", "Temperatura disco non leggibile", "Disco più pieno",
            "Display del case", "Display del dissipatore", "Temperatura / utilizzo CPU e GPU", "Temperatura CPU/GPU, utilizzo, memoria, ventola e potenza",
            "Auto", "Temperatura", "Utilizzo",
            "non trovato", "pronto (non invia)", "connesso · invio dati", "connessione…",
            "Invia dati ai display", "Avvia con Windows", "I display sono gestiti da questo programma.", "L’invio ai display è disattivato",
            "«{0}» è in esecuzione: invio sospeso per evitare conflitti", "Lingua", "Impossibile impostare l’avvio automatico: {0}" },

        ["pt"] = new[] { "Sensores ativos", "Iniciando sensores…", "Não foi possível abrir os sensores: {0}", "Erro de sensor: {0}",
            "Temperatura da CPU", "Temperatura da GPU", "Uso da CPU", "Uso da GPU", "Memória", "Ventoinha", "Potência da CPU", "Placa-mãe", "Temperatura do disco", "Ocupação do disco",
            "Média {0} MHz", "Sensor ilegível", "Sem sensor de ventoinha", "Temperatura do disco ilegível", "Disco mais cheio",
            "Ecrã da caixa", "Ecrã do cooler", "Temperatura / uso da CPU e GPU", "Temperatura CPU/GPU, uso, memória, ventoinha e potência",
            "Auto", "Temperatura", "Uso",
            "não encontrado", "pronto (sem enviar)", "conectado · enviando dados", "conectando…",
            "Enviar dados para os ecrãs", "Iniciar com o Windows", "Os ecrãs são geridos por este programa.", "O envio para os ecrãs está desativado",
            "“{0}” está em execução: envio suspenso para evitar conflito", "Idioma", "Não foi possível configurar o início automático: {0}" },

        ["ru"] = new[] { "Датчики работают", "Запуск датчиков…", "Не удалось открыть датчики: {0}", "Ошибка датчика: {0}",
            "Температура CPU", "Температура GPU", "Загрузка CPU", "Загрузка GPU", "Память", "Вентилятор", "Мощность CPU", "Материнская плата", "Температура диска", "Заполнение диска",
            "Среднее {0} МГц", "Датчик не читается", "Нет датчика вентилятора", "Температура диска не читается", "Самый заполненный диск",
            "Дисплей корпуса", "Дисплей кулера", "Температура / загрузка CPU и GPU", "Температура CPU/GPU, загрузка, память, вентилятор и мощность",
            "Авто", "Температура", "Загрузка",
            "не найден", "готов (данные не отправляются)", "подключён · отправка данных", "подключение…",
            "Отправлять данные на дисплеи", "Запускать с Windows", "Дисплеями управляет эта программа.", "Отправка на дисплеи отключена",
            "«{0}» запущена: отправка приостановлена во избежание конфликта", "Язык", "Не удалось настроить автозапуск: {0}" },

        ["ar"] = new[] { "المستشعرات تعمل", "جارٍ تشغيل المستشعرات…", "تعذّر فتح المستشعرات: {0}", "خطأ في المستشعر: {0}",
            "حرارة المعالج", "حرارة بطاقة الرسوميات", "استخدام المعالج", "استخدام بطاقة الرسوميات", "الذاكرة", "المروحة", "طاقة المعالج", "اللوحة الأم", "حرارة القرص", "امتلاء القرص",
            "المتوسط {0} ميغاهرتز", "تعذّرت قراءة المستشعر", "لا يوجد مستشعر مروحة", "تعذّرت قراءة حرارة القرص", "أكثر الأقراص امتلاءً",
            "شاشة الهيكل", "شاشة المبرّد", "حرارة واستخدام المعالج وبطاقة الرسوميات", "حرارة المعالج/الرسوميات والاستخدام والذاكرة والمروحة والطاقة",
            "تلقائي", "الحرارة", "الاستخدام",
            "غير موجود", "جاهز (لا يتم الإرسال)", "متصل · يتم إرسال البيانات", "جارٍ الاتصال…",
            "إرسال البيانات إلى الشاشات", "التشغيل مع ويندوز", "تتم إدارة الشاشات بواسطة هذا البرنامج.", "الإرسال إلى الشاشات متوقف",
            "«{0}» قيد التشغيل: تم إيقاف الإرسال لتجنّب التعارض", "اللغة", "تعذّر ضبط التشغيل التلقائي: {0}" },

        ["ja"] = new[] { "センサー動作中", "センサーを起動中…", "センサーを開けませんでした: {0}", "センサーエラー: {0}",
            "CPU温度", "GPU温度", "CPU使用率", "GPU使用率", "メモリ", "ファン", "CPU電力", "マザーボード", "ディスク温度", "ディスク使用率",
            "平均 {0} MHz", "センサーを読み取れません", "ファンセンサーなし", "ディスク温度を読み取れません", "最も使用率の高いディスク",
            "ケースディスプレイ", "クーラーディスプレイ", "CPU・GPUの温度 / 使用率", "CPU/GPU温度、使用率、メモリ、ファン、電力",
            "自動", "温度", "使用率",
            "見つかりません", "準備完了（送信なし）", "接続済み · データ送信中", "接続中…",
            "ディスプレイにデータを送信", "Windows と同時に起動", "ディスプレイはこのプログラムが管理しています。", "ディスプレイへの送信はオフです",
            "「{0}」が実行中のため、競合を避けて送信を停止しています", "言語", "自動起動を設定できませんでした: {0}" },

        ["ko"] = new[] { "센서 작동 중", "센서 시작 중…", "센서를 열 수 없습니다: {0}", "센서 오류: {0}",
            "CPU 온도", "GPU 온도", "CPU 사용률", "GPU 사용률", "메모리", "팬", "CPU 전력", "메인보드", "디스크 온도", "디스크 사용량",
            "평균 {0} MHz", "센서를 읽을 수 없음", "팬 센서 없음", "디스크 온도를 읽을 수 없음", "가장 가득 찬 디스크",
            "케이스 디스플레이", "쿨러 디스플레이", "CPU 및 GPU 온도 / 사용률", "CPU/GPU 온도, 사용률, 메모리, 팬, 전력",
            "자동", "온도", "사용률",
            "찾을 수 없음", "준비됨 (전송 안 함)", "연결됨 · 데이터 전송 중", "연결 중…",
            "디스플레이로 데이터 전송", "Windows와 함께 시작", "디스플레이는 이 프로그램이 관리합니다.", "디스플레이 전송이 꺼져 있습니다",
            "“{0}”이(가) 실행 중이라 충돌 방지를 위해 전송하지 않습니다", "언어", "자동 시작을 설정할 수 없습니다: {0}" },

        ["zh-CN"] = new[] { "传感器运行中", "正在启动传感器…", "无法打开传感器：{0}", "传感器错误：{0}",
            "CPU 温度", "GPU 温度", "CPU 使用率", "GPU 使用率", "内存", "风扇", "CPU 功耗", "主板", "磁盘温度", "磁盘占用",
            "平均 {0} MHz", "无法读取传感器", "无风扇传感器", "无法读取磁盘温度", "占用最高的磁盘",
            "机箱显示屏", "散热器显示屏", "CPU 和 GPU 温度 / 使用率", "CPU/GPU 温度、使用率、内存、风扇和功耗",
            "自动", "温度", "使用率",
            "未找到", "就绪（未发送）", "已连接 · 正在发送数据", "正在连接…",
            "向显示屏发送数据", "随 Windows 启动", "显示屏由本程序管理。", "已关闭向显示屏发送数据",
            "“{0}”正在运行：为避免冲突已暂停发送", "语言", "无法设置开机启动：{0}" },

        ["zh-TW"] = new[] { "感測器運作中", "正在啟動感測器…", "無法開啟感測器：{0}", "感測器錯誤：{0}",
            "CPU 溫度", "GPU 溫度", "CPU 使用率", "GPU 使用率", "記憶體", "風扇", "CPU 功耗", "主機板", "磁碟溫度", "磁碟使用量",
            "平均 {0} MHz", "無法讀取感測器", "無風扇感測器", "無法讀取磁碟溫度", "使用量最高的磁碟",
            "機殼顯示器", "散熱器顯示器", "CPU 與 GPU 溫度 / 使用率", "CPU/GPU 溫度、使用率、記憶體、風扇與功耗",
            "自動", "溫度", "使用率",
            "找不到", "就緒（未傳送）", "已連線 · 正在傳送資料", "連線中…",
            "傳送資料到顯示器", "隨 Windows 啟動", "顯示器由本程式管理。", "已關閉傳送到顯示器",
            "「{0}」正在執行：為避免衝突已暫停傳送", "語言", "無法設定開機啟動：{0}" },

        ["nl"] = new[] { "Sensoren actief", "Sensoren starten…", "Sensoren konden niet worden geopend: {0}", "Sensorfout: {0}",
            "CPU-temperatuur", "GPU-temperatuur", "CPU-gebruik", "GPU-gebruik", "Geheugen", "Ventilator", "CPU-vermogen", "Moederbord", "Schijftemperatuur", "Schijfgebruik",
            "Gemiddeld {0} MHz", "Sensor onleesbaar", "Geen ventilatorsensor", "Schijftemperatuur onleesbaar", "Volste schijf",
            "Kastdisplay", "Koelerdisplay", "CPU- en GPU-temperatuur / gebruik", "CPU-/GPU-temperatuur, gebruik, geheugen, ventilator en vermogen",
            "Automatisch", "Temperatuur", "Gebruik",
            "niet gevonden", "gereed (verzendt niet)", "verbonden · gegevens verzenden", "verbinden…",
            "Gegevens naar displays sturen", "Starten met Windows", "De displays worden door dit programma beheerd.", "Verzenden naar displays staat uit",
            "“{0}” draait: verzenden gepauzeerd om conflicten te voorkomen", "Taal", "Automatisch starten instellen mislukt: {0}" },

        ["pl"] = new[] { "Czujniki działają", "Uruchamianie czujników…", "Nie można otworzyć czujników: {0}", "Błąd czujnika: {0}",
            "Temperatura CPU", "Temperatura GPU", "Użycie CPU", "Użycie GPU", "Pamięć", "Wentylator", "Moc CPU", "Płyta główna", "Temperatura dysku", "Zajętość dysku",
            "Średnio {0} MHz", "Nie można odczytać czujnika", "Brak czujnika wentylatora", "Nie można odczytać temperatury dysku", "Najbardziej zapełniony dysk",
            "Wyświetlacz obudowy", "Wyświetlacz chłodzenia", "Temperatura / użycie CPU i GPU", "Temperatura CPU/GPU, użycie, pamięć, wentylator i moc",
            "Auto", "Temperatura", "Użycie",
            "nie znaleziono", "gotowe (bez wysyłania)", "połączono · wysyłanie danych", "łączenie…",
            "Wysyłaj dane do wyświetlaczy", "Uruchamiaj z Windows", "Wyświetlaczami zarządza ten program.", "Wysyłanie do wyświetlaczy jest wyłączone",
            "„{0}” jest uruchomiony: wysyłanie wstrzymane, aby uniknąć konfliktu", "Język", "Nie udało się ustawić autostartu: {0}" },

        ["cs"] = new[] { "Senzory běží", "Spouštění senzorů…", "Senzory se nepodařilo otevřít: {0}", "Chyba senzoru: {0}",
            "Teplota CPU", "Teplota GPU", "Využití CPU", "Využití GPU", "Paměť", "Ventilátor", "Výkon CPU", "Základní deska", "Teplota disku", "Zaplnění disku",
            "Průměr {0} MHz", "Senzor nelze přečíst", "Žádný senzor ventilátoru", "Teplotu disku nelze přečíst", "Nejplnější disk",
            "Displej skříně", "Displej chladiče", "Teplota / využití CPU a GPU", "Teplota CPU/GPU, využití, paměť, ventilátor a výkon",
            "Auto", "Teplota", "Využití",
            "nenalezeno", "připraveno (neodesílá)", "připojeno · odesílání dat", "připojování…",
            "Odesílat data na displeje", "Spouštět s Windows", "Displeje spravuje tento program.", "Odesílání na displeje je vypnuto",
            "„{0}“ běží: odesílání pozastaveno kvůli konfliktu", "Jazyk", "Nepodařilo se nastavit automatické spuštění: {0}" },
    };

    // Disk kartı metinleri: disks, health, health_na, used
    private static readonly Dictionary<string, string[]> Extra = new()
    {
        ["tr"] = new[] { "Diskler", "Sağlık", "sağlık bilgisi yok", "dolu" },
        ["en"] = new[] { "Disks", "Health", "no health data", "used" },
        ["de"] = new[] { "Datenträger", "Zustand", "keine Zustandsdaten", "belegt" },
        ["fr"] = new[] { "Disques", "État", "état indisponible", "utilisé" },
        ["es"] = new[] { "Discos", "Estado", "sin datos de estado", "usado" },
        ["it"] = new[] { "Dischi", "Salute", "dati di salute assenti", "usato" },
        ["pt"] = new[] { "Discos", "Saúde", "sem dados de saúde", "usado" },
        ["ru"] = new[] { "Диски", "Состояние", "нет данных о состоянии", "занято" },
        ["ar"] = new[] { "الأقراص", "الصحة", "لا توجد بيانات صحة", "مستخدم" },
        ["ja"] = new[] { "ディスク", "健全性", "健全性データなし", "使用中" },
        ["ko"] = new[] { "디스크", "상태", "상태 정보 없음", "사용" },
        ["zh-CN"] = new[] { "磁盘", "健康", "无健康数据", "已用" },
        ["zh-TW"] = new[] { "磁碟", "健康", "無健康資料", "已用" },
        ["nl"] = new[] { "Schijven", "Gezondheid", "geen gezondheidsdata", "in gebruik" },
        ["pl"] = new[] { "Dyski", "Stan", "brak danych o stanie", "zajęte" },
        ["cs"] = new[] { "Disky", "Stav", "bez údajů o stavu", "využito" },
    };
    private static readonly string[] ExtraKeys = { "disks", "health", "health_na", "used" };

    // Hakkında penceresi: about, about_case_d, about_cooler_d, about_note, about_ids, about_custom, apply, reset, about_compat, close
    private static readonly string[] Extra2Keys = { "about", "about_case_d", "about_cooler_d", "about_note", "about_ids", "about_custom", "apply", "reset", "about_compat", "close" };
    private static readonly Dictionary<string, string[]> Extra2 = new()
    {
        ["tr"] = new[] { "Hakkında", "Kasa ekranı: TM1721 segment ekran (USB HID). CPU ve GPU sıcaklığını, CPU ve GPU kullanımını gösterir; °C/°F; 200 ms'de bir güncellenir.", "Soğutucu ekranı (USB HID). Saniyede bir 9 değer alır:", "Ekranda gerçekte neyin çizildiğine cihazın kendi yazılımı karar verir. Bu liste orijinal programların veri paketinden çıkarılmıştır. Değerler 0–255; fan ve güç 16 bit.", "Bağlı USB HID cihazları", "Cihaz kimliği (VID:PID, onaltılık)", "Uygula", "Varsayılan", "ARC Monitor veya CPU COOLER V4.0 ile çalışan her OEM cihazla çalışır. Cihazınızın kimliği farklıysa aşağıya yazın.", "Kapat" },
        ["en"] = new[] { "About", "Case display: TM1721 segment display (USB HID). Shows CPU and GPU temperature and CPU and GPU usage; °C/°F; refreshed every 200 ms.", "Cooler display (USB HID). Receives 9 values once per second:", "What the screen actually draws is decided by the device's own firmware. This list comes from the original programs' data packet. Values are 0–255; fan and power are 16-bit.", "Connected USB HID devices", "Device ID (VID:PID, hex)", "Apply", "Default", "Works with any OEM unit that runs ARC Monitor or CPU COOLER V4.0. If your unit uses a different ID, enter it below.", "Close" },
        ["de"] = new[] { "Info", "Gehäuse-Display: TM1721-Segmentanzeige (USB HID). Zeigt CPU- und GPU-Temperatur sowie CPU- und GPU-Auslastung; °C/°F; Aktualisierung alle 200 ms.", "Kühler-Display (USB HID). Empfängt einmal pro Sekunde 9 Werte:", "Was die Anzeige tatsächlich darstellt, bestimmt die Firmware des Geräts. Diese Liste stammt aus dem Datenpaket der Originalprogramme. Werte 0–255; Lüfter und Leistung 16 Bit.", "Verbundene USB-HID-Geräte", "Geräte-ID (VID:PID, hex)", "Anwenden", "Standard", "Funktioniert mit jedem OEM-Gerät, das ARC Monitor oder CPU COOLER V4.0 nutzt. Hat Ihr Gerät eine andere ID, tragen Sie sie unten ein.", "Schließen" },
        ["fr"] = new[] { "À propos", "Écran du boîtier : afficheur à segments TM1721 (USB HID). Affiche la température et l’utilisation du CPU et du GPU ; °C/°F ; mise à jour toutes les 200 ms.", "Écran du refroidisseur (USB HID). Reçoit 9 valeurs par seconde :", "Ce que l’écran dessine réellement dépend du micrologiciel de l’appareil. Cette liste provient du paquet de données des programmes d’origine. Valeurs 0–255 ; ventilateur et puissance sur 16 bits.", "Appareils USB HID connectés", "ID de l’appareil (VID:PID, hex)", "Appliquer", "Par défaut", "Fonctionne avec tout appareil OEM utilisant ARC Monitor ou CPU COOLER V4.0. Si l’ID de votre appareil diffère, saisissez-le ci-dessous.", "Fermer" },
        ["es"] = new[] { "Acerca de", "Pantalla de la caja: display de segmentos TM1721 (USB HID). Muestra temperatura y uso de CPU y GPU; °C/°F; se actualiza cada 200 ms.", "Pantalla del disipador (USB HID). Recibe 9 valores por segundo:", "Lo que la pantalla dibuja lo decide el firmware del propio dispositivo. Esta lista procede del paquete de datos de los programas originales. Valores 0–255; ventilador y potencia en 16 bits.", "Dispositivos USB HID conectados", "ID del dispositivo (VID:PID, hex)", "Aplicar", "Predeterminado", "Funciona con cualquier equipo OEM que use ARC Monitor o CPU COOLER V4.0. Si su equipo usa otro ID, introdúzcalo abajo.", "Cerrar" },
        ["it"] = new[] { "Informazioni", "Display del case: display a segmenti TM1721 (USB HID). Mostra temperatura e utilizzo di CPU e GPU; °C/°F; aggiornamento ogni 200 ms.", "Display del dissipatore (USB HID). Riceve 9 valori al secondo:", "Ciò che lo schermo disegna davvero lo decide il firmware del dispositivo. Questo elenco deriva dal pacchetto dati dei programmi originali. Valori 0–255; ventola e potenza a 16 bit.", "Dispositivi USB HID collegati", "ID dispositivo (VID:PID, hex)", "Applica", "Predefinito", "Funziona con qualsiasi dispositivo OEM che usa ARC Monitor o CPU COOLER V4.0. Se il tuo dispositivo ha un ID diverso, inseriscilo qui sotto.", "Chiudi" },
        ["pt"] = new[] { "Sobre", "Ecrã da caixa: display de segmentos TM1721 (USB HID). Mostra temperatura e uso da CPU e GPU; °C/°F; atualiza a cada 200 ms.", "Ecrã do cooler (USB HID). Recebe 9 valores por segundo:", "O que o ecrã desenha de facto é decidido pelo firmware do próprio dispositivo. Esta lista vem do pacote de dados dos programas originais. Valores 0–255; ventoinha e potência em 16 bits.", "Dispositivos USB HID ligados", "ID do dispositivo (VID:PID, hex)", "Aplicar", "Predefinição", "Funciona com qualquer equipamento OEM que use o ARC Monitor ou o CPU COOLER V4.0. Se o seu usa outro ID, introduza-o abaixo.", "Fechar" },
        ["ru"] = new[] { "О программе", "Дисплей корпуса: сегментный дисплей TM1721 (USB HID). Показывает температуру и загрузку CPU и GPU; °C/°F; обновление каждые 200 мс.", "Дисплей кулера (USB HID). Получает 9 значений раз в секунду:", "Что именно рисует экран, определяет прошивка самого устройства. Список составлен по пакету данных оригинальных программ. Значения 0–255; вентилятор и мощность — 16 бит.", "Подключённые USB HID-устройства", "ID устройства (VID:PID, hex)", "Применить", "По умолчанию", "Работает с любым OEM-устройством, использующим ARC Monitor или CPU COOLER V4.0. Если ID вашего устройства другой, введите его ниже.", "Закрыть" },
        ["ar"] = new[] { "حول", "شاشة الهيكل: شاشة مقاطع TM1721 (USB HID). تعرض حرارة واستخدام المعالج وبطاقة الرسوميات؛ °C/°F؛ تُحدَّث كل 200 مللي ثانية.", "شاشة المبرّد (USB HID). تستقبل 9 قيم كل ثانية:", "ما تعرضه الشاشة فعلياً يحدده البرنامج الثابت للجهاز نفسه. هذه القائمة مأخوذة من حزمة بيانات البرامج الأصلية. القيم 0–255؛ المروحة والطاقة 16 بت.", "أجهزة USB HID المتصلة", "معرّف الجهاز (VID:PID، ست عشري)", "تطبيق", "افتراضي", "يعمل مع أي جهاز OEM يستخدم ARC Monitor أو CPU COOLER V4.0. إذا كان معرّف جهازك مختلفاً فأدخله أدناه.", "إغلاق" },
        ["ja"] = new[] { "このアプリについて", "ケースディスプレイ: TM1721 セグメントディスプレイ（USB HID）。CPU/GPU の温度と使用率を表示。°C/°F、200 ms ごとに更新。", "クーラーディスプレイ（USB HID）。毎秒 9 個の値を受信:", "画面に実際に何が描画されるかはデバイス自身のファームウェアが決めます。この一覧は元のプログラムのデータパケットに基づきます。値は 0–255、ファンと電力は 16 ビット。", "接続中の USB HID デバイス", "デバイス ID（VID:PID、16 進）", "適用", "既定値", "ARC Monitor または CPU COOLER V4.0 を使う OEM 製品なら動作します。ID が異なる場合は下に入力してください。", "閉じる" },
        ["ko"] = new[] { "정보", "케이스 디스플레이: TM1721 세그먼트 디스플레이(USB HID). CPU/GPU 온도와 사용률 표시, °C/°F, 200 ms마다 갱신.", "쿨러 디스플레이(USB HID). 초당 9개 값을 받습니다:", "화면에 실제로 무엇이 그려지는지는 장치 자체 펌웨어가 결정합니다. 이 목록은 원본 프로그램의 데이터 패킷에서 가져왔습니다. 값 0–255, 팬과 전력은 16비트.", "연결된 USB HID 장치", "장치 ID (VID:PID, 16진수)", "적용", "기본값", "ARC Monitor 또는 CPU COOLER V4.0을 쓰는 모든 OEM 장치에서 동작합니다. ID가 다르면 아래에 입력하세요.", "닫기" },
        ["zh-CN"] = new[] { "关于", "机箱显示屏：TM1721 段码显示屏（USB HID）。显示 CPU 和 GPU 的温度与使用率；°C/°F；每 200 毫秒刷新。", "散热器显示屏（USB HID）。每秒接收 9 个数值：", "屏幕实际显示什么由设备自身固件决定。此列表来自原版程序的数据包。数值 0–255；风扇和功耗为 16 位。", "已连接的 USB HID 设备", "设备 ID（VID:PID，十六进制）", "应用", "默认", "适用于任何使用 ARC Monitor 或 CPU COOLER V4.0 的 OEM 设备。如果您的设备 ID 不同，请在下方填写。", "关闭" },
        ["zh-TW"] = new[] { "關於", "機殼顯示器：TM1721 段碼顯示器（USB HID）。顯示 CPU 與 GPU 的溫度與使用率；°C/°F；每 200 毫秒更新。", "散熱器顯示器（USB HID）。每秒接收 9 個數值：", "螢幕實際顯示什麼由裝置自身韌體決定。此清單來自原版程式的資料封包。數值 0–255；風扇與功耗為 16 位元。", "已連線的 USB HID 裝置", "裝置 ID（VID:PID，十六進位）", "套用", "預設", "適用於任何使用 ARC Monitor 或 CPU COOLER V4.0 的 OEM 裝置。若您的裝置 ID 不同，請在下方輸入。", "關閉" },
        ["nl"] = new[] { "Over", "Kastdisplay: TM1721-segmentdisplay (USB HID). Toont CPU- en GPU-temperatuur en -gebruik; °C/°F; ververst elke 200 ms.", "Koelerdisplay (USB HID). Ontvangt 9 waarden per seconde:", "Wat het scherm werkelijk tekent, bepaalt de firmware van het apparaat zelf. Deze lijst komt uit het datapakket van de originele programma’s. Waarden 0–255; ventilator en vermogen 16-bit.", "Verbonden USB HID-apparaten", "Apparaat-ID (VID:PID, hex)", "Toepassen", "Standaard", "Werkt met elk OEM-apparaat dat ARC Monitor of CPU COOLER V4.0 gebruikt. Heeft uw apparaat een andere ID, vul die hieronder in.", "Sluiten" },
        ["pl"] = new[] { "Informacje", "Wyświetlacz obudowy: wyświetlacz segmentowy TM1721 (USB HID). Pokazuje temperaturę i użycie CPU oraz GPU; °C/°F; odświeżanie co 200 ms.", "Wyświetlacz chłodzenia (USB HID). Odbiera 9 wartości na sekundę:", "To, co ekran faktycznie rysuje, określa firmware samego urządzenia. Lista pochodzi z pakietu danych oryginalnych programów. Wartości 0–255; wentylator i moc 16-bitowe.", "Podłączone urządzenia USB HID", "ID urządzenia (VID:PID, hex)", "Zastosuj", "Domyślne", "Działa z każdym urządzeniem OEM używającym ARC Monitor lub CPU COOLER V4.0. Jeśli Twoje ma inny ID, wpisz go poniżej.", "Zamknij" },
        ["cs"] = new[] { "O programu", "Displej skříně: segmentový displej TM1721 (USB HID). Zobrazuje teplotu a využití CPU a GPU; °C/°F; obnova každých 200 ms.", "Displej chladiče (USB HID). Přijímá 9 hodnot za sekundu:", "Co displej skutečně vykreslí, určuje firmware samotného zařízení. Seznam vychází z datového paketu původních programů. Hodnoty 0–255; ventilátor a výkon 16bitové.", "Připojená zařízení USB HID", "ID zařízení (VID:PID, hex)", "Použít", "Výchozí", "Funguje s každým OEM zařízením, které používá ARC Monitor nebo CPU COOLER V4.0. Má-li vaše jiné ID, zadejte ho níže.", "Zavřít" },
    };

    // Güç kutuları: t_gpu_power, t_total_power, power_est
    private static readonly string[] Extra3Keys = { "t_gpu_power", "t_total_power", "power_est" };
    private static readonly Dictionary<string, string[]> Extra3 = new()
    {
        ["tr"] = new[] { "GPU gücü", "Tahmini toplam tüketim", "CPU + GPU + ~{0} W diğer" },
        ["en"] = new[] { "GPU power", "Total (estimated)", "CPU + GPU + ~{0} W other" },
        ["de"] = new[] { "GPU-Leistung", "Gesamt (geschätzt)", "CPU + GPU + ca. {0} W Rest" },
        ["fr"] = new[] { "Puissance GPU", "Total (estimé)", "CPU + GPU + ~{0} W autres" },
        ["es"] = new[] { "Potencia GPU", "Total (estimado)", "CPU + GPU + ~{0} W resto" },
        ["it"] = new[] { "Potenza GPU", "Totale (stimato)", "CPU + GPU + ~{0} W altro" },
        ["pt"] = new[] { "Potência da GPU", "Total (estimado)", "CPU + GPU + ~{0} W resto" },
        ["ru"] = new[] { "Мощность GPU", "Всего (оценка)", "CPU + GPU + ~{0} Вт прочее" },
        ["ar"] = new[] { "طاقة بطاقة الرسوميات", "الإجمالي (تقديري)", "المعالج + الرسوميات + ~{0} واط أخرى" },
        ["ja"] = new[] { "GPU電力", "合計（推定）", "CPU + GPU + 他 約{0} W" },
        ["ko"] = new[] { "GPU 전력", "합계(추정)", "CPU + GPU + 기타 약 {0} W" },
        ["zh-CN"] = new[] { "GPU 功耗", "总计（估算）", "CPU + GPU + 其他约 {0} W" },
        ["zh-TW"] = new[] { "GPU 功耗", "總計（估算）", "CPU + GPU + 其他約 {0} W" },
        ["nl"] = new[] { "GPU-vermogen", "Totaal (geschat)", "CPU + GPU + ~{0} W overig" },
        ["pl"] = new[] { "Moc GPU", "Razem (szac.)", "CPU + GPU + ~{0} W reszta" },
        ["cs"] = new[] { "Výkon GPU", "Celkem (odhad)", "CPU + GPU + ~{0} W ostatní" },
    };

    // Sistem tepsisi: tray_switch, tray_open, tray_exit
    private static readonly string[] Extra4Keys = { "tray_switch", "tray_open", "tray_exit" };
    private static readonly Dictionary<string, string[]> Extra4 = new()
    {
        ["tr"] = new[] { "Sistem saati yanında küçük başlat", "Aç", "Çıkış" },
        ["en"] = new[] { "Start in tray (next to the clock)", "Open", "Exit" },
        ["de"] = new[] { "Im Infobereich starten (neben der Uhr)", "Öffnen", "Beenden" },
        ["fr"] = new[] { "Démarrer dans la zone de notification (près de l’horloge)", "Ouvrir", "Quitter" },
        ["es"] = new[] { "Iniciar en la bandeja (junto al reloj)", "Abrir", "Salir" },
        ["it"] = new[] { "Avvia nell’area di notifica (accanto all’orologio)", "Apri", "Esci" },
        ["pt"] = new[] { "Iniciar na bandeja (junto ao relógio)", "Abrir", "Sair" },
        ["ru"] = new[] { "Запускать в трее (рядом с часами)", "Открыть", "Выход" },
        ["ar"] = new[] { "البدء في صينية النظام (بجانب الساعة)", "فتح", "خروج" },
        ["ja"] = new[] { "システムトレイで起動（時計の横）", "開く", "終了" },
        ["ko"] = new[] { "시스템 트레이에서 시작(시계 옆)", "열기", "종료" },
        ["zh-CN"] = new[] { "在系统托盘启动（时钟旁）", "打开", "退出" },
        ["zh-TW"] = new[] { "在系統匣啟動（時鐘旁）", "開啟", "結束" },
        ["nl"] = new[] { "Starten in systeemvak (naast de klok)", "Openen", "Afsluiten" },
        ["pl"] = new[] { "Uruchamiaj w zasobniku (obok zegara)", "Otwórz", "Zakończ" },
        ["cs"] = new[] { "Spouštět v oznamovací oblasti (u hodin)", "Otevřít", "Konec" },
    };

    // Fan kartı: fans_title, fans_idle
    private static readonly string[] Extra5Keys = { "fans_title", "fans_idle" };
    private static readonly Dictionary<string, string[]> Extra5 = new()
    {
        ["tr"] = new[] { "Fanlar ve pompa", "{0} boş/duran yuva" },
        ["en"] = new[] { "Fans & pump", "{0} idle or empty headers" },
        ["de"] = new[] { "Lüfter & Pumpe", "{0} leere/ruhende Anschlüsse" },
        ["fr"] = new[] { "Ventilateurs et pompe", "{0} connecteurs vides/à l’arrêt" },
        ["es"] = new[] { "Ventiladores y bomba", "{0} conectores vacíos/parados" },
        ["it"] = new[] { "Ventole e pompa", "{0} connettori vuoti/fermi" },
        ["pt"] = new[] { "Ventoinhas e bomba", "{0} conectores vazios/parados" },
        ["ru"] = new[] { "Вентиляторы и помпа", "{0} пустых/остановленных разъёмов" },
        ["ar"] = new[] { "المراوح والمضخة", "{0} منافذ فارغة/متوقفة" },
        ["ja"] = new[] { "ファンとポンプ", "空き/停止 {0} 件" },
        ["ko"] = new[] { "팬 및 펌프", "비어 있거나 정지된 {0}개" },
        ["zh-CN"] = new[] { "风扇与水泵", "{0} 个空置/停转接口" },
        ["zh-TW"] = new[] { "風扇與水泵", "{0} 個空置/停轉接頭" },
        ["nl"] = new[] { "Ventilatoren & pomp", "{0} lege/stilstaande aansluitingen" },
        ["pl"] = new[] { "Wentylatory i pompa", "{0} pustych/zatrzymanych złączy" },
        ["cs"] = new[] { "Ventilátory a čerpadlo", "{0} prázdných/zastavených konektorů" },
    };

    // Fan kontrolü: fan_manual, fan_turbo, fan_noctl
    private static readonly string[] Extra7Keys = { "fan_manual", "fan_turbo", "fan_noctl" };
    private static readonly Dictionary<string, string[]> Extra7 = new()
    {
        ["tr"] = new[] { "Manuel", "Turbo", "Hız kontrolü desteklenmiyor" },
        ["en"] = new[] { "Manual", "Turbo", "Speed control not available" },
        ["de"] = new[] { "Manuell", "Turbo", "Drehzahlregelung nicht verfügbar" },
        ["fr"] = new[] { "Manuel", "Turbo", "Contrôle de vitesse indisponible" },
        ["es"] = new[] { "Manual", "Turbo", "Control de velocidad no disponible" },
        ["it"] = new[] { "Manuale", "Turbo", "Controllo velocità non disponibile" },
        ["pt"] = new[] { "Manual", "Turbo", "Controlo de velocidade indisponível" },
        ["ru"] = new[] { "Ручной", "Турбо", "Управление скоростью недоступно" },
        ["ar"] = new[] { "يدوي", "توربو", "التحكم بالسرعة غير متاح" },
        ["ja"] = new[] { "手動", "ターボ", "速度制御は利用できません" },
        ["ko"] = new[] { "수동", "터보", "속도 제어를 사용할 수 없음" },
        ["zh-CN"] = new[] { "手动", "涡轮", "不支持转速控制" },
        ["zh-TW"] = new[] { "手動", "渦輪", "不支援轉速控制" },
        ["nl"] = new[] { "Handmatig", "Turbo", "Snelheidsregeling niet beschikbaar" },
        ["pl"] = new[] { "Ręczny", "Turbo", "Regulacja prędkości niedostępna" },
        ["cs"] = new[] { "Ruční", "Turbo", "Řízení rychlosti není dostupné" },
    };

    private static readonly Dictionary<string, string> PowerLabel = new()
    {
        ["tr"] = "Güç", ["en"] = "Power", ["de"] = "Leistung", ["fr"] = "Puissance", ["es"] = "Potencia", ["it"] = "Potenza",
        ["pt"] = "Potência", ["ru"] = "Мощность", ["ar"] = "الطاقة", ["ja"] = "電力", ["ko"] = "전력", ["zh-CN"] = "功耗",
        ["zh-TW"] = "功耗", ["nl"] = "Vermogen", ["pl"] = "Moc", ["cs"] = "Výkon",
    };

    private static readonly Dictionary<string, int> Index = Keys.Select((k, i) => (k, i)).ToDictionary(x => x.k, x => x.i);
    // Statik alanlar yazıldıkları sırayla başlatılır: örnek, Packs ve Index'ten SONRA oluşturulmalı.
    public static readonly Loc I = new();

    private string[] _pack = Packs["tr"];
    private string _code = "tr";

    public static System.Windows.Media.ImageSource FlagOf(string code)
    {
        var bi = new System.Windows.Media.Imaging.BitmapImage(new Uri($"pack://application:,,,/Assets/flags/{code}.png"));
        bi.Freeze();
        return bi;
    }
    public System.Windows.Media.ImageSource Flag => FlagOf(_code);

    public string Code => _code;
    public string LanguageName => Languages.First(l => l.Code == _code).Name;
    public bool IsRtl => _code == "ar";

    /// <summary>XAML ve kod için: Loc.I["anahtar"]. Eksik çeviri varsa İngilizceye düşer.</summary>
    public string this[string key]
    {
        get
        {
            int e = Array.IndexOf(ExtraKeys, key);
            if (e >= 0) return Extra[_code][e];
            if (key == "lbl_power") return PowerLabel[_code];
            int e7 = Array.IndexOf(Extra7Keys, key);
            if (e7 >= 0) return Extra7[_code][e7];
            int e5 = Array.IndexOf(Extra5Keys, key);
            if (e5 >= 0) return Extra5[_code][e5];
            int e4 = Array.IndexOf(Extra4Keys, key);
            if (e4 >= 0) return Extra4[_code][e4];
            int e3 = Array.IndexOf(Extra3Keys, key);
            if (e3 >= 0) return Extra3[_code][e3];
            int e2 = Array.IndexOf(Extra2Keys, key);
            if (e2 >= 0) return Extra2[_code][e2];
            if (!Index.TryGetValue(key, out var i)) return key;
            return i < _pack.Length && !string.IsNullOrEmpty(_pack[i]) ? _pack[i] : Packs["en"][i];
        }
    }

    public string F(string key, params object[] args) => string.Format(this[key], args);

    public void Set(string code)
    {
        if (!Packs.ContainsKey(code)) code = "en";
        _code = code; _pack = Packs[code];
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Code)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Flag)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LanguageName)));
    }

    /// <summary>Windows dilinden uygun varsayılanı seçer; desteklenmiyorsa İngilizce.</summary>
    public static string Detect()
    {
        var c = CultureInfo.CurrentUICulture;
        var two = c.TwoLetterISOLanguageName;
        if (two == "zh")
            return c.Name.Contains("TW", StringComparison.OrdinalIgnoreCase) || c.Name.Contains("HK", StringComparison.OrdinalIgnoreCase)
                   || c.Name.Contains("Hant", StringComparison.OrdinalIgnoreCase) ? "zh-TW" : "zh-CN";
        return Packs.ContainsKey(two) ? two : "en";
    }
}
