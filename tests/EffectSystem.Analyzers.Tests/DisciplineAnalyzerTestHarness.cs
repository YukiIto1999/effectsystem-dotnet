using System.Collections.Immutable;
using EffectSystem.Analyzers.Diagnostics;
using EffectSystem.Analyzers.Diagnostics.CapabilityMaterial;
using EffectSystem.Analyzers.Diagnostics.CapturedRequirementBypass;
using EffectSystem.Analyzers.Diagnostics.DeadlineFlow;
using EffectSystem.Analyzers.Diagnostics.MutableDurableStorage;
using EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;
using EffectSystem.Analyzers.Diagnostics.RequirementInclusion;
using EffectSystem.Analyzers.Diagnostics.UnconstructedEffect;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;

namespace EffectSystem.Analyzers.Tests;

/// <summary>効果規律 analyzer の共有テスト基盤</summary>
internal static partial class DisciplineAnalyzerTestHarness
{
    internal static ImmutableArray<DiagnosticAnalyzer> All { get; } =
        ImmutableArray.Create<DiagnosticAnalyzer>(
            new PrimitiveEffectCallAnalyzer(),
            new RuntimeBoundaryAnalyzer(),
            new RequirementInclusionAnalyzer(),
            new CapturedRequirementBypassAnalyzer(),
            new UnconstructedEffectAnalyzer(),
            new EffectTypeErasureAnalyzer(),
            new CapabilityMaterialAnalyzer(),
            new RawThunkFactoryAnalyzer(),
            new MutableDurableStorageAnalyzer(),
            new EffectShapedDelegateInvocationAnalyzer(),
            new DeadlineFlowAnalyzer()
        );

    internal static async Task<ImmutableArray<Diagnostic>> RunAnalyzer(params string[] sources)
    {
        var compilation = CreateCompilation(sources);
        ThrowIfCompilationHasErrors(compilation);

        return await GetAnalyzerDiagnostics(compilation);
    }

    internal static async Task<AnalyzerRun> RunAnalyzerAllowingCompilerErrors(
        params string[] sources
    )
    {
        var compilation = CreateCompilation(sources);
        var compilerDiagnostics = compilation
            .GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToImmutableArray();
        return new AnalyzerRun(compilerDiagnostics, await GetAnalyzerDiagnostics(compilation));
    }

    internal static async Task<ImmutableArray<Diagnostic>> RunAnalyzerWithReferenceAssembly(
        string referenceSource,
        params string[] sources
    )
    {
        var referenceCompilation = CreateCompilation(referenceSource);
        ThrowIfCompilationHasErrors(referenceCompilation);

        var compilation = CreateConsumerCompilation(
            referenceCompilation,
            $"effect-discipline-analyzer-consumer-{Guid.NewGuid():N}",
            sources
        );
        ThrowIfCompilationHasErrors(compilation);

        return await GetAnalyzerDiagnostics(compilation);
    }

    internal static async Task<ImmutableArray<Diagnostic>> RunAnalyzerWithEffectSystemReference(
        string assemblyName,
        params string[] sources
    )
    {
        var referenceCompilation = CreateCompilation();
        var compilation = CreateConsumerCompilation(referenceCompilation, assemblyName, sources);
        ThrowIfCompilationHasErrors(compilation);

        return await GetAnalyzerDiagnostics(compilation);
    }

    private static void ThrowIfCompilationHasErrors(Compilation compilation)
    {
        var errors = compilation
            .GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToImmutableArray();
        if (!errors.IsEmpty)
            throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
    }

