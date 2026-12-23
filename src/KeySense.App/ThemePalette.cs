using System.Windows;
using System.Windows.Media;

namespace KeySense.App;

internal sealed record ThemePalette(
    string Name,
    Color BgColor,
    Color BorderColor,
    SolidColorBrush Bg,
    SolidColorBrush Surface,
    SolidColorBrush SurfaceHover,
    SolidColorBrush Border,
    SolidColorBrush Text,
    SolidColorBrush Secondary,
    SolidColorBrush Muted,
    Color AccentColor,
    SolidColorBrush Accent,
    SolidColorBrush AccentInk,
    SolidColorBrush AccentSoft,
    SolidColorBrush Correct,
    Color ErrorColor,
    SolidColorBrush Error,
    SolidColorBrush ErrorBg,
    SolidColorBrush CurrentBg,
    SolidColorBrush KeyBg,
    SolidColorBrush KeyBorder,
    SolidColorBrush KeyLip,
    SolidColorBrush HomeKeyBg,
    SolidColorBrush OverlayBg,
    SolidColorBrush TrackBg)
{
    static Color Hex(string value) => (Color)ColorConverter.ConvertFromString(value);

    static SolidColorBrush Brush(string value)
    {
        var b = new SolidColorBrush(Hex(value));
        b.Freeze();
        return b;
    }

    public static readonly ThemePalette Dark = new(
        Name: "dark",
        BgColor: Hex("#0E1014"),
        BorderColor: Hex("#1E222D"),
        Bg: Brush("#0E1014"),
        Surface: Brush("#151820"),
        SurfaceHover: Brush("#1E222D"),
        Border: Brush("#252A36"),
        Text: Brush("#EBEEF3"),
        Secondary: Brush("#8C95A6"),
        Muted: Brush("#4E5666"),
        AccentColor: Hex("#E6B86A"),
        Accent: Brush("#E6B86A"),
        AccentInk: Brush("#12141A"),
        AccentSoft: Brush("#292318"),
        Correct: Brush("#6EE7B7"),
        ErrorColor: Hex("#FB7185"),
        Error: Brush("#FB7185"),
        ErrorBg: Brush("#381B24"),
        CurrentBg: Brush("#222735"),
        KeyBg: Brush("#171B24"),
        KeyBorder: Brush("#272D3C"),
        KeyLip: Brush("#090B0F"),
        HomeKeyBg: Brush("#1E2433"),
        OverlayBg: Brush("#CC0A0C10"),
        TrackBg: Brush("#1F2430"));

    public static readonly ThemePalette Light = new(
        Name: "light",
        BgColor: Hex("#F8F7F4"),
        BorderColor: Hex("#DDD8CE"),
        Bg: Brush("#F8F7F4"),
        Surface: Brush("#FFFFFF"),
        SurfaceHover: Brush("#EFECE6"),
        Border: Brush("#E3DFD6"),
        Text: Brush("#1B1D22"),
        Secondary: Brush("#6B7280"),
        Muted: Brush("#A3A8B2"),
        AccentColor: Hex("#B87A14"),
        Accent: Brush("#B87A14"),
        AccentInk: Brush("#FFFFFF"),
        AccentSoft: Brush("#F6EFE1"),
        Correct: Brush("#15805B"),
        ErrorColor: Hex("#DC2646"),
        Error: Brush("#DC2646"),
        ErrorBg: Brush("#FCE7EB"),
        CurrentBg: Brush("#EAE6DC"),
        KeyBg: Brush("#FFFFFF"),
        KeyBorder: Brush("#DDD8CD"),
        KeyLip: Brush("#CFC9BC"),
        HomeKeyBg: Brush("#F3F0E8"),
        OverlayBg: Brush("#B8F4F2EC"),
        TrackBg: Brush("#E8E4DA"));

    public LinearGradientBrush CreateEdgeFade(bool fromLeft)
    {
        var transparent = Color.FromArgb(0, BgColor.R, BgColor.G, BgColor.B);
        var brush = new LinearGradientBrush(
            fromLeft ? BgColor : transparent,
            fromLeft ? transparent : BgColor,
            new Point(0, 0),
            new Point(1, 0));
        brush.Freeze();
        return brush;
    }

    public void ApplyTo(ResourceDictionary resources)
    {
        resources["BgBrush"] = Bg;
        resources["SurfaceBrush"] = Surface;
        resources["SurfaceHoverBrush"] = SurfaceHover;
        resources["BorderBrush"] = Border;
        resources["TextBrush"] = Text;
        resources["SecondaryBrush"] = Secondary;
        resources["MutedBrush"] = Muted;
        resources["AccentBrush"] = Accent;
        resources["AccentInkBrush"] = AccentInk;
        resources["AccentSoftBrush"] = AccentSoft;
        resources["CorrectBrush"] = Correct;
        resources["ErrorBrush"] = Error;
        resources["OverlayBrush"] = OverlayBg;
        resources["TrackBrush"] = TrackBg;
    }
}
