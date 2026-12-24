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
        ThemeToggle.Content = lightTheme ? "深色" : "浅色";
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
            Notice.Text = "主题偏好未保存，本次切换仍然生效";
        }
    }

    void InitializeStreamView()
    {
        // Reserve the paragraph, controls and test banner before sizing the keyboard.
        Workspace.SizeChanged += (_, _) =>
        {
            BrandLabel.Visibility = Show(ActualWidth >= 940);
            Board.MaxHeight = Math.Clamp(Workspace.ActualHeight - 424, 68, 164);
            ResizeReview(Board.MaxHeight < 128);
        };
        Track.SizeChanged += (_, _) =>
        {
            if (model.State.Live is { } live) StreamMetrics(live);
        };
        if (model.State.Live?.Course is { } initial)
        {
            for (int n = 6; n <= initial.Order.Length; n++)
                StartLevel.Items.Add($"{char.ToUpperInvariant(initial.Order[n - 1])}  ·  已开放 {n} 键   {initial.Order[..n].ToUpperInvariant()}");
            StartLevel.SelectedIndex = 0;
        }
        VersionLabel.Text = $"F11 全屏 · v{typeof(App).Assembly.GetName().Version?.ToString(3)}";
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
            Notice.Text = "键盘偏好未保存，本次选择仍然生效";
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
        DailyText.Text = Trainer.IsTest ? "测试模式 · 不计入今日目标" : live.Endless
            ? $"{ms / 60000:00}:{ms / 1000 % 60:00} / {live.DailyMinutes} 分钟"
            : $"{live.TodayLessons} / {live.DailyMinutes} 课   ·   {ms / 60000:00}:{ms / 1000 % 60:00}";
    }

    void UpdateWeakPracticeButton(string? target)
    {
        WeakPractice.Visibility = Show(target != null);
        WeakPractice.Content = target != null ? $"练此弱点  {Route(target)}" : "";
    }

    void RenderSummary(LiveStats live)
    {
        var sum = live.LastSummary;
        string label = live.Endless ? "上一组" : "上一课";
        SpeedLabel.Text = label + " WPM";
        AccuracyLabel.Text = label + "首击准确率";
        PointsLabel.Text = label + "得分";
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
        AccuracyDelta.ToolTip = "与前一次相比，首击准确率变化的百分点";
        Delta(PointsDelta, sum?.ScoreDelta, "+0;-0;0");

        UpdateWeakPracticeButton(reviewPracticeTarget ?? sum?.WeakTarget);
        SummaryBadgeText.Text = sum?.Announcement switch
        {
            "解锁" => $"解锁新键 {sum.NextFocus.ToUpperInvariant()}",
            "复习" => $"复习 {sum.NextFocus.ToUpperInvariant()}",
            _ => ""
        };
        if (sum == null)
        {
            SummaryText.Text = live.Endless ? "每 10 词自动换组，组末按空格继续" : "敲完最后一个字母自动换课，直接输入下一课首字母";
            return;
        }
        string heat = sum.HasFocusHeat
            ? $"   ·   {sum.FocusKey.ToUpperInvariant()} 熟练度 {sum.FocusHeatBefore}% → {sum.FocusHeatAfter}%" : "";
        string goal = !live.Endless && !sum.Counted ? "   ·   不足 80%，未计入目标" : "";
        SummaryText.Text = $"{label}   {sum.Words} 词   ·   最长连对 {sum.BestStreak}{heat}{goal}";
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
        Classic.Visibility = ClassicGuide.Visibility = Show(!typing);
        Guide.Opacity = s.Paused && s.Result == null ? 0 : 1;
        PauseCard.Visibility = Show(s.Paused && s.Result == null);
        Daily.Visibility = HeatPanel.Visibility = PointsPanel.Visibility = Show(stream);
        ClassicTitle.Visibility = DurationPanel.Visibility = Show(!stream);
        KeysToggle.Visibility = Show(typing && !s.Paused);
        KeysToggle.Content = boardOpen ? "隐藏键盘" : "显示键盘";
        Board.Visibility = Show(!stream || boardOpen);
        Next.Content = stream ? "下一课  Enter" : "下一轮  Enter";
        Guide.HorizontalAlignment = stream ? HorizontalAlignment.Center : HorizontalAlignment.Left;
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
        WeakPractice.IsEnabled = !Trainer.Saving && !Trainer.Unsaved;
        EndlessToggle.Content = live.Endless ? "无限流：开" : "无限流：关";
        EndRun.Content = live.Endless ? "结束结算" : "结束本课";
        if (!Trainer.Saving && Trainer.Notice == "" && !Trainer.IsTest)
            Notice.Text = live.Endless
                ? "无限流   ·   空格换组   ·   Tab 跳词   ·   Esc 暂停"
                : "中点表示空格   ·   Tab 跳词   ·   Esc 暂停";
        Count.Text = "";
        if (s.Result != null)
        {
            Classic.Effect = null;
            Classic.Opacity = 1;
            bool emptyRun = s.Result.Total == 0 && s.Result.Skips == 0 && live.Words == 0;
            Prompt.Foreground = theme.Accent;
            Prompt.FontFamily = FontFamily;
            Prompt.Text = emptyRun ? "本课已结束" : s.Result.Interrupted ? "本课已中止" : "训练完成";
            Entry.Inlines.Add(new Run(emptyRun
                ? "本次尚未开始输入，未写入训练记录"
                : $"{s.Result.Wpm:0} WPM   ·   首击 {s.Result.Accuracy:P1}   ·   完成 {live.Words} 词   ·   得分 {live.Score}   ·   最长连对 {live.Best}   ·   跳过 {s.Result.Skips} 词")
            {
                FontFamily = FontFamily,
                FontSize = 15,
                Foreground = theme.Secondary
            });
            Guide.Text = emptyRun
                ? "按 Enter 开始新课，或点击上方切换模式"
                : Trainer.IsTest
                    ? "测试结束，未写入正式记录"
                    : s.Result.Interrupted
                        ? "已保存已练部分，按 Enter 开始下一课"
                        : live.Best > live.PreviousBest
                            ? "刷新最长连对纪录！按 Enter 继续"
                            : "已保存本次训练，按 Enter 开始新一轮";
            if (Trainer.Unsaved || Trainer.Saving) Guide.Text = Notice.Text;
            Highlight("");
            return true;
        }
        LessonProgressPanel.Visibility = Show(!live.Endless);
        LessonProgressFill.Width = 96d * s.Index / live.LessonWords;
        LessonProgressText.Text = $"{s.Index}/{live.LessonWords} 词";
        PracticeText.Display(s, theme);
        string next = s.ExpectingSpace ? "Space" : char.ToUpperInvariant(s.Word[s.Caret]).ToString();
        Highlight(s.Paused ? "" : next, s.WrongKey != null && !s.Paused);
        StreamGuide.Foreground = s.Hint != "" ? theme.Error : theme.Secondary;
        StreamGuide.Text = s.Idle ? "已自动暂停，继续输入即可恢复" :
            s.Hint != "" ? $"{s.Hint}  ·  目标 {next}" : !boardOpen ? "" :
            ReviewDeck.Visibility == Visibility.Visible ? $"下方为{(live.Endless ? "上一组" : "上一课")}分析   ·   输入 {next} 继续" :
            s.ExpectingSpace ? "按空格继续" : $"{FingerName(next)}  ·  {next}";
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
                ? $"{key.Text}  ·  第 {course!.Order.IndexOf(letter) + 1} 个开放"
                : $"{key.Text}  ·  熟练度 {level}%";
        }

        FocusLabel.Text = $"重点键 {focus.ToUpperInvariant()}  ·  {FingerName(focus.ToUpperInvariant())}  ·  {baseline.Heat[focus[0] - 'a']}%";
        if (course != null) RenderCourse(course, focus);
    }

    void RenderCourse(CourseView p, string focus)
    {
        int n = p.Allowed.Length;
        Advance.IsEnabled = n < 26;
        RollBack.IsEnabled = n > 6;
        Advance.Content = n == 26 ? "全部开放" : $"解锁下一键  {char.ToUpperInvariant(p.Order[n])}";
        SampleFill.Width = 68 * p.Samples / 60d;
        string speed = p.Speed?.ToString("0%") ?? "—";
        string accuracy = p.Samples == 0 ? "—" : p.Accuracy.ToString("0.0%");
        string keyLabel = (p.Focus.Length > 0 ? p.Focus : focus).ToUpperInvariant();
        CourseInfo.Text = $"{keyLabel} 样本 {p.Samples}/60  ·  首击 {accuracy}  ·  速度 {speed}  ·  {n}/26 键";
        CourseInfo.ToolTip = $"当前重点键 {keyLabel} 的最近 60 次样本进度。达标解锁条件：60/60 样本、首击 ≥ {p.RequiredAccuracy:0%}、相对速度 ≥ {p.RequiredSpeed:0%}。";
    }
}