    private static CSharpCompilation CreateConsumerCompilation(
        CSharpCompilation referenceCompilation,
        string assemblyName,
        params string[] sources
    )
    {
        using var stream = new MemoryStream();
        var emitResult = referenceCompilation.Emit(stream);
        if (!emitResult.Success)
            throw new InvalidOperationException(
                string.Join(Environment.NewLine, emitResult.Diagnostics)
            );

        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        return CSharpCompilation.Create(
            assemblyName,
            [.. sources.Select(source => CSharpSyntaxTree.ParseText(source, parseOptions))],
            PlatformMetadata.References.Add(MetadataReference.CreateFromImage(stream.ToArray())),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable
            )
        );
    }

    internal static CSharpCompilation CreateCompilation(params string[] sources)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        return CSharpCompilation.Create(
            "EffectSystem",
            [
                CSharpSyntaxTree.ParseText(EffectSystemSource, parseOptions),
                .. sources.Select(source => CSharpSyntaxTree.ParseText(source, parseOptions)),
            ],
            PlatformMetadata.References,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable
            )
        );
    }

    internal static async Task<ImmutableArray<Diagnostic>> GetAnalyzerDiagnostics(
        CSharpCompilation compilation
    )
    {
        var options = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty),
            onAnalyzerException: null,
            concurrentAnalysis: true,
            logAnalyzerExecutionTime: false,
            reportSuppressedDiagnostics: false
        );
        var withAnalyzers = compilation.WithAnalyzers(DisciplineAnalyzerTestHarness.All, options);

        var diagnostics = await withAnalyzers.GetAnalyzerDiagnosticsAsync();
        return [.. diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)];
    }

    /// <summary>診断位置の source 断片を非同期に取得</summary>
    /// <param name="diagnostic">source 位置を持つ診断</param>
    /// <param name="cancellationToken">source 読み取りの取り消し通知</param>
    /// <returns>診断位置に対応する source 断片</returns>
    internal static async Task<string> DiagnosticSourceAsync(
        Diagnostic diagnostic,
        CancellationToken cancellationToken
    )
    {
        var sourceTree =
            diagnostic.Location.SourceTree
            ?? throw new InvalidOperationException("診断位置に source tree がない。");
        var sourceText = await sourceTree.GetTextAsync(cancellationToken);
        return sourceText.ToString(diagnostic.Location.SourceSpan);
    }

    internal static async Task AssertIds(
        ImmutableArray<Diagnostic> diagnostics,
        params string[] expected
    )
    {
        var considered = DiagnosticsForExpectedRules(diagnostics, expected);
        await Assert.That(considered.Length).IsEqualTo(expected.Length);
        for (var index = 0; index < expected.Length; index++)
            await Assert.That(considered[index].Id).IsEqualTo(expected[index]);
    }

    internal static async Task AssertCounts(
        ImmutableArray<Diagnostic> diagnostics,
        params (string Id, int Count)[] expected
    )
    {
        var expectedIds = expected.Select(item => item.Id).ToArray();
        var considered = DiagnosticsForExpectedRules(diagnostics, expectedIds);
        await Assert.That(considered.Length).IsEqualTo(expected.Sum(item => item.Count));
        foreach (var (id, count) in expected)
            await Assert.That(considered.Count(diagnostic => diagnostic.Id == id)).IsEqualTo(count);
    }

    internal static ImmutableArray<Diagnostic> DiagnosticsForExpectedRules(
        ImmutableArray<Diagnostic> diagnostics,
        IReadOnlyCollection<string> expectedIds
    )
    {
        var optionalRuleIds = new[]
        {
            "EFFSYS010",
            "EFFSYS011",
            "EFFSYS012",
            "EFFSYS013",
            "EFFSYS014",
            "EFFSYS015",
        };
        return
        [
            .. diagnostics.Where(diagnostic =>
                !optionalRuleIds.Contains(diagnostic.Id, StringComparer.Ordinal)
                || expectedIds.Contains(diagnostic.Id, StringComparer.Ordinal)
            ),
        ];
    }

    internal sealed record AnalyzerRun(
        ImmutableArray<Diagnostic> CompilerDiagnostics,
        ImmutableArray<Diagnostic> AnalyzerDiagnostics
    );
}
