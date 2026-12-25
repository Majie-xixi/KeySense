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
        Finger.LeftLittle => "左手小指", Finger.LeftRing => "左手无名指",
        Finger.LeftMiddle => "左手中指", Finger.LeftIndex => "左手食指",
        Finger.RightIndex => "右手食指", Finger.RightMiddle => "右手中指",
        Finger.RightRing => "右手无名指", Finger.RightLittle => "右手小指",
        Finger.RightThumb => "右手拇指", _ => ""
    };

    public string Hint => Shift != Finger.None
        ? $"{Name(Shift)}按住 Shift  +  {Name(Primary)}按 {Key}"
        : Key == "Space" ? "右手拇指  ·  空格" : $"{Name(Primary)}  ·  {Key}";
}
