using KeySense.Core;
using KeySense.Engine;
using KeySense.Infrastructure;
using Xunit;

public class ProgressiveTests
{
    const string Order="eniarltosudycghpmkbwfvzxqj";
    readonly Clock clock=new();
    readonly string root=Path.Combine(Path.GetTempPath(),"ks-"+Guid.NewGuid());
    Trainer Open()=>new(new Store(root,clock),clock,new Random(55));
    [Fact] public async Task MaterialsAtEveryLevel()
    {
        var t=Open();
        await t.Dispatch("Test");
        for(int n=6;n<=26;n++)
        for(int seed=0;seed<15;seed++)
        {
            await t.Dispatch("Start:"+n);
            var s=t.Read();
            Assert.Equal(Order[n-1].ToString(),s.Lesson.Focus);
            foreach(string text in new[]{s.Lesson.Text})
            {
                var raw=text.Replace(" ","");
                Assert.Equal(25,text.Split(' ').Length);
                Assert.All(raw,c=>Assert.Contains(c,Order[..n]));
                Assert.InRange(raw.Count(c=>c==Order[n-1])/(double)raw.Length,.30,.40);
                var words=text.Split(' ');
                Assert.All(words.Zip(words.Skip(1)),pair=>Assert.NotEqual(pair.First,pair.Second));
                if(n==6)
                {
                    Assert.True(words.Distinct().Count()>=12);
                    Assert.Contains("line",words);
                    Assert.Contains("linen",words);
                    Assert.DoesNotContain("rani",words);
                }
                if(n<=10) Assert.All(text.Split(' '),w=>Assert.InRange(w.Length,3,5));
                Assert.DoesNotContain("quququ",text);
            }
        }
    }
    [Theory]
    [InlineData(5)]
    [InlineData(100)]
    public void ReviewMaterialsKeepFocusDensity(int count)
    {
        var db=new Store(root,clock);
        File.WriteAllText(Path.Combine(root,"Config","algorithm.json"),$"{{\"lessonWords\":{count}}}");
        foreach(char focus in Order)
        {
            int level=Math.Max(6,Order.IndexOf(focus)+1);
            db.Course=new CourseState(level,focus.ToString(),Fresh:false);
            var words=Open().Read().Lesson.Text.Split(' ');
            Assert.Equal(count,words.Length);
            var raw=string.Concat(words);
            Assert.InRange(raw.Count(c=>c==focus)/(double)raw.Length,.30,.40);
        }
    }

    [Fact] public async Task TargetedPracticeSavesWithoutChangingLevel()
    {
        var t=Open();
        await t.Dispatch("Start:6");
        await t.Dispatch("Practice:ne");
        Assert.Equal("专项",t.Read().Lesson.Mode);
        Assert.All(t.Read().Lesson.Text.Split(' '),word=>Assert.Contains("ne",word));
        foreach(char c in t.Read().Lesson.Text)
        {
            clock.Ms+=200;
            await t.Dispatch(c.ToString());
        }
        Assert.True(Open().History.Single().Timings!["ne"].Count>=12);
        await t.Dispatch("Enter");
        Assert.Equal(6,t.Read().Lesson.Stage);
        await t.Dispatch("英文");
        await t.Dispatch("Practice:;.");
        Assert.All(t.Read().Lesson.Text.Split(' '),w=>Assert.Equal(";.",w));
        foreach(char c in t.Read().Lesson.Text) await t.Dispatch(c.ToString());
        await t.Dispatch("Enter");
        Assert.Equal("英文",t.Read().Lesson.Mode);
    }

