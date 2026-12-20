namespace SevilenMonitor;

/// <summary>Windows (WPF) sürümüne özgü: dil bayrağı resmi.</summary>
public sealed partial class Loc
{
    public static System.Windows.Media.ImageSource FlagOf(string code)
    {
        var bi = new System.Windows.Media.Imaging.BitmapImage(new Uri($"pack://application:,,,/Assets/flags/{code}.png"));
        bi.Freeze();
        return bi;
    }
    public System.Windows.Media.ImageSource Flag => FlagOf(_code);
}
