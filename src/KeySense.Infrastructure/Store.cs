using static KeySense.Core.I18n;
using System.Text;
using System.Text.Json;
using KeySense.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace KeySense.Infrastructure;

public sealed class Store : IStore
{
    public string Root {get;}
    public LocalizedMessage? Warning {get;private set;}
    public Settings Settings {get;private set;}=new();
    readonly string connection;
    readonly string logs;
    readonly JsonSerializerOptions json=new(JsonSerializerDefaults.Web);
    readonly TimeProvider clock;
    readonly ILogger diagnostic;
    public Store(string root,TimeProvider? time=null)
    {
        Root=root;
        clock=time??TimeProvider.System;
        diagnostic=new DiagnosticLog(root,clock);
        logs=Path.Combine(root,"Logs","training");
        foreach(var folder in new[]{"Database","Config","AI","Reports","Backups",logs})
            Directory.CreateDirectory(Path.Combine(root,folder));
        var file=Path.Combine(root,"Database","keysense.db");
        connection=new SqliteConnectionStringBuilder{DataSource=file,Pooling=false}.ToString();
        using var db=Open();
        var cmd=db.CreateCommand();
        cmd.CommandText="pragma user_version";
        if((long)cmd.ExecuteScalar()!>1) throw new InvalidDataException(T("data.newer"));
        cmd.CommandText="""
            BEGIN;
            CREATE TABLE IF NOT EXISTS rounds(id TEXT PRIMARY KEY, payload TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS rounds_month ON rounds(substr(json_extract(payload,'$.date'),1,7));
            CREATE TABLE IF NOT EXISTS progress(id INTEGER PRIMARY KEY, stage INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS course(id INTEGER PRIMARY KEY, state TEXT NOT NULL);
            INSERT OR IGNORE INTO progress VALUES(1,0);
            PRAGMA user_version=1;
            COMMIT;
            """;
        cmd.ExecuteNonQuery();
        var cfg=Path.Combine(root,"Config","algorithm.json");
        if(!File.Exists(cfg)) File.WriteAllText(cfg,JsonSerializer.Serialize(Settings,json));
        try
        {
            var source=File.ReadAllText(cfg);
            var s=JsonSerializer.Deserialize<Settings>(source,json);
            if(s is not {Valid:true}) throw new JsonException();
            // Only replace the untouched auto-generated v0.2 default.
            if(source==JsonSerializer.Serialize(new {threshold=.95,samples=30,idleSeconds=5,dailyMinutes=20,valid=true},json))
                s=s with {DailyMinutes=15};
            Settings=s;
        }
        catch(JsonException)
        {
            diagnostic.LogWarning(new EventId(1,"InvalidSettings"),"Invalid settings");
            Warning=new LocalizedMessage("config.default");
        }
    }

