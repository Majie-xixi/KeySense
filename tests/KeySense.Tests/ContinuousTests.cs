using Xunit;
using KeySense.Core;
using KeySense.Engine;
using KeySense.Infrastructure;

public class ContinuousTests
{
    readonly string root=Path.Combine(Path.GetTempPath(),"ks-"+Guid.NewGuid());
    readonly Clock clock=new();
    Trainer Start(bool endless = true)
    {
        var t=new Trainer(new Store(root),clock,new Random(42));
        if(endless) t.Dispatch("Endless").GetAwaiter().GetResult();
        t.Dispatch("连续").GetAwaiter().GetResult();
        return t;
    }

    [Theory]
    [InlineData(5,1)]
    [InlineData(6,0)]
    [InlineData(25,0)]
    public async Task GoalCountsOnlyEightyPercentCompleted(int skipped,int expected)
    {
        var t=Start(false);
        for(int i=0;i<skipped;i++) await t.Dispatch("Skip");
        foreach(char c in string.Join(" ",t.Read().Lesson.Text.Split(' ').Skip(skipped)))
            await t.Dispatch(c.ToString());
        Assert.Equal(expected,t.Read().Live!.LastSummary!.TodayLessons);
        Assert.Equal(expected,Start(false).Read().Live!.TodayLessons);
        Assert.Single(t.History);
    }

    [Theory]
    [InlineData(false, "correct")]
    [InlineData(false, "wrong")]
    [InlineData(false, "Skip")]
    [InlineData(true, "correct")]
    [InlineData(true, "wrong")]
    [InlineData(true, "Skip")]
    public async Task KeyboardReviewLastsUntilFirstInput(bool endless,string action)
    {
        var t=Start(endless);
        Assert.Null(t.Read().Live!.KeyboardReview);
        foreach(char c in t.Read().Lesson.Text+(endless?" ":""))
        {
            clock.Ms+=180;
            await t.Dispatch(c.ToString());
        }
        var row=Assert.Single(t.History);
        Assert.Same(row,t.Read().Live!.KeyboardReview);
        Assert.NotEmpty(row.Timings!);
        await t.Dispatch("Pause");
        await t.Dispatch("#");
        clock.Ms+=30000;
        await t.Dispatch("Resume");
        Assert.Same(row,t.Read().Live!.KeyboardReview);
        var restarted=Start(false).Read().Live!; // Reuse the saved mode without toggling it.
        Assert.Equal(endless,restarted.Endless);
        Assert.NotNull(restarted.LastSummary);
        Assert.Null(restarted.KeyboardReview);

        var key=t.Read().Word[..1];
        await t.Dispatch(action switch {"correct"=>key,"wrong"=>"#",_=>action});
        var next=t.Read();
        Assert.Null(next.Live!.KeyboardReview);
        Assert.Same(row.Settlement,next.Live.LastSummary);
        if(action=="correct") Assert.Equal(key,next.Typed);
        if(action=="wrong") { Assert.Equal("#",next.WrongKey); Assert.Equal(0,next.Caret); }
        if(action=="Skip") Assert.Equal(1,next.Index);
    }

    [Fact] public async Task KeyboardReviewIsLocalToTheCompletedLesson()
    {
        var t=Start(false);
        foreach(char c in t.Read().Lesson.Text) await t.Dispatch(c.ToString());
        var original=t.Read().Live!.KeyboardReview;
        await t.Dispatch("Test");
        await t.Dispatch("Start:6");
        Assert.Null(t.Read().Live!.KeyboardReview);
        foreach(char c in t.Read().Lesson.Text) await t.Dispatch(c.ToString());
        var trial=Assert.IsType<Round>(t.Read().Live!.KeyboardReview);
        Assert.NotEqual(original!.Id,trial.Id);
        Assert.Same(original,Assert.Single(t.History));
        await t.Dispatch("Test");
        Assert.Same(original,t.Read().Live!.KeyboardReview);
        await t.Dispatch("Resume");
        int count=t.Read().Live!.LessonWords;
        for(int i=0;i<count;i++) await t.Dispatch("Skip");
        Assert.Null(t.Read().Live!.KeyboardReview);
    }

