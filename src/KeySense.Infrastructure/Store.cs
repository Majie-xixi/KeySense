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
    public string? Warning {get;private set;}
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
        if((long)cmd.ExecuteScalar()!>1) throw new InvalidDataException("数据库版本较新，请升级 KeySense");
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
            Warning="配置无效，已采用默认参数";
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
                Warning="连续流偏好未保存，本次切换仍然生效";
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
            Warning="成绩已保存，日志写入失败。请检查目录后重新导出";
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
        string title=days<=1?"今天":$"最近 {days} 天";
        string fileName=days<=1?"today.md":days==7?"weekly.md":"monthly.md";
        var report=new StringBuilder($"# KeySense · {title}\n\n请区分训练与复测，结合样本量指出两个弱项，安排 10 分钟训练和换题复测。样本不足时说明原因，不推断实际使用的手指。\n");
        if(legacyCount>0) report.AppendLine($"\n注：已排除 {legacyCount} 轮旧交互模型（word-edit）记录，避免新旧口径混算。");
        if(recent.Count==0) report.AppendLine("\n所选时间范围内暂无新交互模型（char-block）的已完成训练记录。\n");
        foreach(var mode in recent.GroupBy(r=>r.Mode))
        {
            report.AppendLine($"\n## {mode.Key}\n\n日期 | 类型 | 首击正确 | WPM | 跳过 | 有效秒\n---|---|---|---|---|---");
            foreach(var r in mode) report.AppendLine($"{r.Date:MM-dd HH:mm} | {(r.Review?"复测":"训练")} | {r.Correct}/{r.Total} | {r.Wpm:F1} | {r.Skips} | {r.ActiveMs/1000d:F1}");
            report.AppendLine("\n### 按键统计\n\n按键 | 样本 | 首错 | 间隔中位数（毫秒） | 误按及次数\n---|---:|---:|---:|---");
            foreach(var k in Summary(mode).OrderByDescending(k=>k.Errors))
            {
                string mistakes=string.Join("、",k.Mistakes.Select(m=>$"{Cell(m.Key)} × {m.Value}"));
                report.AppendLine($"{Cell(k.Key)} | {k.Count} | {k.Errors} | {k.MedianMs?.ToString()??"—"} | {mistakes}");
            }
            report.AppendLine("\n### 慢组合与易错组合\n\n以下次数合并统计失误和超过 450 毫秒的停顿，不能当作错误率。\n");
            var pairs=Pairs(mode);
            if(pairs.Count==0) report.AppendLine("暂无记录");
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
                $"缺少专项课程文件：{string.Join("、",missing)}\n\n" +
                $"请将 training_plan.json 和 exercises.json 放入目录：\n{aiDir}\n\n" +
                "要求：UTF-8 编码 JSON，单个文件不超过 250 KB。");
        T Load<T>(string name) where T:class
        {
            var file=new FileInfo(Path.Combine(aiDir,name+".json"));
            if(file.Length>256000)
                throw new InvalidDataException($"专项课程文件过大：{file.Name}（{file.Length / 1024} KB，上限 250 KB）\n\n目录：{aiDir}");
            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(file.FullName),json)
                    ??throw new InvalidDataException($"专项课程文件内容为空：{file.Name}\n\n目录：{aiDir}");
            }
            catch(JsonException)
            {
                throw new InvalidDataException($"专项课程文件 JSON 格式无效：{file.Name}\n\n目录：{aiDir}");
            }
        }
        var plan=Load<Plan>("training_plan");
        var bank=Load<Bank>("exercises");
        if(plan.Mode is not ("drill" or "english")) throw new InvalidDataException("不支持的专项模式");
        bool english=plan.Mode=="english";
        if(plan.Version!=1 || bank.Version!=1 || string.IsNullOrWhiteSpace(plan.PlanId) || plan.PlanId!=bank.PlanId ||
            plan.ExerciseIds is not {Length:>=2 and <=100} || plan.Targets is not {Length:>0 and <=20} ||
            plan.Targets.Any(string.IsNullOrWhiteSpace) || bank.Exercises==null || bank.Exercises.Any(x=>x==null))
            throw new InvalidDataException("计划版本、编号或目标不匹配");
        var items=bank.Exercises.ToDictionary(e=>e.Id);
        var lessons=new List<Lesson>();
        foreach(var id in plan.ExerciseIds)
        {
            if(!items.TryGetValue(id,out var item) || string.IsNullOrWhiteSpace(item.Text) || item.Text.Length>140 ||
                item.Text.Any(c=>english ? c is <' ' or >'~' : !allowed.Contains(c) && c!=' ') ||
                item.Text.Split(' ').Any(w=>w.Length>32))
                throw new InvalidDataException("题目缺失、过长或含未开放字符");
            var text=string.Join(" ",item.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries));
            if(lessons.Any(l=>l.Text==text)) throw new InvalidDataException("重复题目");
            lessons.Add(new("专项",text,false,item.Review,Reason:"本地导入课程",MaterialId:id));
        }
        foreach(bool review in new[]{true,false})
            if(plan.Targets.Any(t=>!lessons.Any(l=>l.Review==review && l.Text.Contains(t,
                english?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal))))
                throw new InvalidDataException("训练或复测未覆盖目标组合");
        return lessons.ToArray();
    }
}
