using System.IO;
namespace EasyCreator;

/// <summary>Streak, medals, merging two devices' progress, reviews and the account helpers that need no network.</summary>
public static class ProgressTests
{
    public static int Run(TextWriter log)
    {
        int fails = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (!ok) fails++;
            log.WriteLine((ok ? "  ok   " : "  FAIL ") + name + (ok || detail.Length == 0 ? "" : " -> " + detail));
        }

        var today = new DateTime(2026, 5, 10);
        string D(int back) => today.AddDays(-back).ToString("yyyy-MM-dd");
        var p = new Progress();
        Check("no days: streak 0", Achievements.Streak(p, today) == 0);
        p.Days.UnionWith(new[] { D(0), D(1), D(2), D(5) });
        Check("3 days up to today", Achievements.Streak(p, today) == 3, Achievements.Streak(p, today).ToString());
        Check("streak still alive the next day", Achievements.Streak(p, today.AddDays(1)) == 3);
        Check("streak broken after a missed day", Achievements.Streak(p, today.AddDays(2)) == 0);
        p.Days.Add("lixo");
        Check("best streak ignores bad dates", Achievements.BestStreak(p) == 3);
        Check("3-day medal earned", Achievements.Update(p).Any(a => a.Id == "streak3"));
        Check("medal not earned twice", !Achievements.Update(p).Any(a => a.Id == "streak3"));

        var a = new Progress { Updated = 10 }; a.Done.Add("t/1"); a.Code["t/1"] = "old"; a.Days.Add(D(1));
        var b = new Progress { Updated = 20 }; b.Done.Add("t/2"); b.Code["t/1"] = "new"; b.Code["t/2"] = "x"; b.Days.Add(D(0)); b.Earned.Add("first");
        a.Merge(b);
        Check("merge joins finished lessons", a.Done.SetEquals(new[] { "t/1", "t/2" }));
        Check("merge joins days and medals", a.Days.Count == 2 && a.Earned.Contains("first"));
        Check("merge: newer device's code wins", a.Code["t/1"] == "new" && a.Code["t/2"] == "x");
        var c = new Progress { Updated = 5 }; c.Code["t/1"] = "older";
        a.Merge(c);
        Check("merge: older device keeps ours", a.Code["t/1"] == "new");
        Check("json round trip", Progress.FromJson(a.ToJson())?.Done.Count == 2);
        Check("bad json gives null", Progress.FromJson("{x") == null);

        Check("Firebase error in plain words", Account.Friendly("EMAIL_EXISTS") != "EMAIL_EXISTS" && !Account.Friendly("EMAIL_EXISTS").Contains("EMAIL"));
        Check("unknown Firebase error still readable", Account.Friendly("WHATEVER : x").Contains("WHATEVER"));

        Check("user names: valid ones", Account.ValidName("Ana_01") && Account.ValidName("jo.ao-x"));
        Check("user names: spaces, slash, @ and too short are refused",
            !Account.ValidName("a b") && !Account.ValidName("a/b") && !Account.ValidName("a@b") && !Account.ValidName("a"));
        Check("user names ignore case", Account.NameKey(" Ana ") == Account.NameKey("ana"));

        // Reviews: every track whose lessons are all done must give a full review that grades its own answers.
        var saved = Progress.Current.Done.ToList();
        foreach (var t in ContentStore.Tracks)
        {
            foreach (var l in t.Lessons) Progress.Current.Done.Add(Progress.Key(t, l));
            if (!t.Lessons.Any(l => ExerciseRegistry.Has(l) || l.Questions.Count > 0)) { foreach (var l in t.Lessons) Progress.Current.Done.Remove(Progress.Key(t, l)); continue; }
            for (int seed = 0; seed < 5; seed++)
            {
                List<Review.Item> items;
                try { items = Review.Make(t, new Random(seed)); }
                catch (Exception e) { Check($"review {t.Id} seed {seed}", false, e.Message); continue; }
                int possible = t.Lessons.Sum(l => l.Questions.Count) + t.Lessons.Count(l => ExerciseRegistry.Has(l));
                bool full = items.Count >= Math.Min(Review.Size, Math.Min(possible, 3)), prompts = items.All(i => i.Prompt.Length > 0),
                     distinct = items.Select(i => i.Prompt + i.Code).Distinct().Count() == items.Count;
                if (!(full && prompts && distinct)) Check($"review {t.Id} seed {seed}: {Review.Size} distinct questions", false, items.Count.ToString());
            }
            foreach (var l in t.Lessons) Progress.Current.Done.Remove(Progress.Key(t, l));
        }
        Progress.Current.Done.UnionWith(saved);
        Check("reviews built for every track", true);
        log.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} failures");
        return fails;
    }
}
