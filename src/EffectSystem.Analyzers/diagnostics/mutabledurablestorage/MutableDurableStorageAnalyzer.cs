using System.Collections.Concurrent;
using System.Collections.Immutable;
using EffectSystem.Analyzers.Facts.RequirementType;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Diagnostics.MutableDurableStorage.DurableStorageCandidateFacts;
using static EffectSystem.Analyzers.Facts.AnalyzerScope;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Diagnostics.MutableDurableStorage;

/// <summary>Domain および Application のコードが、フィールドやプロパティなどに可変状態を保持していないかの検査</summary>
/// <remarks>再代入できるフィールド、書き換え可能なプロパティやイベント、書き込まれるプライマリコンストラクターパラメーターへの EFFSYS012 の報告</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MutableDurableStorageAnalyzer : DiagnosticAnalyzer
{
    /// <summary>フィールドやプロパティなどに保持された可変状態を報告する診断規則</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "EFFSYS012",
        title: "純粋核が可変な durable storage を保持している",
        messageFormat: "純粋核の durable storage {0} は再代入不可にし、static は不変型に限る。可変状態は infrastructure の adapter に置く。",
        category: "Effect",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd
    );

    /// <summary>このアナライザーが報告する EFFSYS012 の診断情報の取得</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>フィールド、プロパティ、イベント、プライマリコンストラクターに対する解析処理の登録</summary>
    /// <param name="context">解析処理を登録するコンテキスト</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(startContext =>
        {
            var classifier = InterfaceContractClassifier.Create(startContext.Compilation);
            var jsonSerializerOptionsType = startContext.Compilation.GetTypeByMetadataName(
                "System.Text.Json.JsonSerializerOptions"
            );
            var frozenJsonOptionsMethods =
                startContext
                    .Compilation.GetTypeByMetadataName(FrozenJsonOptionsMetadataName)
                    ?.GetMembers("Frozen")
                    .OfType<IMethodSymbol>()
                    .ToImmutableArray()
                ?? [];
            var candidates = new ConcurrentDictionary<ISymbol, byte>(
                SymbolEqualityComparer.Default
            );
            var publishers = new ConcurrentDictionary<ISymbol, byte>(
                SymbolEqualityComparer.Default
            );
            var captures = new ConcurrentDictionary<IParameterSymbol, byte>(
                SymbolEqualityComparer.Default
            );
            startContext.RegisterSymbolAction(
                symbolContext => RecordPureCoreDurableStorageCandidate(symbolContext, candidates),
                SymbolKind.Event,
                SymbolKind.Field,
                SymbolKind.Property
            );
            startContext.RegisterOperationAction(
                operationContext =>
                    RecordMutablePrimaryConstructorCapture(operationContext, captures, classifier),
                OperationKind.ParameterReference
            );
            startContext.RegisterOperationAction(
                operationContext =>
                    RecordFrozenJsonOptionsPublisher(
                        operationContext.Operation,
                        jsonSerializerOptionsType,
                        frozenJsonOptionsMethods,
                        publishers
                    ),
                OperationKind.FieldInitializer,
                OperationKind.PropertyInitializer
            );
            startContext.RegisterCompilationEndAction(compilationContext =>
            {
                ReportPureCoreDurableStorageDiagnostics(compilationContext, candidates, publishers);
                ReportMutablePrimaryConstructorCaptures(compilationContext, captures);
            });
        });
    }

    /// <summary>Domain または Application にあるフィールド、プロパティ、イベントの記録</summary>
    /// <param name="context">宣言 symbol の解析文脈</param>
    /// <param name="candidates">宣言候補の格納先</param>
    private static void RecordPureCoreDurableStorageCandidate(
        SymbolAnalysisContext context,
        ConcurrentDictionary<ISymbol, byte> candidates
    )
    {
        if (IsPureCore(NamespaceOf(context.Symbol)))
            candidates.TryAdd(context.Symbol, 0);
    }

    /// <summary>記録した宣言から可変状態を保持するものの診断</summary>
    /// <param name="context">compilation 終了時の解析文脈</param>
    /// <param name="candidates">検査対象の宣言候補</param>
    /// <param name="frozenJsonOptionsPublishers">凍結済み設定を公開する宣言集合</param>
    private static void ReportPureCoreDurableStorageDiagnostics(
        CompilationAnalysisContext context,
        ConcurrentDictionary<ISymbol, byte> candidates,
        ConcurrentDictionary<ISymbol, byte> frozenJsonOptionsPublishers
    )
    {
        foreach (var candidate in candidates.Keys)
        {
            switch (candidate)
            {
                case IFieldSymbol field
                    when IsMutableDurableField(field, frozenJsonOptionsPublishers):
                    ReportPureCoreDurableStorage(context, field, field.Name);
                    break;
                case IPropertySymbol property
                    when IsMutableDurableProperty(
                        property,
                        frozenJsonOptionsPublishers,
                        context.CancellationToken
                    ):
                    ReportPureCoreDurableStorage(context, property, property.Name);
                    break;
                case IEventSymbol @event when IsMutableDurableEvent(@event):
                    ReportPureCoreDurableStorage(context, @event, @event.Name);
                    break;
            }
        }
    }

    /// <summary>可変状態を保持する宣言位置への診断の追加</summary>
    /// <param name="context">診断を追加する解析文脈</param>
    /// <param name="symbol">違反した storage symbol</param>
    /// <param name="name">診断に表示する宣言名</param>
    private static void ReportPureCoreDurableStorage(
        CompilationAnalysisContext context,
        ISymbol symbol,
        string name
    )
    {
        var location = symbol.Locations.FirstOrDefault(candidate => candidate.IsInSource);
        if (location is null)
            return;

        context.ReportDiagnostic(Diagnostic.Create(Rule, location, name));
    }

    /// <summary>書込みを受ける primary constructor parameter の記録</summary>
    /// <param name="context">parameter reference operation の解析文脈</param>
    /// <param name="captures">可変捕捉の格納先</param>
    /// <param name="classifier">compilation 固有の契約 classifier</param>
    private static void RecordMutablePrimaryConstructorCapture(
        OperationAnalysisContext context,
        ConcurrentDictionary<IParameterSymbol, byte> captures,
        InterfaceContractClassifier classifier
    )
    {
        var reference = (IParameterReferenceOperation)context.Operation;
        if (
            !IsMutablePrimaryConstructorCapture(
                reference,
                context.ContainingSymbol,
                classifier,
                context.CancellationToken
            )
        )
        {
            return;
        }

        captures.TryAdd(reference.Parameter, 0);
    }

    /// <summary>primary constructor parameter の可変捕捉診断</summary>
    /// <param name="context">compilation 終了時の解析文脈</param>
    /// <param name="captures">診断対象の parameter 集合</param>
    private static void ReportMutablePrimaryConstructorCaptures(
        CompilationAnalysisContext context,
        ConcurrentDictionary<IParameterSymbol, byte> captures
    )
    {
        foreach (var parameter in captures.Keys)
        {
            var location = parameter.Locations.FirstOrDefault(candidate => candidate.IsInSource);
            if (location is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, parameter.Name));
            }
        }
    }
}
