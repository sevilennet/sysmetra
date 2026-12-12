using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SevilenMonitor;

/// <summary>Çarpıya basılınca sorulan küçük pencere: arka planda çalış / tamamen kapat / vazgeç.</summary>
public sealed class CloseDialog : Window
{
    public enum Choice { Cancel, Background, Exit }
    public Choice Result { get; private set; } = Choice.Cancel;
    public bool Remember => _remember.IsChecked == true;
    private readonly CheckBox _remember;

    private static string T(string tr, string en, string de, string fr, string es, string ru, string ar)
        => Loc.I.Code switch
        {
            "tr" => tr, "de" => de, "fr" => fr, "es" => es, "ru" => ru, "ar" => ar,
            _ => en,
        };

    public CloseDialog()
    {
        Title = "Sevilen Monitor";
        Width = 460; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false;
        Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x15, 0x30));
        Foreground = Brushes.White; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FlowDirection = Loc.I.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        var root = new StackPanel { Margin = new Thickness(26, 22, 26, 20) };
        root.Children.Add(new TextBlock
        {
            Text = T("Program kapatılsın mı?", "Close the program?", "Programm schließen?", "Fermer le programme ?",
                     "¿Cerrar el programa?", "Закрыть программу?", "هل تريد إغلاق البرنامج؟"),
            FontSize = 19, FontWeight = FontWeights.SemiBold,
        });
        root.Children.Add(new TextBlock
        {
            Margin = new Thickness(0, 8, 0, 14), TextWrapping = TextWrapping.Wrap, Opacity = 0.75, FontSize = 13.5,
            Text = T("Arka planda çalışırsa sistem saatinin yanında küçük bir ikon olarak kalır; ekranlara veri göndermeye ve fanları korumaya devam eder.",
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
            Foreground = Brushes.White, Opacity = 0.8, Margin = new Thickness(0, 0, 0, 16),
        };
        root.Children.Add(_remember);

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        Button B(string text, Choice c, bool primary)
        {
            var b = new Button
            {
                Content = text, Padding = new Thickness(16, 8, 16, 8), Margin = new Thickness(8, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand,
                IsDefault = primary, BorderThickness = new Thickness(0), Foreground = Brushes.White,
                Background = new SolidColorBrush(primary ? Color.FromRgb(0x8B, 0x5C, 0xFF) : Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF)),
            };
            b.Click += (_, _) => { Result = c; DialogResult = c != Choice.Cancel; Close(); };
            return b;
        }
        row.Children.Add(B(T("Vazgeç", "Cancel", "Abbrechen", "Annuler", "Cancelar", "Отмена", "إلغاء"), Choice.Cancel, false));
        row.Children.Add(B(T("Tamamen kapat", "Quit", "Beenden", "Quitter", "Salir", "Выйти", "إنهاء"), Choice.Exit, false));
        row.Children.Add(B(T("Arka planda çalışsın", "Keep running in background", "Im Hintergrund laufen", "Continuer en arrière-plan",
                             "Seguir en segundo plano", "Работать в фоне", "العمل في الخلفية"), Choice.Background, true));
        root.Children.Add(row);
        Content = root;
    }
}
