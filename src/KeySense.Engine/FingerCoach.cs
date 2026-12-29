using KeySense.Core;

namespace KeySense.Engine;

public sealed record FingerAdvice(string Keys, int Lessons, int Affected, int Errors, int Attempts,
    DateTime? ReviewOn, int SinceErrors, int SinceAttempts)
{
    public double Rate => (double)Errors / Attempts;
    public string Label => string.Join(" · ", Keys.ToUpperInvariant().ToCharArray());
}

public static class FingerCoach
{
    const string Prefix = "finger:";
    const int Window = 10;
    static readonly string[] Zones = TypingAnalysis.Layout.GroupBy(c => Fingering.For(c).Primary)
        .Select(group => new string(group.ToArray())).ToArray();

    static bool Regular(Round r) => !r.Interrupted && r.InputModel == InteractionModels.CharBlock &&
        r.Mode is "渐进" or "连续" or "指法" or "英文" && r.Keys.Count > 0;

    // History is newest first. Count both directions, once per attempted position.
    static (int Errors, int Attempts) Measure(Round row, string keys)
    {
        int errors = 0, attempts = 0;
        foreach (char key in keys)
        {
            if (!row.Keys.TryGetValue(key.ToString(), out var strokes)) continue;
            attempts += strokes.Count;
            errors += strokes.Count(s => !s.Correct && s.Mistake is { Length: 1 } wrong &&
                wrong[0] != key && keys.Contains(wrong[0]));
        }
        return (errors, attempts);
    }

    public static FingerAdvice? Recommend(IEnumerable<Round> history, DateTime today, string? allowed = null)
    {
        var rows = history.Where(Regular).Take(Window).ToArray();
        if (rows.Length < 3) return null;
        var candidates = new List<(FingerAdvice Advice, double Priority)>();
        foreach (string zone in Zones)
        {
            var pairs = new List<string>();
            for (int i = 0; i < zone.Length; i++)
            for (int j = i + 1; j < zone.Length; j++)
            {
                string pair = $"{zone[i]}{zone[j]}";
                if (allowed != null && !pair.All(allowed.Contains)) continue;
                if (rows.Count(r => Measure(r, pair).Errors > 0) >= 2) pairs.Add(pair);
            }
            // A third key must share a recurring confusion with one of the other two.
            var groups = pairs.SelectMany(a => pairs.Select(b =>
                new string(zone.Where(c => a.Contains(c) || b.Contains(c)).ToArray())))
                .Where(keys => keys.Length <= 3).Distinct();
            foreach (string keys in groups)
            {
                var samples = rows.Select(r => Measure(r, keys)).ToArray();
                int affected = samples.Count(s => s.Errors > 0);
                int errors = samples.Sum(s => s.Errors), attempts = samples.Sum(s => s.Attempts);
                if (affected < 3 || errors < 5 || attempts < 50 || errors * 20 < attempts) continue;
                double recent = samples.Select((s, i) => s.Errors * (i < 3 ? 1 : .7)).Sum();
                double exposure = samples.Select((s, i) => s.Attempts * (i < 3 ? 1 : .7)).Sum();
                if (recent < .05 * exposure) continue;

                var drills = history.Where(r => !r.Interrupted && r.Skips == 0 &&
                    r.MaterialId == Prefix + keys).Take(3).ToArray();
                DateTime? review = null;
                int sinceErrors = 0, sinceAttempts = 0;
                if (drills.Length > 0)
                {
                    int streak = drills.TakeWhile(r => r.Accuracy >= .95).Count();
                    review = drills[0].Date.LocalDateTime.Date.AddDays(streak switch { 2 => 3, 3 => 7, _ => 1 });
                    var after = history.TakeWhile(r => r.Id != drills[0].Id).Where(Regular).Take(Window)
                        .Select(r => Measure(r, keys)).ToArray();
                    sinceErrors = after.Sum(s => s.Errors);
                    sinceAttempts = after.Sum(s => s.Attempts);
                    if (sinceAttempts >= 50 && sinceErrors * 20 < sinceAttempts) continue;
                    if (after.Count(s => s.Errors > 0) >= 3 && sinceErrors >= 5)
                        review = drills[0].Date.LocalDateTime.Date.AddDays(1);
                }
                candidates.Add((new(keys, rows.Length, affected, errors, attempts, review, sinceErrors, sinceAttempts), recent));
            }
        }
        return candidates.OrderByDescending(c => c.Advice.ReviewOn is null || c.Advice.ReviewOn <= today.Date)
            .ThenByDescending(c => c.Priority).Select(c => c.Advice).FirstOrDefault();
    }

    public static Lesson Practice(string keys, Random random, string? allowed = null)
    {
        if (keys.Length is < 2 or > 3 || keys.Distinct().Count() != keys.Length ||
            !Zones.Any(zone => keys.All(zone.Contains))) throw new ArgumentException(nameof(keys));
        var words = keys.Select(c => new string(c, 3)).ToList();
        foreach (char a in keys)
        foreach (char b in keys)
            if (a != b) words.Add($"{a}{b}{a}");
        var mixed = string.Concat(Enumerable.Repeat(keys, 12)).ToCharArray();
        random.Shuffle(mixed);
        words.AddRange(mixed.Chunk(4).Select(chunk => new string(chunk)));
        bool Matches(string word) => keys.Count(word.Contains) >= 2;
        if (allowed != null)
            words.AddRange(ProgressiveCourse.DrillTail(keys, allowed, random, Matches));
        else
        {
            var pool = ProgressiveCourse.CourseWords.Where(w => w.Length <= 8 && Matches(w)).ToArray();
            random.Shuffle(pool);
            words.AddRange(pool.Take(5));
        }
        return new("专项", string.Join(' ', words), Focus: keys, MaterialId: Prefix + keys,
            Reason: new LocalizedMessage("fingerCoach.reason", string.Join(" · ", keys.ToUpperInvariant().ToCharArray())));
    }
}
