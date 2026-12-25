using static KeySense.Core.I18n;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using KeySense.Core;

namespace KeySense.App;

// View from above the keyboard. Mirror only the drawing so both thumbs face inward.
internal sealed class HandDiagram : StackPanel
{
    static readonly Geometry Palm = Geometry.Parse(
        "M 35,151 C 34,135 17,123 14,99 L 5,57 C 3,44 20,40 24,53 L 33,85 " +
        "Q 35,88 35,83 L 28,31 C 26,16 46,14 48,29 L 54,77 Q 56,82 57,76 " +
        "L 55,17 C 55,1 76,1 76,17 L 78,76 Q 79,80 81,76 L 86,32 " +
        "C 88,17 108,20 106,35 L 101,89 Q 101,98 108,92 L 123,76 " +
        "C 133,65 147,77 138,89 L 117,119 C 108,133 97,137 95,151 " +
        "Q 66,160 35,151 Z");
    static readonly Geometry[] Digits =
    [
        Geometry.Parse("M 14,99 L 5,57 C 3,44 20,40 24,53 L 33,85 Q 36,101 14,99 Z"),
        Geometry.Parse("M 35,83 L 28,31 C 26,16 46,14 48,29 L 54,77 Q 56,92 35,83 Z"),
        Geometry.Parse("M 57,76 L 55,17 C 55,1 76,1 76,17 L 78,76 Q 68,87 57,76 Z"),
        Geometry.Parse("M 81,76 L 86,32 C 88,17 108,20 106,35 L 101,89 Q 81,92 81,76 Z"),
        Geometry.Parse("M 108,92 L 123,76 C 133,65 147,77 138,89 L 117,119 Q 96,115 108,92 Z")
    ];
    static readonly Point[] Tips = [new(15,57),new(38,31),new(66,18),new(96,34),new(130,83)];
    static readonly Geometry Joints = Geometry.Parse(
        "M 14,74 l 8,-2 M 37,52 l 9,-1 M 62,42 h 9 M 90,54 l 9,1 M 116,94 l 7,6 M 48,139 Q 65,144 83,139");

    readonly Path outline = new() { Data=Palm, StrokeThickness=2.2, StrokeLineJoin=PenLineJoin.Round };
    readonly Path joints = new() { Data=Joints, StrokeThickness=2, Opacity=.55, StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round };
    readonly Path active = new() { StrokeThickness=2, StrokeLineJoin=PenLineJoin.Round };
    readonly Ellipse dot = new() { Width=8, Height=8 };
    readonly TextBlock caption = new() { FontSize=17, FontWeight=FontWeights.SemiBold,
        HorizontalAlignment=HorizontalAlignment.Center, Margin=new Thickness(0,6,0,0) };

    public bool RightHand { get; set; }
    internal Finger Lit { get; private set; } = Finger.None;

    public HandDiagram()
    {
        var drawing = new Canvas { Width=146, Height=160, RenderTransformOrigin=new(.5,.5) };
        drawing.Children.Add(outline);
        drawing.Children.Add(joints);
        drawing.Children.Add(active);
        drawing.Children.Add(dot);
        Children.Add(drawing);
        Children.Add(caption);
        VerticalAlignment = VerticalAlignment.Center;
        Loaded += (_,_) => drawing.RenderTransform = RightHand ? new ScaleTransform(-1,1) : Transform.Identity;
    }

    internal void Display(Finger finger, ThemePalette theme)
    {
        Lit = finger;
        bool on = finger != Finger.None;
        caption.Text = on ? Fingering.Name(finger) : RightHand ? T("hand.right") : T("hand.left");
        caption.Foreground = on ? theme.Accent : theme.Secondary;
        outline.Fill = theme.SurfaceHover;
        outline.Stroke = joints.Stroke = theme.Muted;
        active.Visibility = dot.Visibility = on ? Visibility.Visible : Visibility.Hidden;
        if (!on) return;
        int index = finger == Finger.RightThumb ? 4 : RightHand ? 7 - (int)finger : (int)finger;
        active.Data = Digits[index];
        active.Fill = active.Stroke = theme.Accent;
        dot.Fill = theme.AccentInk;
        Canvas.SetLeft(dot,Tips[index].X - 4);
        Canvas.SetTop(dot,Tips[index].Y - 4);
    }
}
