using KeySense.Core;

namespace KeySense.Engine;

// One uninterrupted run spans multiple durable rounds. No WPF timing or input types.
internal sealed class Continuous
{
    readonly TimeProvider clock;
    readonly Settings settings;
    readonly Random random;
    readonly bool endless;
    readonly Round? prevRound;
    readonly int focusHeatBefore;
    readonly string initialFocus;
    readonly int lessonWords;
    int todayLessons;
    readonly ProgressiveCourse? course;
    public CourseState? Course=>course?.State;
    public bool Endless=>endless;
    bool skippedInGroup;
    readonly List<Round> history;
    readonly Queue<long> speedHits=[];
    const int AccuracyLimit=100;
    readonly Queue<bool> attempts=[];
    int hits;
    readonly Queue<bool>[] mastery=Enumerable.Range(0,26).Select(_=>new Queue<bool>()).ToArray();
    readonly int[] heat=new int[26];
    readonly Dictionary<DateOnly,long> daily=[];
    readonly int previousBest;
    readonly List<string> past=[];
    int points,streak,best,segmentBest,banked,words,groups;
    bool clean=true;
    long completedMs;
    int total,right,speedChars,skips;
    Session current;
    Lesson upcoming;
    Snapshot? ended;
    DateOnly Today=>DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
    public bool Started {get;private set;}

