using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>期限由来の timeout と Deadline 転送の診断を利用側 source で検査する共有基盤</summary>
internal static class DeadlineAnalyzerSupport
{
    /// <summary>EffectSystem assembly が提供する Deadline の生成と残り時間の API</summary>
    internal const string DeadlineApi = """
        using System;

        namespace EffectSystem.Domain;

        public readonly partial record struct Deadline
        {
            public static Deadline FromBudget(TimeProvider timeProvider, TimeSpan budget) =>
                new(timeProvider.GetUtcNow() + budget);

            public TimeSpan Remaining(TimeProvider timeProvider) =>
                At - timeProvider.GetUtcNow();
        }
        """;

    /// <summary>EffectSystem を参照する利用側 assembly の解析</summary>
    /// <param name="consumer">利用側 source</param>
    /// <returns>解析結果の診断</returns>
    internal static Task<ImmutableArray<Diagnostic>> RunConsumer(string consumer) =>
        RunAnalyzerWithReferenceAssembly(DeadlineApi, consumer);

    /// <summary>assembly 名を指定した利用側 source の解析</summary>
    /// <param name="assemblyName">利用側 assembly 名</param>
    /// <param name="consumer">利用側 source</param>
    /// <returns>解析結果の診断</returns>
    internal static Task<ImmutableArray<Diagnostic>> RunNamedConsumer(
        string assemblyName,
        string consumer
    ) =>
        GetAnalyzerDiagnostics(
            Compile(assemblyName, consumer, [EmitReference(CreateCompilation(DeadlineApi))])
        );

    /// <summary>EffectSystem と別 assembly の利用側コードを参照する利用側 source の解析</summary>
    /// <param name="library">別 assembly として compile する source</param>
    /// <param name="consumer">利用側 source</param>
    /// <returns>解析結果の診断</returns>
    internal static Task<ImmutableArray<Diagnostic>> RunConsumerWithLibrary(
        string library,
        string consumer
    )
    {
        var effectSystem = EmitReference(CreateCompilation(DeadlineApi));
        var vendor = EmitReference(Compile("Vendor.Library", library, []));
        return GetAnalyzerDiagnostics(
            Compile(
                $"effect-discipline-analyzer-consumer-{Guid.NewGuid():N}",
                consumer,
                [effectSystem, vendor]
            )
        );
    }

    /// <summary>EffectSystem を参照する別 assembly の利用側コードを参照する利用側 source の解析</summary>
    /// <param name="library">EffectSystem を参照して別 assembly として compile する source</param>
    /// <param name="consumer">利用側 source</param>
    /// <returns>解析結果の診断</returns>
    internal static Task<ImmutableArray<Diagnostic>> RunConsumerWithEffectLibrary(
        string library,
        string consumer
    )
    {
        var effectSystem = EmitReference(CreateCompilation(DeadlineApi));
        var vendor = EmitReference(Compile("Vendor.Library", library, [effectSystem]));
        return GetAnalyzerDiagnostics(
            Compile(
                $"effect-discipline-analyzer-consumer-{Guid.NewGuid():N}",
                consumer,
                [effectSystem, vendor]
            )
        );
    }

    /// <summary>診断が指す source 断片と順序の照合</summary>
    /// <param name="diagnostics">解析結果の診断</param>
    /// <param name="id">照合する診断 ID</param>
    /// <param name="expected">source 順に並べた診断位置の断片</param>
    /// <returns>照合の完了</returns>
    internal static async Task AssertSites(
        ImmutableArray<Diagnostic> diagnostics,
        string id,
        params string[] expected
    )
    {
        var actual = diagnostics
            .Where(diagnostic => diagnostic.Id == id)
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            )
            .ToArray();
        await Assert.That(actual.Length).IsEqualTo(expected.Length);
        for (var index = 0; index < expected.Length; index++)
            await Assert.That(actual[index]).IsEqualTo(expected[index]);
    }

    /// <summary>compilation の metadata 参照への変換</summary>
    /// <param name="compilation">参照される側の compilation</param>
    /// <returns>emit 済み assembly の参照</returns>
    /// <exception cref="InvalidOperationException">emit の失敗</exception>
    private static PortableExecutableReference EmitReference(CSharpCompilation compilation)
    {
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        if (!emitted.Success)
            throw new InvalidOperationException(
                string.Join(Environment.NewLine, emitted.Diagnostics)
            );

        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    /// <summary>参照を追加した library compilation の作成</summary>
    /// <param name="assemblyName">compile する assembly 名</param>
    /// <param name="source">compile する source</param>
    /// <param name="references">標準参照へ追加する参照</param>
    /// <returns>compile error のない compilation</returns>
    /// <exception cref="InvalidOperationException">compile error</exception>
    private static CSharpCompilation Compile(
        string assemblyName,
        string source,
        IEnumerable<MetadataReference> references
    )
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest))],
            PlatformMetadata.References.AddRange(references),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable
            )
        );
        var errors = compilation
            .GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        if (errors.Any())
            throw new InvalidOperationException(string.Join(Environment.NewLine, errors));

        return compilation;
    }
}
