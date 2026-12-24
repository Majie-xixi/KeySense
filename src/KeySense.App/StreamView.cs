using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using KeySense.Core;

namespace KeySense.App;

public partial class MainWindow
{
    readonly List<(Border Frame, TextBlock Key, Border Bar)> cells = [];
    bool boardOpen;
    bool lightTheme;
    string lastAnnouncement = "";
    WindowState priorWindow;
    // Purely visual inactivity debounce, independent of the training clock.
    readonly DispatcherTimer reveal = new() { Interval = TimeSpan.FromMilliseconds(2200) };
    readonly TranslateTransform laneMotion = new();
    Snapshot? lastFrame;
    string normalGuide = "";
    readonly BlurEffect pauseBlur = new() { Radius = 7 };
    bool dimmed;
    int lastWrongPulse;

    string BoardPreference => Path.Combine(Trainer.DirectoryPath, "Config", "show-keyboard.txt");
    string ThemePreference => Path.Combine(Trainer.DirectoryPath, "Config", "theme.txt");

    void FlashWrong()
    {
        var brush = new SolidColorBrush(theme.ErrorColor);
        LaneCaret.Background = brush;
        if (LaneCaret.Effect is DropShadowEffect glow) glow.Color = theme.ErrorColor;
        brush.BeginAnimation(SolidColorBrush.ColorProperty,
            new ColorAnimation(theme.ErrorColor, theme.AccentColor, TimeSpan.FromMilliseconds(180)));
    }

