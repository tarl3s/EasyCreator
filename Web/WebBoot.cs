using System.IO;
using EasyCreator.Runners;
using Microsoft.JSInterop;

namespace EasyCreator.Web;

/// <summary>Startup for the browser: writes the embedded lessons/translations to the in-memory disk, restores the
/// student's progress from localStorage and keeps it there on every save.</summary>
public static class WebBoot
{
    const string ProgressKey = "easycreator-progress";

    public static void Start(IJSInProcessRuntime js)
    {
        var asm = typeof(WebBoot).Assembly;
        foreach (var name in asm.GetManifestResourceNames())
        {
            if (!name.StartsWith("data/", StringComparison.Ordinal)) continue;
            var path = Path.Combine(AppContext.BaseDirectory, name["data/".Length..].Replace('\\', '/'));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var from = asm.GetManifestResourceStream(name)!;
            using var to = File.Create(path);
            from.CopyTo(to);
        }

        var saved = js.Invoke<string?>("localStorage.getItem", ProgressKey);
        if (!string.IsNullOrEmpty(saved))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Progress.FilePath)!);
            File.WriteAllText(Progress.FilePath, saved);
        }
        Progress.Saved += () =>
        {
            try { js.InvokeVoid("localStorage.setItem", ProgressKey, File.ReadAllText(Progress.FilePath)); } catch { }
        };
        Python = new PyodideRunner(js);
        L.Init();
    }

    static readonly JsRunner Js = new();
    static readonly CInterp.CRunner C = new();
    public static PyodideRunner Python { get; private set; } = null!;

    /// <summary>The runner for a language in the browser; null while it is not available on the web yet.</summary>
    public static ILanguageRunner? RunnerFor(string language) => language switch
    {
        "javascript" => Js,
        "c" => C,
        "python" => Python,
        _ => null,
    };

    /// <summary>What to show while code runs: the first Python run also downloads Python (about 10 MB, once).</summary>
    public static async Task<string> RunningMessage(ILanguageRunner runner, string normal) =>
        runner is PyodideRunner py && !await py.IsReadyAsync()
            ? L.T("Baixando o Python (só na primeira vez, uns 10 MB)…")
            : normal;

    public static bool IsRobotics(Track t) => t.Area == "robotics";
}
