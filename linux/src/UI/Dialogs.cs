using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SevilenMonitor.Devices;
using SevilenMonitor.UI;

namespace SevilenMonitor;

internal static class DialogStyle
{
    public static void Apply(Window w, double width)
    {
        w.Title = "Sevilen Monitor";
        w.Width = width; w.SizeToContent = SizeToContent.Height; w.CanResize = false; w.ShowInTaskbar = false;
        w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        w.Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x15, 0x30));
        w.Foreground = Brushes.White;
        w.FlowDirection = Loc.I.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }

    public static Button Btn(string text, bool primary)
    {
        var b = new Button { Content = text, Margin = new Thickness(8, 0, 0, 0) };
        b.Classes.Add(primary ? "primary" : "subtle");
        return b;
    }
}

/// <summary>Çarpıya basılınca: arka planda çalış / tamamen kapat / vazgeç.</summary>
public sealed class CloseDialog : Window
{
    public enum Choice { Cancel, Background, Exit }
    private readonly CheckBox _remember;
    public bool Remember => _remember.IsChecked == true;

    public CloseDialog()
    {
        DialogStyle.Apply(this, 470);
        var T = LinuxText.Pick;
        var root = new StackPanel { Margin = new Thickness(26, 22, 26, 20) };
        root.Children.Add(new TextBlock
        {
            Text = T("Program kapatılsın mı?", "Close the program?", "Programm schließen?", "Fermer le programme ?",
                     "¿Cerrar el programa?", "Закрыть программу?", "هل تريد إغلاق البرنامج؟"),
            FontSize = 19, FontWeight = FontWeight.SemiBold,
        });
        root.Children.Add(new TextBlock
        {
            Margin = new Thickness(0, 8, 0, 14), TextWrapping = TextWrapping.Wrap, Opacity = 0.75, FontSize = 13.5,
            Text = T("Arka planda çalışırsa sistem saatinin yanında küçük bir simge olarak kalır; ekranlara veri göndermeye ve fanları korumaya devam eder.",
                     "Running in the background keeps a small icon next to the system clock; the displays keep receiving data and fan protection stays active.",
                     "Im Hintergrund bleibt ein kleines Symbol neben der Uhr; die Displays werden weiter versorgt und der Lüfterschutz bleibt aktiv.",
                     "En arrière-plan, une petite icône reste près de l'horloge ; les écrans continuent de recevoir les données et la protection des ventilateurs reste active.",
                     "En segundo plano queda un icono junto al reloj; las pantallas siguen recibiendo datos y la protección de ventiladores sigue activa.",
                     "В фоне остаётся значок рядом с часами; экраны продолжают получать данные, защита вентиляторов активна.",
                     "في الخلفية يبقى رمز صغير بجانب الساعة؛ تستمر الشاشات بتلقي البيانات وتبقى حماية المراوح فعّالة."),
        });
        _remember = new CheckBox
        {
            Content = T("Bir daha sorma", "Don't ask again", "Nicht mehr fragen", "Ne plus demander", "No volver a preguntar", "Больше не спрашивать", "لا تسأل مرة أخرى"),
            Margin = new Thickness(0, 0, 0, 16),
        };
        root.Children.Add(_remember);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        void Add(string text, Choice c, bool primary)
        {
            var b = DialogStyle.Btn(text, primary);
            b.Click += (_, _) => Close(c);
            row.Children.Add(b);
        }
        Add(T("Vazgeç", "Cancel", "Abbrechen", "Annuler", "Cancelar", "Отмена", "إلغاء"), Choice.Cancel, false);
        Add(T("Tamamen kapat", "Quit", "Beenden", "Quitter", "Salir", "Выйти", "إنهاء"), Choice.Exit, false);
        Add(T("Arka planda çalışsın", "Keep running in background", "Im Hintergrund laufen", "Continuer en arrière-plan",
              "Seguir en segundo plano", "Работать в фоне", "العمل في الخلفية"), Choice.Background, true);
        root.Children.Add(row);
        Content = root;
    }
}

/// <summary>Fan/pompa yuvasına ad vermek için küçük giriş penceresi (çift tıklayınca açılır).</summary>
public sealed class RenameDialog : Window
{
    private readonly TextBox _box;
    public string Value => (_box.Text ?? "").Trim();

    public RenameDialog(string current, string original)
    {
        DialogStyle.Apply(this, 400);
        bool tr = Loc.I.Code == "tr";
        var root = new StackPanel { Margin = new Thickness(22, 18, 22, 16) };
        root.Children.Add(new TextBlock { Text = tr ? "Fan / pompa adı" : "Fan / pump name", FontSize = 17, FontWeight = FontWeight.SemiBold });
        root.Children.Add(new TextBlock
        {
            Text = tr ? $"Yuva: {original}. Boş bırakırsanız özgün ad kullanılır. Örnek: Sıvı pompası, Ön fan."
                      : $"Slot: {original}. Leave empty to use the original name. Example: Liquid pump, Front fan.",
            Opacity = 0.7, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 10),
        });
        _box = new TextBox { Text = current, MaxLength = 40 };
        root.Children.Add(_box);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var cancel = DialogStyle.Btn(tr ? "Vazgeç" : "Cancel", false); cancel.Click += (_, _) => Close(false);
        var save = DialogStyle.Btn(tr ? "Kaydet" : "Save", true); save.Click += (_, _) => Close(true); save.IsDefault = true;
        row.Children.Add(cancel); row.Children.Add(save);
        root.Children.Add(row);
        Content = root;
        Opened += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }
}