    void ApplyTheme()
    {
        theme = lightTheme ? ThemePalette.Light : ThemePalette.Dark;
        theme.ApplyTo(Resources);
        LeftFade.Width = RightFade.Width = lightTheme ? 110 : 32;
        LeftFade.Background = theme.CreateEdgeFade(fromLeft: true);
        RightFade.Background = theme.CreateEdgeFade(fromLeft: false);
        LaneCaret.Background = theme.Accent;
        if (LaneCaret.Effect is DropShadowEffect glow)
        {
            glow.Color = theme.AccentColor;
            glow.Opacity = lightTheme ? 0.25 : 0.48;
        }
        ThemeToggle.Content = lightTheme ? "深色" : "浅色";
        UpdateWindowFrame();
        Render();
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

    void DimHeader()
    {
        if (model.State is not { Live: not null, Result: null, Paused: false, Idle: false } ||
            Overlay.IsVisible || Trainer.Unsaved) return;
        reveal.Stop();
        reveal.Start();
        if (dimmed) return;
        dimmed = true;
        UpdateGuide(model.State, model.State.Live!);
        foreach (var item in surroundings) Fade(item, 0);
        Fade(TestBanner, .65);
    }

    UIElement[] surroundings => [Navigation, HistoryButton, Trial, ThemeToggle, Daily,
        MetricsPanel, HeatPanel, BottomBar, LessonProgressPanel];

    void RestoreHeader()
    {
        if (!dimmed) return;
        reveal.Stop();
        dimmed = false;
        Guide.Text = normalGuide;
        foreach (var item in surroundings) Fade(item, 1);
        Fade(TestBanner, 1);
    }

    static void Fade(UIElement item, double target) => item.BeginAnimation(OpacityProperty,
        new DoubleAnimation(item.Opacity, target, TimeSpan.FromMilliseconds(200)));

    void InitializeStreamView()
    {
        StreamText.RenderTransform = LaneCaret.RenderTransform = laneMotion;
        reveal.Tick += (_, _) => RestoreHeader();
        Lane.SizeChanged += (_, _) => Render();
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
        try { boardOpen = File.Exists(BoardPreference) && File.ReadAllText(BoardPreference).Trim() == "1"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { boardOpen = false; }
        try { lightTheme = File.Exists(ThemePreference) && File.ReadAllText(ThemePreference).Trim() == "light"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { lightTheme = false; }

        for (int i = 0; i < 26; i++)
        {
            var key = new TextBlock
            {
                Text = ((char)('A' + i)).ToString(),
                FontSize = 14,
                FontWeight = FontWeights.Medium,
                FontFamily = new FontFamily("Cascadia Mono, JetBrains Mono, Consolas"),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var bar = new Border { Height = 2, CornerRadius = new(1), HorizontalAlignment = HorizontalAlignment.Left };
            var track = new Border { Width = 18, Height = 2, CornerRadius = new(1), Child = bar, Margin = new(0, 5, 0, 0) };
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
        Points.Text = live.Score.ToString("N0");
        Combo.Text = live.Streak.ToString();
        double trackWidth = Track.ActualWidth > 0 ? Track.ActualWidth : 720;
        if (live.Endless)
        {
            Fill.Width = trackWidth * Math.Clamp(live.TodayMs / (live.DailyMinutes * 60000d), 0, 1);
            DailyText.Text = Trainer.IsTest
                ? "测试模式 · 不计入今日目标"
                : $"{live.TodayMs / 60000:00}:{live.TodayMs / 1000 % 60:00} / {live.DailyMinutes}m · {live.Days} 天";
        }
        else
        {
            Fill.Width = trackWidth * Math.Clamp(live.TodayLessons / (double)live.DailyMinutes, 0, 1);
            DailyText.Text = Trainer.IsTest
                ? "测试模式 · 不计入今日目标"
                : $"{live.TodayLessons}/{live.DailyMinutes} 课 · {live.TodayMs / 60000:00}:{live.TodayMs / 1000 % 60:00} · {live.Days} 天";
        }
    }

    bool RenderStream(Snapshot s)
    {
        var live = s.Live;
        bool stream = live != null;
        bool active = stream && !s.Paused && s.Result == null;
        bool showLane = stream && s.Result == null;
        bool showSummary = stream && s.Result != null && live?.Summary != null;
        var course = live?.Course;
        string displayFocus = course is { Focus.Length: > 0 } ? course.Focus : s.Lesson.Focus;
        Advance.Visibility = RollBack.Visibility = CourseStatus.Visibility = Show(course != null);
        EndlessToggle.Visibility = Show(stream && s.Result == null);
        EndlessToggle.Content = live?.Endless == true ? "无限流：开" : "无限流：关";
        if (course != null) RenderCourse(course, displayFocus);
        else lastAnnouncement = "";
        AdvanceToast.Visibility = Show(course != null && active);
        LessonProgressPanel.Visibility = Show(stream && !live!.Endless && s.Result == null);
        if (stream && !live!.Endless && s.Result == null)
        {
            int done = s.Index;
            int total = Math.Max(1, live.LessonWords);
            int left = Math.Max(0, total - done);
            double barW = LessonProgressTrack.ActualWidth > 0 ? LessonProgressTrack.ActualWidth : 280;
            LessonProgressFill.Width = barW * Math.Clamp(done / (double)total, 0, 1);
            LessonProgressText.Text = $"{done}/{total} 词  ·  剩余 {left}";
        }
        Lane.Visibility = Show(showLane);
        Lane.Effect = s.Paused && showLane ? pauseBlur : null;
        Lane.Opacity = s.Paused && showLane ? 0.28 : 1.0;
        Classic.Visibility = Show(!showLane && !showSummary);
        SummaryCard.Visibility = Show(showSummary);
        Guide.Opacity = (s.Paused && s.Result == null) || showSummary ? 0 : 1;
        PauseCard.Visibility = Show(s.Paused && s.Result == null);
        Daily.Visibility = HeatPanel.Visibility = ComboPanel.Visibility = PointsPanel.Visibility = Show(stream);
        ClassicTitle.Visibility = Show(!stream);
        KeysToggle.Visibility = Show(stream && s.Result == null && !s.Paused);
        KeysToggle.Content = boardOpen ? "隐藏键盘" : "显示键盘";
        Board.Visibility = Show(!stream || boardOpen);
        Next.Content = stream ? "下一课  Enter" : "下一轮  Enter";
        if (showSummary) Next.Visibility = Visibility.Collapsed;
        EndRun.Visibility = Show(stream && s.Result == null);
        EndRun.Content = live?.Endless == true ? "结束结算" : "结束本课";
        if (!active || s.Idle || Trainer.Unsaved)
        {
            RestoreHeader();
            lastFrame = null;
            laneMotion.BeginAnimation(TranslateTransform.XProperty, null);
        }
        Guide.HorizontalAlignment = stream ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        Guide.Margin = new Thickness(0);
        if (live == null) return false;
        if (!Trainer.Saving && Trainer.Notice == "")
            Notice.Text = live.Endless
                ? "无限连续流  ·  Tab 跳词  ·  Esc 暂停  ·  暂停内可切回分段课程"
                : "逐字推进，敲对前进  ·  Tab 跳词  ·  Esc 暂停  ·  本课敲完自动结算";

        string focus = displayFocus;
        for (int i = 0; i < 26; i++)
        {
            var (frame, key, bar) = cells[i];
            var track = (Border)bar.Parent;
            char letter = (char)('a' + i);
            bool locked = course != null && !course.Allowed.Contains(letter);
            int level = live.Heat[i];
            bool target = i == focus[0] - 'a';
            bool mastered = course != null ? course.Mastered.Contains(letter) : level >= 75;

            var color = locked ? theme.Muted :
                mastered ? theme.Correct :
                level > 0 && level < 60 && course == null ? theme.Error :
                theme.Text;

            track.Background = locked ? Brushes.Transparent : theme.TrackBg;
            bar.Background = target ? theme.Accent : color;
            bar.Width = locked ? 0 : 18 * level / 100d;

            key.Foreground = target ? theme.Accent : color;
            key.Opacity = locked && lightTheme ? 0.45 : 1.0;
            frame.Background = target ? theme.AccentSoft : Brushes.Transparent;
            frame.BorderBrush = Brushes.Transparent;
            frame.BorderThickness = new Thickness(0);
            frame.ToolTip = locked
                ? $"{key.Text}  ·  第 {course!.Order.IndexOf(letter) + 1} 个开放"
                : $"{key.Text}  ·  熟练度 {level}%";
        }

        bool focusShifted = s.Result != null && course != null && displayFocus != s.Lesson.Focus;
        FocusLabel.Text = $"{(focusShifted ? "下课重点" : "重点键")} {focus.ToUpperInvariant()}  ·  {FingerName(focus.ToUpperInvariant())}  ·  {live.Heat[focus[0] - 'a']}%";
        if (Trainer.IsTest) Notice.Text = "测试模式  ·  不写入训练记录、目标或解锁进度";
        Count.Text = "";
        if (s.Result != null)
        {
            Classic.Effect = null;
            Classic.Opacity = 1.0;
            if (live.Summary is { } sum)
            {
                SummaryWpm.Text = sum.Wpm.ToString("0");
                SummaryAcc.Text = sum.Accuracy.ToString("0.0%");
                SummaryScore.Text = $"+{sum.Score}";
                SummaryStreak.Text = $"最长连对 {sum.BestStreak}";
                if (sum.WpmDelta is { } dw)
                {
                    SummaryWpmDelta.Text = $"{(dw >= 0 ? "+" : "")}{dw:F1} WPM";
                    SummaryWpmDelta.Foreground = dw >= 0 ? theme.Correct : theme.Error;
                }
                else
                {
                    SummaryWpmDelta.Text = "首课基线";
                    SummaryWpmDelta.Foreground = theme.Muted;
                }
                if (sum.AccuracyDelta is { } da)
                {
                    SummaryAccDelta.Text = $"{(da >= 0 ? "+" : "")}{da:P1}";
                    SummaryAccDelta.Foreground = da >= 0 ? theme.Correct : theme.Error;
                }
                else
                {
                    SummaryAccDelta.Text = "首课基线";
                    SummaryAccDelta.Foreground = theme.Muted;
                }
                int hd = sum.FocusHeatAfter - sum.FocusHeatBefore;
                SummaryFocusDelta.Text = $"重点键 {sum.FocusKey.ToUpperInvariant()}  {sum.FocusHeatBefore}% → {sum.FocusHeatAfter}% ({(hd >= 0 ? "+" : "")}{hd}%)";
                SummaryDailyLessons.Text = Trainer.IsTest
                    ? "测试模式 · 未计入"
                    : !s.Result.CountsAsLesson() ? "完成不足 80% · 未计入今日目标"
                    : $"今日 {sum.TodayLessons} / {sum.DailyGoalLessons} 课";
                bool hasBadge = sum.Announcement != "" || sum.NextFocus != sum.FocusKey;
                SummaryBadge.Visibility = Show(hasBadge);
                SummaryBadgeText.Text = sum.Announcement == "解锁"
                    ? $"解锁新键 {sum.NextFocus.ToUpperInvariant()}"
                    : sum.Announcement == "复习"
                        ? $"下课复习 {sum.NextFocus.ToUpperInvariant()}"
                        : $"下课切换 {sum.NextFocus.ToUpperInvariant()}";
                Highlight("");
                return true;
            }
            bool emptyRun = s.Result.Total == 0 && s.Result.Skips == 0 && live.Words == 0;
            Prompt.Foreground = theme.Accent;
            Prompt.FontFamily = FontFamily;
            Prompt.Text = emptyRun ? "本课已结束" : s.Result.Interrupted ? "本课已中止" : "训练完成";
            Entry.Inlines.Add(new Run(emptyRun
                ? "本次尚未开始输入，未写入训练记录"
                : $"完成 {live.Words} 词   ·   得分 {live.Score}   ·   最长连对 {live.Best}   ·   跳过 {s.Result.Skips} 词")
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
        DrawLane(s, live);
        if (s.Paused) Highlight("");
        return true;
    }

    void RenderCourse(CourseView p, string focus)
    {
        string announcement = p.Announcement == "" ? "" : p.Announcement + focus;
        if (announcement != "" && announcement != lastAnnouncement)
        {
            ToastText.Text = $"{(p.Announcement == "解锁" ? "新键已解锁" : "薄弱键复习")}  {focus.ToUpperInvariant()}  ·  {FingerName(focus.ToUpperInvariant())}";
            AdvanceToast.BeginAnimation(OpacityProperty, null);
            AdvanceToast.Opacity = 1;
            AdvanceToast.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(350))
            { BeginTime = TimeSpan.FromSeconds(2.5) });
        }
        lastAnnouncement = announcement;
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

    void DrawLane(Snapshot s, LiveStats live)
    {
        var list = s.Lesson.Text.Split(' ');
        var prior = live.Previous;
        if (prior.Length > 0) prior += " ";
        if (prior.Length > 20) prior = prior[^20..];
        string rest = string.Join(' ', list.Skip(s.Index + 1).Concat(live.Upcoming.Split(' ')));
        StreamText.Inlines.Clear();
        void Put(string value, Brush brush, Brush? background = null, TextDecorationCollection? decorations = null)
        {
            var run = new Run(value) { Foreground = brush };
            if (background != null) run.Background = background;
            if (decorations != null) run.TextDecorations = decorations;
            StreamText.Inlines.Add(run);
        }
        Put(prior, theme.Muted);
        if (s.Caret > 0) Put(s.Word[..Math.Min(s.Caret, s.Word.Length)], theme.Correct);
        bool wrong = s.WrongKey != null;
        if (s.Caret < s.Word.Length)
        {
            Put(s.Word[s.Caret].ToString(), wrong ? theme.Error : theme.Text, wrong ? theme.ErrorBg : theme.CurrentBg);
            if (s.Caret + 1 < s.Word.Length) Put(s.Word[(s.Caret + 1)..], theme.Text);
            if (rest.Length > 0) Put(" ", theme.Secondary);
        }
        else
        {
            Put(" ", wrong ? theme.Error : theme.Accent, wrong ? theme.ErrorBg : theme.CurrentBg, TextDecorations.Underline);
        }
        if (rest.Length > 0) Put(rest[..Math.Min(36, rest.Length)], theme.Secondary);

        var glyph = new FormattedText("M", System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, new Typeface(StreamText.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            StreamText.FontSize, theme.Text, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        double caretX = Lane.ActualWidth > 0 ? Math.Round(Lane.ActualWidth * 0.28) : 280;
        Canvas.SetLeft(LaneCaret, caretX - 4);
        Canvas.SetLeft(StreamText, caretX - (prior.Length + s.Caret) * glyph.Width);
        if (SystemParameters.ClientAreaAnimation && lastFrame is { } before &&
            ((before.Lesson == s.Lesson && before.Index == s.Index && s.Caret == before.Caret + 1) ||
             (before.ExpectingSpace && s.Caret == 0 &&
              (s.Index == before.Index + 1 || (live.Endless && s.Index == 0 && before.Index > 0)))))
        {
            var offset = Math.Min(laneMotion.X + glyph.Width, glyph.Width * 1.5);
            laneMotion.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(offset, 0, TimeSpan.FromMilliseconds(74))
                {
                    DecelerationRatio = 1, FillBehavior = FillBehavior.Stop
                });
        }
        lastFrame = s.Paused || s.Idle ? null : s;

        if (s.WrongPulse != lastWrongPulse)
        {
            lastWrongPulse = s.WrongPulse;
            FlashWrong();
        }
        else if (!wrong)
        {
            LaneCaret.Background = theme.Accent;
            if (LaneCaret.Effect is DropShadowEffect glow) glow.Color = theme.AccentColor;
        }

        string next = s.ExpectingSpace ? "Space" : s.Word[s.Caret].ToString().ToUpperInvariant();
        Highlight(next);
        Guide.Foreground = s.Hint != "" ? theme.Error : theme.Secondary;
        normalGuide = s.Idle ? "已自动暂停，继续输入即可恢复" :
            s.Hint != "" ? $"{s.Hint}  ·  目标 {next}" :
            s.ExpectingSpace ? "按空格继续" : $"{FingerName(next)}  ·  {next}";
        UpdateGuide(s, live);
    }

    void UpdateGuide(Snapshot s, LiveStats live)
    {
        Guide.Text = !dimmed || s.WrongKey != null || s.Hint != "" || boardOpen ? normalGuide :
            live.Course is { Focus.Length: > 0 } course
                ? $"{course.Focus.ToUpperInvariant()} 熟练度 {live.Heat[course.Focus[0] - 'a']}%   ·   连击 {live.Streak}"
                : $"连击 {live.Streak}";
    }
}
