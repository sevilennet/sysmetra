using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace SevilenMonitor;

/// <summary>Linux (Avalonia) sürümüne özgü: dil bayrağı resmi.</summary>
public sealed partial class Loc
{
    private static readonly Dictionary<string, Bitmap> _flags = new();

    public static Bitmap FlagOf(string code)
    {
        if (_flags.TryGetValue(code, out var b)) return b;
        try { b = new Bitmap(AssetLoader.Open(new Uri($"avares://sevilen-monitor/Assets/flags/{code}.png"))); }
        catch { b = null; }
        return _flags[code] = b;
    }
    public Bitmap Flag => FlagOf(_code);
}