    [Fact] public async Task UnlockAndRetain()
    {
        var t=Open();
        await t.Dispatch("Start:6");
        for(int i=0;i<5 && t.Read().Lesson.Stage==6;i++)
        {
            await Group(t);
            if(t.Read().Result!=null && t.Read().Live!.Course!.Allowed.Length==6)
                await t.Dispatch("Next");
        }
        var s=t.Read();
        if(s.Result!=null)
        {
            Assert.Equal("解锁",s.Live!.Summary!.Announcement);
            Assert.Equal("t",s.Live.Summary.NextFocus);
            await t.Dispatch("Next");
            s=t.Read();
        }
        Assert.Equal("t",s.Lesson.Focus);
        Assert.True(s.Live!.Course!.Allowed.Length>6);
        Assert.Equal("t",Open().Read().Lesson.Focus);
    }
    [Fact] public async Task MigratesDefaultOnly()
    {
        var db=new Store(root);
        var cfg=Path.Combine(root,"Config","algorithm.json");
        File.WriteAllText(cfg,"""{"threshold":0.95,"samples":30,"idleSeconds":5,"dailyMinutes":20,"valid":true}""");
        Assert.Equal(15,Open().Read().Live!.DailyMinutes);
        File.WriteAllText(cfg,"""{"dailyMinutes":25}""");
        var t=Open();
        Assert.Equal(25,t.Read().Live!.DailyMinutes);
        await t.Dispatch("连续");
        await Group(t);
        var c=Open();
        Assert.True(c.NeedsStart);
        Assert.Single(c.History);
        Assert.True(c.Read().Live!.TodayMs>0);
    }
    async Task Group(Trainer t,bool slow=false)
    {
        var s=t.Read();
        string input=s.Live!.Endless?s.Lesson.Text+" ":s.Lesson.Text;
        foreach(var c in input)
        {
            clock.Ms+=slow && c.ToString()==s.Lesson.Focus?900:200;
            await t.Dispatch(c.ToString());
        }
    }
    [Fact] public async Task FiveMinutes()
    {
        var t=Open();
        Assert.Equal("渐进",t.Read().Lesson.Mode);
        Assert.True(t.NeedsStart);
        await t.Dispatch("Endless");
        await t.Dispatch("Start:6");
        Assert.Equal(15,t.Read().Live!.DailyMinutes);
        while(clock.Ms<300000)
        {
            var s=t.Read();
            Assert.Null(s.Result);
            var allowed=s.Live!.Course!.Allowed;
            Assert.StartsWith(allowed,Order);
            foreach(var c in s.Lesson.Text+s.Live.Upcoming) Assert.Contains(c,allowed+" ");
            string raw=s.Lesson.Text.Replace(" ","");
            Assert.InRange(raw.Count(c=>c.ToString()==s.Lesson.Focus)/(double)raw.Length,.30,.40);
            await Group(t);
            Assert.True(t.Read().Live!.Streak>0);
        }
        Assert.True(t.Read().Live!.Course!.Allowed.Length>6);
        Assert.Equal(t.Read().Live!.Course!.Allowed,Open().Read().Live!.Course!.Allowed);
    }
    [Fact] public async Task ManualProgress()
    {
        var t=Open();
        await t.Dispatch("Start:18");
        Assert.Equal(Order[..18],t.Read().Live!.Course!.Allowed);
        await t.Dispatch("Advance");
        Assert.Equal("b",t.Read().Lesson.Focus);
        var again=Open();
        Assert.False(again.NeedsStart);
        Assert.Equal(19,again.Read().Live!.Course!.Allowed.Length);
        await again.Dispatch("Back");
        Assert.Equal(18,Open().Read().Live!.Course!.Allowed.Length);
        Assert.Equal(0,new Store(root).Stage);
    }
    [Fact] public async Task HeatAndSpeedGate()
    {
        var t=Open();
        await t.Dispatch("Start:6");
        var key=t.Read().Lesson.Focus[0];
        int n=0;
        foreach(char c in t.Read().Lesson.Text)
        {
            clock.Ms+=200;
            await t.Dispatch(c.ToString());
            if(c==key && ++n==10) break;
        }
        Assert.Equal(10,n);
        Assert.InRange(t.Read().Live!.Heat[key-'a'],1,10);
        var s=Open();
        for(int i=0;i<5;i++)
        {
            await Group(s,true);
            if(s.Read().Result!=null) await s.Dispatch("Next");
        }
        Assert.Equal(6,s.Read().Live!.Course!.Allowed.Length);
    }
    [Fact] public async Task Sandbox()
    {
        var t=Open();
        await t.Dispatch("Test");
        await t.Dispatch("Start:10");
        while(clock.Ms<60000) await Group(t);
        await t.Dispatch("Advance");
        await t.Dispatch("End");
        Assert.True(t.IsTest);
        Assert.Equal(0,t.Read().Live!.TodayMs);
        var again=Open();
        Assert.Empty(again.History);
        Assert.True(again.NeedsStart);
        Assert.Equal(0,again.Read().Live!.TodayMs);
        Assert.Empty(Directory.GetFiles(root,"*.jsonl",SearchOption.AllDirectories));
    }
    [Fact] public async Task OldWeakKeyReturnsWithoutRelocking()
    {
        var t=Open();
        await t.Dispatch("Start:7");
        for(int i=0;i<5 && t.Read().Lesson.Focus=="t";i++)
        {
            if(t.Read().Result!=null) await t.Dispatch("Next");
            foreach(char c in t.Read().Lesson.Text)
            {
                if(c=='a')
                {
                    await t.Dispatch("x");
                }
                clock.Ms+=200;
                await t.Dispatch(c.ToString());
            }
            if(t.Read().Result is {} && t.Read().Live!.Summary?.Announcement=="复习")
            {
                await t.Dispatch("Next");
                break;
            }
        }
        var progress=t.Read().Live!.Course!;
        Assert.Equal("eniarlt",progress.Allowed);
        Assert.Equal("a",t.Read().Lesson.Focus);
    }

