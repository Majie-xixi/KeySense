using KeySense.Core;

namespace KeySense.Engine;

public static class Coach
{
    static readonly string[] Stages=["fj","dk","sl","a;","gh","ei","ru","wo","ty","qp","cm","vn","zx","b,","./"];
    public static int Last => Stages.Length-1;
    public static string Letters(int stage)=>string.Concat(Stages.Take(stage+1));
    public static string Next(int stage)=>stage>=Last?"":Stages[stage+1].ToUpperInvariant();

    public static bool Unlock(List<Round> history,int stage,Settings cfg) =>
        UnlockReasons(history,stage,cfg).Count==0;

    public static List<string> UnlockReasons(List<Round> history,int stage,Settings cfg) =>
        UnlockMessages(history,stage,cfg).Select(m => m.ToString()).ToList();

    internal static List<LocalizedMessage> UnlockMessages(List<Round> history,int stage,Settings cfg)
    {
        var recent=history.Where(r=>r.Mode=="指法" && r.Stage==stage && !r.Interrupted && r.InputModel==InteractionModels.CharBlock).ToList();
        var two=recent.Take(2).ToArray();
        List<LocalizedMessage> reasons=[];
        if(two.Length==0) return [new LocalizedMessage("unlock.first")];
        if(two.Length<2) reasons.Add(new LocalizedMessage("unlock.one"));
        if(!two.Any(r=>r.Review) || (two.Length==2 && two[0].MaterialId==two[1].MaterialId))
            reasons.Add(new LocalizedMessage("unlock.retest"));
        if(two.Any(r=>r.Skips>0)) reasons.Add(new LocalizedMessage("unlock.skip"));
        if(two.Any(r=>r.Accuracy<cfg.Threshold)) reasons.Add(new LocalizedMessage("unlock.accuracy", $"{cfg.Threshold:0.##%}"));
        foreach(char c in two[0].Focus)
        {
            var key=c.ToString();
            if(two.Any(r=>!r.Keys.ContainsKey(key))) reasons.Add(new LocalizedMessage("unlock.use", char.ToUpperInvariant(c)));
            var samples=recent.SelectMany(r=>r.Keys.TryGetValue(key,out var strokes)?
                strokes.AsEnumerable().Reverse():[]).Take(100).ToList();
            if(samples.Count<cfg.Samples)
                reasons.Add(new LocalizedMessage("unlock.samples", char.ToUpperInvariant(c), cfg.Samples-samples.Count));
            else if(samples.Count(s=>s.Correct)<samples.Count*cfg.Threshold)
                reasons.Add(new LocalizedMessage("unlock.keyAccuracy", char.ToUpperInvariant(c), $"{cfg.Threshold:0.##%}"));
        }
        return reasons;
    }

    // IDs in saved rounds refer to these offsets. Append new entries only.
    internal static IReadOnlyList<string> Vocabulary=>Words;
    static readonly string[] Words=("plant train learn dream world light night river cloud ocean focus quiet quick " +
        "green clear bright shine smile water stone north south way dawn sky happy jump keep type home key hand " +
        "write read space power true well deep free every small fast slow brown fox over lazy dog move good " +
        "hello coffee tree build code path walk little open close book wind paper grass star music time day blue " +
        "work mind point please place play plan queen quite quilt quality zebra zone box mix value view voice " +
        "bring spring working action station motion vision start soft fresh round warm calm garden table window " +
        "answer apple arrow autumn balance basket beach bear begin bell best bird block branch brave bread bridge " +
        "brush button camera candle carry chair change check choice circle clean climb clock color come corner " +
        "cover cross dance deepening desk draw drink drive early earth easy edge enjoy enter evening example " +
        "finish first floor flower fly follow food forest friend front fruit game glass great ground grow guide " +
        "half heart high hill hold house idea keepers kind lake lane leaf letter line list listen long look love " +
        "map market meal meet middle milk moon morning mountain name new next note number order page paint " +
        "pair park people picture plain plane plate pocket pool press print puzzle quietness race rain reach " +
        "ready reply rest right road room root run safe school sea seat send shape share shop short show sign " +
        "simple sing sleep snow song sound speak speed stand step stop street strong sun take talk teach team " +
        "test think three touch town travel treehouse turn under use visit wait watch week white wide winter " +
        "wood word year yellow young zero zip query question equal square quote quest request unique").Split(' ');

