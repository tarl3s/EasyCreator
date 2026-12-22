using System.IO;
using EasyCreator.Runners;
using Microsoft.AspNetCore.Components.WebAssembly.Services;
using Microsoft.JSInterop;

namespace EasyCreator.Web;

/// <summary>Startup for the browser: writes the embedded lessons/translations to the in-memory disk, restores the
/// student's progress from localStorage and keeps it there on every save.</summary>
public static class WebBoot
{
    const string ProgressKey = "easycreator-progress";
    const string AccountKey = "easycreator-account";

    public static void Start(IJSInProcessRuntime js, LazyAssemblyLoader loader)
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
        var acc = js.Invoke<string?>("localStorage.getItem", AccountKey);
        if (!string.IsNullOrEmpty(acc)) File.WriteAllText(Account.FilePath, acc);
        Account.Changed += () =>
        {
            try
            {
                if (File.Exists(Account.FilePath)) js.InvokeVoid("localStorage.setItem", AccountKey, File.ReadAllText(Account.FilePath));
                else js.InvokeVoid("localStorage.removeItem", AccountKey);
            }
            catch { }
        };
        Progress.Saved += Account.PushSoon;
        if (Account.Current != null && Account.Configured) _ = Account.Current.Sync();
        Python = new PyodideRunner(js);
        CSharp = new CSharpLoader(loader);
        L.Init();
    }

    static readonly JsRunner Js = new();
    static readonly CInterp.CRunner C = new();
    public static PyodideRunner Python { get; private set; } = null!;
    public static CSharpLoader CSharp { get; private set; } = null!;

    /// <summary>The runner for a language in the browser; null while it is not available on the web yet.</summary>
    public static ILanguageRunner? RunnerFor(string language) => language switch
    {
        "javascript" => Js,
        "c" => C,
        "python" => Python,
        "csharp" => CSharp,
        _ => null,
    };

    /// <summary>What to show while code runs: the first run also downloads Python or the C# compiler (once).</summary>
    public static async Task<string> RunningMessage(ILanguageRunner runner, string normal) => runner switch
    {
        PyodideRunner py when !await py.IsReadyAsync() => L.T("Baixando o Python (só na primeira vez, uns 10 MB)…"),
        CSharpLoader cs when !cs.IsReady => L.T("Baixando o compilador C# (só na primeira vez, uns 5 MB)…"),
        _ => normal,
    };

    /// <summary>Starts downloading what this language needs while the student reads (Python, the C# compiler).</summary>
    public static void Preload(ILanguageRunner? runner)
    {
        if (runner is PyodideRunner py) _ = py.PreloadAsync();
        else if (runner is CSharpLoader cs) _ = cs.LoadAsync().ContinueWith(_ => { }, TaskScheduler.Default);
    }

    public static bool IsRobotics(Track t) => t.Area == "robotics";
}
