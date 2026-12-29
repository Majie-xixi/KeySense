using static KeySense.Core.I18n;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using KeySense.Core;

namespace KeySense.App;

public partial class MainWindow
{
    readonly List<(Border Frame, TextBlock Key, Border Bar)> cells = [];
    bool boardOpen;
    bool lightTheme;
    LessonBaseline? renderedBaseline;
    WindowState priorWindow;
    readonly BlurEffect pauseBlur = new() { Radius = 7 };

    string BoardPreference => Path.Combine(Trainer.DirectoryPath, "Config", "show-keyboard.txt");
    string ThemePreference => Path.Combine(Trainer.DirectoryPath, "Config", "theme.txt");

    void ApplyTheme()
    {
        theme = lightTheme ? ThemePalette.Light : ThemePalette.Dark;
        theme.ApplyTo(Resources);
        renderedBaseline = null;
        ThemeToggle.Content = lightTheme ? T("theme.dark") : T("theme.light");
        UpdateWindowFrame();
        Render();
        if (Overlay.IsVisible)
        {
            bool onAnalysis = AnalysisPage.IsVisible;
            SetHistoryPage(onAnalysis);
            if (!onAnalysis) RenderHistoryRows();
        }
    }

    void ToggleTheme()
    {
        lightTheme = !lightTheme;
        ApplyTheme();
        if (Trainer.IsTest) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ThemePreference)!);
            File.WriteAllText(ThemePreference, lightTheme ? "light" : "dark");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notice.Text = T("theme.error");
        }
    }

    void InitializeStreamView()
    {
        // Reserve the paragraph, controls and test banner before sizing the keyboard.
        Workspace.SizeChanged += (_, _) =>
        {
            BrandLabel.Visibility = Show(ActualWidth >= 940);
            // Reserve a readable paragraph even with the test banner at minimum height.
            Board.MaxHeight = Math.Clamp(Workspace.ActualHeight - 396, 96, 180);
            ResizeReview(Board.MaxHeight < 128);
        };
        Track.SizeChanged += (_, _) =>
        {
            if (model.State.Live is { } live) StreamMetrics(live);
        };
        try { boardOpen = !File.Exists(BoardPreference) || File.ReadAllText(BoardPreference).Trim() != "0"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { boardOpen = true; }
        try { lightTheme = File.Exists(ThemePreference) && File.ReadAllText(ThemePreference).Trim() == "light"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { lightTheme = false; }

        for (int i = 0; i < 26; i++)
        {
            var key = new TextBlock
            {
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Cascadia Mono, JetBrains Mono, Consolas"),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var bar = new Border { Height = 2.5, CornerRadius = new(1.25), HorizontalAlignment = HorizontalAlignment.Left };
            var track = new Border { Width = 18, Height = 2.5, CornerRadius = new(1.25), Child = bar, Margin = new(0, 4, 0, 0) };
            var cell = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            cell.Children.Add(key);
            cell.Children.Add(track);
            var frame = new Border
            {
                Child = cell,
                Margin = new(1.5, 0, 1.5, 0),
                CornerRadius = new(7),
                BorderThickness = new(1),
                BorderBrush = Brushes.Transparent
            };
            Heat.Children.Add(frame);
            cells.Add((frame, key, bar));
        }
    }

    void ToggleBoard()
    {
        boardOpen = !boardOpen;
        Render();
        if (Trainer.IsTest) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BoardPreference)!);
            File.WriteAllText(BoardPreference, boardOpen ? "1" : "0");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notice.Text = T("keyboard.error");
        }
    }

    void ToggleFullscreen()
    {
        if (WindowStyle != WindowStyle.None)
        {
            priorWindow = WindowState;
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Chrome.CaptionHeight = 0;
            WindowControls.Visibility = Visibility.Collapsed;
            RootGrid.Margin = new Thickness(0);
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            Chrome.CaptionHeight = 48;
            WindowControls.Visibility = Visibility.Visible;
            WindowState = priorWindow;
            UpdateChromeState();
        }
    }

    void StreamMetrics(LiveStats live)
    {
        long ms = live.SettledTodayMs;
        double progress = live.Endless ? ms / 60000d : live.TodayLessons;
        Fill.Width = Trainer.IsTest ? 0 : Track.ActualWidth * Math.Clamp(progress / live.DailyMinutes, 0, 1);
        DailyText.Text = Trainer.IsTest ? T("daily.test") : live.Endless
            ? T("daily.minutes", $"{ms / 60000:00}", $"{ms / 1000 % 60:00}", live.DailyMinutes)
            : T("daily.lessons", live.TodayLessons, live.DailyMinutes, $"{ms / 60000:00}", $"{ms / 1000 % 60:00}");
    }

    void UpdateWeakPracticeButton(string? target)
    {
        WeakPractice.Visibility = Show(target != null && (Trainer.DrillKeys is not { } allowed || target.All(allowed.Contains)));
        WeakPractice.Content = target != null ? T("drill.weak", Route(target)) : "";
    }

    void RenderSummary(LiveStats live)
    {
        UpdateFingerAdvice();
        var sum = live.LastSummary;
        string label = live.Endless ? T("period.group") : T("period.lesson");
        SpeedLabel.Text = label + " WPM";
        AccuracyLabel.Text = T("summary.accuracy", label);
        PointsLabel.Text = T("summary.score", label);
        Speed.Text = sum?.Wpm.ToString("0") ?? "—";
        Accuracy.Text = sum?.Accuracy.ToString("0.0%") ?? "—";
        Points.Text = sum?.Score.ToString("N0") ?? "—";
        void Delta(TextBlock block, double? value, string format)
        {
            block.Text = value is double n ? "  " + n.ToString(format) : "";
            block.Foreground = value > 0 ? theme.Correct : value < 0 ? theme.Error : theme.Muted;
        }
        Delta(SpeedDelta, sum?.WpmDelta, "+0.0;-0.0;0.0");
        Delta(AccuracyDelta, sum?.AccuracyDelta * 100, "+0.0' pp';-0.0' pp';0.0' pp'");
        AccuracyDelta.ToolTip = T("metric.delta");
        Delta(PointsDelta, sum?.ScoreDelta, "+0;-0;0");

        UpdateWeakPracticeButton(reviewPracticeTarget ?? sum?.WeakTarget);
        SummaryBadgeText.Text = sum?.Announcement switch
        {
            "解锁" => T("course.unlocked", sum.NextFocus.ToUpperInvariant()),
            "复习" => T("course.review", sum.NextFocus.ToUpperInvariant()),
            _ => ""
        };
        if (sum == null)
        {
            SummaryText.Text = live.Endless ? T("endless.intro") : T("course.intro");
            return;
        }
        string heat = sum.HasFocusHeat
            ? T("summary.heat", sum.FocusKey.ToUpperInvariant(), sum.FocusHeatBefore, sum.FocusHeatAfter) : "";
        string goal = !live.Endless && !sum.Counted ? T("summary.goal") : "";
        SummaryText.Text = T("summary.stats", label, sum.Words, sum.BestStreak, heat, goal);
    }

    bool RenderStream(Snapshot s)
    {
        var live = s.Live;
        bool stream = live != null;
        bool typing = stream && s.Result == null;
        bool progressive = live?.Course != null;
        Advance.Visibility = RollBack.Visibility = CourseStatus.Visibility = Show(progressive);
        EndlessToggle.Visibility = EndRun.Visibility = Show(typing);
        StreamStage.Visibility = Show(typing);
        StreamStage.Effect = s.Paused && typing ? pauseBlur : null;
        StreamStage.Opacity = s.Paused ? .28 : 1;
        StreamStage.IsHitTestVisible = !s.Paused;
        Classic.Visibility = Show(!typing);
        Guide.Opacity = s.Paused && s.Result == null ? 0 : 1;
        PauseCard.Visibility = Show(s.Paused && s.Result == null);
        Daily.Visibility = HeatPanel.Visibility = PointsPanel.Visibility = Show(stream);
        ClassicTitle.Visibility = DurationPanel.Visibility = Show(!stream);
        KeysToggle.Visibility = Show(typing && !s.Paused);
        KeysToggle.Content = boardOpen ? T("keyboard.hide") : T("keyboard.show");
        Board.Visibility = Show(!stream || boardOpen);
        Next.Content = stream ? T("action.lesson") : T("action.next");
        Guide.HorizontalAlignment = s.Result == null ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        if (live == null)
        {
            renderedBaseline = null;
            return false;
        }
        if (!ReferenceEquals(live.Baseline, renderedBaseline))
        {
            renderedBaseline = live.Baseline;
            RenderSummary(live);
            RenderRibbon(live.Baseline, s.Lesson.Focus);
        }
        FingerSuggestion.IsEnabled = WeakPractice.IsEnabled = !Trainer.Saving && !Trainer.Unsaved;
        EndlessToggle.Content = live.Endless ? T("endless.on") : T("endless.off");
        EndRun.Content = live.Endless ? T("endless.end") : T("course.end");
        if (!Trainer.Saving && Trainer.Notice == "" && !Trainer.IsTest)
            Notice.Text = live.Endless
                ? T("endless.hint")
                : T("course.hint");
        Count.Text = "";
        if (s.Result != null)
        {
            Classic.Effect = null;
            Classic.Opacity = 1;
            bool emptyRun = s.Result.Total == 0 && s.Result.Skips == 0 && live.Words == 0;
            Prompt.Foreground = theme.Accent;
            Prompt.FontFamily = FontFamily;
            Prompt.Text = emptyRun ? T("result.ended") : s.Result.Interrupted ? T("result.interrupted") : T("result.finished");
            Entry.Inlines.Add(new Run(emptyRun
                ? T("result.empty")
                : T("result.stats", $"{s.Result.Wpm:0}", $"{s.Result.Accuracy:P1}", live.Words, live.Score, live.Best, s.Result.Skips))
            {
                FontFamily = FontFamily,
                FontSize = 15,
                Foreground = theme.Secondary
            });
            Guide.Text = emptyRun
                ? T("result.start")
                : Trainer.IsTest
                    ? T("result.test")
                    : s.Result.Interrupted
                        ? T("result.saved")
                        : live.Best > live.PreviousBest
                            ? T("result.best")
                            : T("result.continue");
            if (Trainer.Unsaved || Trainer.Saving) Guide.Text = Notice.Text;
            Highlight();
            return true;
        }
        LessonProgressPanel.Visibility = Show(!live.Endless);
        LessonProgressFill.Width = 96d * s.Index / live.LessonWords;
        LessonProgressText.Text = T("course.words", s.Index, live.LessonWords);
        PracticeText.Display(s, theme);
        ShowFingering(s, s.Caret, StreamGuide);
        return true;
    }

    void RenderRibbon(LessonBaseline baseline, string focus)
    {
        var course = baseline.Course;
        for (int i = 0; i < 26; i++)
        {
            var (frame, key, bar) = cells[i];
            var track = (Border)bar.Parent;
            char letter = course?.Order[i] ?? (char)('a' + i);
            key.Text = char.ToUpperInvariant(letter).ToString();
            bool locked = course != null && !course.Allowed.Contains(letter);
            int level = baseline.Heat[letter - 'a'];
            bool target = letter == focus[0];
            bool mastered = course != null ? course.Mastered.Contains(letter) : level >= 75;

            var color = locked ? theme.Muted :
                mastered ? theme.Correct :
                level > 0 && level < 60 && course == null ? theme.Error :
                theme.Text;

            track.Background = locked ? Brushes.Transparent : theme.TrackBg;
            bar.Background = target ? theme.Accent : color;
            bar.Width = locked ? 0 : 18 * level / 100d;

            key.Foreground = target ? theme.Accent : color;
            key.Opacity = locked && lightTheme ? 0.55 : 1.0;
            frame.Background = target ? theme.AccentSoft : locked ? Brushes.Transparent : theme.KeyBg;
            frame.BorderBrush = target ? theme.Accent : locked ? theme.BorderSubtle : theme.KeyBorder;
            frame.BorderThickness = locked ? new Thickness(1) : new Thickness(1, 1, 1, 2);
            frame.ToolTip = locked
                ? T("course.order", key.Text, course!.Order.IndexOf(letter) + 1)
                : T("course.heat", key.Text, level);
        }

        FocusLabel.Text = T("course.focus", focus.ToUpperInvariant(), baseline.Heat[focus[0] - 'a']);
        if (course != null) RenderCourse(course, focus);
    }

    void RenderCourse(CourseView p, string focus)
    {
        int n = p.Allowed.Length;
        Advance.IsEnabled = n < 26;
        RollBack.IsEnabled = n > 6;
        Advance.Content = n == 26 ? T("course.allKeys") : T("course.next", char.ToUpperInvariant(p.Order[n]));
        SampleFill.Width = 68 * p.Samples / 60d;
        string speed = p.Speed?.ToString("0%") ?? "—";
        string accuracy = p.Samples == 0 ? "—" : p.Accuracy.ToString("0.0%");
        string keyLabel = (p.Focus.Length > 0 ? p.Focus : focus).ToUpperInvariant();
        CourseInfo.Text = T("course.info", keyLabel, p.Samples, accuracy, speed, n);
        CourseInfo.ToolTip = T("course.tooltip", keyLabel, $"{p.RequiredAccuracy:0%}", $"{p.RequiredSpeed:0%}");
    }
}