    [Fact] public async Task EndlessChunksNeverBecomeLessons()
    {
        var t=Start();
        foreach(char c in t.Read().Lesson.Text+" ") await t.Dispatch(c.ToString());
        await t.Dispatch(t.Read().Word[0].ToString());
        await t.Dispatch("Endless");
        Assert.Equal(2,t.History.Count);
        Assert.Equal(0,t.Read().Live!.TodayLessons);
        Assert.Equal(0,Start(false).Read().Live!.TodayLessons);
    }

    [Fact] public async Task Seamless()
    {
        var t=Start();
        var first=t.Read().Lesson;
        Assert.Equal("连续",first.Mode);
        Assert.Equal("i",first.Focus);
        Assert.Contains("i",first.Text);
        foreach(char c in first.Text) {clock.Ms+=200;await t.Dispatch(c.ToString());}
        var before=t.Read();
        var saving=t.Dispatch(" ");
        Assert.Null(t.Read().Result);
        Assert.NotEqual(first.Text,t.Read().Lesson.Text);
        string key=t.Read().Word[0].ToString();
        clock.Ms+=200;
        await t.Dispatch(key);
        Assert.Equal(key,t.Read().Typed);
        Assert.True(t.Read().Live!.Score>before.Live!.Score);
        Assert.True(t.Read().Live!.Streak>before.Live.Streak);
        Assert.True(t.Read().ActiveMs>before.ActiveMs);
        Assert.True(t.Read().Wpm>0);
        await saving;
        await t.Dispatch("End");
        var done=t.Read();
        Assert.NotNull(done.Result);
        Assert.Equal(2,new Store(root).History().Count);
        Assert.Equal(done.Live!.Score,new Store(root).History().Sum(x=>x.Score));
        Assert.Equal(done.Live.TodayMs,Start().Read().Live!.TodayMs);
    }
    [Fact] public async Task NoFarming()
    {
        var t=Start();
        string k=t.Read().Word[0].ToString();
        await t.Dispatch(k);
        var points=t.Read().Live!.Score;
        Assert.True(points>0);
        await t.Dispatch("\b");
        await t.Dispatch(k);
        Assert.Equal(points,t.Read().Live!.Score);
        await t.Dispatch("#");
        Assert.Equal(0,t.Read().Live!.Streak);
        await t.Dispatch("Pause");
        clock.Ms+=50000;
        await t.Dispatch("Resume");
        Assert.Equal(0,t.Read().ActiveMs);
        await t.Dispatch("End");
        Assert.NotNull(t.Read().Result);

        var optRoot=Path.Combine(Path.GetTempPath(),"ks-"+Guid.NewGuid());
        Directory.CreateDirectory(Path.Combine(optRoot,"Config"));
        File.WriteAllText(Path.Combine(optRoot,"Config","algorithm.json"),"""{"allowBackspace":true}""");
        var opt=new Trainer(new Store(optRoot),clock,new Random(42));
        await opt.Dispatch("连续");
        string firstKey=opt.Read().Word[0].ToString();
        await opt.Dispatch(firstKey);
        int earned=opt.Read().Live!.Score;
        int streak=opt.Read().Live!.Streak;
        await opt.Dispatch("\b");
        await opt.Dispatch(firstKey);
        Assert.Equal(earned,opt.Read().Live!.Score);
        Assert.Equal(streak,opt.Read().Live!.Streak);
        Assert.Equal(1,opt.Read().Live!.AccuracySamples);
    }
    [Fact] public async Task StopAtBoundary()
    {
        var t=Start();
        foreach(char c in t.Read().Lesson.Text+" ") await t.Dispatch(c.ToString());
        await t.Dispatch("End");
        Assert.NotNull(t.Read().Result);
        Assert.Single(t.History);
        await t.Dispatch("Next");
        Assert.Null(t.Read().Result);
        Assert.Equal(0,t.Read().Live!.Score);
    }

