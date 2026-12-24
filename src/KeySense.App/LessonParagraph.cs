using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using KeySense.Core;

namespace KeySense.App;

// Each word includes its following separator, even at a line break. Typing only
// changes the paint of a cell, never its position or the wrapping of a line.
public sealed class LessonParagraph : FrameworkElement
{
    static readonly Typeface Face = new("Cascadia Mono, JetBrains Mono, Consolas");
    readonly Dictionary<(char, Brush), FormattedText> glyphs = [];
    readonly SolidColorBrush flash = new();
    ThemePalette palette = ThemePalette.Dark;
    Snapshot? state;
    string[] words = [];
    Point[] origins = [];
    double fontSize, advance, dpi;
    internal int LineCount { get; private set; }
    internal Point CaretPosition => At(state!.Index, state.Caret);
    internal char Target => words[state!.Index][state.Caret];

    internal void Display(Snapshot next, ThemePalette theme)
    {
        bool changed = !ReferenceEquals(state?.Lesson, next.Lesson);
        if (changed)
        {
            var parts = next.Lesson.Text.Split(' ');
            words = parts.Select((word, i) => i < parts.Length - 1 || next.Lesson.TrailingSpace
                ? word + "·" : word).ToArray();
            origins = new Point[words.Length];
            LayoutWords();
            if (next.Live!.Endless && state?.Live?.Endless == true && SystemParameters.ClientAreaAnimation)
                BeginAnimation(OpacityProperty, new DoubleAnimation(.8, 1, TimeSpan.FromMilliseconds(100))
                    { FillBehavior = FillBehavior.Stop });
        }
        if (theme != palette) glyphs.Clear();
        if (next.WrongKey != null && (changed || state?.WrongPulse != next.WrongPulse || theme != palette))
        {
            flash.Color = theme.ErrorBg.Color;
            var pulse = theme.ErrorColor;
            pulse.A = 95;
            flash.BeginAnimation(SolidColorBrush.ColorProperty,
                new ColorAnimation(pulse, flash.Color, TimeSpan.FromMilliseconds(180)) { FillBehavior = FillBehavior.Stop });
        }
        state = next;
        palette = theme;
        InvalidateVisual();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        LayoutWords();
    }

    void LayoutWords()
    {
        if (words.Length == 0 || ActualWidth <= 0 || ActualHeight <= 0) return;
        // Choose the shortest line width that fits at the largest legible size.
        // Normal lessons occupy at most three rows. Custom long lessons may use more.
        int total = words.Sum(w => w.Length);
        int maxRows = words.Length <= 25 ? 3 : (words.Length + 5) / 6;
        double best = 0;
        int columns = total;
        for (int width = Math.Max(words.Max(w => w.Length), total / maxRows); width <= total; width++)
        {
            int rows = 1, used = 0;
            foreach (var word in words)
            {
                if (used + word.Length > width) { rows++; used = 0; }
                used += word.Length;
            }
            if (rows > maxRows) continue;
            double size = Math.Min(32, Math.Min((ActualWidth - 12) / (width * .65), ActualHeight / (rows * 1.54)));
            if (size < best || (size == best && rows >= LineCount)) continue;
            (best, columns, LineCount) = (size, width, rows);
        }
        fontSize = Math.Max(1, best);
        advance = fontSize * .65;
        double lineHeight = fontSize * 1.54;
        double x = (ActualWidth - columns * advance) / 2;
        double y = (ActualHeight - LineCount * lineHeight) / 2;
        int column = 0;
        for (int i = 0; i < words.Length; i++)
        {
            if (column + words[i].Length > columns) { y += lineHeight; column = 0; }
            origins[i] = new Point(x + advance * column, y);
            column += words[i].Length;
        }
        glyphs.Clear();
        InvalidateVisual();
    }

    Point At(int word, int character) => origins[word] + new Vector(advance * character, 0);

    protected override void OnRender(DrawingContext dc)
    {
        if (state is not { Live: { } live } s || fontSize == 0) return;
        double scale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (dpi != scale) { dpi = scale; glyphs.Clear(); }
        for (int i = 0; i < words.Length; i++)
        {
            int done = i == s.Index ? s.Caret : i < s.Index
                ? live.SkippedPrefixes.GetValueOrDefault(i, words[i].Length) : 0;
            for (int j = 0; j < words[i].Length; j++)
            {
                char c = words[i][j];
                var pos = At(i, j);
                bool current = i == s.Index && j == s.Caret;
                bool wrong = current && s.WrongKey != null;
                var ink = wrong ? palette.Error : current ? (c == '·' ? palette.Accent : palette.Text) :
                    j < done ? palette.Correct : i < s.Index || c == '·' ? palette.Muted :
                    i == s.Index ? palette.Text : palette.Secondary;
                if (current)
                {
                    double top = pos.Y + fontSize * .12;
                    double cellH = fontSize * 1.28;
                    dc.DrawRoundedRectangle(wrong ? flash : palette.CurrentBg, null,
                        new Rect(pos.X + 0.5, top, advance - 1, cellH), 5, 5);
                    dc.DrawRoundedRectangle(wrong ? palette.Error : palette.Accent, null,
                        new Rect(pos.X + 2.5, top + cellH - 2.6, Math.Max(4, advance - 5), 2.6), 1.3, 1.3);
                }
                if (!glyphs.TryGetValue((c, ink), out var glyph))
                    glyphs[(c, ink)] = glyph = new FormattedText(c.ToString(), CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight, Face, fontSize, ink, dpi);
                dc.DrawText(glyph, new Point(pos.X + (advance - glyph.Width) / 2,
                    pos.Y + (fontSize * 1.54 - glyph.Height) / 2));
            }
        }
    }
}
