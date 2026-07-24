using System.Collections.Immutable;
using EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;

namespace EffectSystem.Analyzers.Tests.Generation.EffectEnvironment;

/// <summary>環境 generator の共有テスト基盤</summary>
internal static class EffectEnvironmentGeneratorTestHarness
{
    internal const string EffectSystemSource = """
        namespace EffectSystem.Domain
        {
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Struct)]
            public sealed class EffectEnvironmentAttribute : System.Attribute;

            public interface IEffectRequirements;

            public readonly record struct Effect<TRequirements, TValue>(System.Func<TRequirements, TValue> Run)
                where TRequirements : IEffectRequirements;

            public sealed class EffectRuntime<TRequirements>(TRequirements requirements)
                where TRequirements : IEffectRequirements
            {
                public TValue Run<TValue>(Effect<TRequirements, TValue> effect, System.Threading.CancellationToken _) =>
                    effect.Run(requirements);
            }
        }
        """;

    internal static GeneratorResult RunGenerator(string source)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var compilation = CSharpCompilation.Create(
            $"effect-environment-generator-probe-{Guid.NewGuid():N}",
            [
                CSharpSyntaxTree.ParseText(EffectSystemSource, parseOptions),
                CSharpSyntaxTree.ParseText(source, parseOptions),
            ],
            References(),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
        var generator = CreateGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create([generator.AsSourceGenerator()], parseOptions: parseOptions);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var updated, out var diagnostics);
        var run = driver.GetRunResult();
        return new GeneratorResult(updated, diagnostics, run.Results.SelectMany(item => item.GeneratedSources).ToImmutableArray());
    }

    internal static IIncrementalGenerator CreateGenerator()
    {
        var type = typeof(PrimitiveEffectCallAnalyzer).Assembly.GetType(
            "EffectSystem.Analyzers.Generation.EffectEnvironment.EffectEnvironmentGenerator");
        return type is null
            ? throw new InvalidOperationException("EffectEnvironmentGenerator is not implemented.")
            : (IIncrementalGenerator)Activator.CreateInstance(type)!;
    }

    internal static ImmutableArray<Diagnostic> CompilationErrors(Compilation compilation) =>
        [.. compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];

    internal static string GeneratedEnvironmentSource(GeneratorResult result) =>
        result.GeneratedSources.Single(source => source.HintName.EndsWith(".EffectEnvironment.g.cs", StringComparison.Ordinal))
            .SourceText
            .ToString();

    internal static int Execute(Compilation compilation, string typeName, string methodName)
    {
        using var assemblyBytes = new MemoryStream();
        var emit = compilation.Emit(assemblyBytes);
        if (!emit.Success)
            throw new InvalidOperationException(string.Join(Environment.NewLine, emit.Diagnostics));

        var assembly = System.Reflection.Assembly.Load(assemblyBytes.ToArray());
        return (int)assembly.GetType(typeName)!.GetMethod(methodName)!.Invoke(null, null)!;
    }

    internal static async Task AssertDiagnostic(ImmutableArray<Diagnostic> diagnostics, string id)
    {
        var diagnostic = diagnostics.Single(item => item.Id == id);
        await Assert.That(diagnostic.Descriptor.HelpLinkUri).IsNotNull().And.IsNotEmpty();
    }

    internal static ImmutableArray<MetadataReference> References() =>
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];

    internal sealed record GeneratorResult(
        Compilation Compilation,
        ImmutableArray<Diagnostic> GeneratorDiagnostics,
        ImmutableArray<GeneratedSourceResult> GeneratedSources);
}
