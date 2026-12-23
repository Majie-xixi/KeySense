using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Documents;
using System.Windows.Threading;
using System.Diagnostics;
using System.ComponentModel;
using KeySense.Core;

namespace KeySense.App;

public partial class MainWindow : Window
{
    readonly PracticeModel model;
    ITrainer Trainer=>model.Trainer;
    static SolidColorBrush Paint(string hex)
    {
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();return b;
    }
    static readonly Brush Lime=Paint("#C4F57A"), Ink=Paint("#141B23"), Light=Paint("#EEF2F6"),
        Muted=Paint("#95A1B6"), Red=Paint("#FF8696"), KeyBase=Paint("#242D39"), Home=Paint("#324054");
    readonly Dictionary<string,Border> caps=[];
    readonly DispatcherTimer timer=new(){ Interval=TimeSpan.FromMilliseconds(200) };
    bool closing;
    public MainWindow(PracticeModel vm)
    {
        InitializeComponent();
        model=vm; DataContext=vm;
        BuildKeyboard();
        InitializeStreamView();
        PreviewMouseMove+=(_,_)=>RestoreHeader();
        PreviewMouseDown+=(_,_)=>RestoreHeader();
        DataObject.AddPastingHandler(this,(_,args)=>{args.CancelCommand();RejectBatch();});
        vm.PropertyChanged+=(_,_)=>Render();
        PreviewKeyDown+=OnKey;
        PreviewTextInput+=OnText;
        Deactivated+=async (_,_)=>await Send("Blur");
        Closing+=BeforeClosing;
        timer.Tick+=(_,_)=>{
            var s=Trainer.Read();
            if(s.Idle!=model.State.Idle) model.Refresh();
            else Metrics(s);
        };
        timer.Start();
        Render();
    }
    async void BeforeClosing(object? sender,CancelEventArgs e)
    {
        if(closing) return;
        e.Cancel=true;
        if(Trainer.Saving) { closing=false; return; }
        if(Trainer.IsTest) await Send("Test");
        await Send("End");
        if(Trainer.Unsaved && MessageBox.Show("本轮尚未保存，仍要退出吗？","KeySense",MessageBoxButton.YesNo)!=MessageBoxResult.Yes) return;
        closing=true;
        timer.Stop();
        await Dispatcher.InvokeAsync(Close,DispatcherPriority.Background);
    }
    async Task Send(string action)
    {
        try { await model.Send(action); }
        catch(Exception ex)
        {
            MessageBox.Show(ex is System.IO.InvalidDataException?ex.Message:
                "操作未完成。请检查本地目录及课程文件格式。\n"+ex.GetType().Name,"KeySense");
            model.Refresh();
        }
    }
    async void OnText(object sender,TextCompositionEventArgs e)
    {
        if(Overlay.IsVisible || Welcome.IsVisible || e.Text.Length==0) return;
        e.Handled=true;
        if(e.Text.Length!=1 || e.Text[0] is <' ' or >'~')
        {
            RejectBatch();
            return;
        }
        // A handled KeyDown normally suppresses TextInput. Unicode simulators
        // may send only a TextInput space, which must also reach the engine.
        await Send(e.Text);
        DimHeader();
    }
    void RejectBatch()
    {
        RestoreHeader();
        if(!Trainer.Unsaved) Notice.Text="已忽略粘贴或非单键输入。请切换英文布局，逐键练习。";
    }
    async void OnKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.F11)
        {
            e.Handled=true;
            if(!e.IsRepeat) ToggleFullscreen();
            return;
        }
        if(Welcome.IsVisible) return;
        if(Overlay.IsVisible)
        {
            if(e.Key==Key.Escape){Overlay.Visibility=Visibility.Collapsed;e.Handled=true;}
            return;
        }
        var modifiers=System.Windows.Input.Keyboard.Modifiers;
        if((e.Key==Key.V && modifiers.HasFlag(ModifierKeys.Control)) ||
            (e.Key==Key.Insert && modifiers.HasFlag(ModifierKeys.Shift)))
        {
            e.Handled=true;
            RejectBatch();
            return;
        }
        string? key=e.Key switch
        {
            Key.Escape=>"Toggle", Key.Tab=>"Skip", Key.Back=>"\b", Key.Delete=>"Delete",
            Key.Space=>" ",Key.Enter=>"Enter",Key.Left=>"Left",Key.Right=>"Right",_=>null
        };
        if(key==null) return;
        e.Handled=true;
        if(!e.IsRepeat || e.Key==Key.Back) await Send(key);
        if(e.Key==Key.Space) DimHeader();
    }
    async void ClickAction(object sender,RoutedEventArgs e)
    {
        var action=(string)((Button)sender).Tag;
        switch(action)
        {
            case "Chosen":
                if(StartLevel.SelectedIndex>=0) await Send("Start:"+(StartLevel.SelectedIndex+6));
                return;
            case "Keyboard": ToggleBoard(); return;
            case "History":
                await Send("Pause");
                Rows.Text=Trainer.History.Count==0?"还没有训练记录，完成第一轮后回来看看。":
                    string.Join("\n",Trainer.History.Select(r=>
                    $"{r.Date:MM-dd HH:mm}     {(r.Mode=="连续"?"全键":r.Mode)} · {(r.Interrupted?"中断":r.Review?"复测":"训练")}      {r.Wpm:F1} WPM      {r.Accuracy:P1}     跳过 {r.Skips}     纠错 {r.RepairMs/1000d:F1} 秒"+
                    (r.Mode is "连续" or "渐进"?$"     +{r.Score} 分":"")+
                    (r.AppVersion!=null?$"     v{r.AppVersion}":"")));
                Overlay.Visibility=Visibility.Visible;
                return;
            case "Folder":
                Process.Start(new ProcessStartInfo(Trainer.DirectoryPath){UseShellExecute=true});return;
            case "Close": Overlay.Visibility=Visibility.Collapsed;return;
            case "Export":
                await Send(action); ReportStatus.Text=Trainer.Notice;return;
            default: await Send(action);return;
        }
    }
    static Visibility Show(bool value)=>value?Visibility.Visible:Visibility.Collapsed;
    void Metrics(Snapshot s)
    {
        if(s.Live is {} live) StreamMetrics(live);
        Speed.Text=s.Wpm.ToString("0");
        bool running=s.Live!=null && s.Result==null;
        Accuracy.Text=running && s.Live!.AccuracySamples==0?"—":s.Accuracy.ToString("0.0%");
        AccuracyLabel.Text=running?$"首击准确率   {s.Live!.AccuracyHits}/{s.Live.AccuracySamples}":"首次准确率";
        Duration.Text=$"{s.ActiveMs/60000:00}:{s.ActiveMs/1000%60:00}";
    }
    void Render()
    {
        var s=model.State;
        var lesson=s.Lesson;
        Metrics(s);
        Welcome.Visibility=Show(Trainer.NeedsStart);
        Trial.Content=Trainer.IsTest?"退出测试":"测试模式";
        Trial.Foreground=Trainer.IsTest?Gold:Muted;
        TrialStart.Content=Trainer.IsTest?"退出测试 · 当前不记录":"测试模式 · 不记录";
        HistoryButton.IsEnabled=!Trainer.IsTest;
        foreach(var b in new[]{Gradual,Flow,Finger,English,Course})
        {
            bool active=(string)b.Tag==lesson.Mode;
            b.Background=active?Lime:KeyBase;
            b.Foreground=active?Ink:Light;
        }
        TitleBlock.Text=lesson.Drill?$"指法练习   /   {lesson.Focus.ToUpperInvariant()}":
            lesson.Mode=="专项"?"专项训练":"英文盲打";
        Reason.Text=lesson.Reason;
        Retry.Visibility=Show(Trainer.Unsaved);
        Next.Visibility=Show(s.Result!=null && !Trainer.Unsaved);
        Pause.Visibility=Skip.Visibility=Show(s.Result==null);
        Pause.Content=s.Paused?"继续  Esc":"暂停  Esc";
        Unlock.Visibility=Show(lesson.Drill);
        Unlock.Content=Trainer.NextKeys.Length==0?"已全部解锁":"解锁下一组   "+Trainer.NextKeys+"   →";
        Unlock.IsEnabled=Trainer.NextKeys.Length>0;
        Notice.Text=Trainer.Saving?"正在保存…":Trainer.Notice!=""?Trainer.Notice:
            "F 和 J 是基准键    ·    绿色为下一键，红色为需要修正的输入";
        string[] words=lesson.Text.Split(' ');
        Count.Text=$"{s.Index+1:00} / {words.Length:00}";
        Prompt.Inlines.Clear(); Entry.Inlines.Clear(); Guide.ToolTip=null; Guide.Foreground=Muted;
        if(RenderStream(s)) return;
        if(s.Result is {} r)
        {
            Prompt.Inlines.Add(new Run(r.Interrupted?"训练中止":"本轮完成"){Foreground=Lime,FontFamily=FontFamily});
            Entry.Inlines.Add(new Run($"首次正确 {r.Correct}/{r.Total}     跳过 {r.Skips}     纠错 {r.Repairs} 次 · {r.RepairMs/1000d:F1} 秒"){FontFamily=FontFamily,FontSize=17});
            Guide.Text=Trainer.Unsaved?Trainer.Notice:Trainer.Progress!=""?Trainer.Progress:"按 Enter 进入下一轮，或选择重练";
            Guide.ToolTip=Guide.Text;
            Highlight("");return;
        }
        if(s.Paused)
        {
            Prompt.Inlines.Add(new Run("已暂停"){FontFamily=FontFamily});
            Guide.Text="按 Esc 继续";Highlight("");return;
        }
        int target=s.TargetIndex;
        Prompt.FontSize=lesson.Drill?36:27;
        int start=Math.Max(0,s.Index-1),size=0;
        for(int i=start;i<words.Length;i++)
        {
            if(size+words[i].Length> (lesson.Drill?76:92) && i>s.Index) break;
            if(i!=start) Prompt.Inlines.Add(" ");
            for(int p=0;p<words[i].Length;p++)
            {
                bool current=i==s.Index && p==target;
                var run=new Run(words[i][p].ToString()){
                    Foreground=current?Ink:i<s.Index || i==s.Index && p<target?Lime:i==s.Index?Light:Muted,
                    Background=current?Lime:Brushes.Transparent};
                Prompt.Inlines.Add(run);
            }
            size+=words[i].Length+1;
        }
        if(!lesson.Drill)
        {
            for(int p=0;p<=s.Typed.Length;p++)
            {
                if(p==s.Caret && !s.Selected) Entry.Inlines.Add(new Run("│"){Foreground=Lime});
                if(p==s.Typed.Length) break;
                bool select=p==s.Caret && s.Selected;
                Entry.Inlines.Add(new Run(s.Typed[p].ToString()){Foreground=select?Ink:s.Good[p]?Lime:Red,Background=select?Red:Brushes.Transparent});
            }
        }
        string key=target>=s.Word.Length?"Space":s.Word[target].ToString().ToUpperInvariant();
        Highlight(key);
        Guide.Text=s.Idle?"已自动暂停，继续输入即可恢复":s.Hint!=""?s.Hint:lesson.Drill?
            $"{FingerName(key)}   ·   按 {key} 键，敲对后继续":
            target<s.Word.Length && char.IsAsciiLetterUpper(s.Word[target])?$"按 Shift + {key} 输入大写字母":
            !caps.ContainsKey(key)?$"请输入英文字符  {key}":
            "输入当前单词，按空格提交    ·    ← → 移动光标";
    }

    static string FingerName(string key)
    {
        string[] groups=["QAZ","WSX","EDC","RFVTGB","YHNUJM","IK,","OL.","P;/"];
        string[] names=["左手小指","左手无名指","左手中指","左手食指","右手食指","右手中指","右手无名指","右手小指"];
        int i=Array.FindIndex(groups,g=>g.Contains(key));
        return i<0?"拇指":names[i];
    }
    void Highlight(string key)
    {
        foreach(var (name,box) in caps)
        {
            bool active=name==key;
            box.Background=active?Lime:name is "F" or "J"?Home:KeyBase;
            ((TextBlock)box.Child).Foreground=active?Ink:Light;
        }
    }
    void BuildKeyboard()
    {
        foreach(var line in new[]{"Q W E R T Y U I O P","A S D F G H J K L ;","Z X C V B N M , . /","Space"})
        {
            var strip=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,
                Margin=new Thickness(line[0] switch{'A'=>34,'Z'=>84,_=>0},0,0,0)};
            foreach(var name in line.Split(' '))
            {
                var label=new TextBlock{Text=name,FontFamily=new FontFamily("Consolas"),FontSize=19,
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                if(name is "F" or "J") label.TextDecorations=TextDecorations.Underline;
                caps[name]=new Border{Child=label,Width=name=="Space"?352:73,Height=48,Margin=new Thickness(4),
                    CornerRadius=new CornerRadius(9),BorderBrush=Paint("#0B0E13"),BorderThickness=new Thickness(0,0,0,3)};
                strip.Children.Add(caps[name]);
            }
            Keyboard.Children.Add(strip);
        }
    }

    internal async Task Probe()
    {
        try
        {
            if(!Welcome.IsVisible || StartLevel.Items.Count!=21) throw new InvalidOperationException();
            void Capture(string preview)
            {
                var panel=(FrameworkElement)Content;
                panel.UpdateLayout();
                var image=new RenderTargetBitmap((int)panel.ActualWidth,(int)panel.ActualHeight,96,96,PixelFormats.Pbgra32);
                image.Render(panel);
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var file=System.IO.File.Create(preview);
                encoder.Save(file);
            }
            var preview=Environment.GetEnvironmentVariable("KEYSENSE_PREVIEW");
            if(preview!=null) Capture(preview+".welcome.png");
            await Send("Test");
            await Send("Start:14");
            await Send("Advance");
            await Send("Back");
            if(!Trainer.IsTest || model.State.Lesson.Stage!=14) throw new InvalidOperationException();
            await Send("Test");
            if(!Trainer.NeedsStart || Trainer.History.Count>0) throw new InvalidOperationException();
            await Send("Start:6");
            if(model.State.Live?.Course?.Allowed!="eniarl") throw new InvalidOperationException();
            if(preview!=null) Capture(preview);
            if(model.State.Live==null || Lane.Visibility!=Visibility.Visible ||
                Points.TranslatePoint(new Point(),this).X>=ActualWidth || Duration.TranslatePoint(new Point(),this).X>=ActualWidth)
                throw new InvalidOperationException();
            void EmitText(string value)
            {
                var composition=new TextComposition(InputManager.Current,this,value);
                RaiseEvent(new TextCompositionEventArgs(InputManager.Current.PrimaryKeyboardDevice,composition)
                    { RoutedEvent=TextCompositionManager.PreviewTextInputEvent });
            }
            EmitText("note seat pocket");
            if(model.State.Typed!="" || model.State.Live.Score!=0 || !Notice.Text.Contains("忽略"))
                throw new InvalidOperationException();
            var words=model.State.Lesson.Text.Split(' ');
            foreach(char c in words[0]) EmitText(c.ToString());
            if(!dimmed) throw new InvalidOperationException();
            EmitText("x");
            EmitText(" ");
            int earned=model.State.Live!.Score;
            if(dimmed || !Guide.Text.Contains("退格")) throw new InvalidOperationException();
            await Send("\b");
            if(!Guide.Text.Contains("已改对") || model.State.Live!.Score!=earned)
                throw new InvalidOperationException();
            EmitText(" ");
            if(model.State.Index!=1 || model.State.Typed!="") throw new InvalidOperationException();
            await Send("Pause");
            if(dimmed) throw new InvalidOperationException();
            await Send("Resume");
            foreach(char c in string.Join(" ",words.Skip(1))+" ") await Send(c.ToString());
            if(model.State.Result!=null || Trainer.History.Count!=1) throw new InvalidOperationException();
            await Send("End");
            if(model.State.Result==null) throw new InvalidOperationException();
            await Send("指法");
            foreach(char c in model.State.Lesson.Text.Replace(" ",""))
            {
                var composition=new TextComposition(InputManager.Current,this,c.ToString());
                RaiseEvent(new TextCompositionEventArgs(InputManager.Current.PrimaryKeyboardDevice,composition)
                    { RoutedEvent=TextCompositionManager.PreviewTextInputEvent });
            }
            while(Trainer.Saving) await Task.Delay(10);
            if(!Prompt.Text.Contains("本轮完成") || !Guide.Text.Contains("复测"))
                throw new InvalidOperationException();
            if(model.State.Result?.Accuracy!=1 || Trainer.History.Count!=2) throw new InvalidOperationException();
            await Send("英文");
            await Send("Export");
            if(model.State.Lesson.Mode!="英文" || !System.IO.File.Exists(System.IO.Path.Combine(Trainer.DirectoryPath,"Reports","weekly.md")))
                throw new InvalidOperationException();
            Application.Current.Shutdown(0);
        }
        catch {Application.Current.Shutdown(2);}
    }
}
