using static KeySense.Core.I18n;
namespace KeySense.Core;

// US QWERTY. The first eight fingers follow the order used by the keyboard zones.
public enum Finger
{
    None = -1, LeftLittle, LeftRing, LeftMiddle, LeftIndex,
    RightIndex, RightMiddle, RightRing, RightLittle, RightThumb
}

public readonly record struct Fingering(string Key, Finger Primary, Finger Shift)
{
    static readonly string[] Groups =
        ["`1QAZ", "2WSX", "3EDC", "45RFVTGB", "67YHNUJM", "8IK,", "9OL.", "0-=P[]\\;'/"];
    const string Shifted = "~!@#$%^&*()_+{}|:\"<>?";
    const string Plain = "`1234567890-=[]\\;',./";

    public static Fingering For(char target)
    {
        if (target == ' ') return new("Space", Finger.RightThumb, Finger.None);
        int shifted = Shifted.IndexOf(target);
        char key = shifted < 0 ? char.ToUpperInvariant(target) : Plain[shifted];
        for (int index = 0; index < Groups.Length; index++)
        {
            if (!Groups[index].Contains(key)) continue;
            var shift = shifted >= 0 || char.IsAsciiLetterUpper(target)
                ? (index < 4 ? Finger.RightLittle : Finger.LeftLittle)
                : Finger.None;
            return new(key.ToString(), (Finger)index, shift);
        }
        return new(target.ToString(), Finger.None, Finger.None);
    }

    public static string Name(Finger finger) => finger switch
    {
        Finger.LeftLittle => T("finger.leftLittle"), Finger.LeftRing => T("finger.leftRing"),
        Finger.LeftMiddle => T("finger.leftMiddle"), Finger.LeftIndex => T("finger.leftIndex"),
        Finger.RightIndex => T("finger.rightIndex"), Finger.RightMiddle => T("finger.rightMiddle"),
        Finger.RightRing => T("finger.rightRing"), Finger.RightLittle => T("finger.rightLittle"),
        Finger.RightThumb => T("finger.thumb"), _ => ""
    };

    public string Hint => Shift != Finger.None
        ? T("finger.shift", Name(Shift), Name(Primary), Key)
        : Key == "Space" ? T("finger.space") : T("finger.key", Name(Primary), Key);
}
