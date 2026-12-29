using static KeySense.Core.I18n;
using KeySense.Core;

namespace KeySense.Engine;

public sealed class KeyMeasure
{
    public int Attempts {get; private set;}
    public int Errors {get; private set;}
    public int Samples {get; private set;}
    long elapsed;
    public double? Mean => Samples==0?null:elapsed/(double)Samples;
    public double? Accuracy => Attempts==0?null:1-Errors/(double)Attempts;
    internal void Add(int attempts,int errors,int samples,long ms)
    {
        Attempts+=attempts;
        Errors+=errors;
        Samples+=samples;
        elapsed+=ms;
    }
    internal void Include(KeyMeasure m)=>Add(m.Attempts,m.Errors,m.Samples,m.elapsed);
}

public sealed class TypingAnalysis
{
    public const string Letters="qwertyuiopasdfghjklzxcvbnm";
    public const string Layout=Letters+";,./";
    public Dictionary<char,KeyMeasure> Keys {get;}=Layout.ToDictionary(c=>c,_=>new KeyMeasure());
    public Dictionary<string,KeyMeasure> Pairs {get;}=[];
    public Dictionary<string,int> Confusions {get;}=[];
    public Dictionary<string,int> Difficult {get;}=[];
    public KeyMeasure Total {get;}=new();

    // A recommended pair may have only two samples. Keep it in view on the round map.
    public IEnumerable<string> SlowPairs(string? weakTarget=null)=>Pairs.OrderByDescending(p=>p.Key==weakTarget)
        .ThenByDescending(p=>p.Value.Samples>=3).ThenByDescending(p=>p.Value.Mean).Select(p=>p.Key);
    public IEnumerable<string> CommonConfusions()=>Confusions.OrderByDescending(p=>p.Value).Select(p=>p.Key);

    public TypingAnalysis(Round round):this([round],DateTime.MinValue,DateTime.MaxValue) {}

    public TypingAnalysis(IEnumerable<Round> rounds,DateTime from,DateTime until)
    {
        foreach(var r in rounds)
        {
            if(r.InputModel!=InteractionModels.CharBlock || r.Date.LocalDateTime<from || r.Date.LocalDateTime>=until) continue;
            foreach(var (key,strokes) in r.Keys)
            {
                if(key.Length!=1 || !Keys.TryGetValue(key[0],out var m)) continue;
                foreach(var s in strokes)
                {
                    bool timed=s.Correct && s.Gap>0;
                    m.Add(1,s.Correct?0:1,timed?1:0,timed?s.Gap!.Value:0);
                    if(!s.Correct && s.Mistake is {Length:1} wrong && Layout.Contains(wrong[0]))
                        Confusions[key+wrong]=Confusions.GetValueOrDefault(key+wrong)+1;
                }
            }
            foreach(var (pair,n) in r.Pairs)
                if(pair.Length==2 && pair.All(Layout.Contains)) Difficult[pair]=Difficult.GetValueOrDefault(pair)+n;
            if(r.Timings==null) continue;
            foreach(var (pair,t) in r.Timings)
            {
                if(pair.Length!=2 || !pair.All(Layout.Contains) || t.Count<=0) continue;
                if(!Pairs.TryGetValue(pair,out var m)) Pairs[pair]=m=new();
                m.Add(0,0,t.Count,t.Milliseconds);
            }
        }
        foreach(var m in Keys.Values) Total.Include(m);
    }

    public KeyMeasure Combine(IEnumerable<char> group)
    {
        var sum=new KeyMeasure();
        foreach(char c in group) sum.Include(Keys[c]);
        return sum;
    }

    // Compare only this lesson. A single hesitation or typo is not a trend.
    public static string? WeakTarget(Round row)
    {
        var gaps=row.Keys.Values.SelectMany(x=>x)
            .Where(s=>s.Correct && s.Gap>0).Select(s=>s.Gap!.Value).Order().ToArray();
        double threshold=gaps.Length>=5 ? Math.Max(150,gaps[gaps.Length/2]*1.5) : 450;
        var slow=row.Timings?
            .Where(p=>p.Key.Length==2 && p.Key.All(Layout.Contains) && p.Value.Count>=2)
            .Select(p=>(p.Key,Average:p.Value.Milliseconds/(double)p.Value.Count))
            .Where(p=>p.Average>threshold).OrderByDescending(p=>p.Average)
            .Select(p=>p.Key).FirstOrDefault();
        if(slow!=null) return slow;

        var missed=row.Keys.Where(p=>p.Key.Length==1 && Layout.Contains(p.Key[0]))
            .Select(p=>(p.Key,Errors:p.Value.Count(s=>!s.Correct && s.Mistake!=null)))
            .Where(p=>p.Errors>=2).OrderByDescending(p=>p.Errors)
            .Select(p=>p.Key).FirstOrDefault();
        if(missed!=null) return missed;
        // Older records have only combined slow/error counts.
        return row.Pairs.Where(p=>p.Key.Length==2 && p.Key.All(Layout.Contains) && p.Value>=2
                && row.Timings?.ContainsKey(p.Key)!=true)
            .OrderByDescending(p=>p.Value).Select(p=>p.Key).FirstOrDefault();
    }

    public static Lesson Practice(string focus,Random random,string? allowed=null)
    {
        if(focus.Length is <1 or >2 || !focus.All(Layout.Contains))
            throw new ArgumentException(T("analysis.choose"),nameof(focus));
        IEnumerable<string> words;
        if(allowed!=null)
        {
            char Pick()=>focus[random.Next(focus.Length)];
            string[] warmup=[focus+focus,focus+focus[0],Pick()+focus,Pick()+focus+Pick()];
            words=warmup.Concat(ProgressiveCourse.DrillTail(focus,allowed,random,w=>w.Contains(focus)));
        }
        else
        {
            var pool=ProgressiveCourse.CourseWords.Where(w=>w.Contains(focus)).ToArray();
            random.Shuffle(pool);
            // Rare transitions and punctuation may not occur in any dictionary word.
            words=pool.Length==0?Enumerable.Repeat(focus,8):
                Enumerable.Range(0,12).Select(i=>pool[i%pool.Length]);
        }
        return new("专项",string.Join(' ',words),Focus:focus,Reason:new LocalizedMessage("reason.target", focus.ToUpperInvariant()),
            MaterialId:"keyboard:"+focus);
    }
}
