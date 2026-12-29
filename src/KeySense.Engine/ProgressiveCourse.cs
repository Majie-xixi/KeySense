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
            rules.CourseAccuracy,rules.CourseSpeed,new string(Allowed.Where(Passed).ToArray()),message,State.Focus);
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
            else
            {
                var nextKey=Allowed.OrderBy(c=>Heat[c-'a']).First().ToString();
                State=new(26,nextKey,false);
                if(nextKey!=Focus.ToString()) message="复习";
            }
        }
        view=null;
    }

    // Keep this separate from Coach's persisted vocabulary offsets.
    internal static IReadOnlyList<string> CourseWords {get;}=Coach.Vocabulary.Concat("""
        air are ear era ran nil ill inn lean line near rail rain real rear rare eel ale lane liar nine reel alien learn
        lie all nail lain lair linen rile linear inner tall tell till tent tint tilt title trail train treat neat rent
        rate tail late net ten tin tan let lit tie tea eat ate toe oat not ton too tot oil one onto tone tool loan lone
        iron root note noon total sit set sea see sat sir seal sale sail rise rest less loss list soil soon star stone
        run sun nut use out our urn unit tune turn true rule user sure suit usual add did end red den dad odd lid led sad
        read need seed lead deal sand side send dry day dye yes yet try year yarn only tiny easy stay yard daily early
        cut cat can car cry ice act ace arc city nice care race rice coast clear class clean close
        age ago get got leg log gas gel gem egg gig gag gear green great glass grass gold stage
        hen her him hot hop hug hat hit the his here hand hear high home heart house light
        mad mud men man arm aim map mom sum time name mine main mean more meet moon room small
        pen pin pan pet pot top tap pup pop pipe paper apple step stop
        kid kit ask sky ink oak elk ski key kick keep look book cook deck lock rock took king kite lake
        bad bag bed big bus bib bob baby best bird blue boat ball back bring black bread
        wet win way won now low row saw new own wow water when where know week wind white write
        few far for fun fit fat fan fin fly fog off fee free life find five fire first fast feel food after
        van vet via vow ivy eve vivid valve serve seven give gave have love move save very even ever live
        zip zoo zap zen zig zag fizz buzz jazz fuzz dizzy fuzzy pizza freeze puzzle zero zone size dozen
        box fox six mix fix tax wax axe max fax vex next text exit exam taxi extra pixel flex
        qua qat qis suq quit quiz quip quad quay quid quill quest quick quiet equal queen query
        quilt quake queue quote square quota quack quell quail quart quite quality liquid unique squeeze
        jam jar jet job joy jog jaw jay jug jot jig jab joke join jump just jury jade jolt judge juice enjoy major object
        """.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)).Distinct().ToArray();

    static int MaxWordLength(int level) => level < 11 ? 5 : level < 19 ? 6 : 8;

    // Keep the focus intact in combinations, including ordered weak pairs.
    public static IEnumerable<string> DrillTail(string focus, string allowed, Random random, Func<string,bool> matches)
    {
        if (!focus.All(allowed.Contains)) throw new ArgumentException(nameof(focus));
        var others = allowed.Except(focus).ToArray();
        if (others.Length == 0) others = focus.ToCharArray();
        random.Shuffle(others);
        var pool = CourseWords.Where(w => w.Length <= MaxWordLength(allowed.Length)
            && w.All(allowed.Contains) && matches(w)).ToArray();
        random.Shuffle(pool);
        int count = Math.Min(5, pool.Length);
        // Always bridge to real words with three combinations. Fill missing slots locally.
        for (int i = 0; i < 8 - count; i++)
        {
            char key = others[i % others.Length];
            yield return (i % 3) switch
            {
                0 => focus + key + focus[0],
                1 => key + focus + key,
                _ => focus[^1] + focus + key
            };
        }
        foreach (var word in pool.Take(count)) yield return word;
    }

    public Lesson Generate(string previous,int count=25,bool trailingSpace=false)
    {
        int max=MaxWordLength(State.Level);
        var available=Allowed;
        // Every focus has three-letter words with one hit. Each remaining slot
        // can therefore absorb two tenths of a hit above the 40% limit.
        var pool=CourseWords.Where(w=>w.Length>=3 && w.Length<=max && w.All(available.Contains))
            .Select(w=>(Word:w,Hits:w.Count(c=>c==Focus))).ToArray();
        rng.Shuffle(pool);
        var recent=previous.Split(' ',StringSplitOptions.RemoveEmptyEntries).TakeLast(25).ToList();
        string[] items=new string[count];
        int hits=0, letters=0;
        for(int i=0;i<count;i++)
        {
            var choice=pool.Where(p=>
            {
                int total=letters+p.Word.Length;
                int score=10*(hits+p.Hits);
                return score>=3*total && score<=4*total+2*(count-i-1);
            }).MinBy(p=>(
                recent.LastIndexOf(p.Word),
                Math.Abs(100*(hits+p.Hits)-37*(letters+p.Word.Length))));
            items[i]=choice.Word;
            hits+=choice.Hits;
            letters+=choice.Word.Length;
            recent.Add(choice.Word);
            if(recent.Count>25) recent.RemoveAt(0);
        }
        var text=string.Join(' ',items);
        return new("渐进",text,Focus:State.Focus,Stage:State.Level,Reason:new LocalizedMessage("nav.progressive"),
            MaterialId:Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..16],
            TrailingSpace:trailingSpace);
    }
}
