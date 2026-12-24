using System.Windows;
using System.Windows.Media;

namespace KeySense.App;

internal sealed record ThemePalette(
    string Name,
    Color BgColor,
    Color BorderColor,
    SolidColorBrush Bg,
    SolidColorBrush Surface,
    SolidColorBrush StageBg,
    SolidColorBrush SurfaceHover,
    SolidColorBrush Border,
    SolidColorBrush BorderSubtle,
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
    SolidColorBrush ModKeyBg,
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
        BgColor: Hex("#131417"),
        BorderColor: Hex("#2A2E38"),
        Bg: Brush("#131417"),
        Surface: Brush("#1A1C21"),
        StageBg: Brush("#17191E"),
        SurfaceHover: Brush("#24272F"),
        Border: Brush("#2A2E38"),
        BorderSubtle: Brush("#21242D"),
        Text: Brush("#EDEAE4"),
        Secondary: Brush("#B5B1A8"),
        Muted: Brush("#928E85"),
        AccentColor: Hex("#E3B469"),
        Accent: Brush("#E3B469"),
        AccentInk: Brush("#141518"),
        AccentSoft: Brush("#2A2318"),
        Correct: Brush("#6ED3A5"),
        ErrorColor: Hex("#F07484"),
        Error: Brush("#F07484"),
        ErrorBg: Brush("#381E25"),
        CurrentBg: Brush("#262A36"),
        KeyBg: Brush("#1C1F27"),
        KeyBorder: Brush("#2E3340"),
        KeyLip: Brush("#0D0F13"),
        HomeKeyBg: Brush("#232733"),
        ModKeyBg: Brush("#16181E"),
        OverlayBg: Brush("#CC0B0C0F"),
        TrackBg: Brush("#232731"));

    public static readonly ThemePalette Light = new(
        Name: "light",
        BgColor: Hex("#F4EFE6"),
        BorderColor: Hex("#DFD7C8"),
        Bg: Brush("#F4EFE6"),
        Surface: Brush("#FCFBF7"),
        StageBg: Brush("#FFFDF9"),
        SurfaceHover: Brush("#EAE3D5"),
        Border: Brush("#DFD7C8"),
        BorderSubtle: Brush("#EBE4D7"),
        Text: Brush("#26231F"),
        Secondary: Brush("#6B645A"),
        Muted: Brush("#9B9386"),
        AccentColor: Hex("#B56E1A"),
        Accent: Brush("#B56E1A"),
        AccentInk: Brush("#FFFFFF"),
        AccentSoft: Brush("#F2E6D0"),
        Correct: Brush("#2A7B5C"),
        ErrorColor: Hex("#C4434F"),
        Error: Brush("#C4434F"),
        ErrorBg: Brush("#F8E5E7"),
        CurrentBg: Brush("#ECE2D0"),
        KeyBg: Brush("#FFFDF9"),
        KeyBorder: Brush("#DCD4C4"),
        KeyLip: Brush("#C8BEA9"),
        HomeKeyBg: Brush("#F3ECE0"),
        ModKeyBg: Brush("#EFE8DB"),
        OverlayBg: Brush("#BDEAE3D6"),
        TrackBg: Brush("#E5DDD0"));

    public void ApplyTo(ResourceDictionary resources)
    {
        resources["BgBrush"] = Bg;
        resources["SurfaceBrush"] = Surface;
        resources["StageBrush"] = StageBg;
        resources["SurfaceHoverBrush"] = SurfaceHover;
        resources["BorderBrush"] = Border;
        resources["BorderSubtleBrush"] = BorderSubtle;
        resources["TextBrush"] = Text;
        resources["SecondaryBrush"] = Secondary;
        resources["MutedBrush"] = Muted;
        resources["AccentBrush"] = Accent;
        resources["AccentInkBrush"] = AccentInk;
        resources["AccentSoftBrush"] = AccentSoft;
        resources["CorrectBrush"] = Correct;
        resources["ErrorBrush"] = Error;
        resources["KeyBgBrush"] = KeyBg;
        resources["KeyBorderBrush"] = KeyBorder;
        resources["ModKeyBrush"] = ModKeyBg;
        resources["OverlayBrush"] = OverlayBg;
        resources["TrackBrush"] = TrackBg;
    }
}
