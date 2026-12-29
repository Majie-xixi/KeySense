using static KeySense.Core.I18n;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Documents;
using System.Windows.Threading;
using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using KeySense.Core;
using Digit = KeySense.Core.Finger;

namespace KeySense.App;

public partial class MainWindow : Window
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    void UpdateWindowFrame()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        int darkMode = lightTheme ? 0 : 1;
        DwmSetWindowAttribute(handle, 20, ref darkMode, sizeof(int));
        int roundCorners = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(handle, 33, ref roundCorners, sizeof(int));
        var c = theme.BorderColor;
        int borderColorRef = c.R | (c.G << 8) | (c.B << 16);
        DwmSetWindowAttribute(handle, 34, ref borderColorRef, sizeof(int));
    }

    void UpdateChromeState()
    {
        bool maximized = WindowState == WindowState.Maximized;
        RootGrid.Margin = maximized && WindowStyle != WindowStyle.None ? new Thickness(7) : new Thickness(0);
        MaxIcon.Data = Geometry.Parse(maximized
            ? "M 2.5,2.5 L 2.5,0.5 L 9.5,0.5 L 9.5,7.5 L 7.5,7.5 M 0.5,2.5 L 7.5,2.5 L 7.5,9.5 L 0.5,9.5 Z"
            : "M 0.5,0.5 L 9.5,0.5 L 9.5,9.5 L 0.5,9.5 Z");
    }

    readonly PracticeModel model;
    readonly IUpdater updater;
    ITrainer Trainer => model.Trainer;
    ThemePalette theme = ThemePalette.Dark;
    readonly Dictionary<string, (Border Box, TextBlock Label, Border? Homing, Border? Zone)> caps = [];
    readonly List<(Border Box, TextBlock Label, Digit Shift)> modCaps = [];
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    bool closing;
    ReleaseInfo? availableRelease;
    CancellationTokenSource? updateCts;
    bool updating;
    int reportDays = 7;
    string lastReportMarkdown = "";
    readonly SemaphoreSlim reportGate = new(1, 1);
    int reportRequest;
    Func<Task>? pendingDialogAction;

    public MainWindow(PracticeModel vm, IUpdater updater)
    {
        InitializeComponent();
        model = vm;
        this.updater = updater;
        DataContext = vm;
        BuildKeyboard();
        InitializeStreamView();
        InitializeLanguagePicker();
        ApplyTheme();
        if (Catalog.HasInvalidTranslations) Notice.Text = T("language.invalid");
        SourceInitialized += (_, _) =>
        {
            UpdateWindowFrame();
            TaskbarIdentity.Attach(new WindowInteropHelper(this).Handle);
        };
        StateChanged += (_, _) => UpdateChromeState();
        DataObject.AddPastingHandler(this, (_, args) => { args.CancelCommand(); RejectBatch(); });
        vm.PropertyChanged += (_, _) => Render();
        PreviewKeyDown += OnKey;
        PreviewTextInput += OnText;
        Deactivated += async (_, _) => await Send("Blur");
        Closing += BeforeClosing;
        timer.Tick += (_, _) =>
        {
            var s = Trainer.Read();
            if (s.Idle != model.State.Idle) model.Refresh();
            else if (s.Live == null) Metrics(s);
        };
        timer.Start();
    }

    async void BeforeClosing(object? sender, CancelEventArgs e)
    {
        if (closing) return;
        e.Cancel = true;
        if (Trainer.Saving) { closing = false; return; }
        if (Trainer.IsTest) await Send("Test");
        await Send("End");
        if (Trainer.Unsaved && MessageBox.Show(T("exit.unsaved"), "KeySense", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        closing = true;
        timer.Stop();
        await Dispatcher.InvokeAsync(Close, DispatcherPriority.Background);
    }

    void ShowDialog(string title, string body, string primaryText, Func<Task> onPrimary, string? secondaryText = null)
    {
        DialogTitle.Text = title;
        DialogBody.Text = body;
        DialogPrimary.Content = primaryText;
        DialogSecondary.Content = secondaryText ?? T("action.cancel");
        pendingDialogAction = onPrimary;
        DialogOverlay.Visibility = Visibility.Visible;
    }

    void CloseDialog()
    {
        pendingDialogAction = null;
        DialogOverlay.Visibility = Visibility.Collapsed;
    }

    async Task Send(string action)
    {
        try { await model.Send(action); }
        catch (Exception ex)
        {
            if (action == "专项")
            {
                string aiDir = System.IO.Path.Combine(Trainer.DirectoryPath, "AI");
                string body = ex is System.IO.InvalidDataException
                    ? ex.Message
                    : T("import.failed", aiDir, ex.GetType().Name);
                ShowDialog(T("import.title"), body, T("import.open"), () =>
                {
                    System.IO.Directory.CreateDirectory(aiDir);
                    Process.Start(new ProcessStartInfo(aiDir) { UseShellExecute = true });
                    return Task.CompletedTask;
                }, T("window.close"));
            }
            else
            {
                MessageBox.Show(ex is System.IO.InvalidDataException ? ex.Message :
                    T("action.failed") + ex.GetType().Name, "KeySense");
            }
            model.Refresh();
        }
    }

    async void OnText(object sender, TextCompositionEventArgs e)
    {
        if (LanguagePicker.IsDropDownOpen || DialogOverlay.IsVisible || Overlay.IsVisible || ReportOverlay.IsVisible || UpdateOverlay.IsVisible || Welcome.IsVisible || e.Text.Length == 0) return;
        e.Handled = true;
        if (e.Text.Length != 1 || e.Text[0] is < ' ' or > '~')
        {
            RejectBatch();
            return;
        }
        // A handled KeyDown normally suppresses TextInput. Unicode simulators
        // may send only a TextInput space, which must also reach the engine.
        await Send(e.Text);
    }

    void RejectBatch()
    {
        if (!Trainer.Unsaved) Notice.Text = T("typing.paste");
    }

    async void OnKey(object sender, KeyEventArgs e)
    {
        if (LanguagePicker.IsDropDownOpen) return;
        if (e.Key == Key.F11)
        {
            e.Handled = true;
            if (!e.IsRepeat) ToggleFullscreen();
            return;
        }
        if (Welcome.IsVisible) return;
        if (DialogOverlay.IsVisible)
        {
            if (e.Key == Key.Escape) { CloseDialog(); e.Handled = true; }
            return;
        }
        if (UpdateOverlay.IsVisible)
        {
            if (e.Key == Key.Escape) { CloseUpdateOverlay(); e.Handled = true; }
            return;
        }
        if (ReportOverlay.IsVisible)
        {
            if (e.Key == Key.Escape) { ReportOverlay.Visibility = Visibility.Collapsed; e.Handled = true; }
            return;
        }
        if (Overlay.IsVisible)
        {
            if (e.Key == Key.Escape) { Overlay.Visibility = Visibility.Collapsed; e.Handled = true; }
            return;
        }
        var modifiers = System.Windows.Input.Keyboard.Modifiers;
        if ((e.Key == Key.V && modifiers.HasFlag(ModifierKeys.Control)) ||
            (e.Key == Key.Insert && modifiers.HasFlag(ModifierKeys.Shift)))
        {
            e.Handled = true;
            RejectBatch();
            return;
        }
        if (model.State.Result != null && model.State.Live != null && e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
            return;
        }
        string? key = e.Key switch
        {
            Key.Escape => "Toggle",
            Key.Tab => "Skip",
            Key.Back => "\b",
            Key.Space => " ",
            Key.Enter => "Enter",
            _ => null
        };
        if (key == null) return;
        e.Handled = true;
        if (!e.IsRepeat || e.Key == Key.Back) await Send(key);
    }

    async void ClickAction(object sender, RoutedEventArgs e)
    {
        var action = (string)((Button)sender).Tag;
        switch (action)
        {
            case "WinMin": WindowState = WindowState.Minimized; return;
            case "WinMax": WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; return;
            case "WinClose": Close(); return;
            case "Theme": ToggleTheme(); return;
            case "Update":
                await Send("Pause");
                Overlay.Visibility = Visibility.Collapsed;
                UpdateOverlay.Visibility = Visibility.Visible;
                await CheckForUpdatesAsync();
                return;
            case "UpdateCheck":
                await CheckForUpdatesAsync();
                return;
            case "UpdateInstall":
                await DownloadAndApplyUpdateAsync();
                return;
            case "UpdateWeb":
                Process.Start(new ProcessStartInfo(availableRelease?.HtmlUrl ?? updater.ReleasesPageUrl) { UseShellExecute = true });
                return;
            case "UpdateClose":
                CloseUpdateOverlay();
                return;
            case "Chosen":
                if (StartLevel.SelectedIndex >= 0) await Send("Start:" + (StartLevel.SelectedIndex + 6));
                return;
            case "Keyboard": ToggleBoard(); return;
            case "WeakPractice":
                if (model.State.Live is { } live &&
                    ((ReviewDeck.IsVisible ? reviewPracticeTarget : null) ?? live.LastSummary?.WeakTarget) is { } weak)
                {
                    if (!live.Started) await Send("Practice:" + weak);
                    else
                    {
                        await Send("Pause");
                        ShowDialog(T("drill.name", Route(weak)), T("drill.weakHelp"),
                            T("drill.start"), () => Send("Practice:" + weak));
                    }
                }
                return;
            case "Analysis":
                await Send("Pause");
                if (ReferenceEquals(sender, SummaryAnalysis) &&
                    Trainer.History.Any(r => r.InputModel == InteractionModels.CharBlock && !r.Interrupted && r.Keys.Count > 0))
                    this.days = 0;
                SetHistoryPage(true);
                Overlay.Visibility = Visibility.Visible;
                return;
            case "FingerDrill":
                if (((Button)sender).CommandParameter is not string drill || Trainer.Saving || Trainer.Unsaved) return;
                async Task BeginFingerDrill()
                {
                    Overlay.Visibility = Visibility.Collapsed;
                    await Send(drill);
                }
                if (model.State.Result == null && !Trainer.NeedsStart && model.State.Live?.Started != false)
                {
                    await Send("Pause");
                    ShowDialog(FingerHeading.Text, FingerEvidence.Text + "\n" + T("drill.help"),
                        T("drill.start"), BeginFingerDrill);
                }
                else await BeginFingerDrill();
                return;
            case "RunTarget":
                var target = layer == Layer.Slips ? selectedKeys[..1] : selectedKeys;
                async Task BeginTarget()
                {
                    Overlay.Visibility = Visibility.Collapsed;
                    await Send("Practice:" + target);
                }
                if (model.State.Result == null && !Trainer.NeedsStart)
                    ShowDialog(T("drill.title"), T("drill.help"), T("drill.begin"), BeginTarget);
                else await BeginTarget();
                return;
            case "History":
                await Send("Pause");
                SetHistoryPage(false);
                DataDirLabel.Text = T("data.path", Trainer.DirectoryPath);
                RenderHistoryRows();
                Overlay.Visibility = Visibility.Visible;
                return;
            case "OpenReport":
                Overlay.Visibility = Visibility.Collapsed;
                ReportOverlay.Visibility = Visibility.Visible;
                await LoadReportAsync(reportDays);
                return;
            case "Report:1":
            case "Report:7":
            case "Report:30":
                if (int.TryParse(action[7..], out int days))
                    await LoadReportAsync(days);
                return;
            case "CopyReport":
                if (!string.IsNullOrEmpty(lastReportMarkdown))
                {
                    Clipboard.SetText(lastReportMarkdown);
                    ReportModalStatus.Foreground = theme.Correct;
                    ReportModalStatus.Text = T("report.copied");
                }
                return;
            case "ReportClose":
                ReportOverlay.Visibility = Visibility.Collapsed;
                return;
            case "ChangeDir":
                await ChangeDataDirectoryAsync();
                return;
            case "Folder":
                Process.Start(new ProcessStartInfo(Trainer.DirectoryPath) { UseShellExecute = true }); return;
            case "Close": Overlay.Visibility = Visibility.Collapsed; return;
            case "DialogPrimary":
                var callback = pendingDialogAction;
                CloseDialog();
                if (callback != null) await callback();
                return;
            case "DialogCancel":
                CloseDialog();
                return;
            case "Back":
                if (model.State.Live?.Course is { } backCourse && backCourse.Allowed.Length > 6)
                {
                    char removed = char.ToUpperInvariant(backCourse.Order[backCourse.Allowed.Length - 1]);
                    string testNote = Trainer.IsTest ? T("confirm.test") : T("confirm.backNote");
                    ShowDialog(T("course.back"), T("confirm.back", backCourse.Allowed.Length, backCourse.Allowed.Length - 1, removed, testNote),
                        T("confirm.goBack"), () => Send("Back"));
                }
                return;
            case "Advance":
                if (model.State.Live?.Course is { } advCourse && advCourse.Allowed.Length < 26)
                {
                    char added = char.ToUpperInvariant(advCourse.Order[advCourse.Allowed.Length]);
                    string testNote = Trainer.IsTest ? T("confirm.test") : T("confirm.restart");
                    ShowDialog(T("course.add"), T("confirm.add", added, advCourse.Allowed.Length, advCourse.Allowed.Length + 1, testNote),
                        T("confirm.unlock"), () => Send("Advance"));
                }
                return;
            case "Unlock":
                if (Trainer.NextKeys.Length > 0)
                {
                    string testNote = Trainer.IsTest ? T("confirm.test") : "";
                    ShowDialog(T("course.group"), T("confirm.group", Trainer.NextKeys, testNote),
                        T("confirm.unlock"), () => Send("Unlock"));
                }
                return;
            case "Export":
                await Send(action); ReportStatus.Text = Trainer.Notice; return;
            default: await Send(action); return;
        }
    }

    async Task LoadReportAsync(int days)
    {
        reportDays = days;
        foreach (var (btn, d) in new[] { (Report1, 1), (Report7, 7), (Report30, 30) })
        {
            bool active = d == days;
            btn.Background = active ? theme.AccentSoft : Brushes.Transparent;
            btn.Foreground = active ? theme.Accent : theme.Secondary;
            btn.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }
        int request = ++reportRequest;
        ReportCopy.IsEnabled = false;
        lastReportMarkdown = ReportPreview.Text = "";
        ReportModalStatus.Foreground = theme.Secondary;
        ReportModalStatus.Text = T("report.progress");
        await reportGate.WaitAsync();
        try
        {
            if (request != reportRequest) return;
            string md = await Trainer.ExportReport(days);
            if (request != reportRequest) return;
            ReportCopy.IsEnabled = true;
            lastReportMarkdown = md;
            ReportPreview.Text = md;
            string label = days <= 1 ? T("time.today") : T("time.recent", days);
            ReportModalStatus.Text = T("report.done", label);
        }
        catch (Exception ex)
        {
            if (request != reportRequest) return;
            ReportModalStatus.Foreground = theme.Error;
            ReportModalStatus.Text = ex.Message;
        }
        finally { reportGate.Release(); }
    }

    async Task ChangeDataDirectoryAsync()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = T("data.select"),
            InitialDirectory = System.IO.Directory.Exists(Trainer.DirectoryPath) ? Trainer.DirectoryPath : ""
        };
        if (dialog.ShowDialog(this) != true) return;
        string chosen = dialog.FolderName;
        try
        {
            KeySense.Infrastructure.DataLocation.ValidateTarget(Trainer.DirectoryPath, chosen, KeySense.Infrastructure.InstallLayout.Root);
            bool useExisting = KeySense.Infrastructure.DataLocation.HasExistingDatabase(chosen);
            if (useExisting)
            {
                var confirm = MessageBox.Show(
                    T("data.existing", chosen),
                    "KeySense", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;
            }
            if (Trainer.IsTest) await Send("Test");
            await Send("End");
            if (Trainer.Unsaved)
            {
                MessageBox.Show(T("data.save"), "KeySense");
                return;
            }
            KeySense.Infrastructure.DataLocation.Migrate(Trainer.DirectoryPath, chosen, useExisting, appDir: KeySense.Infrastructure.InstallLayout.Root);
            MessageBox.Show(
                T("data.changed", chosen),
                "KeySense");
            string launcher = System.IO.Path.Combine(KeySense.Infrastructure.InstallLayout.Root,"KeySense.exe");
            var exe = System.IO.File.Exists(launcher) ? launcher : Environment.ProcessPath;
            if (exe != null && System.IO.File.Exists(exe))
                Process.Start(new ProcessStartInfo(exe, "--restart") { UseShellExecute = false });
            closing = true;
            timer.Stop();
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, T("data.failed"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    void CloseUpdateOverlay()
    {
        updateCts?.Cancel();
        updateCts = null;
        UpdateOverlay.Visibility = Visibility.Collapsed;
    }

    async Task CheckForUpdatesAsync()
    {
        if (updating) return;
        updating = true;
        availableRelease = null;
        updateCts?.Cancel();
        updateCts = new CancellationTokenSource();
        UpdateSummary.Text = T("update.version", updater.CurrentVersion);
        UpdateStatus.Text = T("update.checking");
        UpdateStatus.Foreground = theme.Secondary;
        UpdateInstall.Visibility = Visibility.Collapsed;
        UpdateProgressBox.Visibility = Visibility.Collapsed;
        UpdateNotesBox.Visibility = Visibility.Collapsed;
        UpdateRecheck.IsEnabled = false;
        try
        {
            var result = await updater.CheckAsync(updateCts.Token);
            UpdateStatus.Text = result.Message;
            if (result.HasUpdate && result.Latest is { } latest)
            {
                availableRelease = latest;
                double mb = latest.SizeBytes > 0 ? latest.SizeBytes / (1024d * 1024d) : 0;
                UpdateSummary.Text = $"v{updater.CurrentVersion}  →  {latest.Tag}" + (mb > 0 ? $"   ({mb:F1} MB)" : "");
                UpdateStatus.Foreground = theme.Correct;
                UpdateInstall.Visibility = Visibility.Visible;
                if (!string.IsNullOrWhiteSpace(latest.Notes))
                {
                    UpdateNotes.Text = latest.Notes.Trim();
                    UpdateNotesBox.Visibility = Visibility.Visible;
                }
            }
            else
            {
                UpdateStatus.Foreground = theme.Secondary;
            }
        }
        catch (OperationCanceledException)
        {
            UpdateStatus.Text = T("update.cancel");
        }
        catch (Exception ex)
        {
            UpdateStatus.Foreground = theme.Error;
            UpdateStatus.Text = ex.Message;
        }
        finally
        {
            updating = false;
            UpdateRecheck.IsEnabled = true;
        }
    }

    async Task DownloadAndApplyUpdateAsync()
    {
        if (updating || availableRelease is not { } release) return;
        updating = true;
        updateCts?.Cancel();
        updateCts = new CancellationTokenSource();
        UpdateInstall.IsEnabled = false;
        UpdateRecheck.IsEnabled = false;
        UpdateProgressBox.Visibility = Visibility.Visible;
        UpdateProgressFill.Width = 0;
        UpdateStatus.Foreground = theme.Secondary;
        UpdateStatus.Text = T("update.downloading");
        string? stagedDir = null;
        try
        {
            double barMax = UpdateProgressBox.ActualWidth > 0 ? UpdateProgressBox.ActualWidth : 468;
            var progress = new Progress<double>(ratio =>
            {
                UpdateProgressFill.Width = barMax * Math.Clamp(ratio, 0, 1);
                UpdateStatus.Text = ratio < 0.88 ? T("update.progress", $"{ratio / 0.88:P0}") :
                    ratio < 0.96 ? T("update.verify") : T("update.ready");
            });
            var cancellation = updateCts.Token;
            stagedDir = await updater.DownloadAndVerifyAsync(release, progress, cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (Trainer.IsTest) await Send("Test");
            await Send("End");
            if (Trainer.Unsaved)
            {
                UpdateStatus.Foreground = theme.Error;
                UpdateStatus.Text = T("update.unsaved");
                return;
            }
            cancellation.ThrowIfCancellationRequested();
            updater.LaunchApplyAndRestart(stagedDir, KeySense.Infrastructure.InstallLayout.Root, Environment.ProcessId);
            stagedDir = null;
            closing = true;
            timer.Stop();
            Close();
        }
        catch (OperationCanceledException)
        {
            UpdateStatus.Text = T("update.cancelDownload");
        }
        catch (Exception ex)
        {
            UpdateStatus.Foreground = theme.Error;
            UpdateStatus.Text = ex.Message;
        }
        finally
        {
            if (stagedDir != null)
            {
                try { updater.Discard(stagedDir); }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { }
            }
            updating = false;
            UpdateInstall.IsEnabled = true;
            UpdateRecheck.IsEnabled = true;
        }
    }

    static Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    void Metrics(Snapshot s)
    {
        if (s.Live is { } live)
        {
            StreamMetrics(live);
            return;
        }
        SpeedLabel.Text = "WPM";
        SpeedDelta.Text = AccuracyDelta.Text = PointsDelta.Text = "";
        Speed.Text = s.Wpm.ToString("0");
        int samples = s.Result?.Total ?? s.AccuracySamples;
        int hits = s.Result?.Correct ?? s.AccuracyHits;
        Accuracy.Text = samples == 0 ? "—" : s.Accuracy.ToString("0.0%");
        AccuracyLabel.Text = s.Result == null ? T("metric.first", hits, samples) : T("metric.accuracy");
        Duration.Text = $"{s.ActiveMs / 60000:00}:{s.ActiveMs / 1000 % 60:00}";
    }

    void Render()
    {
        var s = model.State;
        var lesson = s.Lesson;
        Metrics(s);
        Welcome.Visibility = Show(Trainer.NeedsStart);
        TestBanner.Visibility = Show(Trainer.IsTest);
        Trial.Content = Trainer.IsTest ? T("nav.exitTest") : T("nav.test");
        Trial.Foreground = Trainer.IsTest ? theme.Accent : theme.Secondary;
        TrialStart.Content = Trainer.IsTest ? T("test.exit") : T("test.start");
        HistoryButton.IsEnabled = !Trainer.IsTest;
        SummaryAnalysis.Visibility = Show(!Trainer.IsTest);
        SummaryAnalysis.IsEnabled = !Trainer.Saving && !Trainer.Unsaved;
        foreach (var b in new[] { Gradual, Flow, Finger, English, Course })
        {
            bool active = (string)b.Tag == lesson.Mode;
            b.Background = active ? theme.AccentSoft : Brushes.Transparent;
            b.Foreground = active ? theme.Accent : theme.Secondary;
            b.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }
        TitleBlock.Text = lesson.Drill ? T("practice.fingers", lesson.Focus.ToUpperInvariant()) :
            lesson.Mode == "专项" ? T("practice.drill") : T("practice.words");
        Reason.Text = lesson.Reason?.ToString() ?? "";
        Retry.Visibility = Show(Trainer.Unsaved);
        Next.Visibility = Show(s.Result != null && !Trainer.Unsaved);
        Pause.Visibility = Skip.Visibility = Show(s.Result == null && !s.Paused);
        Restart.Visibility = Show(s.Live == null && s.Result != null);
        PauseRestart.Visibility = Show(s.Live == null && s.Result == null);
        string unlockText = Trainer.NextKeys.Length == 0 ? T("course.all") : T("course.nextGroup", Trainer.NextKeys);
        Unlock.Visibility = Show(lesson.Drill && s.Result != null);
        Unlock.Content = unlockText;
        Unlock.IsEnabled = Trainer.NextKeys.Length > 0;
        PauseUnlock.Visibility = Show(lesson.Drill && s.Result == null);
        PauseUnlock.Content = unlockText;
        PauseUnlock.IsEnabled = Trainer.NextKeys.Length > 0;
        Notice.Text = Trainer.Saving ? T("save.busy") : Trainer.Notice != "" ? Trainer.Notice :
            Trainer.IsTest ? T("test.notice") :
            T("practice.notice");
        Prompt.Inlines.Clear();
        Entry.Inlines.Clear();
        Guide.ToolTip = null;
        Guide.Foreground = theme.Secondary;
        RenderKeyboardReview(s);
        ClassicText.Visibility = Show(s.Live == null && s.Result == null);
        ClassicResult.Visibility = Show(s.Result != null);
        if (RenderStream(s)) return;
        ClassicText.Display(s, theme);
        Count.Text = $"{s.Index + 1:00} / {ClassicText.WordCount:00}";
        Classic.Effect = s.Paused && s.Result == null ? pauseBlur : null;
        Classic.Opacity = s.Paused && s.Result == null ? 0.28 : 1.0;
        if (s.Result is { } r)
        {
            Prompt.Foreground = theme.Accent;
            Prompt.FontFamily = FontFamily;
            Prompt.Text = r.Interrupted ? T("result.stopped") : T("result.complete");
            Entry.Inlines.Add(new Run(T("result.round", r.Correct, r.Total, r.Skips, $"{r.ActiveMs / 1000d:F1}"))
            {
                FontFamily = FontFamily,
                FontSize = 15,
                Foreground = theme.Secondary
            });
            Guide.Text = Trainer.Unsaved ? Trainer.Notice : Trainer.Progress != "" ? Trainer.Progress : T("result.next");
            Guide.ToolTip = Guide.Text;
            Highlight();
            return;
        }
        ShowFingering(s, s.TargetIndex, Guide);
    }

    void ShowFingering(Snapshot s, int target, TextBlock guide)
    {
        var cue = Fingering.For(s.ExpectingSpace ? ' ' : s.Word[target]);
        Highlight(s.Paused ? null : cue, s.WrongKey != null);
        guide.Foreground = s.Hint != "" ? theme.Error : theme.Secondary;
        guide.Text = s.Idle ? T("typing.idle", cue.Hint) :
            s.Hint != "" ? $"{s.Hint}  ·  {cue.Hint}" :
            ReviewDeck.Visibility == Visibility.Visible ? T("typing.resume", T(s.Live?.Endless == true ? "period.group" : "period.lesson"), cue.Hint) :
            cue.Hint;
    }

    static Brush? FingerZoneBrush(string key)
    {
        string[] hex = ["#9E7CC1", "#5B8FB9", "#4FA69D", "#78A96B", "#D19A45", "#D17265", "#BD729F", "#8779C2"];
        int i = key.Length == 1 ? (int)Fingering.For(key[0]).Primary : -1;
        if (i < 0 || i >= hex.Length) return null;
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex[i]));
        b.Freeze();
        return b;
    }

    void RenderHistoryRows()
    {
        RecordRows.Children.Clear();
        if (Trainer.History.Count == 0)
        {
            Rows.Text = T("history.empty");
            Rows.Visibility = Visibility.Visible;
            return;
        }
        Rows.Visibility = Visibility.Collapsed;
        var mono = new FontFamily("Cascadia Mono, JetBrains Mono, Consolas");
        foreach (var r in Trainer.History)
        {
            string modeName = ModeName(r.Mode);
            string kind = r.Interrupted ? T("history.stopped") : r.Review ? T("history.review") : T("history.practice");
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(106) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dateBlock = new TextBlock
            {
                Text = r.Date.ToString("MM-dd HH:mm"),
                FontFamily = mono,
                FontSize = 12,
                Foreground = theme.Muted,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(dateBlock, 0);

            var modePill = new Border
            {
                Background = r.Mode is "渐进" or "连续" ? theme.AccentSoft : theme.TrackBg,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 2, 7, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = modeName,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = r.Mode is "渐进" or "连续" ? theme.Accent : theme.Secondary
                }
            };
            var kindBlock = new TextBlock
            {
                Text = kind,
                FontSize = 11.5,
                Foreground = r.Interrupted ? theme.Error : theme.Muted,
                Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var modeWrap = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            modeWrap.Children.Add(modePill);
            modeWrap.Children.Add(kindBlock);
            Grid.SetColumn(modeWrap, 1);

            var wpmBlock = new TextBlock
            {
                Text = $"{r.Wpm,5:F1} WPM",
                FontFamily = mono,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = theme.Text,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(wpmBlock, 2);

            var accBlock = new TextBlock
            {
                Text = $"{r.Accuracy,6:P1}",
                FontFamily = mono,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = theme.Correct,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(accBlock, 3);

            string detail = T("history.skips", r.Skips) + (r.InputModel == InteractionModels.CharBlock
                ? T("history.errors", r.Total - r.Correct)
                : T("history.repair", $"{r.RepairMs / 1000d:F1}"));
            var detailBlock = new TextBlock
            {
                Text = detail,
                FontFamily = mono,
                FontSize = 12,
                Foreground = theme.Secondary,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(detailBlock, 4);

            var rightPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (r.Mode is "连续" or "渐进")
            {
                rightPanel.Children.Add(new TextBlock
                {
                    Text = $"+{r.Score}",
                    FontFamily = mono,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = theme.Accent,
                    Margin = new Thickness(0, 0, 10, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            if (r.AppVersion != null)
            {
                rightPanel.Children.Add(new TextBlock
                {
                    Text = $"v{r.AppVersion}",
                    FontFamily = mono,
                    FontSize = 11,
                    Foreground = theme.Muted,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            Grid.SetColumn(rightPanel, 5);

            grid.Children.Add(dateBlock);
            grid.Children.Add(modeWrap);
            grid.Children.Add(wpmBlock);
            grid.Children.Add(accBlock);
            grid.Children.Add(detailBlock);
            grid.Children.Add(rightPanel);

            var rowCard = new Border
            {
                Child = grid,
                Padding = new Thickness(12, 9, 12, 9),
                BorderBrush = theme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Background = Brushes.Transparent
            };
            RecordRows.Children.Add(rowCard);
        }
    }

    void Highlight(Fingering? cue = null, bool wrong = false)
    {
        if (ReviewDeck.Visibility == Visibility.Visible) cue = null;
        var primary = cue?.Primary ?? Digit.None;
        var shift = cue?.Shift ?? Digit.None;
        bool left = primary <= Digit.LeftIndex;
        LeftHand.Display(left ? primary : shift, theme);
        RightHand.Display(left ? shift : primary, theme);
        if (ReviewDeck.Visibility == Visibility.Visible) return;
        foreach (var (box, label, modifier) in modCaps)
        {
            bool held = shift != Digit.None && modifier == shift;
            box.Background = held ? theme.Accent : theme.ModKeyBg;
            box.BorderBrush = held ? theme.Accent : theme.BorderSubtle;
            label.Foreground = held ? theme.AccentInk : theme.Muted;
        }
        foreach (var (name, cap) in caps)
        {
            bool active = name == cue?.Key;
            cap.Box.Background = active ? (wrong ? theme.Error : theme.Accent) : name is "F" or "J" ? theme.HomeKeyBg : theme.KeyBg;
            cap.Box.BorderBrush = active ? (wrong ? theme.Error : theme.Accent) : theme.KeyBorder;
            cap.Label.Foreground = active ? theme.AccentInk : theme.Text;
            if (cap.Homing != null)
                cap.Homing.Background = active ? theme.AccentInk : theme.Secondary;
            if (cap.Zone != null)
                cap.Zone.Opacity = active ? 0 : (lightTheme ? 0.52 : 0.42);
        }
    }

    void BuildKeyboard()
    {
        var mono = new FontFamily("Cascadia Mono, JetBrains Mono, Consolas");
        void AddModifier(StackPanel strip, string text, double width, Digit modifier = Digit.None)
        {
            var label = new TextBlock
            {
                Text = text,
                FontFamily = FontFamily,
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var box = new Border
            {
                Child = label,
                Width = width,
                Height = 42,
                Margin = new Thickness(2.5),
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1, 1, 1, 2.5)
            };
            modCaps.Add((box, label, modifier));
            strip.Children.Add(box);
        }

        void AddKey(StackPanel strip, string name, double width = 52)
        {
            var label = new TextBlock
            {
                Text = name,
                FontFamily = mono,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = name is "F" or "J" ? new Thickness(0, 0, 0, 2) : new Thickness(0)
            };
            Border? homing = null;
            Border? zone = null;
            var inner = new Grid();
            inner.Children.Add(label);
            if (name is "F" or "J")
            {
                homing = new Border
                {
                    Width = 10,
                    Height = 2,
                    CornerRadius = new CornerRadius(1),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 6)
                };
                inner.Children.Add(homing);
            }
            if (FingerZoneBrush(name) is { } zoneBrush)
            {
                zone = new Border
                {
                    Width = 14,
                    Height = 2,
                    CornerRadius = new CornerRadius(1),
                    Background = zoneBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 2)
                };
                inner.Children.Add(zone);
            }
            var box = new Border
            {
                Child = inner,
                Width = width,
                Height = 42,
                Margin = new Thickness(2.5),
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1, 1, 1, 3)
            };
            caps[name] = (box, label, homing, zone);
            strip.Children.Add(box);
        }

        // Row 1: Tab + QWERTYUIOP + Backspace (Total 770px)
        var r1 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        AddModifier(r1, "Tab", 82);
        foreach (var k in "Q W E R T Y U I O P".Split(' ')) AddKey(r1, k);
        AddModifier(r1, "⌫", 108);
        Keyboard.Children.Add(r1);

        // Row 2: Caps + ASDFGHJKL; + Enter (Total 770px)
        var r2 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        AddModifier(r2, "Caps", 98);
        foreach (var k in "A S D F G H J K L ;".Split(' ')) AddKey(r2, k);
        AddModifier(r2, "Enter", 92);
        Keyboard.Children.Add(r2);

        // Row 3: Shift + ZXCVBNM,./ + Shift (Total 770px)
        var r3 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        AddModifier(r3, "Shift", 122, Digit.LeftLittle);
        foreach (var k in "Z X C V B N M , . /".Split(' ')) AddKey(r3, k);
        AddModifier(r3, "Shift", 68, Digit.RightLittle);
        Keyboard.Children.Add(r3);

        // Row 4: Ctrl Win Alt + Space + Alt Fn Ctrl (Total 770px)
        var r4 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        AddModifier(r4, "Ctrl", 72);
        AddModifier(r4, "Win", 64);
        AddModifier(r4, "Alt", 68);
        AddKey(r4, "Space", 330);
        AddModifier(r4, "Alt", 68);
        AddModifier(r4, "Fn", 64);
        AddModifier(r4, "Ctrl", 69);
        Keyboard.Children.Add(r4);
    }

    internal async Task Probe(SmokeClock clock)
    {
        try
        {
            TaskbarIdentity.Verify(new WindowInteropHelper(this).Handle);
            if (!Welcome.IsVisible || StartLevel.Items.Count != 21) throw new InvalidOperationException();
            void Capture(string preview)
            {
                var panel = (FrameworkElement)Content;
                panel.UpdateLayout();
                var image = new RenderTargetBitmap((int)panel.ActualWidth, (int)panel.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                image.Render(panel);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var file = System.IO.File.Create(preview);
                encoder.Save(file);
            }
            var preview = Environment.GetEnvironmentVariable("KEYSENSE_PREVIEW");
            if (preview != null) Capture(preview + ".welcome.png");
            if (FindName("LanguagePicker") is not ComboBox languages || languages.Items.Count < 2)
                throw new InvalidOperationException("Language choices unavailable");
            languages.SelectedValue = "en-US";
            UpdateLayout();
            if (!Equals(Gradual.Content,"Progressive") || !StartLevel.Items[0].ToString()!.Contains("keys"))
                throw new InvalidOperationException("Welcome page did not change languages");
            if (preview != null) Capture(preview + ".welcome-en.png");
            languages.SelectedValue = "zh-CN";
            await Send("Test");
            if (TestBanner.Visibility != Visibility.Visible) throw new InvalidOperationException();
            await Send("指法");
            if (TestBanner.Visibility != Visibility.Visible || Accuracy.Text != "—") throw new InvalidOperationException();
            if (preview != null) Capture(preview + ".classic.png");
            Highlight(Fingering.For('F'));
            if (LeftHand.Lit != Digit.LeftIndex || RightHand.Lit != Digit.RightLittle ||
                !modCaps.Any(m => m.Shift == Digit.RightLittle && m.Box.Background == theme.Accent))
                throw new InvalidOperationException("大写键应使用对侧小指按 Shift");
            Highlight(Fingering.For('J'));
            if (LeftHand.Lit != Digit.LeftLittle || RightHand.Lit != Digit.RightIndex)
                throw new InvalidOperationException("右手大写键提示错误");
            await Send("渐进");
            await Send("Start:14");
            await Send("Advance");
            await Send("Back");
            if (!Trainer.IsTest || model.State.Lesson.Stage != 14) throw new InvalidOperationException();
            var originalSize = (Width, Height);
            Width = MinWidth;
            Height = MinHeight;
            if (!boardOpen) throw new InvalidOperationException("初次使用时应显示键盘");
            await Dispatcher.Yield(DispatcherPriority.Background);
            UpdateLayout();
            if (PracticeText.LineCount is < 2 or > 3 || PracticeText.ActualHeight < 85 ||
                !TestBanner.IsVisible || !Board.IsVisible || WinClose.TranslatePoint(new Point(WinClose.ActualWidth, 0), this).X > ActualWidth + 1)
                throw new InvalidOperationException("最小窗口下的段落或测试横幅不可见");
            var testLesson = model.State.Lesson;
            if (!LeftHand.IsVisible || !RightHand.IsVisible ||
                LeftHand.TranslatePoint(new Point(),this).X < 0 ||
                RightHand.TranslatePoint(new Point(RightHand.ActualWidth,0),this).X > ActualWidth + 1)
                throw new InvalidOperationException("最小窗口双手提示超出边界");
            if (preview != null) Capture(preview + ".compact-hands.png");
            languages.SelectedValue = "en-US";
            UpdateLayout();
            if (!Equals(KeysToggle.Content, "Hide keyboard") || !CourseInfo.Text.Contains("samples") ||
                !Notice.Text.Contains("history", StringComparison.OrdinalIgnoreCase) || !ReferenceEquals(testLesson, model.State.Lesson) ||
                WinClose.TranslatePoint(new Point(WinClose.ActualWidth, 0), this).X > ActualWidth + 1)
                throw new InvalidOperationException($"Language switch: {KeysToggle.Content} / {CourseInfo.Text} / {Notice.Text} / same lesson={ReferenceEquals(testLesson,model.State.Lesson)}");
            if (preview != null) Capture(preview + ".compact-en.png");
            foreach (char c in testLesson.Text)
            {
                clock.Milliseconds += 200;
                if (c.ToString() == testLesson.Focus) await Send("!");
                await Send(c.ToString());
            }
            if (!WeakPractice.IsVisible || model.State.Live?.LastSummary?.WeakTarget != testLesson.Focus ||
                !TestBanner.IsVisible || Trainer.History.Count != 0 || !ReviewDeck.IsVisible)
                throw new InvalidOperationException("弱点入口或测试隔离失效");
            if (preview != null) Capture(preview + ".compact.png");
            if (!Equals(((Button)ReviewTabs.Children[0]).Content, shortReview ? "Pairs · ms" : "Pairs"))
                throw new InvalidOperationException("English review tab unavailable");
            languages.SelectedValue = "zh-CN";
            WeakPractice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (model.State.Lesson.Mode != "专项" || model.State.Lesson.Focus != testLesson.Focus || !GuideDeck.IsVisible)
                throw new InvalidOperationException("未进入弱点专项");
            foreach (char c in model.State.Lesson.Text) await Send(c.ToString());
            if (!ReviewDeck.IsVisible) throw new InvalidOperationException("专项完成后应显示本轮键盘分析");
            await Send("Enter");
            if (model.State.Lesson.Mode != "渐进" || model.State.Live?.LastSummary?.WeakTarget != testLesson.Focus || !GuideDeck.IsVisible)
                throw new InvalidOperationException("专项未返回原课");
            var metrics = (Speed.Text, Accuracy.Text, Points.Text, DailyText.Text, CourseInfo.Text);
            string nextLesson = model.State.Lesson.Text;
            foreach (char c in nextLesson[..^1]) await Send(c.ToString());
            if (metrics != (Speed.Text, Accuracy.Text, Points.Text, DailyText.Text, CourseInfo.Text))
                throw new InvalidOperationException("课内指标不应随按键变化");
            await Send(nextLesson[^1].ToString());
            if (SpeedDelta.Text == "" || AccuracyDelta.Text == "" || PointsDelta.Text == "" ||
                model.State.Result != null || Trainer.History.Count != 0)
                throw new InvalidOperationException("课末涨跌或测试模式异常");
            if (!ReviewDeck.IsVisible) throw new InvalidOperationException("第二课未显示本轮分析");
            ToggleBoard();
            if (Board.IsVisible) throw new InvalidOperationException("隐藏键盘后仍然显示分析");
            ToggleBoard();
            if (!ReviewDeck.IsVisible) throw new InvalidOperationException("重新显示键盘后丢失分析");
            UpdateLayout();
            var paragraphBounds = (PracticeText.TranslatePoint(new Point(), this), PracticeText.RenderSize);
            await Send("#");
            UpdateLayout();
            if (paragraphBounds != (PracticeText.TranslatePoint(new Point(), this), PracticeText.RenderSize))
                throw new InvalidOperationException("恢复指法提示时段落发生移动");
            if (!GuideDeck.IsVisible || ReviewDeck.IsVisible || model.State.Caret != 0 || model.State.WrongKey != "#")
                throw new InvalidOperationException("首键打错时未恢复指法提示");
            (Width, Height) = originalSize;
            await Dispatcher.Yield(DispatcherPriority.Background);
            await Send("Test");
            if (TestBanner.Visibility != Visibility.Collapsed || !Trainer.NeedsStart || Trainer.History.Count > 0) throw new InvalidOperationException();
            await Send("Start:6");
            if (model.State.Live?.Course?.Allowed != "eniarl") throw new InvalidOperationException();
            // B is locked at level six. Check both the brush and element opacity.
            static double Luminance(Color c) => .2126 * c.ScR + .7152 * c.ScG + .0722 * c.ScB;
            var lockedKey = cells.Single(cell => cell.Key.Text == "B").Key;
            if (!lightTheme && (lockedKey.Opacity < 1 ||
                lockedKey.Foreground is not SolidColorBrush ink || ink.Opacity < 1 || ink.Color.A < 255 ||
                (Luminance(ink.Color) + .05) / (Luminance(theme.BgColor) + .05) < 4.5))
                throw new InvalidOperationException("深色主题未解锁字母的对比度不足");
            if (preview != null)
            {
                Capture(preview);
                ToggleTheme();
                Capture(preview + ".light.png");
                ToggleTheme();
            }
            UpdateLayout();
            string KeyOrder() => string.Concat(cells.Select(c => c.Key.Text));
            if (model.State.Live == null || !StreamStage.IsVisible || PracticeText.LineCount is < 2 or > 3 ||
                KeyOrder() != "ENIARLTOSUDYCGHPMKBWFVZXQJ" || Speed.Text != "—" || Accuracy.Text != "—" || Points.Text != "—")
                throw new InvalidOperationException("初始练习区或解锁顺序错误");
            void EmitText(string value)
            {
                var composition = new TextComposition(InputManager.Current, this, value);
                RaiseEvent(new TextCompositionEventArgs(InputManager.Current.PrimaryKeyboardDevice, composition)
                { RoutedEvent = TextCompositionManager.PreviewTextInputEvent });
            }
            EmitText("note seat pocket");
            if (model.State.Typed != "" || model.State.Live.Score != 0 || !Notice.Text.Contains("忽略"))
                throw new InvalidOperationException();
            var words = model.State.Lesson.Text.Split(' ');
            if (model.State.Live.Endless || words.Length != 25) throw new InvalidOperationException();
            foreach (char c in words[0][..^1]) EmitText(c.ToString());
            if (HeatPanel.Opacity != 1 || MetricsPanel.Opacity != 1 || Speed.Text != "—" || Accuracy.Text != "—")
                throw new InvalidOperationException("输入时外围信息发生变化");
            var beforeError = PracticeText.CaretPosition;
            int caretBefore = model.State.Caret;
            int earned = model.State.Live!.Score;
            char expectedLast = words[0][^1];
            string wrongChar = expectedLast == 'x' ? "z" : "x";
            EmitText(wrongChar);
            EmitText(" ");
            if (PracticeText.CaretPosition != beforeError || PracticeText.Target != expectedLast || model.State.Caret != caretBefore || model.State.WrongKey == null || model.State.Live!.Score != earned)
                throw new InvalidOperationException();
            var expectedCue = Fingering.For(expectedLast);
            if (!StreamGuide.Text.Contains(expectedCue.Hint) ||
                (LeftHand.Lit != expectedCue.Primary && RightHand.Lit != expectedCue.Primary))
                throw new InvalidOperationException("按错时应保持目标键指法");
            if (preview != null) Capture(preview + ".wrong.png");
            languages.SelectedValue = "en-US";
            if (!StreamGuide.Text.Contains("Finish the letter") || !StreamGuide.Text.Contains(expectedCue.Hint) ||
                model.State.Caret != caretBefore || model.State.Live?.Score != earned ||
                model.State.WrongKey != " " || model.State.Lesson.Text != string.Join(" ", words))
                throw new InvalidOperationException("Lost the current word, error or score during a language change");
            if (preview != null) Capture(preview + ".wrong-en.png");
            languages.SelectedValue = "zh-CN";
            await Send("\b");
            if (model.State.Caret != caretBefore || model.State.WrongKey != null || model.State.Live!.Score != earned)
                throw new InvalidOperationException();
            EmitText(expectedLast.ToString());
            if (!model.State.ExpectingSpace || PracticeText.Target != '·') throw new InvalidOperationException();
            if (RightHand.Lit != Digit.RightThumb || LeftHand.Lit != Digit.None || !StreamGuide.Text.Contains("右手拇指"))
                throw new InvalidOperationException("空格指法错误");
            if (preview != null) Capture(preview + ".space.png");
            languages.SelectedValue = "en-US";
            if (!StreamGuide.Text.Contains("Right thumb") || RightHand.Lit != Digit.RightThumb)
                throw new InvalidOperationException("English space hint unavailable");
            languages.SelectedValue = "zh-CN";
            EmitText(" ");
            if (model.State.Index != 1 || model.State.Typed != "") throw new InvalidOperationException();
            await Send("Pause");
            if (!PauseCard.IsVisible || LeftHand.Lit != Digit.None || RightHand.Lit != Digit.None)
                throw new InvalidOperationException("暂停时应熄灭指法提示");
            if (preview != null) Capture(preview + ".paused.png");
            await Send("Resume");
            foreach (char c in string.Join(" ", words.Skip(1)))
            {
                clock.Milliseconds += c switch { 'r' => 350, 'l' => 260, 'e' => 135, 'i' => 170, _ => 195 };
                await Send(c.ToString());
            }
            if (model.State.Result != null || model.State.Live?.LastSummary == null || !SummaryStrip.IsVisible ||
                Trainer.History.Count != 1 || model.State.Index != 0 || model.State.Caret != 0 ||
                Speed.Text == "—" || Accuracy.Text == "—" || Points.Text == "—")
                throw new InvalidOperationException();
            UpdateLayout();
            if (!ReviewDeck.IsVisible || GuideDeck.IsVisible || ReviewMap.Children.Count != 33 ||
                ReviewRoutes.Children.Count != 3 || reviewStats?.Total.Attempts != Trainer.History[0].Total)
                throw new InvalidOperationException("换课后未自动显示本课键对");
            if (!ReviewMeta.IsVisible || !ReviewMeta.Text.StartsWith("仅本课") ||
                !ReviewMeta.Text.Contains(Ms(reviewStats!.Total.Mean)))
                throw new InvalidOperationException("课末键盘缺少本课范围或平均间隔");
            if (preview != null)
            {
                Capture(preview + ".summary.png");
                ToggleTheme();
                Capture(preview + ".summary-light.png");
                ToggleTheme();
            }
            var otherPair = (Button)ReviewRoutes.Children[1];
            otherPair.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (reviewSelection != (string)otherPair.Tag) throw new InvalidOperationException("键对选择未更新");
            ((Button)ReviewTabs.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (reviewSelection != expectedLast + wrongChar || model.State.Paused)
                throw new InvalidOperationException("误触方向或练习状态异常");
            if (preview != null) Capture(preview + ".mistakes.png");
            SummaryAnalysis.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (!AnalysisPage.IsVisible || days != 0 || !Totals.Text.StartsWith("上一课") ||
                currentStats.Total.Attempts != reviewStats.Total.Attempts || previousStats.Total.Attempts != 0)
                throw new InvalidOperationException("从课末打开的击键分析应只显示刚完成的一课");
            foreach (var mode in Enum.GetValues<Layer>())
            {
                ((Button)Layers.Children[(int)mode]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (layer != mode || Map.Children.Count < 30) throw new InvalidOperationException();
                if (mode == Layer.Pairs && preview != null) Capture(preview + ".analysis.png");
                if (mode == Layer.Slips)
                {
                    if (Routes.Children.Count == 0) throw new InvalidOperationException();
                    ((Button)Routes.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if (selectedKeys != expectedLast + wrongChar) throw new InvalidOperationException();
                }
            }
            ((Button)Map.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (selectedKeys != "q") throw new InvalidOperationException();
            languages.SelectedValue = "en-US";
            if (selectedKeys != "q" || !Totals.Text.StartsWith("Last lesson") || days != 0)
                throw new InvalidOperationException("Language switch reset the analysis selection");
            if (preview != null) Capture(preview + ".analysis-en.png");
            languages.SelectedValue = "zh-CN";
            SetHistoryPage(false);
            Overlay.Visibility = Visibility.Collapsed;
            if (model.State.Result != null || model.State.Live?.TodayLessons != 1)
                throw new InvalidOperationException();
            await Send("连续");
            UpdateLayout();
            if (KeyOrder() != "ABCDEFGHIJKLMNOPQRSTUVWXYZ" || PracticeText.LineCount is < 2 or > 3)
                throw new InvalidOperationException("全键模式布局错误");
            await Send("Endless");
            foreach (char c in model.State.Lesson.Text) await Send(c.ToString());
            if (PracticeText.Target != '·' || !model.State.ExpectingSpace)
                throw new InvalidOperationException("无限流词组缺少末尾空格");
            await Send(" ");
            if (model.State.Result != null || model.State.Index != 0 || model.State.Live!.TodayLessons != 1 || !ReviewDeck.IsVisible)
                throw new InvalidOperationException("无限流切换错误");
            if (!ReviewMeta.Text.StartsWith("仅本组")) throw new InvalidOperationException("无限流的分析范围错误");
            SummaryAnalysis.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (currentStats.Total.Attempts != Trainer.History[0].Total || previousStats.Total.Attempts != Trainer.History[1].Total)
                throw new InvalidOperationException("上一课和前一次练习应分别统计");
            ((Button)Periods.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (days != 7 || currentStats.Total.Attempts != Trainer.History.Sum(row => row.Total))
                throw new InvalidOperationException("切换到近 7 天未恢复多轮汇总");
            SetHistoryPage(false);
            Overlay.Visibility = Visibility.Collapsed;
            await Send("指法");
            if (Accuracy.Text != "—" || AccuracyDelta.Text != "") throw new InvalidOperationException();
            // Wait for the actual post-save refresh, not just the writer's flag.
            var refreshed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void AfterSave(object? sender, PropertyChangedEventArgs args)
            {
                if (model.State.Result != null && !Trainer.Saving) refreshed.TrySetResult();
            }
            model.PropertyChanged += AfterSave;
            try
            {
                foreach (char c in model.State.Lesson.Text)
                {
                    clock.Milliseconds += 160;
                    EmitText(c.ToString());
                }
                await refreshed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
            finally { model.PropertyChanged -= AfterSave; }
            if (!Prompt.Text.Contains("本轮完成") || !Guide.Text.Contains("复测") || !ReviewDeck.IsVisible)
                throw new InvalidOperationException($"指法结算异常：{Prompt.Text} / {Guide.Text} / {Trainer.Progress} / {ReviewDeck.IsVisible}");
            if (model.State.Result?.Accuracy != 1 || Trainer.History.Count != 3) throw new InvalidOperationException();
            CheckResultLayout();
            languages.SelectedValue = "en-US";
            if (!Guide.Text.Contains("Retest") || !Prompt.Text.Contains("Round complete") || !ReviewDeck.IsVisible)
                throw new InvalidOperationException("Completed round did not switch languages");
            // A long translated summary must stop before the word counter.
            string summary = Guide.Text;
            Guide.Text = string.Join(" ", Enumerable.Repeat(summary, 3));
            UpdateLayout();
            CheckResultLayout();
            if (preview != null) Capture(preview + ".result-en.png");
            Guide.Text = summary;
            languages.SelectedValue = "zh-CN";
            await Send("Enter");
            if (!GuideDeck.IsVisible || ReviewDeck.IsVisible) throw new InvalidOperationException("下一轮未恢复指法提示");
            await Send("英文");
            await Send("Export");
            if (model.State.Lesson.Mode != "英文" || !System.IO.File.Exists(System.IO.Path.Combine(Trainer.DirectoryPath, "Reports", "weekly.md")))
                throw new InvalidOperationException();
            await Task.WhenAll(LoadReportAsync(1), LoadReportAsync(7), LoadReportAsync(30));
            if (!ReportCopy.IsEnabled || !ReportPreview.Text.StartsWith("# KeySense · 最近 30 天")
                || lastReportMarkdown != ReportPreview.Text) throw new InvalidOperationException();
            languages.SelectedValue = "en-US";
            await LoadReportAsync(30);
            if (!ReportPreview.Text.StartsWith("# KeySense · Last 30 days") || !ReportPreview.Text.Contains("## Drills")
                || Trainer.History.Count != 3 || !Trainer.History.Any(r => r.Mode == "指法"))
                throw new InvalidOperationException("Localized report lost an original mode ID");
            for (int round = 0; round < 4; round++)
            {
                await Send("指法");
                foreach (char c in model.State.Lesson.Text)
                {
                    clock.Milliseconds += 160;
                    if (c == 'f') await Send("g");
                    await Send(c.ToString());
                }
            }
            await Send("连续");
            if (!FingerSuggestion.IsVisible) throw new InvalidOperationException("Missing same-finger suggestion");
            SummaryAnalysis.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            UpdateLayout();
            if (!FingerCard.IsVisible || !FingerHeading.Text.Contains("F · G"))
                throw new InvalidOperationException($"Missing same-finger evidence {FingerCard.IsVisible} {FingerHeading.Text}");
            FingerStart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (model.State.Lesson.MaterialId != "finger:fg") throw new InvalidOperationException("Wrong drill");
            languages.SelectedValue = "zh-CN";
            UpdateLayout();
            var firstWord = ClassicText.WordPosition(0);
            foreach (char c in model.State.Lesson.Text)
            {
                if (c == ' ' && ClassicText.Target != '·') throw new InvalidOperationException("Missing space marker");
                clock.Milliseconds += 240;
                await Send(c.ToString());
                if (model.State.Result == null && ClassicText.LineCount <= 2 &&
                    (!ClassicText.IsVisible || ClassicText.WordPosition(0) != firstWord))
                    throw new InvalidOperationException("Completed drill words moved");
            }
            CheckResultLayout();
            if (preview != null)
            {
                if (!lightTheme) ToggleTheme();
                Capture(preview + ".drill-result.png");
            }
            Width = MinWidth;
            Height = MinHeight;
            await Dispatcher.Yield(DispatcherPriority.Background);
            CheckResultLayout();
            if (preview != null) Capture(preview + ".drill-result-compact.png");
            await Send("Enter");
            if (model.State.Lesson.Mode != "连续" || FingerSuggestion.IsVisible)
                throw new InvalidOperationException("Same-finger cooldown failed");
            CheckLongParagraph(clock);
            Application.Current.Shutdown(0);
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); Application.Current.Shutdown(2); }
    }

    void CheckResultLayout()
    {
        UpdateLayout();
        var hint = Guide.TranslatePoint(new Point(), Classic);
        var counter = Count.TranslatePoint(new Point(), Classic);
        var title = Prompt.TranslatePoint(new Point(), Classic);
        var stats = Entry.TranslatePoint(new Point(0, Entry.ActualHeight), Classic);
        if (!ClassicResult.IsVisible || Guide.ActualWidth <= 0 || Count.ActualWidth <= 0 ||
            Math.Abs(hint.X - title.X) > 1 || Math.Abs(stats.X - hint.X) > 1 ||
            hint.X + Guide.ActualWidth + 8 > counter.X || counter.X + Count.ActualWidth > Classic.ActualWidth - 16 ||
            Math.Min(hint.Y, counter.Y) < stats.Y + 5 ||
            Math.Max(hint.Y + Guide.ActualHeight, counter.Y + Count.ActualHeight) > Classic.ActualHeight - 10 ||
            Classic.ActualHeight > PracticeArea.ActualHeight + 1)
            throw new InvalidOperationException($"Result layout: title {title}, stats {stats}, hint {hint}, count {counter}, card {Classic.RenderSize}, area {PracticeArea.RenderSize}");
    }

    void CheckLongParagraph(SmokeClock clock)
    {
        var text = string.Join(' ', Enumerable.Repeat("typing", 20));
        var session = new KeySense.Engine.Session(new Lesson("专项", text), clock);
        var paragraph = new LessonParagraph();
        paragraph.Measure(new Size(540, 94));
        paragraph.Arrange(new Rect(0, 0, 540, 94));
        paragraph.Display(session.Read(), theme);
        if (paragraph.LineCount < 3) throw new InvalidOperationException("Expected a scrolling exercise");
        int scrolls = 0;
        foreach (char c in text)
        {
            int index = session.Read().Index;
            var previous = paragraph.WordPosition(index);
            session.Send(new(c.ToString()));
            var next = session.Read();
            paragraph.Display(next, theme);
            var current = paragraph.WordPosition(next.Index);
            if (current.Y < 0 || current.Y >= paragraph.ActualHeight)
                throw new InvalidOperationException("Active word is outside the viewport");
            if (previous == paragraph.WordPosition(index)) continue;
            if (c != ' ' || current.X >= previous.X || paragraph.WordPosition(index).Y < 0 ||
                paragraph.WordPosition(index).Y >= current.Y)
                throw new InvalidOperationException("Paragraph scrolled before a line break or lost the previous line");
            scrolls++;
        }
        if (scrolls != paragraph.LineCount - 2) throw new InvalidOperationException("Unexpected scroll count");
    }
}