    [Fact] public async Task BlockedDiskDoesNotEatKeys()
    {
        var store=new TestStore();
        var t=new Trainer(store,clock,new Random(13));
        await t.Dispatch("Endless");
        await t.Dispatch("连续");
        var first=t.Read().Lesson;
        foreach(char c in first.Text) await t.Dispatch(c.ToString());
        var write=t.Dispatch(" ");
        try
        {
            Assert.False(write.IsCompleted);
            Assert.False(t.Saving);
            Assert.Same(Assert.Single(t.History),t.Read().Live!.KeyboardReview);
            string word=t.Read().Word;
            foreach(char c in word) await t.Dispatch(c.ToString());
            Assert.Equal(word,t.Read().Typed);
            Assert.Null(t.Read().Live!.KeyboardReview);
        }
        finally {store.Gate.Set();}
        await write;
        Assert.Null(t.Read().Live!.KeyboardReview);
        await t.Dispatch("End");
        Assert.Equal(2,store.Rows.Count);
    }

    [Fact] public async Task RetryAndNoDuplicates()
    {
        var store=new TestStore{Fail=true};
        store.Gate.Set();
        var t=new Trainer(store,clock);
        await t.Dispatch("Endless");
        await t.Dispatch("连续");
        foreach(char c in t.Read().Lesson.Text+" ") await t.Dispatch(c.ToString());
        Assert.True(t.Unsaved);
        var review=Assert.IsType<Round>(t.Read().Live!.KeyboardReview);
        store.Fail=false;
        await t.Dispatch("Retry");
        Assert.Same(review,t.Read().Live!.KeyboardReview);
        await t.Dispatch("End");
        Assert.Null(t.Read().Live!.KeyboardReview);
        Assert.Single(store.Rows);
        Assert.False(t.Unsaved);
    }

    [Fact] public async Task RollingStatsAndTargets()
    {
        var t=Start();
        await t.Dispatch("#");
        Assert.Equal(0,t.Read().Accuracy);
        await t.Dispatch("Skip");
        foreach(char c in string.Join(" ",t.Read().Lesson.Text.Split(' ').Skip(1))+" ")
        {
            clock.Ms+=1000;
            await t.Dispatch(c.ToString());
        }
        var next=t.Read();
        Assert.Equal("a",next.Lesson.Focus);
        // The initial mistake outlives the 30-second speed window.
        int samples=next.Live!.AccuracySamples;
        Assert.True(samples>30);
        Assert.Equal(samples-1,next.Live.AccuracyHits);
        Assert.Equal(1-1d/samples,next.Accuracy,6);
        Assert.Equal(12,next.Wpm);
        Assert.True(next.Live!.Heat['i'-'a']>0);
        Assert.Equal(next.ActiveMs,next.Live.TodayMs);
        Assert.True(next.Live.Streak>25);
    }
    [Fact] public async Task WrongKeysNeverDeductScoreOrMisalign()
    {
        var t=Start();
        var word=t.Read().Word;
        foreach(char c in word) await t.Dispatch(c.ToString());
        int earned=t.Read().Live!.Score;
        Assert.True(earned>0);
        Assert.True(t.Read().ExpectingSpace);
        foreach(var action in new[]{"x","z","Enter","\b"})
        {
            await t.Dispatch(action);
            Assert.Equal(earned,t.Read().Live!.Score);
            Assert.Equal(0,t.Read().Index);
        }
        Assert.Equal(0,t.Read().Live!.Streak);
        await t.Dispatch(" ");
        Assert.Equal(1,t.Read().Index);
        Assert.Equal(earned,t.Read().Live!.Score);
    }
    [Fact] public async Task OnlyNewSamplesAgeOutErrors()
    {
        var t=Start();
        await t.Dispatch("#");
        await t.Dispatch("Skip");
        int n=0;
        while(n<100)
        {
            var s=t.Read();
            if(s.Caret==s.Word.Length){await t.Dispatch(" ");continue;}
            clock.Ms+=2000;
            await t.Dispatch(s.Word[s.Caret].ToString());
            n++;
            Assert.Equal(Math.Min(n+1,100),t.Read().Live!.AccuracySamples);
            Assert.Equal(n==100?1:n/(double)(n+1),t.Read().Accuracy,6);
        }
    }

