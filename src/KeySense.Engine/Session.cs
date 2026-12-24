using KeySense.Core;

namespace KeySense.Engine;

internal readonly record struct CharEvent(
    char Expected,
    bool Correct,
    bool FirstAttempt,
    bool FirstVisit,
    bool Completed,
    bool IsSpace,
    long ElapsedMs,
    long? Gap,
    string? Mistake);

public sealed class Session(Lesson lesson, TimeProvider clock, Settings? settings=null) : ISession
{
    readonly Settings rules=settings??new();
    internal Action<CharEvent>? OnChar {get;init;}
    readonly string[] words=lesson.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
    string Goal=>words[index];
    bool NeedsSpace=>index+1<words.Length || lesson.TrailingSpace;
    bool ExpectingSpace=>NeedsSpace && caret==Goal.Length;
    string typed="", hint="";
    string? wrongKey;
    int index,caret,maxReached,total,right,speedChars,skips,backspaces,wrongPulse;
    bool paused,posHadError;
    long? last,previousStroke;
    internal void ContinueFrom(Session previous)=>last=previous.last;
    long elapsed,excluded;
    long Now=>clock.GetTimestamp();
    long Gap=>last is long t ? Math.Max(0,(long)clock.GetElapsedTime(t,Now).TotalMilliseconds) : 0;
    long Limit=>rules.IdleSeconds*1000L;
    readonly HashSet<int> attempted=[];
    readonly Dictionary<int,string> firstMistakes=[];
    readonly Dictionary<int,long?> gaps=[];
    readonly Dictionary<string,List<Stroke>> keys=[];
    readonly Dictionary<string,int> pairs=[];
    readonly Dictionary<string,PairTiming> timings=[];
    Round? result;

    public Snapshot Read()
    {
        long duration=elapsed+(paused || result!=null ? 0 : Math.Min(Gap,Limit));
        int okInWord=0;
        for(int p=0;p<maxReached;p++)
            if(!firstMistakes.ContainsKey(p)) okInWord++;
        int attempts=total+attempted.Count;
        int ok=right+okInWord;
        return new(lesson,index,Goal,typed,caret,paused,
            !paused && result==null && Gap>Limit,hint,caret,
            result?.Accuracy ?? (attempts==0 ? 0 : ok/(double)attempts),
            result?.Wpm ?? (duration==0 ? 0 : 12000.0*(speedChars+maxReached)/duration),
            duration,result,ExpectingSpace:ExpectingSpace,WrongKey:wrongKey,WrongPulse:wrongPulse,
            AccuracySamples:result?.Total ?? attempts,AccuracyHits:result?.Correct ?? ok);
    }

    void Tick()
    {
        long delta=Gap;
        if(!paused) elapsed+=Math.Min(delta,Limit);
        if(paused || delta>Limit) previousStroke=null;
        excluded+=paused ? delta : Math.Max(0,delta-Limit);
        last=Now;
    }