/// <summary>Hakkında: sürüm, iki ekranın açıklaması, bağlı HID cihazları ve farklı OEM kimliği girişi.</summary>
public sealed class AboutWindow : Window
{
    private readonly Settings _cfg;
    private readonly CaseDisplay _case;
    private readonly CoolerDisplay _cooler;
    private readonly TextBlock _devices;

    public AboutWindow(Settings cfg, CaseDisplay kasa, CoolerDisplay cooler)
    {
        _cfg = cfg; _case = kasa; _cooler = cooler;
        DialogStyle.Apply(this, 640);
        var L = Loc.I;
        var mist = new SolidColorBrush(Color.Parse("#B3EBEEF7"));
        var fog = new SolidColorBrush(Color.Parse("#80EBEEF7"));
        var root = new StackPanel { Margin = new Thickness(28, 24, 28, 20), Spacing = 4 };

        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(0, 0, 0, 12) };
        try { head.Children.Add(new Image { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://sevilen-monitor/Assets/icon-256.png"))), Width = 56, Height = 56 }); } catch { }
        var ht = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        ht.Children.Add(new TextBlock { Text = "Sevilen Monitor", FontSize = 26, FontWeight = FontWeight.SemiBold });
        var ver = typeof(AboutWindow).Assembly.GetName().Version;
        ht.Children.Add(new TextBlock { Text = $"v{ver?.Major}.{ver?.Minor}.{ver?.Build} · Linux", FontSize = 13, Foreground = mist });
        head.Children.Add(ht);
        root.Children.Add(head);

        root.Children.Add(Heading(L["case_display"]));
        root.Children.Add(Para(L["about_case_d"], mist));
        root.Children.Add(IdRow(root, _case, fog));
        root.Children.Add(Heading(L["cooler_display"]));
        root.Children.Add(Para(L["about_cooler_d"], mist));
        root.Children.Add(Para("CPU °C · GPU °C · CPU % · RAM % · " + L["t_board"] + " °C · GPU % · Fan rpm", Brushes.White, 12.5));
        root.Children.Add(Para(L["about_note"], fog, 12));
        root.Children.Add(IdRow(root, _cooler, fog));

        root.Children.Add(Heading(L["about_ids"]));
        _devices = new TextBlock { FontFamily = new FontFamily("monospace"), FontSize = 12.5, Foreground = mist, TextWrapping = TextWrapping.Wrap, FlowDirection = FlowDirection.LeftToRight };
        root.Children.Add(_devices);
        RefreshDevices();
        root.Children.Add(Para(L["about_compat"], fog, 12, new Thickness(0, 10, 0, 0)));

        var close = DialogStyle.Btn(L["close"], true);
        close.HorizontalAlignment = HorizontalAlignment.Right; close.Margin = new Thickness(0, 14, 0, 0);
        close.Click += (_, _) => Close();
        root.Children.Add(close);
        Content = new ScrollViewer { Content = root, MaxHeight = 860 };
    }

    private void RefreshDevices()
    {
        try
        {
            var ids = HidRaw.List();
            _devices.Text = ids.Count == 0 ? "–" : string.Join("\n", ids.GroupBy(d => (d.Vid, d.Pid)).Select(g =>
            {
                var d = g.First();
                string tag = (d.Vid == _case.Vid && d.Pid == _case.Pid) ? "  ◀ " + Loc.I["case_display"]
                           : (d.Vid == _cooler.Vid && d.Pid == _cooler.Pid) ? "  ◀ " + Loc.I["cooler_display"] : "";
                return $"{d.Vid:X4}:{d.Pid:X4}  {d.Name}{tag}";
            }));
        }
        catch (Exception ex) { _devices.Text = ex.Message; }
    }

    private Control IdRow(StackPanel card, HidDisplay d, IBrush fog)
    {
        var L = Loc.I;
        var wrap = new StackPanel { Margin = new Thickness(0, 2, 0, 10) };
        wrap.Children.Add(new TextBlock { Text = L["about_custom"], FontSize = 12, Foreground = fog, Margin = new Thickness(0, 4, 0, 4) });
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, Spacing = 8 };
        var tb = new TextBox { Text = $"{d.Vid:X4}:{d.Pid:X4}", Width = 150, FontFamily = new FontFamily("monospace") };
        var msg = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        var apply = DialogStyle.Btn(L["apply"], true); apply.Margin = new Thickness(0);
        apply.Click += (_, _) =>
        {
            if (HidRaw.TryParseId(tb.Text, out int v, out int p)) { Save(d, v, p); msg.Text = "✓"; RefreshDevices(); }
            else msg.Text = "VID:PID ?";
        };
        var reset = DialogStyle.Btn(L["reset"], false); reset.Margin = new Thickness(0);
        reset.Click += (_, _) =>
        {
            int v = d is CaseDisplay ? 0x5131 : 0xAA88, p = d is CaseDisplay ? 0x2007 : 0x8666;
            tb.Text = $"{v:X4}:{p:X4}"; Save(d, v, p); msg.Text = "✓"; RefreshDevices();
        };
        row.Children.Add(tb); row.Children.Add(apply); row.Children.Add(reset); row.Children.Add(msg);
        wrap.Children.Add(row);
        return wrap;
    }

    private void Save(HidDisplay d, int vid, int pid)
    {
        d.SetId(vid, pid);
        string id = $"{vid:X4}:{pid:X4}";
        if (d is CaseDisplay) _cfg.CaseId = id; else _cfg.CoolerId = id;
        _cfg.Save();
    }

    private static TextBlock Heading(string t) => new() { Text = t, FontSize = 16, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 2) };
    private static TextBlock Para(string t, IBrush fg, double size = 13, Thickness? m = null) =>
        new() { Text = t, FontSize = size, Foreground = fg, TextWrapping = TextWrapping.Wrap, Margin = m ?? new Thickness(0, 0, 0, 4) };
}
