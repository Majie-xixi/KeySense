using static KeySense.Core.I18n;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using KeySense.Core;
using KeySense.Engine;

namespace KeySense.App;

public partial class MainWindow
{
    enum Layer { Speed, Errors, Pairs, Slips, Load, Compare }
    Layer layer;
    int days=7;
    string selectedKeys="";
    TypingAnalysis currentStats=null!, previousStats=null!;
    readonly Dictionary<char,Point> positions=[];
    static string Ms(double? n)=>n is double v?$"{v:0} ms":"—";
    static string Rate(double? n)=>n is double v?$"{v:P1}":"—";
    static string Route(string keys)=>string.Join(" → ",keys.ToUpperInvariant().ToCharArray());
    static string AssignedFinger(char c)=>Fingering.Name(Fingering.For(c).Primary);

    void SetHistoryPage(bool analysis)
    {
        RecordTools.Visibility=RecordList.Visibility=Show(!analysis);
        AnalysisPage.Visibility=Show(analysis);
        AnalysisTab.Background=analysis?theme.Surface:Brushes.Transparent;
        AnalysisTab.Foreground=analysis?theme.Accent:theme.Secondary;
        RecordTab.Background=analysis?Brushes.Transparent:theme.Surface;
        RecordTab.Foreground=analysis?theme.Secondary:theme.Accent;
        if(analysis) LoadAnalysis();
    }

    void UpdateFingerAdvice()
    {
        var advice = Trainer.IsTest ? null : FingerCoach.Recommend(Trainer.History, DateTime.Today, Trainer.DrillKeys);
        FingerCard.Visibility = Show(advice != null);
        FingerSuggestion.Visibility = Show(advice != null && !(advice.ReviewOn > DateTime.Today));
        if (advice == null) return;
        FingerStart.CommandParameter = FingerSuggestion.CommandParameter = "Finger:" + advice.Keys;
        FingerSuggestion.Content = T("fingerCoach.short", advice.Label);
        FingerHeading.Text = T("fingerCoach.title", AssignedFinger(advice.Keys[0]), advice.Label);
        string detail = T("fingerCoach.detail", advice.Lessons, advice.Affected, advice.Errors,
            advice.Attempts, Rate(advice.Rate));
        if (advice.SinceAttempts > 0)
            detail += T("fingerCoach.after", advice.SinceErrors, advice.SinceAttempts);
        if (advice.ReviewOn is DateTime date)
            detail += date > DateTime.Today ? T("fingerCoach.date", date.ToString("MM/dd")) : T("fingerCoach.due");
        FingerEvidence.Text = detail;
        FingerSuggestion.ToolTip = FingerHeading.Text + "\n" + detail;
    }

    void LoadAnalysis(bool preserveView = false)
    {
        UpdateFingerAdvice();
        if(days==0)
        {
            var valid=Trainer.History.Where(r=>r.InputModel==InteractionModels.CharBlock && !r.Interrupted && r.Keys.Count>0).Take(2).ToArray();
            currentStats=valid.Length>0?new(valid[0]):new([],DateTime.MinValue,DateTime.MinValue);
            previousStats=valid.Length>1?new(valid[1]):new([],DateTime.MinValue,DateTime.MinValue);
            Totals.Text=valid.Length==0
                ?T("analysis.noLast")
                :T("analysis.last", $"{valid[0].Date:MM/dd HH:mm}", $"{currentStats.Total.Attempts:N0}", Rate(currentStats.Total.Accuracy), Ms(currentStats.Total.Mean));
        }
        else
        {
            var end=DateTime.Today.AddDays(1);
            var start=end.AddDays(-days);
            currentStats=new(Trainer.History,start,end);
            previousStats=new(Trainer.History,start.AddDays(-days),start);
            Totals.Text=T("analysis.dates", $"{start:MM/dd}", $"{end.AddDays(-1):MM/dd}", $"{currentStats.Total.Attempts:N0}", Rate(currentStats.Total.Accuracy), Ms(currentStats.Total.Mean));
        }
        if (!preserveView) AnalysisPage.ScrollToTop();
        var selection = selectedKeys;
        DrawAnalysis();
        if (preserveView && (selection.Length == 1 ||
            Routes.Children.OfType<Button>().Any(b => Equals(b.Tag, selection))))
            SelectKeys(selection);
    }