    [Fact] public async Task TestKeepsRealProgressAndHistory()
    {
        var t=Open();
        await t.Dispatch("Start:12");
        await Group(t);
        var saved=t.Read().Live!;
        await t.Dispatch("Test");
        await t.Dispatch("Back");
        await Group(t);
        await t.Dispatch("连续");
        await Group(t);
        await t.Dispatch("Test");
        var again=Open();
        Assert.Single(again.History);
        Assert.Equal(saved.TodayMs,again.Read().Live!.TodayMs);
        Assert.Equal(saved.Course!.Allowed,again.Read().Live!.Course!.Allowed);
        Assert.Equal(saved.Heat,again.Read().Live!.Heat);
    }

    [Fact] public async Task LegacyWordEditRoundsAreIsolated()
    {
        var db=new Store(root,clock);
        var legacy=new Round(Guid.NewGuid(),clock.GetLocalNow(),"渐进",false,6,"e","legacy",
            60,60,60,0,0,0,12000,0,0,0,0,0,
            new(){["e"]=Enumerable.Repeat(new Stroke(true,200,null),60).ToList()},
            new(),new Settings(),Version:2,InputModel:InteractionModels.WordEdit);
        db.Save(legacy);
        var t=Open();
        await t.Dispatch("Start:6");
        Assert.Equal(0,t.Read().Live!.Heat['e'-'a']);
        Assert.Equal(0,t.Read().Live!.Course!.Samples);
    }

    [Fact] public async Task ThreeConsecutiveLessonsAccumulateMasteryAndUnlock()
    {
        var t=Open();
        await t.Dispatch("Start:6");
        Assert.False(t.Read().Live!.Endless);
        int heatBefore=0;
        for(int lesson=1;lesson<=3;lesson++)
        {
            if(lesson==1) heatBefore=t.Read().Live!.Heat['l'-'a'];
            await Group(t);
            var done=t.Read();
            Assert.NotNull(done.Result);
            Assert.NotNull(done.Live!.Summary);
            Assert.Equal(lesson,done.Live.TodayLessons);
            if(lesson==1)
                Assert.True(done.Live.Summary!.FocusHeatAfter>heatBefore);
            else
                Assert.NotNull(done.Live.Summary!.WpmDelta);
            if(lesson<3) await t.Dispatch("Enter");
        }
        var third=t.Read();
        Assert.Equal(3,third.Live!.TodayLessons);
        Assert.True(third.Live.Course!.Allowed.Length>6);
    }

    [Fact] public async Task ReviewFocusDoesNotJumpAwayBeforeSixtySamples()
    {
        var db=new Store(root,clock);
        db.Course=new CourseState(7,"r",Fresh:false);
        var t=new Trainer(db,clock,new Random(55));
        Assert.Equal("r",t.Read().Lesson.Focus);
        Assert.Equal("r",t.Read().Live!.Course!.Focus);
        await Group(t);
        var done=t.Read();
        Assert.NotNull(done.Result);
        Assert.Equal("r",done.Live!.Course!.Focus);
        Assert.InRange(done.Live.Course.Samples,1,59);
        Assert.Equal("r",done.Live.Summary!.NextFocus);
    }
}