    [Fact] public async Task SegmentedLessonProgressAndAutoSettlement()
    {
        var t=Start(endless:false);
        Assert.False(t.Read().Live!.Endless);
        Assert.Equal(25,t.Read().Live!.LessonWords);
        Assert.Equal(25,t.Read().Lesson.Text.Split(' ').Length);
        string text1=t.Read().Lesson.Text;
        foreach(char c in text1)
        {
            clock.Ms+=200;
            await t.Dispatch(c.ToString());
        }
        var done1=t.Read();
        Assert.Null(done1.Result);
        Assert.NotEqual(text1,done1.Lesson.Text);
        Assert.Equal(0,done1.Index);
        Assert.False(done1.Live!.Started);
        Assert.Equal(0,done1.Live.Score);
        Assert.Null(done1.Live.LastSummary?.ScoreDelta);
        Assert.Null(done1.Live.LastSummary?.WeakTarget);
        Assert.NotNull(done1.Live!.LastSummary);
        Assert.Equal(1,done1.Live.TodayLessons);
        Assert.Null(done1.Live.LastSummary!.WpmDelta);
        Assert.Null(done1.Live.LastSummary.AccuracyDelta);

        Assert.Equal(done1.Live.LastSummary,Start(false).Read().Live!.LastSummary);
        Assert.Equal(1,t.Read().Live!.TodayLessons);
        string text2=t.Read().Lesson.Text;
        await t.Dispatch(text2[..1]);
        Assert.Equal(text2[..1],t.Read().Typed);
        Assert.Same(done1.Live.LastSummary,t.Read().Live!.LastSummary);
        await t.Dispatch("#");
        foreach(char c in text2[1..])
        {
            clock.Ms+=150;
            await t.Dispatch(c.ToString());
        }
        var done2=t.Read();
        Assert.Null(done2.Result);
        Assert.Equal(t.History[0].Score-t.History[1].Score,done2.Live!.LastSummary!.ScoreDelta);
        Assert.Equal(t.History[0].Wpm-t.History[1].Wpm,done2.Live.LastSummary.WpmDelta);
        Assert.Equal(t.History[0].Accuracy-t.History[1].Accuracy,done2.Live.LastSummary.AccuracyDelta);
        Assert.Equal(2,done2.Live!.TodayLessons);
        Assert.True(done2.Live.LastSummary!.WpmDelta>0);
        Assert.True(done2.Live.LastSummary.AccuracyDelta<0);
    }

