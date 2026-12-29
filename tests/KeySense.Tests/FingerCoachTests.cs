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
        await trainer.Dispatch("Start:6");
        await trainer.Dispatch("Finger:edc");
        var lesson = trainer.Read().Lesson;
        Assert.StartsWith("eee ddd ccc ", lesson.Text);
        Assert.Contains("cdc", lesson.Text);
        Assert.Contains("ded", lesson.Text);
        Assert.Contains(lesson.Text.Split(' '), w => w.Any(c => !"edc".Contains(c)));
        foreach (char key in lesson.Text) await trainer.Dispatch(key.ToString());
        Assert.Equal("finger:edc", trainer.Read().Result!.MaterialId);
        await trainer.Dispatch("Enter");
        Assert.Equal("渐进", trainer.Read().Lesson.Mode);
        Assert.Throws<ArgumentException>(() => FingerCoach.Practice("ef", new Random()));
    }
}
