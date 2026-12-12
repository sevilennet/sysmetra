using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SevilenMonitor;

/// <summary>Fan/pompa yuvasına ad vermek için küçük giriş penceresi (çift tıklayınca açılır).</summary>
public sealed class RenameDialog : Window
{
    private readonly TextBox _box;
    public string Value => _box.Text.Trim();

    public RenameDialog(string current, string original)
    {
        bool tr = Loc.I.Code == "tr";
        Title = "Sevilen Monitor";
        Width = 380; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x15, 0x30)); Foreground = Brushes.White;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FlowDirection = Loc.I.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var root = new StackPanel { Margin = new Thickness(22, 18, 22, 16) };
        root.Children.Add(new TextBlock { Text = tr ? "Fan / pompa adı" : "Fan / pump name", FontSize = 17, FontWeight = FontWeights.SemiBold });
        root.Children.Add(new TextBlock
        {
            Text = tr ? $"Yuva: {original}. Boş bırakırsanız özgün ad kullanılır. Örnek: Sıvı pompası, Ön fan."
                      : $"Slot: {original}. Leave empty to use the original name. Example: Liquid pump, Front fan.",
            Opacity = 0.7, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 10),
        });
        _box = new TextBox { Text = current, Padding = new Thickness(8, 6, 8, 6), FontSize = 14, MaxLength = 40 };
        root.Children.Add(_box);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        Button B(string t, bool ok)
        {
            var b = new Button { Content = t, Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(8, 0, 0, 0), IsDefault = ok, IsCancel = !ok,
                BorderThickness = new Thickness(0), Foreground = Brushes.White,
                Background = new SolidColorBrush(ok ? Color.FromRgb(0x8B, 0x5C, 0xFF) : Color.FromArgb(0x33, 255, 255, 255)) };
            b.Click += (_, _) => { DialogResult = ok; Close(); };
            return b;
        }
        row.Children.Add(B(tr ? "Vazgeç" : "Cancel", false));
        row.Children.Add(B(tr ? "Kaydet" : "Save", true));
        root.Children.Add(row);
        Content = root;
        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }
}
