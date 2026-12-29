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
    double scrollY;
    internal int LineCount { get; private set; }
    internal int WordCount => words.Length;
    internal Point WordPosition(int index) => At(index, 0);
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
            if (next.Live?.Endless == true && state?.Live?.Endless == true && SystemParameters.ClientAreaAnimation)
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
        if (changed) LayoutWords();
        else UpdateScroll();
        InvalidateVisual();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        LayoutWords();
    }

    int RowsFor(int columns)
    {
        int rows = 1, used = 0;
        foreach (var word in words)
        {
            if (used + word.Length > columns) { rows++; used = 0; }
            used += word.Length;
        }
        return rows;
    }

    void LayoutWords()
    {
        if (state == null || ActualWidth <= 0 || ActualHeight <= 0) return;
        int total = words.Sum(w => w.Length);
        int longest = words.Max(w => w.Length);
        if (state.Live == null)
        {
            // Classic rounds keep a readable two-line viewport, even for long imports.
            fontSize = Math.Min(state.Lesson.Drill ? 30 : 26,
                Math.Min(ActualHeight / (2 * 1.54), Math.Max(1, ActualWidth - 12) / (longest * .65)));
            int capacity = Math.Clamp((int)((ActualWidth - 12) / (fontSize * .65)), longest, total);
            LineCount = RowsFor(capacity);
            PlaceWords(capacity, Math.Min(2, LineCount));
            return;
        }
        // Choose the shortest line width that fits at the largest legible size.
        // Normal lessons occupy at most three rows. Custom long lessons may use more.
        int maxRows = words.Length <= 25 ? 3 : (words.Length + 5) / 6;
        double best = 0;
        int columns = total;
        for (int width = Math.Max(longest, total / maxRows); width <= total; width++)
        {
            int rows = RowsFor(width);
            if (rows > maxRows) continue;
            double size = Math.Min(32, Math.Min((ActualWidth - 12) / (width * .65), ActualHeight / (rows * 1.54)));
            if (size < best || (size == best && rows >= LineCount)) continue;
            (best, columns, LineCount) = (size, width, rows);
        }
        fontSize = Math.Max(1, best);
        PlaceWords(columns, LineCount);
    }

    void PlaceWords(int columns, int visibleRows)
    {
        advance = fontSize * .65;
        double lineHeight = fontSize * 1.54;
        double x = (ActualWidth - columns * advance) / 2;
        double y = (ActualHeight - visibleRows * lineHeight) / 2;
        int column = 0;
        for (int i = 0; i < words.Length; i++)
        {
            if (column + words[i].Length > columns) { y += lineHeight; column = 0; }
            origins[i] = new Point(x + advance * column, y);
            column += words[i].Length;
        }
        UpdateScroll();
        glyphs.Clear();
        InvalidateVisual();
    }

    void UpdateScroll()
    {
        // Keep the preceding line visible. Never move text within a line.
        scrollY = state is { Live: null } s && LineCount > 2
            ? Math.Max(0, origins[s.Index].Y - origins[0].Y - fontSize * 1.54) : 0;
    }

    Point At(int word, int character) => origins[word] + new Vector(advance * character, -scrollY);

    protected override void OnRender(DrawingContext dc)
    {
        if (state is not { } s || fontSize == 0) return;
        double scale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (dpi != scale) { dpi = scale; glyphs.Clear(); }
        for (int i = 0; i < words.Length; i++)
        {
            if (s.Live == null)
            {
                double center = origins[i].Y - scrollY + fontSize * .77;
                if (center < 0 || center >= ActualHeight) continue;
            }
            int done = i == s.Index ? s.Caret : i < s.Index
                ? s.Live?.SkippedPrefixes.GetValueOrDefault(i, words[i].Length) ?? words[i].Length : 0;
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
