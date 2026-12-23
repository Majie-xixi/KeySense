using KeySense.Core;

namespace KeySense.Engine;

public sealed class Trainer : ITrainer
{
    readonly IStore store;
    readonly TimeProvider clock;
    readonly Random random;
    readonly List<Round> history;
    Session session;
    int stage;
    Lesson[] course=[];
    int cursor;
    public IReadOnlyList<Round> History=>history;
    public string DirectoryPath=>store.Root;
    public string NextKeys=>Coach.Next(stage);
    public string Progress {get;private set;}="";
    public string Notice {get;private set;}="";
    public bool Saving {get;private set;}
    public bool Unsaved {get;private set;}
    bool started;

    public Trainer(IStore store, TimeProvider clock,Random? random=null)
    {
        this.store=store;
        this.clock=clock;
        this.random=random??new Random();
        stage=Math.Clamp(store.Stage,0,Coach.Last);
        history=store.History();
        Notice=store.Warning??"";
        session=New(history.FirstOrDefault()?.Mode=="英文"?"英文":"指法");
    }
    Session New(string mode)=>new(Coach.Make(mode,stage,history,random,clock.GetLocalNow()),clock,store.Settings);
    public Snapshot Read()=>session.Read();

    public async Task Dispatch(string action)
    {
        if(Saving) return;
        var state=Read();
        if(Unsaved)
        {
            if(action=="Retry") await Save(state.Result!);
            return;
        }
        if(action=="Export")
        {
            Saving=true;
            try { await Task.Run(store.Export); Notice="已导出最近 7 天报告和弱点摘要"; }
            finally { Saving=false; }
            return;
        }
        if(action=="Unlock")
        {
            if(stage<Coach.Last)
            {
                store.Stage=stage+1;
                stage++;
                Progress="";
                Notice="已解锁，新键将在下轮指法练习中加入";
            }
            return;
        }
        if(action=="End" && !started) return;
        if(action is "指法" or "英文" or "专项" or "Next" or "Restart")
        {
            Lesson[]? loaded=null;
            if(action=="专项") loaded=store.Import(Coach.Letters(stage));
            if(started && state.Result==null)
            {
                session.Send(new("End"));
                await Save(Read().Result!);
                if(Unsaved) return;
            }
            if(loaded!=null){ course=loaded; cursor=0; }
            Progress="";
            var mode=action is "Next" or "Restart"?state.Lesson.Mode:action;
            if(mode=="专项" && action=="Next" && ++cursor>=course.Length)
            {
                mode="指法"; Notice=store.Warning??"专项课程完成";
            }
            session=action=="Restart"?new(state.Lesson with {Review=false},clock,store.Settings):
                mode=="专项"?new(course[cursor],clock,store.Settings):New(mode);
            started=false;
            return;
        }
        if(state.Result!=null)
        {
            if(action=="Enter") await Dispatch("Next");
            return;
        }
        if(action=="Toggle") action=state.Paused?"Resume":"Pause";
        if(action.Length==1 || action=="Skip") { started=true; Notice=""; }
        session.Send(new(action));
        if(Read().Result is {} result) await Save(result);
    }

    async Task Save(Round result)
    {
        Saving=true;
        try
        {
            bool eligible=result is {Interrupted:false,Mode:"指法"} && result.Stage==stage && stage<Coach.Last;
            var reasons=eligible?Coach.UnlockReasons([result,..history],stage,store.Settings):[];
            bool unlock=eligible && reasons.Count==0;
            int next=unlock?stage+1:stage;
            await Task.Run(()=>store.Save(result,next));
            history.Insert(0,result);
            stage=next;
            Progress=reasons.Count>0?"解锁条件 · "+string.Join("，",reasons):"";
            Notice=store.Warning??(unlock?"已解锁下一组按键":"");
            Unsaved=false;
        }
        catch(Exception)
        {
            Unsaved=true; Notice="本轮未保存，请确认磁盘可写后重试";
        }
        finally { Saving=false; }
    }
}