    Button Choice(Panel panel,string name,bool active,Action click)
    {
        var b=new Button { Content=name, Background=active?theme.Surface:Brushes.Transparent,
            Foreground=active?theme.Accent:theme.Secondary,
            FontWeight=active?FontWeights.SemiBold:FontWeights.Normal,
            Padding=new Thickness(11,5,11,5), Margin=new Thickness(1,0,1,0) };
        b.Click+=(_,e)=>{e.Handled=true;click();};
        panel.Children.Add(b);
        return b;
    }

    void DrawLegendSwatches()
    {
        LegendSwatches.Children.Clear();
        void AddSwatch(Brush brush, string text)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = brush, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = text, FontSize = 11.5, Foreground = theme.Muted, VerticalAlignment = VerticalAlignment.Center });
            LegendSwatches.Children.Add(sp);
        }
        switch (layer)
        {
            case Layer.Speed:
                AddSwatch(theme.Correct, T("legend.fast"));
                AddSwatch(theme.Error, T("legend.slow"));
                break;
            case Layer.Errors:
            case Layer.Slips:
                AddSwatch(theme.Correct, T("legend.stable"));
                AddSwatch(theme.Error, T("legend.error"));
                break;
            case Layer.Compare:
                AddSwatch(theme.Correct, T("legend.faster"));
                AddSwatch(theme.Error, T("legend.slower"));
                break;
            case Layer.Pairs:
                AddSwatch(theme.Accent, T("legend.selected"));
                break;
        }
    }

    void DrawAnalysis()
    {
        Periods.Children.Clear();
        Layers.Children.Clear();
        Routes.Children.Clear();
        foreach(int n in new[]{0,1,7,30})
            Choice(Periods,n==0?T("period.lesson"):n==1?T("time.today"):T("time.range", n),days==n,()=>{days=n;LoadAnalysis();});
        foreach(var mode in Enum.GetValues<Layer>())
            Choice(Layers,T("layer." + mode),layer==mode,()=>{layer=mode;DrawAnalysis();});

        var a=currentStats;
        bool legacy=layer==Layer.Pairs && a.Pairs.Count==0;
        var top=layer switch
        {
            Layer.Slips=>a.CommonConfusions(),
            Layer.Pairs when legacy=>a.Difficult.OrderByDescending(p=>p.Value).Select(p=>p.Key),
            Layer.Pairs=>a.SlowPairs(),
            _=>Enumerable.Empty<string>()
        };
        var paths=top.Take(5).ToArray();
        Legend.Text=layer switch
        {
            Layer.Speed=>T("legend.speed"),
            Layer.Errors=>T("legend.errors"),
            Layer.Slips=>T("legend.slips"),
            Layer.Pairs when legacy=>T("legend.legacy"),
            Layer.Pairs=>T("legend.pairs"),
            Layer.Load=>T("legend.fingers"),
            _=>days==0
                ?T("legend.previous")
                :T("legend.days", days)
        };
        if(a.Total.Attempts==0) Legend.Text=T("analysis.noData");
        else if(paths.Length==0 && layer==Layer.Slips) Legend.Text=T("analysis.noSlips");
        selectedKeys=paths.FirstOrDefault()??a.Keys.OrderByDescending(p=>p.Value.Attempts).First().Key.ToString();
        foreach(var pair in paths)
        {
            var label=layer==Layer.Slips?T("analysis.count", a.Confusions[pair]):legacy?T("analysis.count", a.Difficult[pair]):Ms(a.Pairs[pair].Mean);
            Choice(Routes,$"{Route(pair)}  {label}",pair==selectedKeys,()=>SelectKeys(pair)).Tag=pair;
        }
        DrawLegendSwatches();
        DrawKeys();
        SelectKeys(selectedKeys);
    }

    enum MapLayout { History, Review, ShortReview }

    IEnumerable<(char Key,Grid Face,Point Origin,string Tip)> KeyFaces(TypingAnalysis a,Layer mode,MapLayout layout)
    {
        bool compact=layout!=MapLayout.History;
        bool singleLine=layout==MapLayout.ShortReview;
        var (width,height,stepX,stepY,stagger)=layout switch
        {
            MapLayout.ShortReview=>(46,19,52,24,14),
            MapLayout.Review=>(58,41,66,49,18),
            _=>(72,70,79,78,21)
        };
        int inset=singleLine?1:2;
        var max=Math.Max(1,a.Keys.Values.Max(m=>m.Attempts));
        string[] rows=["qwertyuiop","asdfghjkl;","zxcvbnm,./"];
        string[] colors=["#BA86DE","#549DD6","#37B7AD","#79B963","#E7AA43","#E87868","#D472AF","#9984DD"];
        var fingers=TypingAnalysis.Layout.Select(AssignedFinger).Distinct().ToList();
        for(int row=0;row<rows.Length;row++)
        for(int col=0;col<10;col++)
        {
            char c=rows[row][col];
            var m=a.Keys[c];
            double? delta=mode==Layer.Compare?m.Mean-previousStats.Keys[c].Mean:null;
            var tone=mode switch
            {
                Layer.Errors or Layer.Slips=>(1-m.Accuracy)*5,
                Layer.Compare=>delta/100,
                _=>m.Mean/a.Total.Mean-1
            };
            var tint=tone>0?theme.Error:theme.Correct;
            if(mode==Layer.Load)
                tint=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[fingers.IndexOf(AssignedFinger(c))]));
            var face=new Grid {Width=width,Height=height};
            face.Children.Add(new Border {CornerRadius=new(compact?6:9),Background=tint,
                Opacity=mode==Layer.Load?.33:tone.HasValue?.10+.34*Math.Min(1,Math.Abs(tone.Value)):0});
            if(!singleLine && m.Attempts>0)
            {
                double size=(compact?10:15)*Math.Sqrt(m.Attempts/(double)max);
                face.Children.Add(new Ellipse {Width=size,Height=size,Fill=tint,Opacity=.75,
                    HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(5)});
            }
            face.Children.Add(new TextBlock {
                Text=c.ToString().ToUpperInvariant(),FontWeight=FontWeights.SemiBold,
                FontSize=singleLine?13:compact?15:21,
                Margin=singleLine?new(3,0,0,0):compact?new(6,1,0,0):new(9,7,0,0),
                VerticalAlignment=singleLine?VerticalAlignment.Center:VerticalAlignment.Top,
                Foreground=compact && m.Attempts==0?theme.Muted:theme.Text
            });
            string value=mode switch
            {
                Layer.Load=>m.Attempts.ToString("N0"),
                Layer.Slips when singleLine=>(1-m.Accuracy)?.ToString("0%")??"—",
                Layer.Errors or Layer.Slips=>Rate(1-m.Accuracy),
                Layer.Compare=>delta.HasValue?$"{delta:+0;-0;0} ms":"—",
                Layer.Pairs when singleLine=>m.Mean?.ToString("0")??"—",
                _=>Ms(m.Mean)
            };
            if(!compact || m.Attempts>0)
                face.Children.Add(new TextBlock {
                    Text=value,FontSize=singleLine?11.5:12,Foreground=theme.Text,
                    HorizontalAlignment=singleLine?HorizontalAlignment.Right:HorizontalAlignment.Center,
                    VerticalAlignment=singleLine?VerticalAlignment.Center:VerticalAlignment.Bottom,
                    Margin=singleLine?new(0,0,3,0):new(0,0,0,compact?2:8)
                });
            var origin=new Point(col*stepX+row*stagger+inset,row*stepY+inset);
            yield return (c,face,origin,T("analysis.key", AssignedFinger(c), m.Attempts, Rate(m.Accuracy), Ms(m.Mean)));
        }
    }

    void DrawKeys()
    {
        Map.Children.Clear();
        positions.Clear();
        foreach(var (c,face,origin,tip) in KeyFaces(currentStats,layer,MapLayout.History))
        {
            var key=Choice(Map,"",false,()=>SelectKeys(c.ToString()));
            key.Content=face;
            key.Tag=c.ToString();
            key.Padding=key.Margin=new Thickness(0);
            key.BorderThickness=new Thickness(1.5,1.5,1.5,3);
            key.BorderBrush=theme.KeyBorder;
            key.Background=theme.KeyBg;
            key.ToolTip=tip;
            Canvas.SetLeft(key,origin.X);Canvas.SetTop(key,origin.Y);
            positions[c]=origin+new Vector(38,37);
        }
    }

    string SelectedTarget => layer == Layer.Slips ? selectedKeys[..1] : selectedKeys;

    void SelectKeys(string keys)
    {
        selectedKeys=keys;
        var a=currentStats;
        var c=keys[0];
        var m=a.Keys[c];
        bool locked=Trainer.DrillKeys is { } allowed && !SelectedTarget.All(allowed.Contains);
        RunTarget.IsEnabled=!locked && !Trainer.Unsaved && !Trainer.Saving;
        foreach(var key in Map.Children.OfType<Button>())
            key.BorderBrush=keys.Contains((string)key.Tag)?theme.Accent:theme.KeyBorder;
        while(Map.Children.Count>positions.Count) Map.Children.RemoveAt(Map.Children.Count-1);
        foreach(Button chip in Routes.Children)
        {
            string pair=(string)chip.Tag;
            bool active=pair==keys;
            chip.Foreground=active?theme.Accent:theme.Secondary;
            chip.Background=active?theme.AccentSoft:theme.Bg;
            chip.BorderBrush=active?theme.Accent:theme.BorderSubtle;
            chip.BorderThickness=new Thickness(1);
            DrawRoute(Map,positions,pair,active,SelectKeys);
        }
        SelectionTitle.Text=Route(keys);
        if(keys.Length==2)
        {
            if(layer==Layer.Slips)
            {
                SelectionStats.Text=T("selection.slip", char.ToUpperInvariant(c), char.ToUpperInvariant(keys[1]), a.Confusions[keys], m.Attempts);
                SelectionNote.Text=T("selection.slipNote");
            }
            else
            {
                var t=a.Pairs.GetValueOrDefault(keys);
                SelectionStats.Text=t==null?T("selection.noTiming"):T("selection.pair", Ms(t.Mean), t.Samples, Ms(previousStats.Pairs.GetValueOrDefault(keys)?.Mean));
                SelectionNote.Text=T("selection.pairNote", a.Difficult.GetValueOrDefault(keys));
            }
            if(locked) SelectionNote.Text=T("drill.locked");
            return;
        }
        SelectionTitle.Text+=$"    {AssignedFinger(c)}";
        SelectionStats.Text=T("selection.key", m.Attempts, m.Errors, Rate(m.Accuracy), Ms(m.Mean), m.Samples);
        var group=a.Combine(TypingAnalysis.Layout.Where(k=>AssignedFinger(k)==AssignedFinger(c)));
        var prior=previousStats.Keys[c];
        SelectionNote.Text=layer==Layer.Load
            ?T("selection.finger", group.Attempts, Rate(a.Total.Attempts==0?null:group.Attempts/(double)a.Total.Attempts), Rate(group.Accuracy))
            :T("selection.previous", days == 0 ? T("time.previous") : T("time.earlier", days), prior.Attempts, Rate(prior.Accuracy), Ms(prior.Mean));
        if(locked) SelectionNote.Text=T("drill.locked");
    }

    void DrawRoute(Canvas map,Dictionary<char,Point> centers,string pair,bool active,Action<string> select,double scale=1)
    {
        var start=centers[pair[0]];
        var end=centers[pair[1]];
        var ink=active?theme.Accent:theme.Secondary;
        var path=new StreamGeometry();
        using(var g=path.Open())
        {
            var d=end-start;
            if(d.Length==0)
            {
                start+=new Vector(4,-4)*scale;
                end+=new Vector(22,-4)*scale;
                g.BeginFigure(start,false,false);
                g.BezierTo(start+new Vector(-20,-35)*scale,end+new Vector(20,-35)*scale,end,true,false);
                d=new(-20,35);
            }
            else
            {
                double dist=d.Length;
                d.Normalize();
                var mid=start+(end-start)*.5+new Vector(-d.Y,d.X)*Math.Min(38*scale,dist*.25);
                double trim=scale<1 ? Math.Min(scale<.5 ? 13 : 21, dist*.32) : 14*scale;
                start+=d*trim;
                end-=d*trim;
                g.BeginFigure(start,false,false);
                g.QuadraticBezierTo(mid,end,true,false);
                d=end-mid;
            }
            d.Normalize();
            var side=new Vector(-d.Y,d.X)*(5*scale);
            g.BeginFigure(end,true,true);
            g.LineTo(end-d*(10*scale)+side,true,false);
            g.LineTo(end-d*(10*scale)-side,true,false);
        }
        var arrow=new Path { Data=path,Stroke=ink,Fill=ink,StrokeThickness=(active?3:2)*scale,
            Opacity=active?1:scale<1?.37:.55,Cursor=System.Windows.Input.Cursors.Hand,ToolTip=Route(pair) };
        arrow.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;select(pair);};
        map.Children.Add(arrow);
    }
}
