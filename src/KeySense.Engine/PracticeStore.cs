using KeySense.Core;
namespace KeySense.Engine;

// The test session can read course inputs, but all mutations stay in memory.
internal sealed class PracticeStore(IStore source) : IStore
{
    public List<Round> History()=>[];
    public void Save(Round round,int? stage=null)
    {
        if(stage.HasValue) Stage=stage.Value;
        if(round.NextCourse!=null) Course=round.NextCourse;
    }
    public int Stage {get;set;}=source.Stage;
    public CourseState? Course {get;set;}=source.Course;
    public bool Endless {get;set;}=source.Endless;
    public Settings Settings=>source.Settings;
    public string Root=>source.Root;
    public LocalizedMessage? Warning=>null;
    public Lesson[] Import(string allowed)=>source.Import(allowed);
    public void Export(){}
    public string ExportReport(int days=7)=>"";
}