    [Fact] public async Task PendingLessonWritesRetryInOrderWithoutLosingNewInput()
    {
        var store=new TestStore{Fail=true};
        var t=new Trainer(store,clock,new Random(23));
        await t.Dispatch("Start:6");
        async Task Finish()
        {
            foreach(char c in t.Read().Lesson.Text) await t.Dispatch(c.ToString());
        }
        var first=Finish();
        var second=Finish();
        var text=t.Read().Lesson.Text;
        try
        {
            Assert.False(first.IsCompleted);
            Assert.False(second.IsCompleted);
            Assert.False(t.Saving);
            Assert.Null(t.Read().Result);
            Assert.Equal(2,t.History.Count);
            await t.Dispatch(text[..1]);
            Assert.Equal(text[..1],t.Read().Typed);
        }
        finally { store.Gate.Set(); }
        await Task.WhenAll(first,second);
        Assert.True(t.Unsaved);
        var summary=t.Read().Live!.LastSummary;
        store.Fail=false;
        await t.Dispatch("Retry");
        Assert.False(t.Unsaved);
        Assert.Equal(t.History.Reverse().Select(r=>r.Id),store.Rows.Select(r=>r.Id));
        Assert.Equal(2,t.Read().Live!.TodayLessons);
        Assert.Same(summary,t.Read().Live!.LastSummary);
        Assert.Equal(text[..1],t.Read().Typed);
        foreach(char c in text[1..]) await t.Dispatch(c.ToString());
        await t.Dispatch("End");
        Assert.Equal(3,store.Rows.Count);
        Assert.Equal(3,store.Rows.Select(r=>r.Id).Distinct().Count());
    }

    [Fact] public async Task WeakKeyOpensPracticeAndReturnsToTheSameMode()
    {
        var t=Start(false);
        string target=t.Read().Lesson.Focus;
        foreach(char c in t.Read().Lesson.Text)
        {
            clock.Ms+=200;
            if(c.ToString()==target) await t.Dispatch("!");
            await t.Dispatch(c.ToString());
        }
        var summary=t.Read().Live!.LastSummary!;
        Assert.Equal(target,summary.WeakTarget);
        await t.Dispatch("Practice:"+summary.WeakTarget);
        Assert.Equal("专项",t.Read().Lesson.Mode);
        Assert.All(t.Read().Lesson.Text.Split(' '),w=>Assert.Contains(target,w));
        foreach(char c in t.Read().Lesson.Text) await t.Dispatch(c.ToString());
        await t.Dispatch("Enter");
        Assert.Equal("连续",t.Read().Lesson.Mode);
        Assert.Equal(summary,t.Read().Live!.LastSummary);
        Assert.Equal(2,t.History.Count);
    }

    [Fact] public async Task SkipRetainsOnlyTheTypedPrefixUntilNextLesson()
    {
        var t=Start(false);
        await t.Dispatch(t.Read().Word[..1]);
        var before=t.Read().Live!;
        await t.Dispatch("Skip");
        Assert.Empty(before.SkippedPrefixes);
        Assert.Equal(1,t.Read().Live!.SkippedPrefixes[0]);
        for(int i=1;i<25;i++) await t.Dispatch("Skip");
        Assert.Empty(t.Read().Live!.SkippedPrefixes);
        Assert.False(t.Read().Live!.LastSummary!.Counted);
    }

    [Fact] public async Task EndBeforeTypingEndsViewWithoutSavingEmptyRound()
    {
        var t=Start(endless:false);
        await t.Dispatch("End");
        var done=t.Read();
        Assert.NotNull(done.Result);
        Assert.True(done.Result!.Interrupted);
        Assert.Equal(0,done.Result.Total);
        Assert.Equal(0,done.AccuracySamples);
        Assert.Equal(0,done.AccuracyHits);
        Assert.Empty(t.History);
        Assert.Empty(new Store(root).History());
    }
    sealed class TestStore : IStore
    {
        public readonly ManualResetEventSlim Gate=new();
        public readonly List<Round> Rows=[];
        public bool Fail;
        public List<Round> History()=>[..Rows];
        public void Save(Round round,int? stage=null)
        {
            if(!Gate.Wait(4000) || Fail) throw new IOException();
            Rows.Add(round);
        }
        public int Stage {get;set;}
        public CourseState? Course {get;set;}
        public bool Endless {get;set;}
        public Settings Settings=>new();
        public string Root=>"";
        public LocalizedMessage? Warning=>null;
        public Lesson[] Import(string allowed)=>[];
        public void Export() {}
        public string ExportReport(int days=7)=>"";
    }
}
