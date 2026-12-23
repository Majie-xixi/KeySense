using KeySense.Core;

namespace KeySense.Engine;

public sealed class Session(Lesson lesson, TimeProvider clock, Settings? settings=null) : ISession
{
    readonly Settings rules=settings??new();
    internal Action<char,Stroke>? Observed {get;init;}
    readonly string[] words=lesson.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
    string Goal=>words[index];
    string typed="", hint="";
    int index,caret,total,right,speedChars,missing,extra,skips,repairs,backspaces,repairTo;
    bool selected,paused,submitted;
    long? last,repairStart,previousStroke;
    internal void ContinueFrom(Session previous)=>last=previous.last;
    long elapsed,excluded,repairMs,abandoned;
    long Now=>clock.GetTimestamp();
    long Gap=>last is long t ? Math.Max(0,(long)clock.GetElapsedTime(t,Now).TotalMilliseconds) : 0;
    long Limit=>rules.IdleSeconds*1000L;
    readonly Dictionary<int,(char kind,string? actual)> errors=[];
    readonly Dictionary<int,int> additions=[];
    // One slot per typed character, including corrections without a usable gap.
    readonly List<long?> intervals=[];
    readonly Dictionary<string,List<Stroke>> keys=[];
    readonly Dictionary<string,int> pairs=[];
    Round? result;

    public Snapshot Read()
    {
        long duration=elapsed+(paused || result!=null ? 0 : Math.Min(Gap,Limit));
        var map=Alignment.Compare(Goal,typed,!submitted);
        var good=new bool[typed.Length];
        foreach(var e in map.Where(e=>e.Kind=='=')) good[e.Actual]=true;
        int target=map.FirstOrDefault(e=>e.Actual==caret)?.Target ??
            map.Count(e=>e.Kind!='+');
        var positions=map.Where(e=>e.Kind!='+').Select(e=>e.Target).Union(errors.Keys);
        int unrecorded=map.Where(e=>e.Kind=='+').GroupBy(e=>e.Target)
            .Sum(g=>Math.Max(0,g.Count()-additions.GetValueOrDefault(g.Key)));
        int attempts=total+positions.Count()+additions.Values.Sum()+unrecorded;
        int ok=right+map.Count(e=>e.Kind=='=' && !errors.ContainsKey(e.Target));
        return new(lesson,index,Goal,typed,caret,selected,paused,
            !paused && result==null && Gap>Limit,hint,target,
            result?.Accuracy ?? (attempts==0 ? 1 : ok/(double)attempts),
            result?.Wpm ?? (duration==0 ? 0 : 12000.0*(speedChars+good.Count(x=>x))/duration),
            duration,good,result);
    }

    void Tick()
    {
        long delta=Gap;
        if(!paused) elapsed+=Math.Min(delta,Limit);
        if(paused || delta>Limit) previousStroke=null;
        excluded+=paused ? delta : Math.Max(0,delta-Limit);
        last=Now;
    }

    public void Send(Input input)
    {
        if(result!=null) return;
        string k=input.Key;
        if(k is "Blur" or "Pause" or "Resume")
        {
            if(last!=null) Tick();
            paused=k!="Resume";
            previousStroke=null;
            return;
        }
        if(paused && k!="End") return;
        if(k=="End")
        {
            Tick();
            if(lesson.Mode is "连续" or "渐进" && (typed.Length>0 || errors.Count>0 || index>0))
            {
                Settle(false,partial:true);
                return;
            }
            Finish(true); return;
        }
        if(k=="Enter" && index!=words.Length-1) return;
        if(k.Length!=1 && k is not ("Skip" or "Enter" or "Delete" or "Left" or "Right")) return;
        if(lesson.Drill && k!="Skip" && (k.Length!=1 || k[0]<' ')) return;
        if(!selected && ((caret==0 && k is "\b" or "Left") ||
            (caret==typed.Length && k is "Delete" or "Right"))) return;
        if(!lesson.Drill && typed.Length==0 && k is " " or "Enter") return;
        Tick();
        hint="";
        if(k=="Skip"){ Settle(true); return; }
        if(lesson.Drill)
        {
            if(k[0]!=Goal[caret])
            {
                errors.TryAdd(caret,('x',k));
                hint="再试一次，按亮起的键";
                previousStroke=null;
                return;
            }
            CaptureGap();
            typed+=k; caret++;
            if(typed==Goal) Settle(false);
            return;
        }
        if(k is " " or "Enter")
        {
            if(typed==Goal){ Settle(false); return; }
            submitted=true;
            var edits=Alignment.Compare(Goal,typed,false);
            Record(edits);
            var first=edits.First(e=>e.Kind!='=');
            selected=first.Kind!='-'; caret=first.Actual;
            hint=first.Kind switch {'-'=>"在光标处补字",'+'=>"按退格删除多余字符",_=>"直接输入正确字符替换"};
            repairStart??=elapsed;
            previousStroke=null;
            return;
        }
        if(k is "Left" or "Right")
        {
            caret=Math.Clamp(caret+(k=="Left"?-1:1),0,typed.Length);
            selected=false; previousStroke=null; return;
        }
        bool delete=k is "\b" or "Delete";
        if(k=="\b") backspaces++;
        if(delete || selected)
        {
            int pos=caret-(k=="\b" && !selected?1:0);
            if(pos<0 || pos>=typed.Length) return;
            var before=Alignment.Compare(Goal,typed,!submitted);
            var removed=before.First(e=>e.Actual==pos && e.Kind!='-');
            // Keep omissions when the user backs through the correctly aligned suffix.
            var fixedByEdit=before.Where(e=>
                (e.Kind=='-' && e.Actual<=pos) ||
                (removed.Kind=='+' && e.Kind=='+' && e.Target==removed.Target) ||
                (e.Kind=='x' && e.Actual==pos)).ToList();
            if(fixedByEdit.Count>0)
            {
                Record(fixedByEdit);
                repairStart??=elapsed;
                repairTo=Math.Max(repairTo,fixedByEdit.Max(e=>e.Target+(e.Kind=='+'?0:1)));
            }
            intervals.RemoveAt(pos);
            typed=typed.Remove(pos,1); caret=pos; selected=false;
            previousStroke=null;
        }
        if(!delete)
        {
            if(typed.Length>=Goal.Length+20) return;
            if(caret<typed.Length && !submitted)
            {
                var omitted=Alignment.Compare(Goal,typed,true).Where(e=>e.Actual==caret && e.Kind=='-').ToList();
                if(omitted.Count>0)
                {
                    Record(omitted); repairStart??=elapsed;
                    repairTo=Math.Max(repairTo,omitted.Last().Target+1);
                }
            }
            CaptureGap();
            typed=typed.Insert(caret++,k);
        }
        if(repairStart is long start && (submitted ? typed==Goal :
            typed.Length>=repairTo && Goal.StartsWith(typed,StringComparison.Ordinal)))
        {
            repairMs+=elapsed-start; repairs++;
            repairStart=null; repairTo=0;
        }
    }

