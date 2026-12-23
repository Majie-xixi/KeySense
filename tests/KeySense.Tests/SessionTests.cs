using KeySense.Core;
using KeySense.Engine;
using Xunit;

public sealed class Clock : TimeProvider
{
    public long Ms;
    public override long TimestampFrequency => 1000;
    public override long GetTimestamp() => Ms;
}

public class SessionTests
{
    readonly Clock time = new();
    Session Start(string words, bool drill=false) => new(new Lesson("test",words,drill),time);
    [Theory]
    [InlineData("pant","l",200,300,400)]
    [InlineData("plxant","\b",400,500,600)]
    public void EditsPreserveSuffixGaps(string raw,string fix,long a,long n,long t)
    {
        var s=Start("plant");
        for(int i=0;i<raw.Length;i++)
        {
            time.Ms+=100*(i+1);
            s.Send(new(raw[i].ToString()));
        }
        Type(s," "+fix+" ");
        var keys=s.Read().Result!.Keys;
        Assert.Equal(a,keys["a"].Single().Gap);
        Assert.Equal(n,keys["n"].Single().Gap);
        Assert.Equal(t,keys["t"].Single().Gap);
    }

    [Fact] public void ExtraOnceEvenDuringRepair()
    {
        var s=Start("plant");
        Type(s,"plaant");
        foreach(var key in "  \b ")
        {
            Type(s,key.ToString());
            Assert.Equal(5d/6,s.Read().Accuracy,6);
        }
    }
    [Fact] public void LiveBlocked()
    {
        var s=Start("fj",true);
        Type(s,"gggg");
        Assert.Equal(0,s.Read().Accuracy);
        Type(s,"fj");
        Assert.Equal(.5,s.Read().Accuracy);
    }
    void Type(Session s,string input)
    {
        foreach(char c in input) { time.Ms+=100; s.Send(new Input(c.ToString())); }
    }
    [Fact] public void WordBoundary()
    {
        var s=Start("cat dog");
        Type(s,"cut ");
        Assert.Equal(1,s.Read().Caret);
        Type(s,"a dog ");
        var r=s.Read().Result!;
        Assert.Equal(7,r.SpeedChars);
        Assert.Equal(5,r.Correct);
        Assert.Equal(6,r.Total);
        Assert.Equal(100,r.RepairMs);
    }
    [Theory]
    [InlineData("pant l ",4,5,1,0)]
    [InlineData("pa\blant ",4,5,0,0)]
    [InlineData("plaant  \b ",5,6,0,1)]
    public void Alignment(string keys,int right,int total,int missing,int extra)
    {
        var s=Start("plant"); Type(s,keys);
        var r=s.Read().Result!;
        Assert.Equal(right,r.Correct);
        Assert.Equal(total,r.Total);
        Assert.Equal(missing,r.Missing);
        Assert.Equal(extra,r.Extra);
    }
    [Fact] public void Timing()
    {
        var s=Start("internationalization");
        Type(s,"im\bnternationalization ");
        Assert.Equal(100,s.Read().Result!.RepairMs);
    }
    [Fact] public void Skipped()
    {
        var s=Start("plant"); Type(s,"pl"); s.Send(new("Skip"));
        var r=s.Read().Result!;
        Assert.Equal(2,r.Correct); Assert.Equal(5,r.Total);
        Assert.Equal(0,r.SpeedChars); Assert.Equal(1,r.Skips);
        Assert.False(r.Keys.ContainsKey("a"));
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pauses(bool refresh)
    {
        var s=Start("cat"); Type(s,"cut ");
        for(int i=0;i<119;i++){ time.Ms+=100; if(refresh) s.Read(); }
        Type(s,"a"); s.Send(new("Blur")); time.Ms+=50000; s.Send(new("Resume"));
        Type(s," ");
        var r=s.Read().Result!;
        Assert.Equal(5000,r.RepairMs); Assert.Equal(5400,r.ActiveMs);
    }
    [Fact] public void DrillBlocks()
    {
        var s=Start("fj",true); Type(s,"g"); Assert.Equal(0,s.Read().Caret);
        Type(s,"fj"); Assert.Equal(1,s.Read().Result!.Correct);
    }
    [Fact] public void BacktrackOverMissing()
    {
        var s=Start("plant"); Type(s,"pant\b\b\blant ");
        Assert.Equal(4,s.Read().Result!.Correct);
        Assert.Equal(1,s.Read().Result!.Missing);
        Assert.Equal(300,s.Read().Result!.RepairMs);
    }
    [Fact] public void TwoExtras()
    {
        var s=Start("cat"); Type(s,"catxx\b\b ");
        Assert.Equal(2,s.Read().Result!.Extra);
        Assert.Equal(5,s.Read().Result!.Total);
    }
    [Fact] public void SkipRetainsBlockedAttempt()
    {
        var s=Start("fj",true); Type(s,"g"); s.Send(new("Skip"));
        Assert.Equal("g",s.Read().Result!.Keys["f"].Single().Mistake);
        Assert.False(s.Read().Result!.Keys.ContainsKey("j"));
    }
    [Fact] public void EmptyEditsDoNotStartClock()
    {
        var s=Start("fj",true); s.Send(new("Left")); time.Ms+=10000; Type(s,"fj");
        Assert.Equal(100,s.Read().Result!.ActiveMs);
        s=Start("cat"); Type(s,"\b"); time.Ms+=10000; Type(s,"cat ");
        Assert.Equal(300,s.Read().Result!.ActiveMs);
    }
}
