using System.IO;
using System.Text.Json;

namespace EasyCreator;

/// <summary>What the student finished and the code they last wrote per lesson; %APPDATA%\EasyCreator\progress.json.</summary>
public sealed class Progress
{
    public HashSet<string> Done { get; set; } = new();
    public Dictionary<string, string> Code { get; set; } = new();
    public Dictionary<string, string> Runner { get; set; } = new(); // language id -> preferred runner display name
    public string Language { get; set; } = "";
    /// <summary>Days (yyyy-MM-dd, local time) on which the student finished something: the streak.</summary>
    public HashSet<string> Days { get; set; } = new();
    /// <summary>Medal ids already earned (see <see cref="Achievements"/>).</summary>
    public HashSet<string> Earned { get; set; } = new();
    /// <summary>Small one-off facts, e.g. "review-perfect".</summary>
    public HashSet<string> Flags { get; set; } = new();
    /// <summary>When this file last changed (UTC ticks): the newer code wins when two devices are merged.</summary>
    public long Updated { get; set; }

    static Progress? _current;
    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EasyCreator", "progress.json");

    public static Progress Current => _current ??= Load();

    static Progress Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Progress>(File.ReadAllText(FilePath)) ?? new(); }
        catch { /* a broken file starts fresh rather than crashing the app */ }
        return new();
    }

    /// <summary>Set by --snap so the visual review never writes into the real progress file.</summary>
    public static bool ReadOnly { get; set; }

    /// <summary>Raised after the file is written (the web version copies it into the browser's storage).</summary>
    public static event Action? Saved;

    public void Save()
    {
        if (ReadOnly) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            Updated = DateTime.UtcNow.Ticks;
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this));
            File.Move(tmp, FilePath, true);
            Saved?.Invoke();
        }
        catch { }
    }

    /// <summary>Marks a lesson done, counts today in the streak, saves, and returns medals earned just now.</summary>
    public List<Achievements.Info> Complete(string key)
    {
        Done.Add(key);
        return Touch();
    }

    /// <summary>Counts today as a study day, updates medals and saves.</summary>
    public List<Achievements.Info> Touch()
    {
        Days.Add(Achievements.Today);
        var fresh = Achievements.Update(this);
        Save();
        return fresh;
    }

    /// <summary>Joins another device's progress into this one: finished lessons, days and medals add up; for saved
    /// code and settings the more recently updated side wins.</summary>
    public void Merge(Progress other)
    {
        Done.UnionWith(other.Done);
        Days.UnionWith(other.Days);
        Earned.UnionWith(other.Earned);
        Flags.UnionWith(other.Flags);
        bool theirs = other.Updated > Updated;
        foreach (var (k, v) in other.Code) if (theirs || !Code.ContainsKey(k)) Code[k] = v;
        foreach (var (k, v) in other.Runner) if (theirs || !Runner.ContainsKey(k)) Runner[k] = v;
        if (theirs && other.Language.Length > 0) Language = other.Language;
        Updated = Math.Max(Updated, other.Updated);
    }

    public string ToJson() => JsonSerializer.Serialize(this);
    public static Progress? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<Progress>(json); } catch { return null; }
    }

    public static string Key(Track t, Lesson l) => t.Id + "/" + l.Id;
    public bool IsDone(Track t, Lesson l) => Done.Contains(Key(t, l));

    /// <summary>Lessons unlock in order: the first one, and any after a finished lesson.</summary>
    public bool IsUnlocked(Track t, int index) => index == 0 || IsDone(t, t.Lessons[index - 1]) || IsDone(t, t.Lessons[index]);

    public int DoneCount(Track t) => t.Lessons.Count(l => IsDone(t, l));
}
