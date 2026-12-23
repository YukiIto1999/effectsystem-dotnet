using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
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
                new(timeProvider.GetTimestamp(), budget);

            public TimeSpan Remaining(TimeProvider timeProvider) =>
                Budget - TimeSpan.FromTicks(timeProvider.GetTimestamp() - _startTimestamp);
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

    /// <summary>診断が指す source 断片と囲む method か local function の名前と順序の照合</summary>
    /// <param name="diagnostics">解析結果の診断</param>
    /// <param name="id">照合する診断 ID</param>
    /// <param name="expected">source 順に並べた診断位置の囲む宣言の名前と断片</param>
    /// <returns>照合の完了</returns>
    /// <exception cref="InvalidOperationException">method か local function の外を指す診断</exception>
    internal static async Task AssertMemberSites(
        ImmutableArray<Diagnostic> diagnostics,
        string id,
        params (string Member, string Expression)[] expected
    )
    {
        var actual = diagnostics
            .Where(diagnostic => diagnostic.Id == id)
            .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
            .Select(Locate);
        await Assert.That(Render(actual)).IsEqualTo(Render(expected));
    }

    /// <summary>診断が指す断片と囲む method か local function の名前の取得</summary>
    /// <param name="diagnostic">source 上の位置を持つ診断</param>
    /// <returns>最も内側の method か local function の名前と診断が指す断片</returns>
    /// <exception cref="InvalidOperationException">source 上の位置か囲む method か local function の不在</exception>
    private static (string Member, string Expression) Locate(Diagnostic diagnostic)
    {
        var span = diagnostic.Location.SourceSpan;
        if (diagnostic.Location.SourceTree is not { } tree)
            throw new InvalidOperationException($"{diagnostic.Id} has no source location.");
        var member =
            tree.GetRoot()
                .FindNode(span)
                .AncestorsAndSelf()
                .Select(DeclaredName)
                .OfType<string>()
                .FirstOrDefault()
            ?? throw new InvalidOperationException(
                $"{diagnostic.Id} at {span} is outside any method or local function."
            );
        return (member, tree.GetText().ToString(span));
    }

    /// <summary>method か local function の宣言名の取得</summary>
    /// <param name="node">診断位置を囲む syntax</param>
    /// <returns>method か local function の名前か、それ以外の syntax を示す null</returns>
    private static string? DeclaredName(SyntaxNode node) =>
        node switch
        {
            MethodDeclarationSyntax method => method.Identifier.Text,
            LocalFunctionStatementSyntax local => local.Identifier.Text,
            _ => null,
        };

    /// <summary>診断位置の一覧の行ごとの表示</summary>
    /// <param name="sites">囲む宣言の名前と断片の並び</param>
    /// <returns>順序を保つ一覧の表示</returns>
    private static string Render(IEnumerable<(string Member, string Expression)> sites) =>
        string.Join("\n", sites.Select(site => $"{site.Member}: {site.Expression}"));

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
