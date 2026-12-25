using KeySense.Core;
using Xunit;

public class FingeringTests
{
    [Theory]
    [InlineData("`1qaz", Finger.LeftLittle)]
    [InlineData("2wsx", Finger.LeftRing)]
    [InlineData("3edc", Finger.LeftMiddle)]
    [InlineData("45rfvtgb", Finger.LeftIndex)]
    [InlineData("67yhnujm", Finger.RightIndex)]
    [InlineData("8ik,", Finger.RightMiddle)]
    [InlineData("9ol.", Finger.RightRing)]
    [InlineData("0-=p[]\\;'/", Finger.RightLittle)]
    [InlineData(" ", Finger.RightThumb)]
    public void PlainKeysUseOneFinger(string keys, Finger finger)
    {
        foreach (char key in keys)
        {
            var cue = Fingering.For(key);
            Assert.Equal(finger, cue.Primary);
            Assert.Equal(Finger.None, cue.Shift);
            Assert.Contains(Fingering.Name(finger), cue.Hint);
        }
    }

    [Fact]
    public void ShiftedKeysUseTheOppositeLittleFinger()
    {
        const string plain = "abcdefghijklmnopqrstuvwxyz`1234567890-=[]\\;',./";
        const string shifted = "ABCDEFGHIJKLMNOPQRSTUVWXYZ~!@#$%^&*()_+{}|:\"<>?";
        for (int i = 0; i < shifted.Length; i++)
        {
            var cue = Fingering.For(shifted[i]);
            var unshifted = Fingering.For(plain[i]);
            Assert.Equal(unshifted.Key, cue.Key);
            Assert.Equal(unshifted.Primary, cue.Primary);
            Assert.Equal(cue.Primary <= Finger.LeftIndex ? Finger.RightLittle : Finger.LeftLittle, cue.Shift);
        }
        Assert.Equal(Finger.None, Fingering.For('\t').Primary);
    }
}
