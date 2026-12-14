using System.Diagnostics;
using System.Text.Json;
using EasyCreator.Runners;
using Microsoft.JSInterop;

namespace EasyCreator.Web;

/// <summary>Python in the browser: real CPython (Pyodide) in a Web Worker (wwwroot/js/python.js + python-worker.js).
/// Errors use the same friendly messages as the desktop runner (<see cref="PythonErrors"/>).</summary>
public sealed class PyodideRunner(IJSRuntime js) : ILanguageRunner
{
    public string LanguageId => "python";
    public string DisplayName => "Python (Pyodide)";
    public bool IsExternal => false;
    public bool IsAvailable => true;

    /// <summary>True once Python is downloaded and started; before that the first run waits for the download.</summary>
    public async Task<bool> IsReadyAsync() => await js.InvokeAsync<bool>("ecPython.isReady");

    /// <summary>Starts downloading Python in the background.</summary>
    public async Task PreloadAsync() { try { await js.InvokeAsync<bool>("ecPython.preload"); } catch { } }

    public async Task<RunResult> RunAsync(string code, string stdin, TimeSpan timeout, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        JsonElement r;
        try
        {
            r = await js.InvokeAsync<JsonElement>("ecPython.run", ct, code ?? "", RunnerUtil.NormalizeNewlines(stdin ?? ""),
                (int)timeout.TotalMilliseconds);
        }
        catch (Exception ex)
        {
            return RunnerUtil.Fail(L.F("Erro interno ao rodar Python: {0}", ex.Message), "", sw);
        }
        string S(string name) => r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        int N(string name) => r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;

        var stdout = S("stdout");
        var stderr = S("stderr").TrimEnd();
        string? error = S("kind") switch
        {
            "ok" => null,
            "syntax" => PythonErrors.Syntax(r.TryGetProperty("indent", out var i) && i.ValueKind == JsonValueKind.True, N("line"), N("col"), S("message")),
            "runtime" => PythonErrors.Runtime(N("line"), S("type"), S("message")),
            "exit" => r.TryGetProperty("other", out _) ? PythonErrors.Exit(null, S("other")) : PythonErrors.Exit(N("code"), null),
            "output" => RunnerUtil.OutputLimitMessage,
            "timeout" => RunnerUtil.TimeoutMessage(timeout),
            "loadError" => L.F("Não foi possível baixar o Python: {0}. Confira a internet e tente de novo.", S("message")),
            _ => L.F("Erro interno ao rodar Python: {0}", S("message")),
        };
        if (error == null) return new RunResult(true, stdout, stderr, sw.Elapsed);
        return RunnerUtil.Fail(stderr.Length > 0 ? stderr + "\n" + error : error, stdout, sw);
    }
}
