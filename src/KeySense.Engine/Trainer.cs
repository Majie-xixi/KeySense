using static KeySense.Core.I18n;
using KeySense.Core;

namespace KeySense.Engine;

public sealed class Trainer : ITrainer
{
    readonly IStore store;
    readonly TimeProvider clock;
    readonly Random random;
    readonly List<Round> history;
    Session session=null!;
    Continuous? stream;
    readonly Queue<Round> pending=[];
    Task writing=Task.CompletedTask;
    int stage;
    Lesson[] course=[];
    int cursor;
    string? returnMode;
    string? drillKeys;
    public string? DrillKeys => sandbox != null ? sandbox.DrillKeys :
        stream?.Course is { } active ? ProgressiveCourse.Order[..active.Level] : drillKeys;
    public IReadOnlyList<Round> History=>history;
    public string DirectoryPath=>store.Root;
    Trainer? sandbox;
    CourseState? level;
    bool endless;
    public bool IsTest=>sandbox!=null;
    public bool NeedsStart=>sandbox?.NeedsStart??(stream?.Course!=null && level==null);
    public string NextKeys=>sandbox?.NextKeys??Coach.Next(stage);
    List<LocalizedMessage> progress = [];
    LocalizedMessage? notice;
    public string Progress => sandbox?.Progress ?? (progress.Count == 0 ? "" :
        T("course.requirements", string.Join(T("list.conditions"), progress)));
    public string Notice => sandbox?.Notice ?? notice?.ToString() ?? "";
    public bool Saving {get=>sandbox?.Saving??field;private set;}
    public bool Unsaved {get=>sandbox?.Unsaved??field;private set;}
    bool started;

    public Trainer(IStore store, TimeProvider clock,Random? random=null)
    {
        this.store=store;
        this.clock=clock;
        this.random=random??new Random();
        stage=Math.Clamp(store.Stage,0,Coach.Last);
        history=store.History();
        notice=store.Warning;
        level=store.Course;
        endless=store.Endless;
        stream=NewStream(true);
    }
    Continuous NewStream(bool progressive)=>new(history,store.Settings,clock,random,
        progressive?level??ProgressiveCourse.Initial(6):null,endless);
    Session New(string mode)=>new(Coach.Make(mode,stage,history,random,clock.GetLocalNow()),clock,store.Settings);
    public Snapshot Read()
    {
        if(sandbox==null) return stream?.Read()??session.Read();
        var s=sandbox.Read();
        return s.Live==null?s:s with {Live=s.Live with {TodayMs=0,SettledTodayMs=0,TodayLessons=0,Days=0}};
    }

    // Continuous has already installed the next lesson. Keep Saving false while
    // this writer runs so the next input can be dispatched before I/O completes.
    void Enqueue(Round row)
    {
        if(row.NextCourse!=null) level=row.NextCourse;
        history.Insert(0,row);
        pending.Enqueue(row);
        if(writing.IsCompleted) writing=Flush();
    }

    async Task Flush()
    {
        while(pending.TryPeek(out var row))
        {
            try { await Task.Run(()=>store.Save(row)); }
            catch(Exception)
            {
                Unsaved=true;
                notice=new LocalizedMessage("save.io");
                return;
            }
            pending.Dequeue();
            Unsaved=false;
            if(store.Warning!=null) notice=store.Warning;
        }
    }

    async Task FinishStream()
    {
        Saving=true;
        try
        {
            if(stream!.Send("End") is {} row) Enqueue(row);
            await writing;
        }
        finally {Saving=false;}
    }

