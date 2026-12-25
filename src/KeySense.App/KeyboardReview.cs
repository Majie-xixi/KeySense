using System.Windows;
using System.Windows.Controls;
using KeySense.Core;
using KeySense.Engine;

namespace KeySense.App;

public partial class MainWindow
{
    Round? reviewRound;
    TypingAnalysis? reviewStats;
    ThemePalette? reviewTheme;
    Layer reviewLayer;
    string reviewSelection = "";
    string? reviewPracticeTarget;
    bool shortReview;

    void ResizeReview(bool shortLayout)
    {
        if (shortReview == shortLayout) return;
        shortReview = shortLayout;
        ReviewFrame.Padding = shortLayout ? new(6, 2, 6, 2) : new(10, 7, 10, 7);
        ReviewMap.Width = shortLayout ? 546 : 696;
        ReviewMap.Height = shortLayout ? 72 : 148;
        DrawReview(reviewLayer, reviewSelection, userPicked: reviewPracticeTarget != null);
    }

    // Keep the transient map independent of the history page and its date filters.
    void RenderKeyboardReview(Snapshot s)
    {
        var round = s.Live == null ? s.Result : boardOpen ? s.Live.KeyboardReview : null;
        if (round is { Interrupted: true } or { Keys.Count: 0 }) round = null;
        if (ReferenceEquals(reviewRound, round) && ReferenceEquals(reviewTheme, theme)) return;

        reviewTheme = theme;
        if (!ReferenceEquals(reviewRound, round))
        {
            reviewRound = round;
            reviewStats = round == null ? null : new TypingAnalysis(round);
            reviewLayer = reviewStats is { Pairs.Count: 0, Total.Errors: > 0 } ? Layer.误触 : Layer.键对;
            reviewSelection = "";
            reviewPracticeTarget = null;
            if (s.Live is { } live) UpdateWeakPracticeButton(live.LastSummary?.WeakTarget);
        }
        bool visible = reviewStats?.Total.Attempts > 0;
        GuideDeck.Visibility = Show(!visible);
        ReviewDeck.Visibility = Show(visible);
        DrawReview(reviewLayer, reviewSelection);
    }

    void DrawReview(Layer mode, string selection = "", bool userPicked = false)
    {
        ReviewMap.Children.Clear();
        ReviewTabs.Children.Clear();
        ReviewRoutes.Children.Clear();
        if (reviewStats is not { Total.Attempts: > 0 } stats) return;

        reviewLayer = mode;
        bool errors = mode == Layer.误触;
        var ranked = errors ? stats.CommonConfusions() : stats.SlowPairs(reviewRound?.Settlement?.WeakTarget);
        var routes = ranked.Take(shortReview ? 1 : 3).ToArray();
        reviewSelection = routes.Contains(selection) ? selection : routes.FirstOrDefault() ?? "";
        if (userPicked && reviewSelection.Length > 0)
        {
            reviewPracticeTarget = errors ? reviewSelection[..1] : reviewSelection;
            UpdateWeakPracticeButton(reviewPracticeTarget);
        }

        void Tab(string label, Layer target, string tip)
        {
            var button = Choice(ReviewTabs, label, mode == target, () => DrawReview(target));
            button.ToolTip = tip;
            if (mode == target) button.Background = theme.AccentSoft;
        }
        Tab(shortReview ? "键对 · ms" : "本轮键对", Layer.键对, "键帽为平均间隔，绿快红慢。箭头为词内连续首击正确的键对。");
        Tab($"误触 {stats.Total.Errors}", Layer.误触, "键帽为首击错误率，箭头从目标键指向实际误按键。");
        ReviewMeta.Visibility = Show(!shortReview);
        if (!shortReview)
        {
            string scope = reviewRound?.Mode is "渐进" or "连续"
                ? (model.State.Live?.Endless == true ? "仅本组" : "仅本课")
                : "仅本轮";
            ReviewMeta.Text = $"{scope} · {stats.Total.Attempts} 击 · 均 {Ms(stats.Total.Mean)}";
        }

        Dictionary<char, Point> centers = [];
        var layout = shortReview ? MapLayout.ShortReview : MapLayout.Review;
        foreach (var (key, face, origin, tip) in KeyFaces(stats, mode, layout))
        {
            var cap = new Border
            {
                Child = face, ToolTip = tip, Background = theme.KeyBg, CornerRadius = new(7),
                BorderThickness = shortReview ? new(1) : new(1.5, 1.5, 1.5, 2.5),
                BorderBrush = reviewSelection.Contains(key) ? theme.Accent : theme.KeyBorder
            };
            Canvas.SetLeft(cap, origin.X);
            Canvas.SetTop(cap, origin.Y);
            ReviewMap.Children.Add(cap);
            centers[key] = origin + (shortReview ? new Vector(24, 11) : new Vector(30, 21));
        }

        void Select(string pair) => DrawReview(mode, pair, userPicked: true);
        foreach (var pair in routes)
        {
            bool active = pair == reviewSelection;
            var detail = errors ? $"误按 {stats.Confusions[pair]} 次" :
                $"{Ms(stats.Pairs[pair].Mean)}  ·  {stats.Pairs[pair].Samples} 次";
            var button = Choice(ReviewRoutes, $"{Route(pair)}    {detail}", active, () => Select(pair));
            button.Tag = pair;
            button.Margin = new(0, 2, 0, 2);
            button.Padding = new(4, 5, 4, 5);
            button.BorderThickness = new(1);
            button.BorderBrush = active ? theme.Accent : theme.BorderSubtle;
            button.Background = active ? theme.AccentSoft : theme.KeyBg;
        }
        if (routes.Length == 0)
            ReviewRoutes.Children.Add(new TextBlock
            {
                Text = errors ? "键盘图内暂无误触" : "暂无有效键对",
                HorizontalAlignment = HorizontalAlignment.Center, Foreground = theme.Secondary, Margin = new(0, 9, 0, 0)
            });
        foreach (var pair in routes.OrderBy(p => p == reviewSelection))
            DrawRoute(ReviewMap, centers, pair, pair == reviewSelection, Select, scale: shortReview ? .45 : .65);
    }
}
