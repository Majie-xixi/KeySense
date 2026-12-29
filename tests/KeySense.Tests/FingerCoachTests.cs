using KeySense.Core;
using KeySense.Engine;
using KeySense.Infrastructure;
using Xunit;

public class FingerCoachTests
{
    static Round Sample(string wrong = "dd", char target = 'e', int attempts = 20)
    {
        var session = new Session(new Lesson("英文", new string(target, attempts)), new Clock());
        for (int i = 0; i < attempts; i++)
        {
            if (i < wrong.Length) session.Send(new(wrong[i].ToString()));
            session.Send(new(target.ToString()));
        }
        return session.Read().Result!;
    }

    static FingerAdvice? Advice(params Round[] rows) => FingerCoach.Recommend(rows, DateTime.Today);

    [Fact]
    public void RequiresRecurringSameFingerErrorsAndEnoughExposure()
    {
        Assert.Null(Advice(Sample("dddddd"), Sample(""), Sample("")));
        Assert.Null(Advice(Sample("ff"), Sample("ff"), Sample("ff")));
        Assert.Null(Advice(Sample(), Sample(), Sample() with { Interrupted = true }));
        Assert.Null(Advice(Sample(), Sample(), Sample() with { Mode = "专项" }));
        Assert.Null(Advice(Sample(), Sample(), Sample() with { InputModel = InteractionModels.WordEdit }));
        Assert.Null(Advice(Sample(), Sample(), Sample(attempts: 9)));
        Assert.Null(Advice(Sample(), Sample("d"), Sample("d")));
        Assert.Null(Advice(Sample(), Sample(), Sample(attempts: 100)));
        var result = Advice(Sample(), Sample("ee", 'd'), Sample("dc"))!;
        Assert.Equal("ed", result.Keys);
        Assert.Equal(5, result.Errors);
        Assert.Equal(60, result.Attempts);
    }

    [Fact]
    public void ThreeConnectedKeysAndRecentRecovery()
    {
        Round[] rows = [Sample("ec", 'd'), Sample("ec", 'd'), Sample("ec", 'd')];
        Assert.Equal("edc", Advice(rows)!.Keys);
        Assert.Null(FingerCoach.Recommend(rows, DateTime.Today, "eniarltosud"));
        Round[] withLockedThird = [Sample("eec", 'd'), Sample("eec", 'd'), Sample("ec", 'd')];
        Assert.Equal("edc", Advice(withLockedThird)!.Keys);
        Assert.Equal("ed", FingerCoach.Recommend(withLockedThird, DateTime.Today, "eniarltosud")!.Keys);
        Assert.Null(FingerCoach.Recommend(withLockedThird, DateTime.Today, "eniarl"));
        Assert.Null(Advice([Sample(""), Sample(""), Sample(""), .. rows]));
        Assert.Null(FingerCoach.Recommend(Enumerable.Range(0,10).Select(_ => Sample("")).Concat(rows), DateTime.Today));
    }

    [Fact]
    public void SchedulesReviewsAndRetiresRecoveredKeys()
    {
        Round[] rows = [Sample(), Sample(), Sample()];
        var drill = Sample("") with { Mode = "专项", MaterialId = "finger:ed" };
        Assert.Equal(DateTime.Today.AddDays(1), Advice(drill, rows[0], rows[1], rows[2])!.ReviewOn);
        Assert.Equal(DateTime.Today.AddDays(3), Advice([drill, drill with { Id = Guid.NewGuid() }, .. rows])!.ReviewOn);
        Assert.Null(Advice([Sample("", attempts: 50), drill, .. rows]));
    }

    [Fact]
    public async Task DrillBalancesKeysAndReturnsToCourse()
    {
        var store = new Store(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));
        var trainer = new Trainer(store, new Clock(), new Random(7));
        await trainer.Dispatch("Start:13");
        await trainer.Dispatch("Finger:edc");
        var lesson = trainer.Read().Lesson;
        Assert.StartsWith("eee ddd ccc ", lesson.Text);
        Assert.Contains("cdc", lesson.Text);
        Assert.Contains("ded", lesson.Text);
        Assert.Contains(lesson.Text.Split(' '), w => w.Any(c => !"edc".Contains(c)));
        Assert.All(lesson.Text, c => Assert.Contains(c, "eniarltosudyc "));
        foreach (char key in lesson.Text) await trainer.Dispatch(key.ToString());
        Assert.Equal("finger:edc", trainer.Read().Result!.MaterialId);
        await trainer.Dispatch("Enter");
        Assert.Equal("渐进", trainer.Read().Lesson.Mode);
        Assert.Throws<ArgumentException>(() => FingerCoach.Practice("ef", new Random()));
    }

    [Fact]
    public async Task LockedTargetsCannotReplaceAnActiveLessonOrNestedDrill()
    {
        var trainer = new Trainer(new Store(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())),
            new Clock(), new Random(9));
        await trainer.Dispatch("Start:7");
        var initial = trainer.Read().Lesson;
        await trainer.Dispatch(initial.Text[0].ToString());
        await trainer.Dispatch("Finger:edc");
        await trainer.Dispatch("Practice:rz");
        Assert.Same(initial, trainer.Read().Lesson);
        Assert.Empty(trainer.History);
        await trainer.Dispatch("Finger:rt");
        var drill = trainer.Read().Lesson;
        Assert.Equal("finger:rt", drill.MaterialId);
        Assert.All(drill.Text, c => Assert.Contains(c, "eniarlt "));
        Assert.Contains(drill.Text.Split(' '), w => w.Contains('r') && w.Contains('t') && w.Any(c => !"rt".Contains(c)));
        await trainer.Dispatch("Restart");
        await trainer.Dispatch("Practice:z");
        Assert.Equal(drill.Text, trainer.Read().Lesson.Text);
        await trainer.Dispatch("Practice:rr");
        Assert.All(trainer.Read().Lesson.Text, c => Assert.Contains(c, "eniarlt "));
        await trainer.Dispatch("连续");
        await trainer.Dispatch("Finger:edc");
        Assert.Equal("finger:edc", trainer.Read().Lesson.MaterialId);
    }

    [Fact]
    public async Task WeakDrillsUseOnlyCurrentLevelEvenWithoutDictionaryMatches()
    {
        var trainer = new Trainer(new Store(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())),
            new Clock(), new Random(7));
        foreach (string target in new[] { "e", "ne", "ii" })
        {
            await trainer.Dispatch("渐进");
            await trainer.Dispatch("Start:6");
            await trainer.Dispatch("Practice:" + target);
            var lesson = trainer.Read().Lesson;
            Assert.Equal("专项", lesson.Mode);
            Assert.All(lesson.Text, c => Assert.Contains(c, "eniarl "));
            var words = lesson.Text.Split(' ');
            Assert.All(words, word => Assert.Contains(target, word));
            Assert.All(words.Take(4), word => Assert.True(word.All(target.Contains)));
            Assert.Contains(words.Skip(4), word => word.Any(c => !target.Contains(c)));
        }
    }
}
