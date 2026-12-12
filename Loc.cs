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
