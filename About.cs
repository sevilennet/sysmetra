using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SevilenMonitor.Devices;

namespace SevilenMonitor;

/// <summary>
/// "Hakkında": iki ekranın hangi veriyi aldığı, bağlı USB HID cihazları ve cihaz kimliği ayarı.
/// Kimlik girilebilmesi, aynı protokolü konuşan farklı OEM cihazların da kullanılmasını sağlar.
/// </summary>
public sealed class AboutWindow : Window
{
    private readonly Settings _cfg;
    private readonly CaseDisplay _case;
    private readonly CoolerDisplay _cooler;
    private TextBox _caseId, _coolerId;
    private TextBlock _devices;

    private static Brush Res(string k) => Application.Current.Resources[k] is Color c ? new SolidColorBrush(c) : (Brush)Application.Current.Resources[k];

    public AboutWindow(Settings cfg, CaseDisplay c, CoolerDisplay k)
    {
        _cfg = cfg; _case = c; _cooler = k;
        var L = Loc.I;
        Title = $"Sevilen Monitor – {L["about"]}";
        Width = 760; Height = 760; MinWidth = 640; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Foreground = Brushes.White;
        FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico"));
        Background = new LinearGradientBrush(
            new GradientStopCollection {
                new GradientStop((Color)Application.Current.Resources["Abyss"], 0),
                new GradientStop((Color)Application.Current.Resources["Midnight"], 0.55),
                new GradientStop((Color)Application.Current.Resources["DeepIndigo"], 1) },
            new Point(0, 0), new Point(1, 1));
        FlowDirection = L.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        var root = new StackPanel { Margin = new Thickness(28, 24, 28, 20) };

        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(new Image { Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/icon-256.png")), Width = 56, Height = 56, Margin = new Thickness(0, 0, 14, 0) });
        var ht = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        ht.Children.Add(new TextBlock { Text = "Sevilen Monitor", FontSize = 26, FontWeight = FontWeights.SemiBold });
        var ver = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?.Split('+')[0] ?? "";
        ht.Children.Add(new TextBlock { Text = $"v{ver}", FontSize = 13, Foreground = Res("Mist") });
        head.Children.Add(ht);
        root.Children.Add(head);

        root.Children.Add(Card(card =>
        {
            card.Children.Add(Para(L["about_compat"], Res("Mist")));
        }, 18));

        // Kasa ekranı
        root.Children.Add(Card(card =>
        {
            card.Children.Add(Heading(L["case_display"]));
            card.Children.Add(Para(L["about_case_d"], Res("Mist")));
            _caseId = IdRow(card, _case);
        }));

        // Soğutucu ekranı
        root.Children.Add(Card(card =>
        {
            card.Children.Add(Heading(L["cooler_display"]));
            card.Children.Add(Para(L["about_cooler_d"], Res("Mist")));
            var rows = new (string bytes, string key, string unit)[]
            {
                ("1", "t_cpu_temp", "°C"), ("2", "t_gpu_temp", "°C"), ("3", "t_cpu_load", "%"), ("4", "t_mem", "%"),
                ("5", "t_board", "°C"), ("6", "t_gpu_load", "%"), ("7–8", "t_fan", "rpm"), ("9–10", "t_power", "W"),
            };
            var grid = new Grid { Margin = new Thickness(0, 6, 0, 8), FlowDirection = FlowDirection.LeftToRight };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            for (int i = 0; i < rows.Length; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition());
                AddCell(grid, i, 0, "#" + rows[i].bytes, Res("Fog"));
                AddCell(grid, i, 1, L[rows[i].key], Brushes.White);
                AddCell(grid, i, 2, rows[i].unit, Res("Mist"));
            }
            card.Children.Add(grid);
            _coolerId = IdRow(card, _cooler);
        }));

        // Bağlı cihazlar
        root.Children.Add(Card(card =>
        {
            card.Children.Add(Heading(L["about_ids"]));
            _devices = new TextBlock { FontFamily = new FontFamily("Consolas"), FontSize = 12.5, Foreground = Res("Mist"), TextWrapping = TextWrapping.Wrap, FlowDirection = FlowDirection.LeftToRight };
            card.Children.Add(_devices);
        }));

        root.Children.Add(Para(L["about_note"], Res("Fog"), 11.5, new Thickness(2, 4, 2, 10)));

        var close = new Button { Content = L["close"], Padding = new Thickness(26, 8, 26, 8), HorizontalAlignment = HorizontalAlignment.Right, Cursor = System.Windows.Input.Cursors.Hand };
        close.Click += (_, _) => Close();
        root.Children.Add(close);

        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
        RefreshDevices();
    }

    private void RefreshDevices()
    {
        try
        {
            var ids = RawHid.ListIds();
            _devices.Text = ids.Count == 0 ? "–" : string.Join("   ", ids.Select(d =>
            {
                string tag = (d.Vid == _case.Vid && d.Pid == _case.Pid) ? " ◀ " + Loc.I["case_display"]
                           : (d.Vid == _cooler.Vid && d.Pid == _cooler.Pid) ? " ◀ " + Loc.I["cooler_display"] : "";
                return $"{d.Vid:X4}:{d.Pid:X4}{tag}";
            }));
        }
        catch (Exception ex) { _devices.Text = ex.Message; }
    }

    private TextBox IdRow(StackPanel card, HidDisplay d)
    {
        var L = Loc.I;
        card.Children.Add(new TextBlock { Text = L["about_custom"], FontSize = 12, Foreground = Res("Fog"), Margin = new Thickness(0, 4, 0, 4) });
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        var tb = new TextBox { Text = $"{d.Vid:X4}:{d.Pid:X4}", Width = 150, Padding = new Thickness(8, 5, 8, 5), FontFamily = new FontFamily("Consolas") };
        var apply = new Button { Content = L["apply"], Padding = new Thickness(16, 5, 16, 5), Margin = new Thickness(8, 0, 0, 0) };
        var reset = new Button { Content = L["reset"], Padding = new Thickness(16, 5, 16, 5), Margin = new Thickness(8, 0, 0, 0) };
        var msg = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Foreground = Res("Mist") };
        apply.Click += (_, _) =>
        {
            if (RawHid.TryParseId(tb.Text, out int v, out int p)) { Save(d, v, p); msg.Text = "✓"; RefreshDevices(); }
            else msg.Text = "VID:PID ?";
        };
        reset.Click += (_, _) =>
        {
            int v = d is CaseDisplay ? 0x5131 : 0xAA88, p = d is CaseDisplay ? 0x2007 : 0x8666;
            tb.Text = $"{v:X4}:{p:X4}"; Save(d, v, p); msg.Text = "✓"; RefreshDevices();
        };
        row.Children.Add(tb); row.Children.Add(apply); row.Children.Add(reset); row.Children.Add(msg);
        card.Children.Add(row);
        return tb;
    }