    public async Task Dispatch(string action)
    {
        if(Saving) return;
        if(action=="Test" && !Unsaved)
        {
            if(sandbox!=null){sandbox=null;return;}
            await Dispatch("Pause");
            await writing;
            if(!Unsaved) sandbox=new Trainer(new PracticeStore(store),clock);
            return;
        }
        if(sandbox!=null)
        {
            if(action!="Export") await sandbox.Dispatch(action);
            return;
        }
        var state=Read();
        if(Unsaved)
        {
            if(action=="Retry")
            {
                if(stream==null) await Save(state.Result!);
                else
                {
                    Saving=true;
                    try { await (writing=Flush()); if(!Unsaved) notice=store.Warning??new LocalizedMessage("save.saved"); }
                    finally { Saving=false; }
                }
            }
            return;
        }
        if(action=="Export")
        {
            await ExportReport(7);
            notice=new LocalizedMessage("report.exported");
            return;
        }
        Lesson? practice=null;
        bool finger=action.StartsWith("Finger:",StringComparison.Ordinal);
        if(finger || action.StartsWith("Practice:",StringComparison.Ordinal))
        {
            string target=action[(finger?7:9)..];
            var allowed=DrillKeys;
            // Check before ending the current session, including an in-progress drill.
            if(allowed!=null && !target.All(allowed.Contains))
            {
                notice=new LocalizedMessage("drill.locked");
                return;
            }
            practice=finger ? FingerCoach.Practice(target,random,allowed) :
                TypingAnalysis.Practice(target,random,allowed);
            action="专项";
        }
        if(stream!=null)
        {
            if(action=="Endless")
            {
                await FinishStream();
                if(Unsaved) return;
                endless=!endless;
                store.Endless=endless;
                stream=NewStream(stream.Course!=null);
                notice=endless?new LocalizedMessage("endless.enabled"):new LocalizedMessage("endless.disabled", store.Settings.LessonWords);
                return;
            }
            if(stream.Course!=null && (action is "Advance" or "Back" || action.StartsWith("Start:")))
            {
                int count=stream.Course.Level;
                if(action=="Advance") count++;
                else if(action=="Back") count--;
                else if(!int.TryParse(action[6..],out count)) return;
                if(count is <6 or >26) return;
                await FinishStream();
                if(Unsaved) return;
                var chosen=ProgressiveCourse.Initial(count);
                store.Course=chosen;
                level=chosen;
                stream=NewStream(true);
                notice=action=="Back"?new LocalizedMessage("course.backDone"):new LocalizedMessage("course.level", char.ToUpperInvariant(chosen.Focus[0]));
                return;
            }
            if(NeedsStart && action is not ("连续" or "指法" or "英文" or "专项" or "渐进")) return;
            if(action=="End")
            {
                await FinishStream();
                if(!Unsaved && store.Warning==null) notice=null;
                return;
            }
            if(action=="Enter" && state.Result!=null) action="Next";
            if(action is not ("渐进" or "连续" or "英文" or "指法" or "专项" or "Next" or "Restart"))
            {
                if(action=="Toggle") action=state.Paused?"Resume":"Pause";
                if(action.Length==1 && store.Warning==null) notice=null;
                if(stream.Send(action) is {} row)
                {
                    Enqueue(row);
                    await writing;
                }
                return;
            }
        }
        if(action=="Unlock")
        {
            if(stage<Coach.Last)
            {
                store.Stage=stage+1;
                stage++;
                progress = [];
                notice=new LocalizedMessage("course.groupAdded");
            }
            return;
        }
        if(action=="End" && !started) return;
        if(action is "渐进" or "连续" or "指法" or "英文" or "专项" or "Next" or "Restart")
        {
            Lesson[]? loaded=null;
            var sourceKeys=practice!=null ? DrillKeys : null;
            if(action=="专项" && practice==null) loaded=store.Import(Coach.Letters(stage));
            if(stream!=null)
            {
                await FinishStream();
                if(Unsaved) return;
                stream=null;
            }
            else if(started && state.Result==null)
            {
                session.Send(new("End"));
                await Save(Read().Result!);
                if(Unsaved) return;
            }
            if(loaded!=null){ course=loaded; cursor=0; }
            progress = [];
            if(practice!=null)
            {
                returnMode??=state.Lesson.Mode;
                drillKeys=sourceKeys;
                session=new(practice,clock,store.Settings);
                started=false;
                notice=store.Warning;
                return;
            }
            var mode=action is "Next" or "Restart"?state.Lesson.Mode:action;
            if(returnMode!=null && action=="Next") mode=returnMode;
            if(action!="Restart") { returnMode=null; drillKeys=null; }
            if(mode=="专项" && action=="Next" && ++cursor>=course.Length)
            {
                mode="指法";
                notice=store.Warning??new LocalizedMessage("import.done");
            }
            if(mode is "连续" or "渐进")
            {
                started=false;
                stream=NewStream(mode=="渐进");
                notice=store.Warning;
                return;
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
        if(action.Length==1 || action=="Skip") { started=true; notice=null; }
        session.Send(new(action));
        if(Read().Result is {} result) await Save(result);
    }

    public async Task<string> ExportReport(int days=7)
    {
        if(sandbox!=null) return T("report.test");
        Saving=true;
        try
        {
            await writing;
            if(Unsaved) throw new InvalidOperationException(T("report.unsaved"));
            string md=await Task.Run(()=>store.ExportReport(days));
            return md;
        }
        finally { Saving=false; }
    }

    async Task Save(Round result)
    {
        Saving=true;
        try
        {
            bool eligible=result is {Interrupted:false,Mode:"指法"} && result.Stage==stage && stage<Coach.Last;
            var reasons=eligible?Coach.UnlockMessages([result,..history],stage,store.Settings):[];
            bool unlock=eligible && reasons.Count==0;
            int next=unlock?stage+1:stage;
            await Task.Run(()=>store.Save(result,next));
            history.Insert(0,result);
            stage=next;
            progress = reasons;
            notice=store.Warning??(unlock?new LocalizedMessage("course.newGroup"):null);
            Unsaved=false;
        }
        catch(Exception)
        {
            Unsaved=true; notice=new LocalizedMessage("save.roundFailed");
        }
        finally { Saving=false; }
    }
}
