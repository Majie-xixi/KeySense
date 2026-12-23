using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using KeySense.Core;

namespace KeySense.App;

public partial class MainWindow
{
    readonly List<(Border Frame,TextBlock Key,Border Bar,TextBlock Rank)> cells=[];
    static readonly Brush Blue=Paint("#90C9FF"),Gold=Paint("#FFCA83"),Pale=Paint("#667384");
    bool boardOpen;
    string lastAnnouncement="";
    WindowState priorWindow;
    // Purely visual inactivity debounce, independent of the training clock.
    readonly DispatcherTimer reveal=new(){Interval=TimeSpan.FromMilliseconds(1600)};
    bool dimmed;
    void DimHeader()
    {
        if(model.State is not {Live:not null,Result:null,Paused:false,Idle:false} ||
            model.State.Live.Correcting || Overlay.IsVisible || Trainer.Unsaved) return;
        reveal.Stop();
        reveal.Start();
        if(dimmed) return;
        dimmed=true;
        Fade(Navigation,.22); Fade(HistoryButton,.22); Fade(Daily,.25);
        Fade(MetricsPanel,.52); Fade(HeatPanel,.55);
    }
    void RestoreHeader()
    {
        if(!dimmed) return;
        reveal.Stop();
        dimmed=false;
        foreach(var item in new UIElement[]{Navigation,HistoryButton,Daily,MetricsPanel,HeatPanel}) Fade(item,1);
    }
    static void Fade(UIElement item,double target)=>item.BeginAnimation(OpacityProperty,
        new DoubleAnimation(item.Opacity,target,TimeSpan.FromMilliseconds(190)));
    string BoardPreference=>Path.Combine(Trainer.DirectoryPath,"Config","show-keyboard.txt");
    void InitializeStreamView()
    {
        reveal.Tick+=(_,_)=>RestoreHeader();
        if(model.State.Live?.Course is {} initial)
        {
            for(int n=6;n<=initial.Order.Length;n++)
                StartLevel.Items.Add($"{char.ToUpperInvariant(initial.Order[n-1])}    ·    已开放 {n} 键     {initial.Order[..n].ToUpperInvariant()}");
            StartLevel.SelectedIndex=0;
        }
        VersionLabel.Text=$"F11 全屏    ·    v{typeof(App).Assembly.GetName().Version?.ToString(3)}";
        try { boardOpen=File.Exists(BoardPreference) && File.ReadAllText(BoardPreference)=="1"; }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException) { boardOpen=false; }
        for(int i=0;i<26;i++)
        {
            var key=new TextBlock{Text=((char)('A'+i)).ToString(),FontSize=18,
                FontFamily=new FontFamily("Consolas"),HorizontalAlignment=HorizontalAlignment.Center};
            var bar=new Border{Height=4,CornerRadius=new(2),HorizontalAlignment=HorizontalAlignment.Left};
            var track=new Border{Width=24,Height=4,CornerRadius=new(2),Background=Home,Child=bar,Margin=new(0,7,0,0)};
            var cell=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            cell.Children.Add(key);
            var rank=new TextBlock{FontFamily=new FontFamily("Consolas"),FontSize=11,HorizontalAlignment=HorizontalAlignment.Center,
                Foreground=Pale,Margin=new(0,1,0,0)};
            cell.Children.Add(track);
            cell.Children.Add(rank);
            var frame=new Border{Child=cell,Margin=new(2),CornerRadius=new(8)};
            Heat.Children.Add(frame);
            cells.Add((frame,key,bar,rank));
        }
    }

    void ToggleBoard()
    {
        boardOpen=!boardOpen;
        Render();
        if(Trainer.IsTest) return;
        try { File.WriteAllText(BoardPreference,boardOpen?"1":"0"); }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException)
        {Notice.Text="键盘偏好未保存，本次选择仍然生效"; }
    }

    void ToggleFullscreen()
    {
        if(WindowStyle!=WindowStyle.None)
        {
            priorWindow=WindowState;
            WindowState=WindowState.Normal;
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;
            WindowState=WindowState.Maximized;
        }
        else
        {
            WindowState=WindowState.Normal;
            WindowStyle=WindowStyle.SingleBorderWindow;
            ResizeMode=ResizeMode.CanResize;
            WindowState=priorWindow;
        }
    }

    void StreamMetrics(LiveStats live)
    {
        Points.Text=live.Score.ToString("N0");
        Combo.Text=live.Streak.ToString();
        Fill.Width=736*Math.Clamp(live.TodayMs/(live.DailyMinutes*60000d),0,1);
        DailyText.Text=$"{live.TodayMs/60000:00}:{live.TodayMs/1000%60:00} / {live.DailyMinutes} 分钟    ·    连续 {live.Days} 天";
        if(Trainer.IsTest) DailyText.Text="测试模式  ·  不计入今日目标";
    }

    bool RenderStream(Snapshot s)
    {
        var live=s.Live;
        bool stream=live!=null;
        bool active=stream && !s.Paused && s.Result==null;
        var course=live?.Course;
        Advance.Visibility=RollBack.Visibility=CourseStatus.Visibility=Show(course!=null);
        if(course!=null) RenderCourse(course,s.Lesson.Focus);
        else lastAnnouncement="";
        AdvanceToast.Visibility=Show(course!=null && active);
        Lane.Visibility=Show(active);
        Classic.Visibility=Show(!active);
        Daily.Visibility=HeatPanel.Visibility=ComboPanel.Visibility=PointsPanel.Visibility=Show(stream);
        ClassicTitle.Visibility=Restart.Visibility=Show(!stream);
        KeysToggle.Visibility=Show(stream);
        KeysToggle.Content=boardOpen?"隐藏键盘":"显示键盘";
        Board.Visibility=Show(!stream || boardOpen);
        Next.Content=stream?"再练一次  Enter":"下一轮  Enter";
        EndRun.Visibility=Show(stream && s.Result==null);
        if(!active || s.Idle || live!.Correcting || Trainer.Unsaved) RestoreHeader();
        Guide.HorizontalAlignment=stream?HorizontalAlignment.Center:HorizontalAlignment.Left;
        Guide.Margin=stream?new Thickness(0,0,0,16):new Thickness(0,0,90,16);
        if(live==null) return false;
        if(!Trainer.Saving && Trainer.Notice=="")
            Notice.Text="空格提交   ·   Tab 跳词   ·   Esc 暂停   ·   速度按最近 30 秒有效时间计算";
        string focus=s.Lesson.Focus;
        for(int i=0;i<26;i++)
        {
            var (frame,key,bar,rank)=cells[i];
            char letter=(char)('a'+i);
            bool locked=course!=null && !course.Allowed.Contains(letter);
            rank.Visibility=locked?Visibility.Visible:course!=null?Visibility.Hidden:Visibility.Collapsed;
            rank.Text=locked?$"#{course!.Order.IndexOf(letter)+1}":"";
            int level=live.Heat[i];
            var color=level switch {0=>Pale,<60=>Red,<75=>Gold,<98=>Lime,_=>Blue};
            if(course!=null) color=locked?Pale:course.Mastered.Contains(letter)?Lime:Light;
            bool target=i==focus[0]-'a';
            key.Foreground=target?Ink:color;
            frame.Background=target?Lime:Brushes.Transparent;
            bar.Background=target?Blue:color;
            bar.Width=locked?0:24*level/100d;
            frame.ToolTip=locked?$"第 {course!.Order.IndexOf(letter)+1} 个开放":$"{key.Text}   熟练度 {level}%";
        }
        FocusLabel.Text=$"重点键  {focus.ToUpperInvariant()}     ·     {FingerName(focus.ToUpperInvariant())}     ·     熟练度 {live.Heat[focus[0]-'a']}%";
        if(Trainer.IsTest) Notice.Text="测试模式   ·   不写入训练记录、目标或解锁进度";
        Count.Text="";
        if(s.Result!=null)
        {
            Prompt.Inlines.Add(new Run("训练完成"){Foreground=Lime,FontFamily=FontFamily});
            Entry.Inlines.Add(new Run($"完成 {live.Words} 词    ·    得分 {live.Score}    ·    最长连对 {live.Best}    ·    跳过 {s.Result.Skips} 词")
                {FontFamily=FontFamily,FontSize=18});
            Guide.Text=Trainer.IsTest?"测试结束，未写入正式记录":live.Best>live.PreviousBest?"刷新最长连对纪录！按 Enter 继续":"已保存本次训练，按 Enter 开始新一轮";
            if(Trainer.Unsaved || Trainer.Saving) Guide.Text=Notice.Text;
            Highlight("");
            return true;
        }
        if(s.Paused) return false;
        DrawLane(s,live);
        return true;
    }

    void RenderCourse(CourseView p,string focus)
    {
        string announcement=p.Announcement==""?"":p.Announcement+focus;
        if(announcement!="" && announcement!=lastAnnouncement)
        {
            ToastText.Text=$"{(p.Announcement=="解锁"?"新键已解锁":"薄弱键复习")}   {focus.ToUpperInvariant()}    ·    {FingerName(focus.ToUpperInvariant())}";
            AdvanceToast.BeginAnimation(OpacityProperty,null);
            AdvanceToast.Opacity=1;
            AdvanceToast.BeginAnimation(OpacityProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(350))
                {BeginTime=TimeSpan.FromSeconds(2.5)});
        }
        lastAnnouncement=announcement;
        int n=p.Allowed.Length;
        Advance.IsEnabled=n<26;
        RollBack.IsEnabled=n>6;
        Advance.Content=n==26?"全部开放":$"解锁下一键   {char.ToUpperInvariant(p.Order[n])}";
        SampleFill.Width=90*p.Samples/60d;
        string speed=p.Speed?.ToString("0%")??"—";
        string accuracy=p.Samples==0?"—":p.Accuracy.ToString("0.0%");
        CourseInfo.Text=$"{p.Samples}/60    ·    首击 {accuracy} / {p.RequiredAccuracy:0%}    ·    相对速度 {speed} / {p.RequiredSpeed:0%}    ·    {n}/26 键";
        CourseInfo.ToolTip="提交单词后更新。首击与相对速度均达标后，下一组自动解锁。";
    }

    void DrawLane(Snapshot s,LiveStats live)
    {
        var list=s.Lesson.Text.Split(' ');
        var prior=live.Previous;
        if(prior.Length>0) prior+=" ";
        if(prior.Length>20) prior=prior[^20..];
        string tail=" "+string.Join(' ',list.Skip(s.Index+1).Concat(live.Upcoming.Split(' ')));
        StreamText.Inlines.Clear();
        void Put(string value,Brush brush,bool selected=false)
        {
            var run=new Run(value){Foreground=brush};
            if(selected) run.Background=Home;
            StreamText.Inlines.Add(run);
        }
        Put(prior,Pale);
        int pos=Math.Min(s.TargetIndex,s.Word.Length);
        for(int i=0;i<s.Caret;i++) Put(s.Typed[i].ToString(),s.Good[i]?Lime:Red);
        if(live.Correcting)
        {
            for(int i=s.Caret;i<s.Typed.Length;i++)
                Put(s.Typed[i].ToString(),s.Good[i]?Lime:Red,i==s.Caret && s.Selected);
        }
        else for(int i=pos;i<s.Word.Length;i++)
        {
            int typed=s.Caret+i-pos;
            bool bad=typed<s.Typed.Length && !s.Good[typed];
            Put(s.Word[i].ToString(),bad?Red:typed<s.Typed.Length?Lime:Light,i==pos);
        }
        Put(tail[..Math.Min(32,tail.Length)],Muted);
        var glyph=new FormattedText("M",System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,new Typeface(StreamText.FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),
            StreamText.FontSize,Light,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        Canvas.SetLeft(StreamText,291-(prior.Length+s.Caret)*glyph.Width);
        string next=pos>=s.Word.Length?"Space":s.Word[pos].ToString().ToUpperInvariant();
        Highlight(next);
        if(live.Correcting && !s.Idle)
        {
            bool fixedWord=live.CorrectionComplete;
            Guide.Foreground=fixedWord?Lime:Gold;
            string step=fixedWord?"已改对，空格继续":s.Hint!=""?s.Hint:"仍有错误，按空格定位";
            Guide.Text=$"目标词  {s.Word}    ·    {step}    ·    纠错不扣分";
            return;
        }
        Guide.Foreground=s.Hint!=""?Red:Muted;
        Guide.Text=s.Idle?"已自动暂停，输入即可恢复":s.Hint!=""?$"{s.Hint}    ·    目标 {s.Word}":
            s.Good.Any(ok=>!ok)?$"目标词   {s.Word}    ·    可继续输入，空格检查":
            next=="Space"?"按空格继续":$"{FingerName(next)}   ·   {next}";
    }
}