    private void Save(HidDisplay d, int vid, int pid)
    {
        d.SetId(vid, pid);
        string id = $"{vid:X4}:{pid:X4}";
        if (d is CaseDisplay) _cfg.CaseId = id; else _cfg.CoolerId = id;
        _cfg.Save();
    }

    private static Border Card(Action<StackPanel> fill, double topMargin = 12)
    {
        var sp = new StackPanel();
        fill(sp);
        return new Border
        {
            Margin = new Thickness(0, topMargin, 0, 0), Padding = new Thickness(18, 14, 18, 14), CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(Color.FromArgb(0x1A, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x2E, 255, 255, 255)), BorderThickness = new Thickness(1),
            Child = sp,
        };
    }

    private static TextBlock Heading(string t) => new() { Text = t, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };

    private static TextBlock Para(string t, Brush fg, double size = 13, Thickness? m = null) =>
        new() { Text = t, FontSize = size, Foreground = fg, TextWrapping = TextWrapping.Wrap, Margin = m ?? new Thickness(0, 0, 0, 6) };

    private static void AddCell(Grid g, int row, int col, string text, Brush fg)
    {
        var tb = new TextBlock { Text = text, Foreground = fg, FontSize = 13, Margin = new Thickness(0, 2, 8, 2) };
        Grid.SetRow(tb, row); Grid.SetColumn(tb, col); g.Children.Add(tb);
    }
}