    public Continuous(List<Round> history,Settings settings,TimeProvider clock,Random random,CourseState? level=null,bool endless=false)
    {
        this.clock=clock;
        this.settings=settings;
        this.random=random;
        this.history=history;
        this.endless=endless;
        foreach(var r in history)
        {
            var day=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(r.Date,clock.LocalTimeZone).DateTime);
            daily[day]=daily.GetValueOrDefault(day)+r.ActiveMs;
            if(!r.Interrupted && r.InputModel==InteractionModels.CharBlock && r.Mode is "渐进" or "连续" && day==Today)
                todayLessons++;
        }
        if(level!=null) course=new(level,history,settings,random);
        var prior=history.Where(x=>x.Mode==(course==null?"连续":"渐进") && x.InputModel==InteractionModels.CharBlock).ToList();
        prevRound=prior.FirstOrDefault(r=>!r.Interrupted);
        previousBest=prior.Select(r=>r.BestStreak).DefaultIfEmpty().Max();
        groups=prior.Count;
        foreach(var r in prior.Take(32).Reverse())
            foreach(var (key,samples) in r.Keys)
                if(key.Length==1) foreach(var sample in samples) Observe(key[0],sample.Correct);
        int count=endless?10:settings.LessonWords;
        var first=course?.Generate("",count,endless)??Generate(groups,"",count,endless);
        lessonWords=first.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length;
        initialFocus=first.Focus;
        char f=first.Focus.Length>0?first.Focus[0]:'a';
        focusHeatBefore=f is >='a' and <='z'?(course?.Heat??heat)[f-'a']:0;
        current=Create(first);
        upcoming=endless
            ?(course?.Generate(first.Text,10,true)??Generate(groups+1,first.Text,10,true))
            :first with { Text="" };
    }
    Session Create(Lesson item)=>new(item,clock,settings){OnChar=ev=>HandleChar(item.Focus,ev)};

    void HandleChar(string focus,CharEvent ev)
    {
        Started=true;
        long stamp=completedMs+ev.ElapsedMs;
        while(speedHits.Count>0 && speedHits.Peek()<=stamp-30000) speedHits.Dequeue();
        if(!ev.FirstVisit)
        {
            if(!ev.Correct) { clean=false; streak=0; }
            return;
        }
        if(ev.IsSpace)
        {
            if(!ev.Correct) { clean=false; streak=0; }
            else if(ev.Completed) speedHits.Enqueue(stamp);
            return;
        }
        if(!ev.Correct)
        {
            clean=false;
            streak=0;
            if(ev.FirstAttempt)
            {
                Observe(ev.Expected,false);
                course?.Observe(ev.Expected,new Stroke(false,null,ev.Mistake));
                attempts.Enqueue(false);
                if(attempts.Count>AccuracyLimit && attempts.Dequeue()) hits--;
            }
            return;
        }
        if(ev.Completed) speedHits.Enqueue(stamp);
        if(ev.FirstAttempt)
        {
            Observe(ev.Expected,true);
            course?.Observe(ev.Expected,new Stroke(true,ev.Gap,null));
            attempts.Enqueue(true);
            if(attempts.Count>AccuracyLimit && attempts.Dequeue()) hits--;
            hits++;
            streak++;
            best=Math.Max(best,streak);
            segmentBest=Math.Max(segmentBest,streak);
            points+=1+(ev.Expected.ToString()==focus?2:0);
            points+=streak switch {25=>10,50=>25,100=>60,_=>0};
        }
    }

    void Observe(char key,bool ok)
    {
        if(key is <'a' or >'z') return;
        var i=key-'a';
        var q=mastery[i];
        q.Enqueue(ok);
        if(q.Count>40) q.Dequeue();
        // Confidence ramps up over the first 20 attempts. Unknown keys stay neutral.
        heat[i]=(int)Math.Round(100.0*q.Count(b=>b)/(q.Count+Math.Max(0,20-q.Count)*.35));
    }

    Lesson Generate(int number,string previous,int count=25,bool trailingSpace=false)
    {
        string[] focusCycle=["i","a","i","q","i","z"];
        var focus=focusCycle[number%focusCycle.Length];
        var weak=Coach.Priority(history.Where(r=>r.Mode=="连续").Take(20),clock.GetLocalNow()).key;
        if(number%3==2 && weak.Length==1 && weak[0] is >='a' and <='z') focus=weak;
        var excluded=previous.Split(' ').ToHashSet();
        var pool=Coach.Vocabulary.Where(w=>!excluded.Contains(w)).ToArray();
        random.Shuffle(pool);
        int targetReal=Math.Max(4,count/3);
        int targetMix=Math.Max(7,count*2/3);
        var selected=pool.Where(w=>w.Contains(focus)).Take(targetReal).ToList();
        // English-like onset, vowel and coda combinations, mixed with familiar words.
        string[] onsets=["br","fl","m","n","pr","sl","st","tr","w","sh","gr","cl","dr","sp","bl"];
        string[] endings=["nd","ll","sh","ft","st","mp","ck","nt","ng","sk"];
        string Pick(string[] options)=>options[random.Next(options.Length)];
        for(int i=0;i<count*3 && selected.Count<targetMix;i++)
        {
            string word=focus switch {
                "q"=>"qu"+"iaeo"[random.Next(4)]+Pick(endings),
                "z"=>"z"+"aieo"[random.Next(4)]+Pick(endings),
                "a" or "i" or "o" or "e" or "u"=>Pick(onsets)+focus+Pick(endings),
                _=>focus+"aieo"[random.Next(4)]+Pick(endings)
            };
            if(!selected.Contains(word) && !excluded.Contains(word)) selected.Add(word);
        }
        var result=selected.Concat(pool).Distinct().Take(count).ToArray();
        random.Shuffle(result);
        string text=string.Join(' ',result);
        var id=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..16];
        return new("连续",text,Focus:focus,Reason:"全键进阶",MaterialId:id,TrailingSpace:trailingSpace);
    }

    public Snapshot Read()
    {
        if(ended!=null) return ended;
        var s=current.Read();
        long ms=completedMs+s.ActiveMs;
        int speedCount=speedHits.Count(time=>time>ms-30000);
        int days=0;
        var today=Today;
        var todayMs=daily.GetValueOrDefault(today)+s.ActiveMs;
        for(var d=todayMs>0?today:today.AddDays(-1);daily.GetValueOrDefault(d)>0 || (d==today && todayMs>0);d=d.AddDays(-1)) days++;
        var live=new LiveStats(points,streak,best,todayMs,settings.DailyMinutes,(int[])(course?.Heat??heat).Clone(),
            string.Join(' ',past),upcoming.Text,words,previousBest,days,attempts.Count,hits,course?.View(),
            Endless:endless,LessonWords:lessonWords,TodayLessons:todayLessons);
        return s with {Live=live,ActiveMs=ms,
            Wpm=ms<1000?0:speedCount*12000d/Math.Min(30000,ms),
            Accuracy=attempts.Count==0?0:hits/(double)attempts.Count,
            AccuracySamples=attempts.Count,AccuracyHits=hits};
    }

    public Round? Send(string action)
    {
        if(ended!=null) return null;
        var before=current.Read();
        bool stop=action=="End";
        if(stop && !Started)
        {
            current.Send(new("End"));
            var afterEmpty=current.Read();
            var finalEmpty=Read();
            ended=finalEmpty with {
                Result=afterEmpty.Result,
                ActiveMs=0,
                Accuracy=0,
                Wpm=0,
                AccuracySamples=0,
                AccuracyHits=0,
                Live=finalEmpty.Live! with {TodayMs=daily.GetValueOrDefault(Today),TodayLessons=todayLessons}
            };
            return null;
        }
        if(before.Paused && action is not ("End" or "Resume")) return null;
        current.Send(new(action));
        var after=current.Read();
        if(!stop && (after.Result!=null || before.Index!=after.Index))
        {
            Started=true;
            if(action=="Skip"){streak=0;skippedInGroup=true;}
            else
            {
                words++;
                if(clean) points+=5;
            }
            past.Add(before.Word);
            if(past.Count>4) past.RemoveAt(0);
            clean=true;
        }
        if(after.Result is not {} row) return null;

        bool empty=stop && row.Total==0 && row.Interrupted;
        var record=row with { Score=points-banked,BestStreak=segmentBest };
        if(stop)
        {
            var summary=endless
                ? record with {Total=total+row.Total,Correct=right+row.Correct,
                    SpeedChars=speedChars+row.SpeedChars,ActiveMs=completedMs+(empty?0:row.ActiveMs),
                    Skips=skips+row.Skips,Score=points,BestStreak=best,Interrupted=false}
                : record;
            if(!empty)
            {
                daily[Today]=daily.GetValueOrDefault(Today)+row.ActiveMs;
                if(endless) todayLessons++;
            }
            var final=Read();
            ended=final with {Result=summary,ActiveMs=summary.ActiveMs,Accuracy=summary.Accuracy,Wpm=summary.Wpm,
                AccuracySamples=summary.Total,AccuracyHits=summary.Correct,
                Live=final.Live! with {TodayMs=daily.GetValueOrDefault(Today),TodayLessons=todayLessons}};
            return empty?null:record;
        }
        if(!endless)
        {
            daily[Today]=daily.GetValueOrDefault(Today)+row.ActiveMs;
            todayLessons++;
            char focusChar=initialFocus.Length>0?initialFocus[0]:'a';
            int heatAfter=focusChar is >='a' and <='z'?(course?.Heat??heat)[focusChar-'a']:0;
            string announcement="";
            string nextFocus=initialFocus;
            if(course!=null)
            {
                course.Complete(skippedInGroup);
                var view=course.View();
                announcement=view.Announcement;
                nextFocus=course.State.Focus;
                record=record with {NextCourse=course.State};
            }
            var lessonSummary=new LessonSummary(
                Words:words,
                Wpm:record.Wpm,
                Accuracy:record.Accuracy,
                Score:points,
                BestStreak:best,
                Skips:record.Skips,
                ActiveMs:record.ActiveMs,
                WpmDelta:prevRound!=null?record.Wpm-prevRound.Wpm:null,
                AccuracyDelta:prevRound!=null?record.Accuracy-prevRound.Accuracy:null,
                FocusKey:initialFocus,
                FocusHeatBefore:focusHeatBefore,
                FocusHeatAfter:heatAfter,
                TodayLessons:todayLessons,
                DailyGoalLessons:settings.DailyMinutes,
                Announcement:announcement,
                NextFocus:nextFocus);
            var final=Read();
            ended=final with {Result=record,ActiveMs=record.ActiveMs,Accuracy=record.Accuracy,Wpm=record.Wpm,
                AccuracySamples=record.Total,AccuracyHits=record.Correct,
                Live=final.Live! with {TodayMs=daily.GetValueOrDefault(Today),TodayLessons=todayLessons,
                    Summary=lessonSummary,Course=course?.View()}};
            return record;
        }
        total+=row.Total;right+=row.Correct;speedChars+=row.SpeedChars;skips+=row.Skips;
        daily[Today]=daily.GetValueOrDefault(Today)+row.ActiveMs;
        completedMs+=row.ActiveMs;
        banked=points;segmentBest=0;
        if(course!=null)
        {
            course.Complete(skippedInGroup);
            record=record with {NextCourse=course.State};
            if(upcoming.Focus!=course.State.Focus || upcoming.Stage!=course.State.Level)
                upcoming=course.Generate(before.Lesson.Text,10,true);
            skippedInGroup=false;
        }
        var next=Create(upcoming);
        next.ContinueFrom(current);
        current=next;
        upcoming=course?.Generate(upcoming.Text,10,true)??Generate(++groups+1,upcoming.Text,10,true);
        return record;
    }
}
