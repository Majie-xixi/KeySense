using KeySense.Core;

namespace KeySense.Engine;

internal sealed class ProgressiveCourse
{
    public const string Order="eniarltosudycghpmkbwfvzxqj";
    const int Window=60;
    readonly Settings rules;
    readonly Random rng;
    readonly Dictionary<char,Queue<Stroke>> samples=Order.ToDictionary(c=>c,_=>new Queue<Stroke>());
    readonly Dictionary<char,double> smoothed=[];
    public CourseState State {get;private set;}
    public int[] Heat {get;}=new int[26];
    string Allowed=>Order[..State.Level];
    char Focus=>State.Focus[0];
    string message="";
    CourseView? view;

    public static CourseState Initial(int level)=>new(level,Order[level-1].ToString());

    public ProgressiveCourse(CourseState state,List<Round> history,Settings settings,Random random)
    {
        rules=settings;
        rng=random;
        State=state;
        foreach(var round in history.AsEnumerable().Reverse()
            .Where(r=>r.Mode=="渐进" && r.InputModel==InteractionModels.CharBlock))
            foreach(var pair in round.Keys)
                foreach(var stroke in pair.Value) Observe(pair.Key[0],stroke);
    }

    public void Observe(char key,Stroke stroke)
    {
        if(!samples.TryGetValue(key,out var q)) return;
        q.Enqueue(stroke);
        if(q.Count>Window) q.Dequeue();
        double value=stroke.Correct?1:0;
        var trend=.96*smoothed.GetValueOrDefault(key,value)+.04*value;
        smoothed[key]=trend;
        // First ten attempts contribute at most ten points; reach full confidence by 60.
        double cap=q.Count<=10?q.Count:10+(q.Count-10)*1.8;
        Heat[key-'a']=(int)Math.Round(trend*cap);
        view=null;
    }
    static double? Median(IEnumerable<Stroke> data)
    {
        var ms=data.Where(s=>s.Correct && s.Gap>0).Select(s=>s.Gap!.Value).Order().ToArray();
        return ms.Length<5?null:(ms[(ms.Length-1)/2]+ms[ms.Length/2])/2d;
    }
    double Accuracy(char c)=>samples[c].Count==0?0:samples[c].Count(x=>x.Correct)/(double)samples[c].Count;
    public CourseView View()
    {
        if(view!=null) return view;
        double? baseline=Median(Allowed.SelectMany(k=>samples[k]));
        double? Ratio(char c)=>baseline/Median(samples[c]);
        bool Passed(char c)=>samples[c].Count==Window && Accuracy(c)>=rules.CourseAccuracy && Ratio(c)>=rules.CourseSpeed;
        return view=new(Allowed,Order,samples[Focus].Count,Accuracy(Focus),Ratio(Focus),
            rules.CourseAccuracy,rules.CourseSpeed,new string(Allowed.Where(Passed).ToArray()),message);
    }

    public void Complete(bool skipped)
    {
        message="";
        view=null;
        var stats=View();
        var weak=Allowed.Where(c=>c!=Focus && samples[c].Count>=20 && Accuracy(c)<rules.CourseAccuracy-.05)
            .OrderBy(Accuracy).Select(c=>c.ToString()).FirstOrDefault();
        if(weak!=null && (!State.Fresh || stats.Samples>=Window) && Accuracy(Focus)>Accuracy(weak[0]))
        {
            State=new(State.Level,weak,false);
            message="复习";
        }
        else if(!skipped && stats.Mastered.Contains(Focus))
        {
            if(State.Level<26)
            {
                State=Initial(State.Level+1);
                message="解锁";
            }
            else State=new(26,Allowed.OrderBy(c=>Heat[c-'a']).First().ToString(),false);
        }
        else if(!State.Fresh && stats.Samples<Window && weak==null)
            State=new(State.Level,Allowed.OrderBy(c=>Heat[c-'a']).First().ToString(),false);
        view=null;
    }

    public Lesson Generate(string previous,int count=25,bool trailingSpace=false)
    {
        int max=State.Level<11?5:State.Level<19?6:8;
        int min=max-2;
        var available=Allowed;
        char focus=Focus;
        var exclude=previous.Split(' ').ToHashSet();
        if(focus=='q')
        {
            // Two qu syllables per six letters keep the rare key near one third.
            var realQ=new[]{"quick","quiet","queen","quest","quilt","query","quake","queue","quote","equal","square","quota","quack","quell","quail","quart"};
            rng.Shuffle(realQ);
            int realCount=Math.Max(2,count/7);
            var blends=(from a in "aeio" from b in "aeio" select $"qu{a}qu{b}")
                .Concat(from a in "aeio" from c in "nrst" select $"{c}qu{a}qu")
                .ToArray();
            rng.Shuffle(blends);
            var chosen=realQ.Where(w=>!exclude.Contains(w)).Take(realCount).ToList();
            chosen.AddRange(blends.OrderBy(w=>exclude.Contains(w)).Take(Math.Max(0,count-chosen.Count)));
            return Build(chosen.ToArray(),trailingSpace);
        }
        int targetReal=Math.Max(2,count/5);
        var real=Coach.Vocabulary.Concat(["air","are","ear","era","ill","inn","lean","line","near","rail","rain","real","rear","rare","eel","ale","lane","liar","nine","reel","alien","learn"])
            .Where(w=>w.Length>=min && w.Length<=max && w.All(available.Contains) &&
                w.Count(c=>c==focus)<=1 && !exclude.Contains(w)).Distinct().ToArray();
        rng.Shuffle(real);
        var words=real.Take(targetReal).ToList();
        int letters=words.Sum(w=>w.Length), hits=words.Sum(w=>w.Count(c=>c==focus));
        var vowels=available.Where(c=>"aeiou".Contains(c) && c!=focus).ToArray();
        var consonants=available.Where(c=>!"aeiouq".Contains(c) && c!=focus).ToArray();
        bool vowel="aeiou".Contains(focus);
        while(words.Count<count)
        {
            int length=rng.Next(min,max+1);
            int targetHits=Math.Clamp((int)Math.Round((letters+length)*.35)-hits,1,(length+1)/2);
            string word="";
            for(int attempt=0;attempt<25;attempt++)
            {
                bool first=targetHits>length/2 || rng.Next(2)==0;
                var slots=Enumerable.Range(0,length).Where(i=>i%2==(first?0:1)).ToArray();
                rng.Shuffle(slots);
                char[] chars=new char[length];
                for(int i=0;i<length;i++)
                {
                    var choices=((i%2==0)==first)==vowel?vowels:consonants;
                    chars[i]=choices[rng.Next(choices.Length)];
                }
                foreach(int i in slots.Take(targetHits))
                {
                    chars[i]=focus;
                }
                word=new string(chars);
                if(!exclude.Contains(word) && !words.Contains(word)) break;
            }
            words.Add(word);
            letters+=length;hits+=targetHits;
        }
        return Build(words.ToArray(),trailingSpace);
    }

    Lesson Build(string[] items,bool trailingSpace=false)
    {
        rng.Shuffle(items);
        var text=string.Join(' ',items);
        return new("渐进",text,Focus:State.Focus,Stage:State.Level,Reason:"渐进训练",
            MaterialId:Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..16],
            TrailingSpace:trailingSpace);
    }
}
