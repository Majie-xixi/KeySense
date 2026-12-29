namespace KeySense.Core;

public static class InteractionModels
{
    public const string WordEdit = "word-edit";
    public const string CharBlock = "char-block";
}

public record Lesson(string Mode, string Text, bool Drill=false, bool Review=false,
    string Focus="", int Stage=0, LocalizedMessage? Reason=null, string MaterialId="", int[]? WordIds=null,
    bool TrailingSpace=false);
public record Input(string Key);
public record Settings(double Threshold=.95, int Samples=30, int IdleSeconds=5, int DailyMinutes=15,
    double CourseAccuracy=.95, double CourseSpeed=.60, bool AllowBackspace=false,
    bool Endless=false, int LessonWords=25)
{
    public bool Valid => Threshold is >=.85 and <=1 && Samples is >=10 and <=100 && IdleSeconds is >=2 and <=120 &&
        DailyMinutes is >=1 and <=240 && CourseAccuracy is >=.8 and <=1 && CourseSpeed is >0 and <=1 &&
        LessonWords is >=5 and <=100;
}
public record Stroke(bool Correct, long? Gap, string? Mistake);
public record PairTiming(long Milliseconds, int Count);
public record Round(Guid Id, DateTimeOffset Date, string Mode, bool Review, int Stage,
    string Focus, string MaterialId, int Total, int Correct, int SpeedChars,
    int Missing, int Extra, int Skips, long ActiveMs, long RepairMs, int Repairs,
    int Backspaces, long PauseMs, long AbandonedMs, Dictionary<string,List<Stroke>> Keys,
    Dictionary<string,int> Pairs, Settings Rules, bool Interrupted=false, int Version=1, int[]? WordIds=null,
    int Score=0, int BestStreak=0, string? AppVersion=null, CourseState? NextCourse=null,
    string InputModel=InteractionModels.WordEdit, int? LessonSize=null,
    Dictionary<string,PairTiming>? Timings=null, LessonSummary? Settlement=null)
{
    // Older records didn't distinguish endless batches from segmented lessons.
    public bool CountsAsLesson() => !Interrupted && InputModel==InteractionModels.CharBlock &&
        Mode is "渐进" or "连续" && (LessonSize??Rules.LessonWords)>0 && Skips*5<=(LessonSize??Rules.LessonWords);
    public double Accuracy => Total==0 ? 0 : Correct/(double)Total;
    public double Wpm => ActiveMs<=0 ? 0 : SpeedChars*12000.0/ActiveMs;
}
public record CourseState(int Level,string Focus,bool Fresh=true);
public record CourseView(string Allowed,string Order,int Samples,double Accuracy,double? Speed,
    double RequiredAccuracy,double RequiredSpeed,string Mastered,string Announcement,string Focus="");
public record LessonSummary(
    int Words,
    double Wpm,
    double Accuracy,
    int Score,
    int BestStreak,
    int Skips,
    long ActiveMs,
    double? WpmDelta,
    double? AccuracyDelta,
    string FocusKey,
    int FocusHeatBefore,
    int FocusHeatAfter,
    int TodayLessons,
    int DailyGoalLessons,
    string Announcement,
    string NextFocus,
    int? ScoreDelta,
    string? WeakTarget,
    bool Counted,
    bool HasFocusHeat=true);
public record LessonBaseline(int[] Heat,CourseView? Course);
public record LiveStats(int Score,int Streak,int Best,long TodayMs,int DailyMinutes,int[] Heat,
    string Upcoming,int Words,int PreviousBest,int Days,
    LessonBaseline Baseline,long SettledTodayMs,IReadOnlyDictionary<int,int> SkippedPrefixes,bool Started,
    int AccuracySamples,int AccuracyHits,CourseView? Course=null,
    bool Endless=false,int LessonWords=0,int TodayLessons=0,LessonSummary? LastSummary=null,
    Round? KeyboardReview=null);
public record Snapshot(Lesson Lesson,int Index,string Word,string Typed,int Caret,
    bool Paused,bool Idle,string Hint,int TargetIndex,double Accuracy,double Wpm,long ActiveMs,
    Round? Result,LiveStats? Live=null,bool ExpectingSpace=false,string? WrongKey=null,int WrongPulse=0,
    int AccuracySamples=0,int AccuracyHits=0);
public interface ISession
{
    Snapshot Read();
    void Send(Input input);
}
public interface IStore
{
    List<Round> History();
    void Save(Round round,int? stage=null);
    int Stage {get;set;}
    CourseState? Course {get;set;}
    bool Endless {get;set;}
    Settings Settings {get;}
    string Root {get;}
    LocalizedMessage? Warning {get;}
    Lesson[] Import(string allowed);
    void Export();
    string ExportReport(int days=7);
}

public interface ITrainer
{
    string? DrillKeys {get;}
    bool NeedsStart {get;}
    bool IsTest {get;}
    Snapshot Read();
    Task Dispatch(string action);
    Task<string> ExportReport(int days=7);
    IReadOnlyList<Round> History {get;}
    string Notice {get;}
    string NextKeys {get;}
    string Progress {get;}
    string DirectoryPath {get;}
    bool Saving {get;}
    bool Unsaved {get;}
}

public record ReleaseInfo(
    string Version,
    string Tag,
    string Notes,
    string AssetName,
    string DownloadUrl,
    string? Sha256Url,
    long SizeBytes,
    string HtmlUrl);

public record UpdateCheckResult(
    bool HasUpdate,
    string CurrentVersion,
    ReleaseInfo? Latest,
    string Message);

public interface IUpdater
{
    string CurrentVersion {get;}
    string ReleasesPageUrl {get;}
    Task<UpdateCheckResult> CheckAsync(CancellationToken ct=default);
    Task<string> DownloadAndVerifyAsync(ReleaseInfo release,IProgress<double>? progress=null,CancellationToken ct=default);
    void Discard(string stagingDir);
    void LaunchApplyAndRestart(string stagingDir,string targetDir,int currentPid);
}
