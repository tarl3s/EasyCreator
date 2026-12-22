using System.Globalization;

namespace EasyCreator;

/// <summary>Medals earned from the progress file, and the streak of consecutive study days.</summary>
public static class Achievements
{
    public sealed record Info(string Id, string Icon, string Title, string Description, Func<Progress, bool> Earned);

    static int DoneIn(Progress p, string area) =>
        ContentStore.InArea(area).Sum(t => p.DoneCount(t));

    static bool AnyTrackComplete(Progress p) =>
        ContentStore.Tracks.Any(t => t.Lessons.Count > 0 && p.DoneCount(t) == t.Lessons.Count);

    public static readonly Info[] All =
    {
        new("first", "🌱", "Primeiro passo", "Termine sua primeira lição.", p => p.Done.Count >= 1),
        new("ten", "📚", "Dez lições", "Termine 10 lições.", p => p.Done.Count >= 10),
        new("fifty", "🏅", "Cinquenta lições", "Termine 50 lições.", p => p.Done.Count >= 50),
        new("hundred", "🏆", "Cem lições", "Termine 100 lições.", p => p.Done.Count >= 100),
        new("track", "🎓", "Trilha completa", "Termine todas as lições de uma trilha.", AnyTrackComplete),
        new("coder", "💻", "Programador", "Termine 10 lições de programação.", p => DoneIn(p, "programming") >= 10),
        new("maker", "🤖", "Maker", "Termine 5 lições de robótica.", p => DoneIn(p, "robotics") >= 5),
        new("scientist", "🔬", "Cientista", "Termine 5 lições de física.", p => DoneIn(p, "physics") >= 5),
        new("engineer", "🛠️", "Engenheiro", "Termine 5 lições de engenharia (elétrica, metalurgia ou projetos).",
            p => DoneIn(p, "electrical") + DoneIn(p, "metallurgy") + DoneIn(p, "projects") >= 5),
        new("explorer", "🧭", "Explorador", "Termine uma lição em 4 áreas diferentes.",
            p => Areas.All.Count(a => DoneIn(p, a.Id) > 0) >= 4),
        new("review", "🧠", "Boa memória", "Acerte todas as perguntas de uma revisão.", p => p.Flags.Contains("review-perfect")),
        new("streak3", "🔥", "Três dias seguidos", "Estude 3 dias seguidos.", p => BestStreak(p) >= 3),
        new("streak7", "⚡", "Uma semana", "Estude 7 dias seguidos.", p => BestStreak(p) >= 7),
        new("streak30", "🌟", "Um mês", "Estude 30 dias seguidos.", p => BestStreak(p) >= 30),
    };

    public static string Today => DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static List<DateTime> Sorted(Progress p) => p.Days
        .Select(d => DateTime.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var x) ? x : (DateTime?)null)
        .Where(x => x != null).Select(x => x!.Value).Distinct().OrderBy(x => x).ToList();

    /// <summary>Consecutive days up to today (or yesterday: the streak is still alive until today ends).</summary>
    public static int Streak(Progress p, DateTime? today = null)
    {
        var set = Sorted(p).ToHashSet();
        var day = (today ?? DateTime.Now).Date;
        if (!set.Contains(day)) day = day.AddDays(-1);
        int n = 0;
        while (set.Contains(day)) { n++; day = day.AddDays(-1); }
        return n;
    }

    public static int BestStreak(Progress p)
    {
        int best = 0, run = 0; DateTime? prev = null;
        foreach (var d in Sorted(p))
        {
            run = prev != null && (d - prev.Value).TotalDays == 1 ? run + 1 : 1;
            best = Math.Max(best, run); prev = d;
        }
        return best;
    }

    /// <summary>Records the medals now earned and returns the new ones (to celebrate them).</summary>
    public static List<Info> Update(Progress p)
    {
        var fresh = All.Where(a => !p.Earned.Contains(a.Id) && a.Earned(p)).ToList();
        foreach (var a in fresh) p.Earned.Add(a.Id);
        return fresh;
    }
}
