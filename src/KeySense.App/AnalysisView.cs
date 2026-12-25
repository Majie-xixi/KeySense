using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using KeySense.Core;
using KeySense.Engine;

namespace KeySense.App;

public partial class MainWindow
{
    enum Layer { 速度, 错误, 键对, 误触, 手指负荷, 历史对比 }
    Layer layer;
    int days=7;
    string selectedKeys="";
    TypingAnalysis currentStats=null!, previousStats=null!;
    readonly Dictionary<char,Point> positions=[];
    static string Ms(double? n)=>n is double v?$"{v:0} ms":"—";
    static string Rate(double? n)=>n is double v?$"{v:P1}":"—";
    static string Route(string keys)=>string.Join(" → ",keys.ToUpperInvariant().ToCharArray());
    static string AssignedFinger(char c)=>FingerName(char.ToUpperInvariant(c).ToString());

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

    void LoadAnalysis()
    {
        if(days==0)
        {
            var valid=Trainer.History.Where(r=>r.InputModel==InteractionModels.CharBlock && !r.Interrupted && r.Keys.Count>0).Take(2).ToArray();
            currentStats=valid.Length>0?new(valid[0]):new([],DateTime.MinValue,DateTime.MinValue);
            previousStats=valid.Length>1?new(valid[1]):new([],DateTime.MinValue,DateTime.MinValue);
            Totals.Text=valid.Length==0
                ?"暂无已保存的单课击键记录"
                :$"上一课（{valid[0].Date:MM/dd HH:mm}）   ·   {currentStats.Total.Attempts:N0} 次首击   ·   准确率 {Rate(currentStats.Total.Accuracy)}   ·   均 {Ms(currentStats.Total.Mean)}";
        }
        else
        {
            var end=DateTime.Today.AddDays(1);
            var start=end.AddDays(-days);
            currentStats=new(Trainer.History,start,end);
            previousStats=new(Trainer.History,start.AddDays(-days),start);
            Totals.Text=$"{start:MM/dd} – {end.AddDays(-1):MM/dd}   ·   {currentStats.Total.Attempts:N0} 次首击   ·   准确率 {Rate(currentStats.Total.Accuracy)}   ·   均 {Ms(currentStats.Total.Mean)}";
        }
        AnalysisPage.ScrollToTop();
        DrawAnalysis();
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
            case Layer.速度:
                AddSwatch(theme.Correct, "较快");
                AddSwatch(theme.Error, "较慢");
                break;
            case Layer.错误:
            case Layer.误触:
                AddSwatch(theme.Correct, "稳定");
                AddSwatch(theme.Error, "易错");
                break;
            case Layer.历史对比:
                AddSwatch(theme.Correct, "加快");
                AddSwatch(theme.Error, "变慢");
                break;
            case Layer.键对:
                AddSwatch(theme.Accent, "选中路线");
                break;
        }
    }

    void DrawAnalysis()
    {
        Periods.Children.Clear();
        Layers.Children.Clear();
        Routes.Children.Clear();
        foreach(int n in new[]{0,1,7,30})
            Choice(Periods,n==0?"上一课":n==1?"今天":$"近 {n} 天",days==n,()=>{days=n;LoadAnalysis();});
        foreach(var mode in Enum.GetValues<Layer>())
            Choice(Layers,mode.ToString(),layer==mode,()=>{layer=mode;DrawAnalysis();});

        var a=currentStats;
        bool legacy=layer==Layer.键对 && a.Pairs.Count==0;
        var top=layer switch
        {
            Layer.误触=>a.CommonConfusions(),
            Layer.键对 when legacy=>a.Difficult.OrderByDescending(p=>p.Value).Select(p=>p.Key),
            Layer.键对=>a.SlowPairs(),
            _=>Enumerable.Empty<string>()
        };
        var paths=top.Take(5).ToArray();
        Legend.Text=layer switch
        {
            Layer.速度=>"平均击键间隔   ·   绿快，红慢（相对个人均值）   ·   圆点越大，首击次数越多",
            Layer.错误=>"首击错误率   ·   绿色为全对，红色越深错误率越高   ·   灰色为暂无样本",
            Layer.误触=>"目标键 → 实际误按键   ·   显示最常见的 5 组误触，点击路线查看详情",
            Layer.键对 when legacy=>"旧记录仅统计出错或间隔超过 450 ms 的键对。完成新版练习后可查看平均耗时。",
            Layer.键对=>"词内连续首击正确的平均间隔   ·   优先显示至少 3 个样本的慢键对，点击路线查看详情",
            Layer.手指负荷=>"颜色区分标准指法分区   ·   键上显示首击次数，选择键位查看对应手指的预计负荷",
            _=>days==0
                ?"与前一次练习比较平均间隔   ·   绿色为加快，红色为变慢，灰色为缺少可比样本"
                :$"与此前 {days} 天比较平均间隔   ·   绿色为加快，红色为变慢，灰色为缺少可比样本"
        };
        if(a.Total.Attempts==0) Legend.Text="这段时间暂无已保存的击键记录。可以切换时间范围，或选键开始练习。";
        else if(paths.Length==0 && layer==Layer.误触) Legend.Text="这段时间没有键盘图内的误触记录。";
        selectedKeys=paths.FirstOrDefault()??a.Keys.OrderByDescending(p=>p.Value.Attempts).First().Key.ToString();
        foreach(var pair in paths)
        {
            var label=layer==Layer.误触?$"{a.Confusions[pair]} 次":legacy?$"{a.Difficult[pair]} 次":Ms(a.Pairs[pair].Mean);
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
            double? delta=mode==Layer.历史对比?m.Mean-previousStats.Keys[c].Mean:null;
            var tone=mode switch
            {
                Layer.错误 or Layer.误触=>(1-m.Accuracy)*5,
                Layer.历史对比=>delta/100,
                _=>m.Mean/a.Total.Mean-1
            };
            var tint=tone>0?theme.Error:theme.Correct;
            if(mode==Layer.手指负荷)
                tint=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[fingers.IndexOf(AssignedFinger(c))]));
            var face=new Grid {Width=width,Height=height};
            face.Children.Add(new Border {CornerRadius=new(compact?6:9),Background=tint,
                Opacity=mode==Layer.手指负荷?.33:tone.HasValue?.10+.34*Math.Min(1,Math.Abs(tone.Value)):0});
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
                Layer.手指负荷=>m.Attempts.ToString("N0"),
                Layer.误触 when singleLine=>(1-m.Accuracy)?.ToString("0%")??"—",
                Layer.错误 or Layer.误触=>Rate(1-m.Accuracy),
                Layer.历史对比=>delta.HasValue?$"{delta:+0;-0;0} ms":"—",
                Layer.键对 when singleLine=>m.Mean?.ToString("0")??"—",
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
            yield return (c,face,origin,$"{AssignedFinger(c)}   ·   {m.Attempts} 次   ·   首击 {Rate(m.Accuracy)}   ·   平均 {Ms(m.Mean)}");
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

    void SelectKeys(string keys)
    {
        selectedKeys=keys;
        var a=currentStats;
        var c=keys[0];
        var m=a.Keys[c];
        RunTarget.IsEnabled=!Trainer.Unsaved && !Trainer.Saving;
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
            if(layer==Layer.误触)
            {
                SelectionStats.Text=$"目标 {char.ToUpperInvariant(c)}，误按 {char.ToUpperInvariant(keys[1])} 共 {a.Confusions[keys]} 次，目标键首击共 {m.Attempts} 次";
                SelectionNote.Text="专项练习将加强目标键，避免重复错误的按键顺序。";
            }
            else
            {
                var t=a.Pairs.GetValueOrDefault(keys);
                SelectionStats.Text=t==null?"旧记录没有计时样本":$"平均 {Ms(t.Mean)}    ·    {t.Samples} 个有效样本    ·    前期 {Ms(previousStats.Pairs.GetValueOrDefault(keys)?.Mean)}";
                SelectionNote.Text=$"出错或超过 450 ms 共 {a.Difficult.GetValueOrDefault(keys)} 次。词库无匹配时直接练习键对。";
            }
            return;
        }
        SelectionTitle.Text+=$"    {AssignedFinger(c)}";
        SelectionStats.Text=$"首击 {m.Attempts} 次    ·    错误 {m.Errors} 次    ·    准确率 {Rate(m.Accuracy)}    ·    平均 {Ms(m.Mean)}（{m.Samples} 次）";
        var group=a.Combine(TypingAnalysis.Layout.Where(k=>AssignedFinger(k)==AssignedFinger(c)));
        var prior=previousStats.Keys[c];
        SelectionNote.Text=layer==Layer.手指负荷
            ?$"该指负责 {group.Attempts} 次，占比 {Rate(a.Total.Attempts==0?null:group.Attempts/(double)a.Total.Attempts)}，准确率 {Rate(group.Accuracy)}"
            :$"{(days==0?"前一次练习":$"此前 {days} 天")}    ·    首击 {prior.Attempts} 次    ·    准确率 {Rate(prior.Accuracy)}    ·    平均 {Ms(prior.Mean)}";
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
