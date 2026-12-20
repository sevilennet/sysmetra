namespace SevilenMonitor.UI;

/// <summary>
/// Linux sürümüne özgü metinler (16 dil, Loc.Languages sırasıyla:
/// tr, en, de, fr, es, it, pt, ru, ar, ja, ko, zh-CN, zh-TW, nl, pl, cs).
/// Loc.Override kancasıyla ortak çevirilerin önüne geçer.
/// </summary>
public static class LinuxText
{
    private static readonly Dictionary<string, string[]> T = new()
    {
        ["autostart_switch"] = new[] { "Oturum açılınca başlat", "Start at login", "Bei Anmeldung starten", "Démarrer à l’ouverture de session",
            "Iniciar al iniciar sesión", "Avvia all’accesso", "Iniciar ao entrar na sessão", "Запускать при входе", "التشغيل عند تسجيل الدخول",
            "ログイン時に起動", "로그인 시 시작", "登录时启动", "登入時啟動", "Starten bij aanmelden", "Uruchamiaj po zalogowaniu", "Spustit po přihlášení" },
        ["perm_needed"] = new[] { "Ekranlara erişim izni yok. “İzinleri kur” ile bir kez yönetici şifresi girin.",
            "No permission to access the displays. Click “Set up permissions” and enter your admin password once.",
            "Kein Zugriff auf die Displays. Auf „Berechtigungen einrichten“ klicken und einmal das Admin-Passwort eingeben.",
            "Pas d’accès aux écrans. Cliquez sur « Configurer les autorisations » et saisissez une fois le mot de passe administrateur.",
            "Sin permiso para las pantallas. Pulse «Configurar permisos» e introduzca una vez la contraseña de administrador.",
            "Nessun accesso ai display. Fai clic su «Configura permessi» e inserisci una volta la password di amministratore.",
            "Sem permissão para os ecrãs. Clique em «Configurar permissões» e introduza uma vez a palavra-passe de administrador.",
            "Нет доступа к экранам. Нажмите «Настроить доступ» и один раз введите пароль администратора.",
            "لا يوجد إذن للوصول إلى الشاشات. انقر «إعداد الأذونات» وأدخل كلمة مرور المسؤول مرة واحدة.",
            "ディスプレイへのアクセス権がありません。「権限を設定」をクリックし、管理者パスワードを一度入力してください。",
            "디스플레이 접근 권한이 없습니다. ‘권한 설정’을 누르고 관리자 암호를 한 번 입력하세요.",
            "没有访问显示屏的权限。请点击“设置权限”并输入一次管理员密码。",
            "沒有存取顯示器的權限。請點選「設定權限」並輸入一次管理員密碼。",
            "Geen toegang tot de displays. Klik op ‘Rechten instellen’ en voer één keer het beheerderswachtwoord in.",
            "Brak dostępu do wyświetlaczy. Kliknij „Skonfiguruj uprawnienia” i raz wpisz hasło administratora.",
            "Bez přístupu k displejům. Klikněte na „Nastavit oprávnění“ a jednou zadejte heslo správce." },
        ["perm_button"] = new[] { "İzinleri kur", "Set up permissions", "Berechtigungen einrichten", "Configurer les autorisations", "Configurar permisos",
            "Configura permessi", "Configurar permissões", "Настроить доступ", "إعداد الأذونات", "権限を設定", "권한 설정", "设置权限", "設定權限",
            "Rechten instellen", "Skonfiguruj uprawnienia", "Nastavit oprávnění" },
        ["relogin"] = new[] { "Fan kontrolü ve CPU gücü için oturumu kapatıp yeniden açın.",
            "Sign out and back in to enable fan control and CPU power.",
            "Für Lüftersteuerung und CPU-Leistung ab- und wieder anmelden.",
            "Déconnectez-vous puis reconnectez-vous pour activer le contrôle des ventilateurs et la puissance CPU.",
            "Cierre sesión y vuelva a entrar para activar el control de ventiladores y la potencia de CPU.",
            "Esci e rientra per attivare il controllo ventole e la potenza CPU.",
            "Termine a sessão e entre novamente para ativar o controlo das ventoinhas e a potência da CPU.",
            "Выйдите из сеанса и войдите снова, чтобы включить управление вентиляторами и мощность ЦП.",
            "سجّل الخروج ثم الدخول مجددًا لتفعيل التحكم بالمراوح وقدرة المعالج.",
            "ファン制御とCPU電力を有効にするには、いったんログアウトして再ログインしてください。",
            "팬 제어와 CPU 전력을 사용하려면 로그아웃 후 다시 로그인하세요.",
            "请注销并重新登录以启用风扇控制和 CPU 功耗。",
            "請登出並重新登入以啟用風扇控制與 CPU 功耗。",
            "Meld je af en weer aan om ventilatorregeling en CPU-vermogen in te schakelen.",
            "Wyloguj się i zaloguj ponownie, aby włączyć sterowanie wentylatorami i moc CPU.",
            "Odhlaste se a znovu přihlaste, abyste zapnuli řízení ventilátorů a výkon CPU." },
        ["pump_note"] = new[] { "Pompa her zaman BIOS ayarında kalır", "The pump always stays on its BIOS setting", "Die Pumpe bleibt immer auf der BIOS-Einstellung",
            "La pompe reste toujours sur le réglage du BIOS", "La bomba siempre se queda con el ajuste de la BIOS", "La pompa resta sempre sull’impostazione del BIOS",
            "A bomba fica sempre na configuração do BIOS", "Помпа всегда работает по настройке BIOS", "تبقى المضخة دائمًا على إعداد BIOS",
            "ポンプは常にBIOS設定のままです", "펌프는 항상 BIOS 설정을 따릅니다", "水泵始终保持 BIOS 设置", "水泵始終維持 BIOS 設定",
            "De pomp blijft altijd op de BIOS-instelling", "Pompa zawsze pozostaje na ustawieniu BIOS", "Čerpadlo vždy zůstává na nastavení BIOS" },
        ["not_mounted"] = new[] { "bağlı değil", "not mounted", "nicht eingehängt", "non monté", "no montado", "non montato", "não montado",
            "не смонтирован", "غير مُركَّب", "未マウント", "마운트 안 됨", "未挂载", "未掛載", "niet gekoppeld", "niezamontowany", "nepřipojeno" },
        ["about_cooler_d"] = new[] { "Soğutucu ekranı (USB HID). Saniyede bir şu değerleri alır:", "Cooler display (USB HID). Receives these values once per second:",
            "Kühler-Display (USB HID). Erhält einmal pro Sekunde diese Werte:", "Écran du refroidisseur (USB HID). Reçoit ces valeurs une fois par seconde :",
            "Pantalla del disipador (USB HID). Recibe estos valores una vez por segundo:", "Display del dissipatore (USB HID). Riceve questi valori una volta al secondo:",
            "Ecrã do refrigerador (USB HID). Recebe estes valores uma vez por segundo:", "Экран кулера (USB HID). Раз в секунду получает значения:",
            "شاشة المبرد (USB HID). تستقبل هذه القيم مرة كل ثانية:", "クーラーディスプレイ (USB HID)。毎秒次の値を受け取ります:",
            "쿨러 디스플레이 (USB HID). 매초 다음 값을 받습니다:", "散热器显示屏 (USB HID)。每秒接收以下数值：", "散熱器顯示器 (USB HID)。每秒接收以下數值：",
            "Koelerdisplay (USB HID). Ontvangt elke seconde deze waarden:", "Wyświetlacz chłodzenia (USB HID). Co sekundę otrzymuje te wartości:",
            "Displej chladiče (USB HID). Každou sekundu přijímá tyto hodnoty:" },
    };

    public static void Install()
    {
        var idx = Loc.Languages.Select((l, i) => (l.Code, i)).ToDictionary(x => x.Code, x => x.i);
        Loc.Override = (code, key) =>
            T.TryGetValue(key, out var arr) && idx.TryGetValue(code, out var i) && i < arr.Length ? arr[i] : null;
    }

    /// <summary>Kapatma ve ad verme pencereleri için kısa metinler (Windows sürümüyle aynı diller; diğerleri İngilizce).</summary>
    public static string Pick(string tr, string en, string de, string fr, string es, string ru, string ar) => Loc.I.Code switch
    {
        "tr" => tr, "de" => de, "fr" => fr, "es" => es, "ru" => ru, "ar" => ar, _ => en,
    };
}
