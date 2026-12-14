using EasyCreator.Runners;
using Microsoft.CodeAnalysis;

namespace EasyCreator.Web.CSharp;

/// <summary>Entry point the site calls by reflection after lazily loading this assembly (and Roslyn): a C# runner
/// that compiles against the reference assemblies embedded here.</summary>
public static class CSharpWeb
{
    public static ILanguageRunner Create()
    {
        var asm = typeof(CSharpWeb).Assembly;
        var refs = new List<MetadataReference>();
        foreach (var name in asm.GetManifestResourceNames())
        {
            if (!name.StartsWith("refs/", StringComparison.Ordinal)) continue;
            using var s = asm.GetManifestResourceStream(name)!;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            refs.Add(MetadataReference.CreateFromImage(ms.ToArray(), filePath: name["refs/".Length..]));
        }
        CSharpRunner.UseReferences(refs);
        return new CSharpRunner();
    }
}
