using KeySense.Core;
using KeySense.Engine;
using KeySense.Infrastructure;
using Xunit;

public sealed class ProgressTests
{
    readonly string root=Path.Combine(Path.GetTempPath(),"ks-"+Guid.NewGuid());
    [Fact] public void DueOnlyAfterPassedReview()
    {
        var a=Drill(20,false);
        Assert.DoesNotContain("到期",Coach.Priority([a],a.Date.AddDays(2)).why);
        var b=a with {Review=true};
        Assert.Contains("到期",Coach.Priority([b],b.Date.AddMinutes(10)).why);
        b.Keys["f"][0]=new(false,null,"g");
        Assert.DoesNotContain("到期",Coach.Priority([b],b.Date.AddDays(1)).why);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EnglishReviewIndependentOfDrill(int stage)
    {
        var clock=new Clock();
        var initial=Coach.Make("英文",0,[],new Random(123),clock.GetLocalNow());
        var session=new Session(initial,clock);
        foreach(char k in initial.Text) session.Send(new(k.ToString()));
        var db=new Store(root);
        db.Save(session.Read().Result!);
        var next=Coach.Make("英文",stage,db.History(),new Random(123),clock.GetLocalNow());
        Assert.True(next.Review);
        Assert.Empty(initial.Text.Split(' ').Intersect(next.Text.Split(' ')));
    }
    [Fact] public void MonthlyIsolation()
    {
        var db=new Store(root);
        db.Save(Drill(20,false) with {Date=DateTimeOffset.UnixEpoch});
        var log=Path.Combine(root,"Logs","training","1970-01.jsonl");
        File.SetLastWriteTimeUtc(log,DateTime.UnixEpoch);
        db.Save(Drill(20,false));
        Assert.Equal(DateTime.UnixEpoch,File.GetLastWriteTimeUtc(log));
        db.Export();
        Assert.NotEqual(DateTime.UnixEpoch,File.GetLastWriteTimeUtc(log));
    }
    [Fact] public async Task EnglishCourseAtFirstStage()
    {
        var db=new Store(root);
        File.WriteAllText(Path.Combine(root,"AI","training_plan.json"),
            """{"version":1,"mode":"english","planId":"x","targets":["pl"],"exerciseIds":["a","b"]}""");
        File.WriteAllText(Path.Combine(root,"AI","exercises.json"),
            """{"version":1,"planId":"x","exercises":[{"id":"a","text":"Please reply quickly.","review":false},{"id":"b","text":"\"Don't play!\"","review":true}]}""");
        var flow=new Trainer(db,new Clock());
        await flow.Dispatch("专项");
        Assert.Equal("Please reply quickly.",flow.Read().Lesson.Text);
    }
    [Fact] public void ReadableReport()
    {
        var db=new Store(root);
        var r=Drill(20,false);
        r.Pairs["pl"]=3;
        db.Save(r);db.Export();
        var md=File.ReadAllText(Path.Combine(root,"Reports","weekly.md"));
        Assert.Contains("pl",md);
        Assert.Contains("不推断实际使用的手指",md);
        Assert.DoesNotContain("{\"",md);
    }
    [Fact] public async Task FailedLogSurvivesSwitch()
    {
        var db=new Store(root);
        var log=Path.Combine(root,"Logs","training");
        Directory.Delete(log);
        File.WriteAllText(log,"private-marker");
        var trainer=new Trainer(db,new Clock());
        await trainer.Dispatch("指法");
        await trainer.Dispatch("f");
        await trainer.Dispatch("英文");
        Assert.Contains("日志写入失败",trainer.Notice);
        var diag=File.ReadAllText(Path.Combine(root,"Logs","application","events.log"));
        Assert.Contains("TrainingLogWriteFailed",diag);
        Assert.DoesNotContain(root,diag);
        Assert.DoesNotContain("private-marker",diag);
    }
    [Fact] public void ReportClock()
    {
        var db=new Store(root,new FixedClock());
        var day=DateTimeOffset.UnixEpoch.AddDays(20);
        foreach(int offset in new[]{-8,-7,0,1})
            db.Save(Drill(20,false) with {Date=day.AddDays(offset),Mode="day"+offset});
        db.Export();
        var md=File.ReadAllText(Path.Combine(root,"Reports","weekly.md"));
        Assert.Contains("day-7",md);
        Assert.Contains("day0",md);
        Assert.DoesNotContain("day-8",md);
        Assert.DoesNotContain("day1",md);
    }
    sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()=>DateTimeOffset.UnixEpoch.AddDays(20);
    }
    [Fact] public void ProgressMatchesRule()
    {
        var first=Drill(15,false);
        var reasons=Coach.UnlockReasons([first],0,new());
        Assert.Contains(reasons,x=>x.Contains("15"));
        Assert.Contains(reasons,x=>x.Contains("复测"));
        Assert.Empty(Coach.UnlockReasons([Drill(15,true),first],0,new()));
    }
    static Round Drill(int length,bool review)
    {
        var t=new Clock();
        var s=new Session(new("指法",new string('f',length),true,review,"f",0,MaterialId:review?"b":"a"),t);
        for(int i=0;i<length;i++){t.Ms+=2500;s.Send(new("f"));}
        return s.Read().Result!;
    }
    [Fact] public void SlowUnlock()
    {
        var a=Drill(15,false);
        Assert.False(Coach.Unlock([Drill(14,true),a],0,new()));
        Assert.True(Coach.Unlock([Drill(15,true),a],0,new()));
        Assert.False(Coach.Unlock([Drill(15,true) with {MaterialId="a"},a],0,new()));
        Assert.False(Coach.Unlock([Drill(15,false),a],0,new()));
    }
    [Fact] public void SaveOnce()
    {
        var db=new Store(root);
        var r=Drill(20,false);
        db.Save(r); db.Save(r); db.Stage=2;
        var other=new Store(root);
        Assert.Equal(2,other.Stage);
        Assert.Single(other.History());
        Assert.Single(File.ReadAllLines(Directory.GetFiles(root,"*.jsonl",SearchOption.AllDirectories).Single()));
    }
    [Fact] public void BadCourse()
    {
        var db=new Store(root);
        File.WriteAllText(Path.Combine(root,"AI","training_plan.json"),"{");
        Assert.ThrowsAny<Exception>(()=>db.Import("fj"));
        Assert.NotEmpty(Coach.Make("指法",0,[],new Random(0),DateTimeOffset.UnixEpoch).Text);
    }
    [Fact] public void ThresholdIsInclusive()
    {
        var a=Drill(20,false);
        var b=Drill(20,true);
        foreach(var r in new[]{a,b}) r.Keys["f"][0]=new(false,null,"g");
        Assert.True(Coach.Unlock([a with {Correct=19},b with {Correct=19}],0,new()));
        b.Keys["f"][1]=new(false,null,"g");
        Assert.False(Coach.Unlock([a,b],0,new()));
    }
    [Fact] public void ValidCourse()
    {
        var db=new Store(root);
        File.WriteAllText(Path.Combine(root,"AI","training_plan.json"),
            """{"version":1,"planId":"demo","targets":["fj"],"exerciseIds":["a","b"]}""");
        File.WriteAllText(Path.Combine(root,"AI","exercises.json"),
            """{"version":1,"planId":"demo","exercises":[{"id":"a","text":"fj jf","review":false},{"id":"b","text":"jfj","review":true}]}""");
        var lessons=db.Import("fj");
        Assert.Equal(2,lessons.Length);
        Assert.True(lessons[1].Review);
        Assert.Throws<InvalidDataException>(()=>db.Import("f"));
    }