    static string FormatKey(string key)=>key==" "?"Space":key;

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
            if(lesson.Mode is "连续" or "渐进" && (maxReached>0 || attempted.Count>0 || index>0))
            {
                Settle(false,partial:true);
                return;
            }
            Finish(true); return;
        }
        if(k=="\b")
        {
            if(wrongKey!=null)
            {
                if(last!=null) Tick();
                wrongKey=null;
                hint="";
                previousStroke=null;
                backspaces++;
                return;
            }
            if(!rules.AllowBackspace || caret==0) return;
            Tick();
            backspaces++;
            caret--;
            typed=typed[..caret];
            posHadError=false;
            previousStroke=null;
            hint="";
            return;
        }
        if(k=="Skip")
        {
            Tick();
            hint="";
            wrongKey=null;
            Settle(true);
            return;
        }
        if(k.Length!=1 || k[0] is <' ' or >'~') return;
        Tick();
        char expected=ExpectingSpace?' ':Goal[caret];
        if(k[0]!=expected)
        {
            previousStroke=null;
            posHadError=true;
            wrongKey=k;
            wrongPulse++;
            hint=ExpectingSpace?"词尾请按空格继续":
                k==" "?"先敲完当前字母，再按空格":$"按成了 {FormatKey(k)}";
            if(!ExpectingSpace)
            {
                bool firstAttempt=attempted.Add(caret);
                if(firstAttempt) firstMistakes[caret]=k;
                OnChar?.Invoke(new(expected,Correct:false,FirstAttempt:firstAttempt,
                    FirstVisit:caret>=maxReached,Completed:false,IsSpace:false,
                    ElapsedMs:elapsed,Gap:null,Mistake:k));
            }
            else
            {
                OnChar?.Invoke(new(' ',Correct:false,FirstAttempt:false,
                    FirstVisit:true,Completed:false,IsSpace:true,
                    ElapsedMs:elapsed,Gap:null,Mistake:k));
            }
            return;
        }
        wrongKey=null;
        hint="";
        if(ExpectingSpace)
        {
            previousStroke=elapsed;
            posHadError=false;
            OnChar?.Invoke(new(' ',Correct:true,FirstAttempt:true,
                FirstVisit:true,Completed:true,IsSpace:true,
                ElapsedMs:elapsed,Gap:null,Mistake:null));
            Settle(false);
            return;
        }
        bool firstVisit=caret>=maxReached;
        bool letterFirstAttempt=attempted.Add(caret);
        long? gap=firstVisit && letterFirstAttempt && !posHadError && previousStroke is long t ? elapsed-t : null;
        previousStroke=elapsed;
        posHadError=false;
        if(firstVisit)
        {
            gaps[caret]=gap;
            maxReached=caret+1;
        }
        typed+=expected;
        caret++;
        OnChar?.Invoke(new(expected,Correct:true,FirstAttempt:letterFirstAttempt,
            FirstVisit:firstVisit,Completed:true,IsSpace:false,
            ElapsedMs:elapsed,Gap:gap,Mistake:null));
        if(caret==Goal.Length && !NeedsSpace) Settle(false);
    }

    void Settle(bool skip,bool partial=false)
    {
        total+=partial?attempted.Count:Goal.Length;
        for(int pos=0;pos<Goal.Length;pos++)
        {
            bool hasError=firstMistakes.TryGetValue(pos,out var mistake);
            bool completed=pos<maxReached;
            if(!completed && !hasError) continue;
            bool correct=completed && !hasError;
            if(correct) right++;
            string key=Goal[pos].ToString();
            if(!keys.ContainsKey(key)) keys[key]=[];
            long? gap=correct?gaps.GetValueOrDefault(pos):null;
            keys[key].Add(new(correct,gap,mistake));
            if(pos>0 && gap>0 && !firstMistakes.ContainsKey(pos-1))
            {
                string pair=Goal.Substring(pos-1,2);
                var prior=timings.GetValueOrDefault(pair);
                timings[pair]=new((prior?.Milliseconds??0)+gap.Value,(prior?.Count??0)+1);
            }
            if(pos>0 && (!correct || gap>450))
            {
                string pair=Goal.Substring(pos-1,2);
                pairs[pair]=pairs.GetValueOrDefault(pair)+1;
            }
        }
        if(partial)
        {
            speedChars+=maxReached;
            Finish(interrupted:!lesson.TrailingSpace);
            return;
        }
        if(skip)
        {
            skips++;
            previousStroke=null;
        }
        else speedChars+=Goal.Length+(NeedsSpace?1:0);
        if(index+1==words.Length){ Finish(false); return; }
        index++;
        typed=hint="";
        wrongKey=null;
        caret=maxReached=0;
        posHadError=false;
        attempted.Clear();
        firstMistakes.Clear();
        gaps.Clear();
    }

    void Finish(bool interrupted)
    {
        result=new(Guid.NewGuid(),clock.GetLocalNow(),lesson.Mode,lesson.Review,lesson.Stage,
            lesson.Focus,lesson.MaterialId,total,right,speedChars,0,0,skips,elapsed,0,
            0,backspaces,excluded,0,keys,pairs,rules,interrupted,Version:3,
            WordIds:lesson.Mode=="英文" ? lesson.WordIds : null,
            AppVersion:typeof(Session).Assembly.GetName().Version?.ToString(3),
            InputModel:InteractionModels.CharBlock,Timings:timings);
    }
}
