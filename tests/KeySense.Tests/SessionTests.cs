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
    Session Start(string words, string mode="英文", bool drill=false, Settings? settings=null) =>
        new(new Lesson(mode,words,drill),time,settings);
    void Type(Session s,string input)
    {
        foreach(char c in input) { time.Ms+=100; s.Send(new Input(c.ToString())); }
    }

    [Fact] public void AnalysisSeparatesMistakesFromCleanTransitions()
    {
        var s=Start("net net net");
        Type(s,"net nret ");
        time.Ms+=200;
        Type(s,"net");
        var r=s.Read().Result!;
        var day=r.Date.LocalDateTime.Date;
        var stats=new TypingAnalysis([r,r with {Date=r.Date.AddDays(-1)},r with {InputModel=InteractionModels.WordEdit}],day,day.AddDays(1));
        Assert.Equal(9,stats.Total.Attempts);
        Assert.Equal(1,stats.Confusions["er"]);
        Assert.Equal(2,stats.Pairs["ne"].Samples);
        Assert.Equal(100d,stats.Pairs["ne"].Mean);
        Assert.Equal(2,stats.Pairs["et"].Samples);
        Assert.Equal(2/3d,stats.Keys['e'].Accuracy!.Value,5);
        var old=new TypingAnalysis([r with {Timings=null}],day,day.AddDays(1));
        Assert.Empty(old.Pairs);
        Assert.Equal(1,old.Difficult["ne"]);
    }

    [Fact] public void RoundMapRanksRepeatedPairsAndIntendedToActualMistakes()
    {
        var s=Start("net net net net net net");
        Type(s,"net net net nret nret nxet");
        var row=s.Read().Result! with
        {
            Timings=new(){ ["ne"]=new(690,3), ["et"]=new(1440,4), ["te"]=new(800,1) }
        };
        var stats=new TypingAnalysis(row);
        Assert.Equal(new[]{"et","ne","te"},stats.SlowPairs());
        Assert.Equal(new[]{"ne","et","te"},stats.SlowPairs("ne"));
        Assert.Equal(new[]{"er","ex"},stats.CommonConfusions());
        Assert.Equal(3,stats.Total.Errors);
        Assert.Equal(2,stats.Confusions["er"]);
        Assert.Equal(360,stats.Pairs["et"].Mean);
    }

    [Fact] public void AnalysisWeightsSamplesAndExcludesPauses()
    {
        var s=Start("ne ne ne");
        Type(s,"ne n");
        time.Ms+=200;
        Type(s,"e n");
        time.Ms+=10000;
        Type(s,"e");
        var r=s.Read().Result!;
        Assert.Equal(new PairTiming(400,2),r.Timings!["ne"]);
        var stats=new TypingAnalysis([r,r with {Timings=new(){["ne"]=new(500,1)}}],DateTime.MinValue,DateTime.MaxValue);
        Assert.Equal(300d,stats.Pairs["ne"].Mean);
    }

    [Fact] public void RecommendationRequiresRepeatedEvidenceAndUsesIntendedKey()
    {
        var s=Start("net net net");
        Type(s,"net net net");
        var row=s.Read().Result!;
        Assert.Null(TypingAnalysis.WeakTarget(row));
        var slow=row with {Timings=new(){["et"]=new(840,2),["ne"]=new(1300,2),["zz"]=new(950,1)}};
        Assert.Equal("ne",TypingAnalysis.WeakTarget(slow));
        Assert.Equal("et",TypingAnalysis.WeakTarget(row with {Timings=null,Pairs=new(){["et"]=3}}));
        var errors=Start("net net");
        Type(errors,"nret nret");
        Assert.Equal("e",TypingAnalysis.WeakTarget(errors.Read().Result!));
    }

    [Fact] public void RandomMashingNeverMisalignsOrDeadlocks()
    {
        var s=Start("cat dog");
        Type(s,"xyz!@#   123");
        Assert.Equal(0,s.Read().Caret);
        Assert.Equal("",s.Read().Typed);
        Assert.NotNull(s.Read().WrongKey);
        Assert.True(s.Read().WrongPulse>=10);
        Type(s,"c");
        Assert.Equal(1,s.Read().Caret);
        Assert.Equal("c",s.Read().Typed);
        Assert.Null(s.Read().WrongKey);
        Type(s,"a");
        Type(s,"t");
        Assert.True(s.Read().ExpectingSpace);
        Type(s,"x");
        Assert.Equal(0,s.Read().Index);
        Assert.True(s.Read().ExpectingSpace);
        Type(s," ");
        Assert.Equal(1,s.Read().Index);
        Type(s,"dog");
        var r=s.Read().Result!;
        Assert.Equal(InteractionModels.CharBlock,r.InputModel);
        Assert.Equal(3,r.Version);
        Assert.Equal(6,r.Total);
        Assert.Equal(5,r.Correct);
        Assert.Equal(7,r.SpeedChars);
        Assert.Equal("x",r.Keys["c"].Single().Mistake);
    }

    [Fact] public void SpaceAsNormalCharacter()
    {
        var single=Start("cat dog");
        Type(single," ");
        Assert.Equal(0,single.Read().Caret);
        Assert.Equal(" ",single.Read().WrongKey);
        Type(single,"cat");
        Assert.True(single.Read().ExpectingSpace);
        Type(single,"d");
        Assert.Equal(0,single.Read().Index);
        Type(single," dog");
        var r=single.Read().Result!;
        Assert.NotNull(r);
        Assert.Equal(6,r.Total);
        Assert.Equal(5,r.Correct);
        Assert.Equal(7,r.SpeedChars);
        Assert.False(r.Keys.ContainsKey(" "));
        Assert.Equal(" ",r.Keys["c"].Single().Mistake);

        var stream=new Session(new Lesson("渐进","cat",TrailingSpace:true),time);
        Type(stream,"cat");
        Assert.Null(stream.Read().Result);
        Assert.True(stream.Read().ExpectingSpace);
        Type(stream," ");
        Assert.NotNull(stream.Read().Result);
        Assert.Equal(4,stream.Read().Result!.SpeedChars);
    }

    [Fact] public void SinglePositionDeduplicatesRepeatedMistakes()
    {
        var s=Start("ab");
        Type(s,"xyzz");
        Assert.Equal(0,s.Read().Accuracy);
        Type(s,"ab");
        var r=s.Read().Result!;
        Assert.Equal(2,r.Total);
        Assert.Equal(1,r.Correct);
        Assert.Single(r.Keys["a"]);
        Assert.False(r.Keys["a"].Single().Correct);
        Assert.Equal("x",r.Keys["a"].Single().Mistake);
        Assert.Null(r.Keys["a"].Single().Gap);
        Assert.Equal(100,r.Keys["b"].Single().Gap);
    }

    [Fact] public void CleanGapsExcludePostErrorAndCrossSpacePreserved()
    {
        var s=Start("ab cd");
        time.Ms+=100; s.Send(new("a"));
        time.Ms+=220; s.Send(new("b"));
        time.Ms+=180; s.Send(new(" "));
        time.Ms+=240; s.Send(new("x"));
        time.Ms+=150; s.Send(new("c"));
        time.Ms+=310; s.Send(new("d"));
        var r=s.Read().Result!;
        Assert.Null(r.Keys["a"].Single().Gap);
        Assert.Equal(220,r.Keys["b"].Single().Gap);
        Assert.Null(r.Keys["c"].Single().Gap);
        Assert.Equal(310,r.Keys["d"].Single().Gap);

        var clean=Start("ab cd");
        time.Ms+=100; clean.Send(new("a"));
        time.Ms+=200; clean.Send(new("b"));
        time.Ms+=150; clean.Send(new(" "));
        time.Ms+=250; clean.Send(new("c"));
        time.Ms+=180; clean.Send(new("d"));
        var cr=clean.Read().Result!;
        Assert.Equal(250,cr.Keys["c"].Single().Gap);
        Assert.Equal(180,cr.Keys["d"].Single().Gap);
    }

    [Fact] public void DefaultBackspaceClearsFlashWithoutSteppingBack()
    {
        var s=Start("cat");
        Type(s,"c");
        Assert.Equal(1,s.Read().Caret);
        Type(s,"x");
        Assert.Equal("x",s.Read().WrongKey);
        Type(s,"\b");
        Assert.Equal(1,s.Read().Caret);
        Assert.Equal("c",s.Read().Typed);
        Assert.Null(s.Read().WrongKey);
        Type(s,"\b");
        Assert.Equal(1,s.Read().Caret);
        Assert.Equal("c",s.Read().Typed);
    }

    [Fact] public void OptInBackspaceGuardsFlashAndPreservesFirstTryStats()
    {
        var s=Start("cat dog",settings:new Settings(AllowBackspace:true));
        Type(s,"c");
        Type(s,"x");
        Type(s,"\b");
        Assert.Equal(1,s.Read().Caret);
        Assert.Null(s.Read().WrongKey);
        Type(s,"\b");
        Assert.Equal(0,s.Read().Caret);
        Assert.Equal("",s.Read().Typed);
        Type(s,"\b");
        Assert.Equal(0,s.Read().Caret);
        Type(s,"cat ");
        Type(s,"\b");
        Assert.Equal(1,s.Read().Index);
        Assert.Equal(0,s.Read().Caret);
        Type(s,"dog");
        var r=s.Read().Result!;
        Assert.Equal(6,r.Total);
        Assert.Equal(5,r.Correct);
        Assert.True(r.Keys["c"].Single().Correct);
        Assert.False(r.Keys["a"].Single().Correct);
        Assert.Equal("x",r.Keys["a"].Single().Mistake);
        Assert.Null(r.Keys["a"].Single().Gap);
    }

    [Fact] public void SkippedRetainsAttemptedAndExcludesSuffix()
    {
        var s=Start("plant");
        Type(s,"pl");
        Type(s,"x");
        s.Send(new("Skip"));
        var r=s.Read().Result!;
        Assert.Equal(2,r.Correct);
        Assert.Equal(5,r.Total);
        Assert.Equal(0,r.SpeedChars);
        Assert.Equal(1,r.Skips);
        Assert.Equal("x",r.Keys["a"].Single().Mistake);
        Assert.False(r.Keys.ContainsKey("n"));
        Assert.False(r.Keys.ContainsKey("t"));
    }

    [Fact] public void DrillBlocksAndSkipRetainsBlockedAttempt()
    {
        var s=Start("fj",mode:"指法",drill:true);
        Type(s,"ggg");
        Assert.Equal(0,s.Read().Caret);
        Assert.Equal(0,s.Read().Accuracy);
        Type(s,"fj");
        var r=s.Read().Result!;
        Assert.Equal(1,r.Correct);
        Assert.Equal(2,r.Total);

        var skipped=Start("fj",mode:"指法",drill:true);
        Type(skipped,"g");
        skipped.Send(new("Skip"));
        Assert.Equal("g",skipped.Read().Result!.Keys["f"].Single().Mistake);
        Assert.False(skipped.Read().Result!.Keys.ContainsKey("j"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PausesDeductExcessIdleAndBlur(bool refresh)
    {
        var s=Start("cat");
        Type(s,"c");
        for(int i=0;i<119;i++){ time.Ms+=100; if(refresh) s.Read(); }
        Type(s,"a");
        s.Send(new("Blur"));
        time.Ms+=50000;
        s.Send(new("Resume"));
        Type(s,"t");
        var r=s.Read().Result!;
        Assert.Equal(5100,r.ActiveMs);
        Assert.Null(r.Keys["a"].Single().Gap);
        Assert.Null(r.Keys["t"].Single().Gap);
    }

    [Fact] public void EmptyEditsAndIgnoredKeysDoNotStartClock()
    {
        var s=Start("fj",mode:"指法",drill:true);
        s.Send(new("Left"));
        s.Send(new("\b"));
        s.Send(new("Enter"));
        s.Send(new("Delete"));
        time.Ms+=10000;
        Type(s,"fj");
        Assert.Equal(100,s.Read().Result!.ActiveMs);

        s=Start("cat");
        Type(s,"\b");
        time.Ms+=10000;
        Type(s,"cat");
        Assert.Equal(200,s.Read().Result!.ActiveMs);
    }

    [Fact] public void InitialAccuracyHasZeroSamples()
    {
        var drill=Start("fj jf",mode:"指法",drill:true).Read();
        Assert.Equal(0,drill.AccuracySamples);
        Assert.Equal(0,drill.AccuracyHits);
        Assert.Equal(0,drill.Accuracy);

        var english=Start("cat dog",mode:"英文").Read();
        Assert.Equal(0,english.AccuracySamples);
        Assert.Equal(0,english.AccuracyHits);
        Assert.Equal(0,english.Accuracy);
    }

    [Fact] public void DrillRequiresSpaceBetweenGroups()
    {
        var s=Start("fj jf",mode:"指法",drill:true);
        Type(s," ");
        Assert.Equal(0,s.Read().Caret);
        Assert.Equal(" ",s.Read().WrongKey);
        Type(s,"fj");
        Assert.True(s.Read().ExpectingSpace);
        Assert.Equal(0,s.Read().Index);
        Type(s," ");
        Assert.Equal(1,s.Read().Index);
        Assert.Equal(0,s.Read().Caret);
        Type(s,"jf");
        var r=s.Read().Result!;
        Assert.Equal(4,r.Total);
        Assert.Equal(3,r.Correct);
        Assert.Equal(5,r.SpeedChars);
        Assert.False(r.Keys.ContainsKey(" "));
        Assert.Equal(" ",r.Keys["f"].First().Mistake);
        Assert.Equal(2,r.Keys["f"].Count);
    }
}