    void CaptureGap()
    {
        intervals.Insert(caret,previousStroke is long time && repairStart==null && caret==typed.Length
            ? elapsed-time : null);
        previousStroke=elapsed;
    }

    void Record(List<Edit> edits)
    {
        foreach(var e in edits.Where(e=>e.Kind is '-' or 'x'))
            errors.TryAdd(e.Target,(e.Kind,e.Kind=='x'?typed[e.Actual].ToString():null));
        foreach(var g in edits.Where(e=>e.Kind=='+').GroupBy(e=>e.Target))
            additions[g.Key]=Math.Max(additions.GetValueOrDefault(g.Key),g.Count());
    }

    void Settle(bool skip,bool partial=false)
    {
        var edits=Alignment.Compare(Goal,typed,(partial || skip) && !submitted);
        if(skip && lesson.Drill && errors.ContainsKey(caret))
            edits.Add(new(caret,caret,'='));
        Record(edits);
        int surplus=additions.Values.Sum();
        extra+=surplus;
        total+=(partial?edits.Where(e=>e.Kind!='+').Select(e=>e.Target).Union(errors.Keys).Count():Goal.Length)+surplus;
        missing+=errors.Values.Count(v=>v.kind=='-');
        foreach(var e in edits.Where(e=>e.Kind!='+'))
        {
            int pos=e.Target;
            bool correct=!errors.TryGetValue(pos,out var fault);
            if(correct) right++;
            string key=Goal[pos].ToString();
            if(!keys.ContainsKey(key)) keys[key]=[];
            long? gap=correct && e.Kind=='=' ? intervals[e.Actual] : null;
            var stroke=new Stroke(correct,gap,fault.actual);
            keys[key].Add(stroke);
            Observed?.Invoke(Goal[pos],stroke);
            if(pos>0 && (!correct || gap>450))
            {
                string pair=Goal.Substring(pos-1,2);
                pairs[pair]=pairs.GetValueOrDefault(pair)+1;
            }
        }
        if(partial)
        {
            speedChars+=edits.Count(e=>e.Kind=='=');
            if(repairStart is long start) abandoned+=elapsed-start;
            Finish(false);
            return;
        }
        if(skip) skips++;
        else speedChars+=Goal.Length+(!lesson.Drill && (index+1<words.Length || lesson.Mode is "连续" or "渐进")?1:0);
        if(repairStart is long t) abandoned+=elapsed-t;
        repairStart=null;
        if(index+1==words.Length){ Finish(false); return; }
        index++; typed=hint=""; caret=repairTo=0; selected=submitted=false;
        errors.Clear(); intervals.Clear(); additions.Clear(); previousStroke=null;
    }

    void Finish(bool interrupted)
    {
        if(interrupted && repairStart is long t) abandoned+=elapsed-t;
        result=new(Guid.NewGuid(),clock.GetLocalNow(),lesson.Mode,lesson.Review,lesson.Stage,
            lesson.Focus,lesson.MaterialId,total,right,speedChars,missing,extra,skips,elapsed,repairMs,
            repairs,backspaces,excluded,abandoned,keys,pairs,rules,interrupted,Version:2,
            WordIds:lesson.Mode=="英文" ? lesson.WordIds : null,
            AppVersion:typeof(Session).Assembly.GetName().Version?.ToString(3));
    }
}
