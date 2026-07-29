using System.Reflection;
using System.Runtime.Loader;
using EffectSystem.Testing.Policies;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>同一宣言に対する source / reflection 方針分類 probe</summary>
internal sealed class PurePolicyDelegateSurfaceProbe : IDisposable
{
    private const string Source =
        """
        namespace Probe.Domain
        {
            internal delegate ref int RefReturn(int value);
            internal delegate ref readonly int RefReadonlyReturn(int value);
            internal delegate int RefParameter(ref int value);
            internal delegate int InParameter(in int value);
            internal delegate int OutParameter(out int value);

            internal interface IRefReturnPolicy
            {
                int Apply(RefReturn transform, int value);
            }

            internal interface IRefReadonlyReturnPolicy
            {
                int Apply(RefReadonlyReturn transform, int value);
            }

            internal interface IRefParameterPolicy
            {
                int Apply(RefParameter transform, int value);
            }

            internal interface IInParameterPolicy
            {
                int Apply(InParameter transform, int value);
            }

            internal interface IOutParameterPolicy
            {
                int Apply(OutParameter transform, int value);
            }
        }
        """;

    private readonly ProbeLoadContext loadContext = new();

    internal PurePolicyDelegateSurfaceProbe()
    {
        var references = ((string?)AppContext.GetData(
                "TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path));
        Compilation = CSharpCompilation.Create(
            "Probe.Policy.DelegateSurfaces",
            [CSharpSyntaxTree.ParseText(
                Source,
                new CSharpParseOptions(LanguageVersion.Preview))],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var result = Compilation.Emit(stream);
        if (!result.Success)
        {
            throw new InvalidOperationException(
                string.Join("\n", result.Diagnostics));
        }

        stream.Position = 0;
        Assembly = loadContext.LoadFromStream(stream);
    }

    internal CSharpCompilation Compilation { get; }

    internal Assembly Assembly { get; }

    public void Dispose() => loadContext.Unload();

    private sealed class ProbeLoadContext() : AssemblyLoadContext(true);
}
