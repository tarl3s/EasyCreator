namespace EasyCreator;

/// <summary>A short quiz over lessons the student already finished in a track, to make the ideas stick.
/// Questions come from the exercise generators (fresh numbers each time) and from the lessons' own questions.</summary>
public static class Review
{
    public sealed record Item(string LessonTitle, string Prompt, string Code, Question Question, string Explanation);

    public const int Size = 5;

    public static bool Available(Track t) => Candidates(t).Any();

    static IEnumerable<Lesson> Candidates(Track t) => t.Lessons.Where(l => Progress.Current.IsDone(t, l)
        && (ExerciseRegistry.Has(l) || l.Questions.Count > 0));

    public static List<Item> Make(Track t, Random? rng = null)
    {
        rng ??= new Random();
        var lessons = Candidates(t).OrderBy(_ => rng.Next()).ToList();
        var items = new List<Item>();
        for (int round = 0; items.Count < Size && round < 8 && lessons.Count > 0; round++)
            foreach (var l in lessons)
            {
                if (items.Count >= Size) break;
                var item = From(l, rng);
                if (item != null && items.All(i => i.Prompt + i.Code != item.Prompt + item.Code)) items.Add(item);
            }
        return items;
    }

    static Item? From(Lesson l, Random rng)
    {
        if (ExerciseRegistry.ByLesson.TryGetValue(l.Id, out var g))
            for (int i = 0; i < 12; i++)
            {
                Exercise ex;
                try { ex = g.Make(l, rng.Next(2) == 0 ? Difficulty.Easy : Difficulty.Medium, rng); }
                catch { break; }
                if (ex.Question != null && !ex.IsCode) return new(l.Title, ex.Prompt, ex.Code, ex.Question, ex.Explanation);
            }
        if (l.Questions.Count == 0) return null;
        var q = l.Questions[rng.Next(l.Questions.Count)];
        return new(l.Title, q.Prompt, "", q, q.Explanation);
    }
}
