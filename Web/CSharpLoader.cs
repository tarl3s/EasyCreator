using System.Reflection;
using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace EasyCreator.Web;

/// <summary>C# in the browser. Roslyn is big, so it is not part of the site's first download: the first C# run (or
/// opening a C# lesson) downloads it, then this forwards to the desktop runner (CSharp/ project, by reflection so the
/// site never touches Roslyn types before they are loaded).</summary>
public sealed class CSharpLoader(LazyAssemblyLoader loader) : ILanguageRunner
{
    static readonly string[] Assemblies = { "EasyCreator.Web.CSharp.wasm", "Microsoft.CodeAnalysis.wasm", "Microsoft.CodeAnalysis.CSharp.wasm" };

    Task<ILanguageRunner>? _loading;
    ILanguageRunner? _runner;

    public string LanguageId => "csharp";
    public string DisplayName => "C# (Roslyn)";
    public bool IsExternal => false;
    public bool IsAvailable => true;
    public bool IsReady => _runner != null;

    /// <summary>Downloads and starts the compiler (once). A warm-up compile makes the first real run quick.</summary>
    public Task<ILanguageRunner> LoadAsync() => _loading ??= Load();

    async Task<ILanguageRunner> Load()
    {
        var loaded = await loader.LoadAssembliesAsync(Assemblies);
        // A second attempt (after a failure) gets nothing back: the assemblies are already loaded.
        var asm = loaded.Concat(AppDomain.CurrentDomain.GetAssemblies()).FirstOrDefault(a => a.GetName().Name == "EasyCreator.Web.CSharp")
                  ?? throw new InvalidOperationException("C# runner assembly missing");
        var create = asm.GetType("EasyCreator.Web.CSharp.CSharpWeb")!.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)!;
        var runner = (ILanguageRunner)create.Invoke(null, null)!;
        await runner.RunAsync("System.Console.Write(1);", "", TimeSpan.FromSeconds(5));
        _runner = runner;
        return runner;
    }

    public async Task<RunResult> RunAsync(string code, string stdin, TimeSpan timeout, CancellationToken ct = default)
    {
        ILanguageRunner runner;
        try { runner = await LoadAsync(); }
        catch (Exception ex)
        {
            Console.Error.WriteLine("C# loader: " + ex);
            _loading = null; // try again next time (e.g. the connection dropped)
            return new RunResult(false, "", L.F("Não foi possível baixar o compilador C#: {0}. Confira a internet e tente de novo.", ex.Message), TimeSpan.Zero);
        }
        return await runner.RunAsync(code, stdin, timeout, ct);
    }
}