    SqliteConnection Open()
    {
        var db=new SqliteConnection(connection);
        db.Open();
        return db;
    }
    public int Stage
    {
        get
        {
            using var db=Open();
            using var cmd=db.CreateCommand();
            cmd.CommandText="SELECT stage FROM progress WHERE id=1";
            return Convert.ToInt32(cmd.ExecuteScalar());
        }
        set { using var db=Open(); SetStage(db,value); }
    }
    string EndlessFile=>Path.Combine(Root,"Config","endless.txt");
    public bool Endless
    {
        get
        {
            try
            {
                if(File.Exists(EndlessFile))
                    return File.ReadAllText(EndlessFile).Trim()=="1";
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException) { }
            return Settings.Endless;
        }
        set
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(EndlessFile)!);
                Write(EndlessFile,value?"1":"0");
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException)
            {
                Warning=new LocalizedMessage("endless.error");
            }
        }
    }
    public CourseState? Course
    {
        get
        {
            using var db=Open();
            using var cmd=db.CreateCommand();
            cmd.CommandText="SELECT state FROM course WHERE id=1";
            return cmd.ExecuteScalar() is string value?JsonSerializer.Deserialize<CourseState>(value,json):null;
        }
        set
        {
            using var db=Open();
            SaveCourse(db,value,null);
        }
    }
    void SaveCourse(SqliteConnection db,CourseState? value,SqliteTransaction? tx)
    {
        using var cmd=db.CreateCommand();
        cmd.Transaction=tx;
        cmd.CommandText="INSERT OR REPLACE INTO course VALUES(1,$state)";
        cmd.Parameters.AddWithValue("$state",JsonSerializer.Serialize(value,json));
        cmd.ExecuteNonQuery();
    }
    static void SetStage(SqliteConnection db,int value,SqliteTransaction? tx=null)
    {
        using var cmd=db.CreateCommand();
        cmd.Transaction=tx;
        cmd.CommandText="UPDATE progress SET stage=max(stage,$stage) WHERE id=1";
        cmd.Parameters.AddWithValue("$stage",value);
        cmd.ExecuteNonQuery();
    }

    public List<Round> History()=>ReadRounds(null);
    static string Month(Round round)=>round.Date.ToString("yyyy-MM",CultureInfo.InvariantCulture);
    List<Round> ReadRounds(string? month)
    {
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText=month==null ? "SELECT payload FROM rounds ORDER BY rowid DESC" :
            "SELECT payload FROM rounds WHERE substr(json_extract(payload,'$.date'),1,7)=$month ORDER BY rowid DESC";
        if(month!=null) cmd.Parameters.AddWithValue("$month",month);
        using var rd=cmd.ExecuteReader();
        List<Round> rows=[];
        while(rd.Read()) rows.Add(JsonSerializer.Deserialize<Round>(rd.GetString(0),json)!);
        return rows;
    }

    public void Save(Round round,int? stage=null)
    {
        using var db=Open();
        using(var tx=db.BeginTransaction())
        {
            using var cmd=db.CreateCommand();
            cmd.Transaction=tx;
            cmd.CommandText="INSERT OR IGNORE INTO rounds VALUES($id,$data)";
            cmd.Parameters.AddWithValue("$id",round.Id.ToString());
            cmd.Parameters.AddWithValue("$data",JsonSerializer.Serialize(round,json));
            if(cmd.ExecuteNonQuery()>0 && round.NextCourse!=null) SaveCourse(db,round.NextCourse,tx);
            if(stage!=null) SetStage(db,stage.Value,tx);
            tx.Commit();
        }
        try { WriteLogs(ReadRounds(Month(round))); Warning=null; }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or SqliteException or JsonException)
        {
            diagnostic.LogWarning(new EventId(2,"TrainingLogWriteFailed"),"Log unavailable");
            Warning=new LocalizedMessage("save.logs");
        }
    }
    static void Write(string path,string content)
    {
        var temp=path+"."+Guid.NewGuid()+".tmp";
        File.WriteAllText(temp,content);
        File.Move(temp,path,true);
    }
    void WriteLogs(List<Round> rows)
    {
        Directory.CreateDirectory(logs);
        foreach(var month in rows.AsEnumerable().Reverse().GroupBy(Month))
            Write(Path.Combine(logs,month.Key+".jsonl"),string.Join("\n",month.Select(r=>
                JsonSerializer.Serialize(new {r.Id,r.Date,r.Mode,r.Review,r.Stage,r.Focus,r.Total,r.Correct,
                    r.SpeedChars,r.Missing,r.Extra,r.Skips,r.ActiveMs,r.RepairMs,r.Repairs,r.Backspaces,
                    r.PauseMs,r.AbandonedMs,r.Keys.Count,r.Pairs,r.Rules,r.Interrupted,r.Version,r.Wpm,r.Accuracy,
                    r.Score,r.BestStreak,r.AppVersion,r.InputModel,r.LessonSize,summary=Summary([r])},json)))+"\n");
    }
    record KeySummary(string Key,int Count,int Errors,long? MedianMs,Dictionary<string,int> Mistakes);
    static KeySummary[] Summary(IEnumerable<Round> rows)=>rows.SelectMany(r=>r.Keys)
        .GroupBy(p=>p.Key).Select(g=>{
            var samples=g.SelectMany(p=>p.Value).ToArray();
            var gaps=samples.Where(x=>x.Gap!=null).Select(x=>x.Gap).Order().ToArray();
            return new KeySummary(g.Key,samples.Length,samples.Count(x=>!x.Correct),
                gaps.Length>0?gaps[gaps.Length/2]:null,
                samples.Where(x=>x.Mistake!=null).GroupBy(x=>x.Mistake!).ToDictionary(x=>x.Key,x=>x.Count()));
        }).ToArray();

    static Dictionary<string,int> Pairs(IEnumerable<Round> rows)=>rows.SelectMany(r=>r.Pairs)
        .GroupBy(p=>p.Key).OrderByDescending(g=>g.Sum(p=>p.Value))
        .ToDictionary(g=>g.Key,g=>g.Sum(p=>p.Value));
    static string Cell(string text)=>text.Replace("|","\\|").Replace("<","&lt;").Replace(">","&gt;");

    public void Export() => ExportReport(7);

    public string ExportReport(int days=7)
    {
        var rows=History();
        WriteLogs(rows);
        var now=clock.GetUtcNow();
        var localToday=DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var windowRows=days<=1
            ? rows.Where(r=>!r.Interrupted &&
                DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(r.Date,clock.LocalTimeZone).DateTime)==localToday).ToList()
            : rows.Where(r=>!r.Interrupted && r.Date>=now.AddDays(-days) && r.Date<=now).ToList();
        var recent=windowRows.Where(r=>r.InputModel==InteractionModels.CharBlock).ToList();
        int legacyCount=windowRows.Count-recent.Count;
        string title=days<=1?T("time.today"):T("time.recent", days);
        string fileName=days<=1?"today.md":days==7?"weekly.md":"monthly.md";
        var report=new StringBuilder(T("report.intro", title));
        if(legacyCount>0) report.AppendLine(T("report.legacy", legacyCount));
        if(recent.Count==0) report.AppendLine(T("report.empty"));
        foreach(var mode in recent.GroupBy(r=>r.Mode))
        {
            report.AppendLine(T("report.header", ModeName(mode.Key)));
            foreach(var r in mode) report.AppendLine($"{r.Date:MM-dd HH:mm} | {(r.Review ? T("history.review") : T("history.practice"))} | {r.Correct}/{r.Total} | {r.Wpm:F1} | {r.Skips} | {r.ActiveMs/1000d:F1}");
            report.AppendLine(T("report.keys"));
            foreach(var k in Summary(mode).OrderByDescending(k=>k.Errors))
            {
                string mistakes=string.Join(T("list.separator"),k.Mistakes.Select(m=>$"{Cell(m.Key)} × {m.Value}"));
                report.AppendLine($"{Cell(k.Key)} | {k.Count} | {k.Errors} | {k.MedianMs?.ToString()??"—"} | {mistakes}");
            }
            report.AppendLine(T("report.pairs"));
            var pairs=Pairs(mode);
            if(pairs.Count==0) report.AppendLine(T("report.none"));
            foreach(var p in pairs) report.AppendLine($"- {Cell(p.Key)} × {p.Value}");
        }
        string content=report.ToString();
        Write(Path.Combine(Root,"Reports",fileName),content);
        Write(Path.Combine(Root,"AI","weaknesses.json"),JsonSerializer.Serialize(recent.GroupBy(r=>r.Mode)
            .Select(g=>new {mode=g.Key,inputModel=InteractionModels.CharBlock,days,keys=Summary(g),pairs=Pairs(g)}),json));
        Warning=null;
        return content;
    }

    record Plan(int Version,string PlanId,string[] Targets,string[] ExerciseIds,string Mode="drill");
    record Bank(int Version,string PlanId,Item[] Exercises);
    record Item(string Id,string Text,bool Review);
    public Lesson[] Import(string allowed)
    {
        string aiDir=Path.Combine(Root,"AI");
        string[] required=["training_plan.json","exercises.json"];
        var missing=required.Where(f=>!File.Exists(Path.Combine(aiDir,f))).ToArray();
        if(missing.Length>0)
            throw new InvalidDataException(
                T("import.missing", string.Join(T("list.separator"), missing), aiDir));
        TDocument Load<TDocument>(string name) where TDocument:class
        {
            var file=new FileInfo(Path.Combine(aiDir,name+".json"));
            if(file.Length>256000)
                throw new InvalidDataException(T("import.size", file.Name, file.Length / 1024, aiDir));
            try
            {
                return JsonSerializer.Deserialize<TDocument>(File.ReadAllText(file.FullName),json)
                    ??throw new InvalidDataException(T("import.empty", file.Name, aiDir));
            }
            catch(JsonException)
            {
                throw new InvalidDataException(T("import.json", file.Name, aiDir));
            }
        }
        var plan=Load<Plan>("training_plan");
        var bank=Load<Bank>("exercises");
        if(plan.Mode is not ("drill" or "english")) throw new InvalidDataException(T("import.mode"));
        bool english=plan.Mode=="english";
        if(plan.Version!=1 || bank.Version!=1 || string.IsNullOrWhiteSpace(plan.PlanId) || plan.PlanId!=bank.PlanId ||
            plan.ExerciseIds is not {Length:>=2 and <=100} || plan.Targets is not {Length:>0 and <=20} ||
            plan.Targets.Any(string.IsNullOrWhiteSpace) || bank.Exercises==null || bank.Exercises.Any(x=>x==null))
            throw new InvalidDataException(T("import.plan"));
        var items=bank.Exercises.ToDictionary(e=>e.Id);
        var lessons=new List<Lesson>();
        foreach(var id in plan.ExerciseIds)
        {
            if(!items.TryGetValue(id,out var item) || string.IsNullOrWhiteSpace(item.Text) || item.Text.Length>140 ||
                item.Text.Any(c=>english ? c is <' ' or >'~' : !allowed.Contains(c) && c!=' ') ||
                item.Text.Split(' ').Any(w=>w.Length>32))
                throw new InvalidDataException(T("import.exercise"));
            var text=string.Join(" ",item.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries));
            if(lessons.Any(l=>l.Text==text)) throw new InvalidDataException(T("import.duplicate"));
            lessons.Add(new("专项",text,false,item.Review,Reason:new LocalizedMessage("reason.local"),MaterialId:id));
        }
        foreach(bool review in new[]{true,false})
            if(plan.Targets.Any(t=>!lessons.Any(l=>l.Review==review && l.Text.Contains(t,
                english?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal))))
                throw new InvalidDataException(T("import.targets"));
        return lessons.ToArray();
    }
}