    public static (string key,string why) Priority(IEnumerable<Round> rounds, DateTimeOffset now)
    {
        var (key, reason) = PriorityMessage(rounds,now);
        return (key,reason.ToString());
    }

    static (string key,LocalizedMessage why) PriorityMessage(IEnumerable<Round> rounds, DateTimeOffset now)
    {
        int[] intervals=[10,1440,4320,10080,20160,43200];
        var ranked=rounds.Where(r=>!r.Interrupted && r.InputModel==InteractionModels.CharBlock).SelectMany(r=>r.Keys.Select(p=>(r,p.Key,p.Value)))
            .GroupBy(t=>t.Key).Select(g=>{
                var data=g.SelectMany(t=>t.Value.AsEnumerable().Reverse()).Take(100).ToArray();
                var gaps=data.Where(x=>x.Gap!=null).Select(x=>x.Gap!.Value).Order().ToArray();
                var median=gaps.Length>0?gaps[gaps.Length/2]:0;
                double errors=data.Count(x=>!x.Correct)/(double)data.Length;
                var streak=g.Where(t=>t.r.Review).TakeWhile(t=>t.Value.All(x=>x.Correct)).Take(6).Count();
                bool due=streak>0 && (now-g.First().r.Date).TotalMinutes>=intervals[streak-1];
                double variation=gaps.Length<4?0:Math.Min(1,(gaps[gaps.Length*3/4]-gaps[gaps.Length/4])/400d);
                double trend=Math.Max(0,data.Take(10).Count(x=>!x.Correct)/10d-errors);
                var score=.35*Math.Min(1,errors*6)+.25*Math.Clamp((median-200)/500d,0,1)
                    +.15*variation+.15*(due?1:0)+.1*trend;
                return (g.Key,data.Length,score,why:new LocalizedMessage("reason.history", g.Key.ToUpperInvariant(), data.Length, data.Count(x=>!x.Correct), due ? new LocalizedMessage("reason.due") : null));
            }).Where(x=>x.Length>=20).OrderByDescending(x=>x.score).FirstOrDefault();
        return ranked.Key==null?("",new LocalizedMessage("reason.start")): (ranked.Key,ranked.why);
    }

    public static Lesson Make(string mode,int stage,List<Round> history,Random random,DateTimeOffset now)
    {
        var prior=history.Where(r=>r.Mode==mode && !r.Interrupted && r.InputModel==InteractionModels.CharBlock).ToList();
        var (weak,why)=PriorityMessage(prior,now);
        bool drill=mode=="指法";
        var previous=prior.FirstOrDefault(r=>!drill || r.Stage==stage);
        bool review=previous is {Review:false};
        var excluded=review ? (previous?.WordIds??[]).ToHashSet() : [];
        int[]? wordIds=null;
        string focus=drill?Stages[stage]:weak;
        string text;
        string id;
        do
        {
            if(drill)
            {
                var letters=Letters(stage);
                var items=(string.Concat(Enumerable.Repeat(focus,15))+
                    new string(Enumerable.Range(0,6).Select(_=>letters[random.Next(letters.Length)]).ToArray()))
                    .ToCharArray();
                if(letters.Contains(weak) && weak.Length==1 && !focus.Contains(weak))
                    for(int i=30;i<33;i++) items[i]=weak[0];
                random.Shuffle(items);
                text=string.Join(" ",items.Chunk(6).Select(a=>new string(a)));
            }
            else
            {
                var pair=prior.Take(8).SelectMany(r=>r.Pairs).GroupBy(p=>p.Key).OrderByDescending(g=>g.Sum(p=>p.Value))
                    .Select(g=>g.Key).FirstOrDefault();
                var chosen=Enumerable.Range(0,Words.Length).Where(i=>!excluded.Contains(i))
                    .OrderByDescending(i=>random.NextDouble()+
                        (review?0:(weak!="" && Words[i].Contains(weak)?.48:0)+(pair!=null && Words[i].Contains(pair)?.65:0)))
                    .Take(12).ToArray();
                text=string.Join(" ",chosen.Select(i=>Words[i]));
                wordIds=chosen.Order().ToArray();
            }
            id=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..16];
        } while(prior.Any(r=>r.MaterialId==id));
        return new(mode,text,drill,review,focus,drill?stage:0,review?new LocalizedMessage("reason.review"):why,id,wordIds);
    }
}
