using Xunit;
using KeySense.Core;
using KeySense.Infrastructure;
using KeySense.Engine;

public class FlowTests
{
    [Fact] public void Reproducible()
    {
        var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        var clock=new Clock();
        var db=new Store(root);
        Assert.Equal(new Trainer(db,clock,new Random(42)).Read().Lesson,new Trainer(db,clock,new Random(42)).Read().Lesson);
    }
    [Fact] public async Task Play()
    {
        var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        var flow=new Trainer(new Store(root),new Clock());
        await flow.Dispatch("指法");
        var lesson=flow.Read().Lesson;
        await flow.Dispatch("Unlock");
        Assert.Equal(lesson,flow.Read().Lesson);
        foreach(char k in lesson.Text.Replace(" ","")) await flow.Dispatch(k.ToString());
        Assert.Single(flow.History);
        Assert.NotNull(flow.Read().Result);
        await flow.Dispatch("Next");
        Assert.Equal(1,flow.Read().Lesson.Stage);
        Assert.Equal(1,new Store(root).Stage);
        await flow.Dispatch("英文");
        Assert.Equal("英文",flow.Read().Lesson.Mode);
    }
}