    [Fact] public void LegacyJsonDeserializesAsWordEditAndExcludedFromExport()
    {
        var db=new Store(root,new FixedClock());
        var day=DateTimeOffset.UnixEpoch.AddDays(20);
        var legacy=new Round(Guid.NewGuid(),day,"指法",false,0,"f","old-mat",
            20,20,20,0,0,0,10000,0,0,0,0,0,
            new(){["f"]=Enumerable.Repeat(new Stroke(true,200,null),20).ToList()},
            new(),new Settings(),Version:2);
        // Write raw v2 JSON without inputModel to simulate pre-refactor SQLite rows.
        using(var conn=new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(root,"Database","keysense.db")};Pooling=false"))
        {
            conn.Open();
            using var cmd=conn.CreateCommand();
            var raw=System.Text.Json.JsonSerializer.Serialize(new {
                legacy.Id,legacy.Date,legacy.Mode,legacy.Review,legacy.Stage,legacy.Focus,
                legacy.MaterialId,legacy.Total,legacy.Correct,legacy.SpeedChars,
                legacy.Missing,legacy.Extra,legacy.Skips,legacy.ActiveMs,legacy.RepairMs,
                legacy.Repairs,legacy.Backspaces,legacy.PauseMs,legacy.AbandonedMs,
                legacy.Keys,legacy.Pairs,legacy.Rules,legacy.Interrupted,legacy.Version
            },new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
            cmd.CommandText="INSERT INTO rounds VALUES($id,$data)";
            cmd.Parameters.AddWithValue("$id",legacy.Id.ToString());
            cmd.Parameters.AddWithValue("$data",raw);
            cmd.ExecuteNonQuery();
        }
        var loaded=db.History().Single();
        Assert.Equal(InteractionModels.WordEdit,loaded.InputModel);
        Assert.Equal("",Coach.Priority([loaded],day.AddDays(1)).key);
        Assert.False(Coach.Unlock([loaded,loaded with {Id=Guid.NewGuid(),Review=true,MaterialId="old-2"}],0,new()));
        db.Export();
        var md=File.ReadAllText(Path.Combine(root,"Reports","weekly.md"));
        Assert.Contains("已排除 1 轮旧交互模型",md);
        Assert.DoesNotContain("## 指法",md);
    }

    [Fact] public void DataLocationRejectsGitRepoAndAppDir()
    {
        string current=Path.Combine(root,"cur");
        string repo=Path.Combine(root,"fake-repo");
        Directory.CreateDirectory(Path.Combine(repo,".git"));
        string insideRepo=Path.Combine(repo,"sub");
        Assert.True(DataLocation.IsInsideGitRepo(insideRepo));
        Assert.Throws<InvalidDataException>(()=>DataLocation.ValidateTarget(current,insideRepo));

        string appDir=Path.Combine(root,"app");
        Directory.CreateDirectory(appDir);
        Assert.Throws<InvalidDataException>(()=>DataLocation.ValidateTarget(current,Path.Combine(appDir,"data"),appDir));
        Assert.Throws<InvalidDataException>(()=>DataLocation.ValidateTarget(current,current));
    }

    [Fact] public void InstallerMigratesOnceAndRespectsLaterDirectoryChanges()
    {
        string app=Path.Combine(root,"app"), old=Path.Combine(root,"old"), custom=Path.Combine(root,"custom");
        string pointer=Path.Combine(root,"pointer.txt"), target=Path.Combine(app,"Data");
        Directory.CreateDirectory(app);
        var db=new Store(old);
        db.Save(Drill(20,false));
        File.WriteAllText(Path.Combine(old,"AI","example.txt"),"demo");
        DataLocation.SelectExisting(old,pointer);
        Assert.Equal(old,DataLocation.InstalledRoot(app,root,pointer));
        File.WriteAllText(Path.Combine(app,"KeySense.install.ini"),"");
        Assert.Equal(target,DataLocation.InstalledRoot(app,root,pointer));
        Assert.Equal("demo",File.ReadAllText(Path.Combine(target,"AI","example.txt")));
        Assert.Single(new Store(target).History());
        Assert.Single(db.History());
        Assert.Equal(target,DataLocation.InstalledRoot(app,root,pointer));
        DataLocation.Migrate(target,custom,pointerFile:pointer,appDir:app);
        Assert.Equal(custom,DataLocation.InstalledRoot(app,root,pointer));
        Assert.Single(new Store(custom).History());
    }

    [Fact] public void FreshInstallKeepsDataOnReinstallAndRejectsGit()
    {
        string app=Path.Combine(root,"app"), old=Path.Combine(root,"old");
        string pointer=Path.Combine(old,"pointer.txt"), target=Path.Combine(app,"Data");
        Directory.CreateDirectory(app);
        File.WriteAllText(Path.Combine(app,"KeySense.install.ini"),"");
        Assert.Equal(target,DataLocation.InstalledRoot(app,old,pointer));
        new Store(target).Save(Drill(20,false));
        File.Delete(pointer);
        Assert.Equal(target,DataLocation.InstalledRoot(app,old,pointer));
        Assert.Single(new Store(target).History());
        Directory.CreateDirectory(Path.Combine(app,".git"));
        Assert.Throws<IOException>(()=>DataLocation.InstalledRoot(app,old,pointer));
    }

    [Fact] public void MissingCustomDatabaseCannotSilentlyStartFresh()
    {
        Directory.CreateDirectory(root);
        var pointer=Path.Combine(root,"pointer.txt");
        Assert.Equal(root,DataLocation.ResolveRoot(root,pointer));
        foreach(var value in new[]{Path.Combine(root,"offline"),"", "relative"})
        {
            File.WriteAllText(pointer,value);
            Assert.ThrowsAny<IOException>(()=>DataLocation.ResolveRoot(root,pointer));
        }
    }

    [Fact] public void DataLocationMigratesDatabaseAndResolvesPointer()
    {
        string src=Path.Combine(root,"src-data");
        string dst=Path.Combine(root,"dst-data");
        string pointer=Path.Combine(root,"pointer","data-root.txt");
        var db=new Store(src);
        db.Save(Drill(20,false));
        File.WriteAllText(Path.Combine(src,"Config","theme.txt"),"light");
        DataLocation.Migrate(src,dst,useExistingTarget:false,pointerFile:pointer);
        Assert.Equal(Path.GetFullPath(dst),DataLocation.ResolveRoot(defaultRoot:src,pointerFile:pointer));
        var migrated=new Store(dst);
        Assert.Single(migrated.History());
        Assert.Equal("light",File.ReadAllText(Path.Combine(dst,"Config","theme.txt")));
    }

    [Fact] public void ExportReportFiltersToday7And30Days()
    {
        var db=new Store(root,new FixedClock());
        var day=DateTimeOffset.UnixEpoch.AddDays(20);
        db.Save(Drill(20,false) with {Date=day,Mode="today"});
        db.Save(Drill(20,false) with {Date=day.AddDays(-5),Mode="week"});
        db.Save(Drill(20,false) with {Date=day.AddDays(-20),Mode="month"});
        db.Save(Drill(20,false) with {Date=day.AddDays(-40),Mode="old"});

        string todayMd=db.ExportReport(1);
        Assert.Contains("today",todayMd);
        Assert.DoesNotContain("week",todayMd);
        Assert.True(File.Exists(Path.Combine(root,"Reports","today.md")));

        string weekMd=db.ExportReport(7);
        Assert.Contains("today",weekMd);
        Assert.Contains("week",weekMd);
        Assert.DoesNotContain("month",weekMd);
        Assert.True(File.Exists(Path.Combine(root,"Reports","weekly.md")));

        string monthMd=db.ExportReport(30);
        Assert.Contains("today",monthMd);
        Assert.Contains("week",monthMd);
        Assert.Contains("month",monthMd);
        Assert.DoesNotContain("old",monthMd);
        Assert.True(File.Exists(Path.Combine(root,"Reports","monthly.md")));
    }

    [Fact] public void ImportErrorNamesMissingFilesAndAiDirectory()
    {
        var db=new Store(root);
        var ex=Assert.Throws<InvalidDataException>(()=>db.Import("fj"));
        Assert.Contains("training_plan.json",ex.Message);
        Assert.Contains("exercises.json",ex.Message);
        Assert.Contains(Path.Combine(root,"AI"),ex.Message);
    }
}

