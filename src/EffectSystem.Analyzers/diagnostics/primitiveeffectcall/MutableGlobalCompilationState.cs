using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using static EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>可変グローバル解析のコンパイル単位状態</summary>
internal sealed class MutableGlobalCompilationState
{
    /// <summary>可変性免除の型一致に使う JsonSerializerOptions symbol</summary>
    private readonly INamedTypeSymbol? _jsonSerializerOptionsType;

    /// <summary>凍結済み設定を生成する正規メソッド集合</summary>
    private readonly ImmutableArray<IMethodSymbol> _frozenJsonOptionsMethods;

    /// <summary>参照位置を収集した static 可変 member 集合</summary>
    private readonly ConcurrentDictionary<ISymbol, MutableGlobalUsage> _mutableGlobals = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>凍結済み設定だけを公開する member 集合</summary>
    private readonly ConcurrentDictionary<ISymbol, byte> _frozenJsonOptionsPublishers = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>compilation から可変性判定に必要な symbol を解決する初期化</summary>
    /// <param name="compilation">解析対象の compilation</param>
    internal MutableGlobalCompilationState(Compilation compilation)
    {
        _jsonSerializerOptionsType = compilation.GetTypeByMetadataName(
            "System.Text.Json.JsonSerializerOptions"
        );
        _frozenJsonOptionsMethods =
            compilation
                .GetTypeByMetadataName(FrozenJsonOptionsMetadataName)
                ?.GetMembers("Frozen")
                .OfType<IMethodSymbol>()
                .ToImmutableArray()
            ?? [];
    }

    /// <summary>static member 使用状況の記録</summary>
    /// <param name="member">参照された member</param>
    /// <param name="location">参照位置</param>
    /// <param name="isMutation">変更を伴う参照なら true</param>
    internal void Record(ISymbol member, Location location, bool isMutation)
    {
        var usage = _mutableGlobals.GetOrAdd(
            member,
            static symbol => new MutableGlobalUsage(symbol)
        );
        usage.Record(location, isMutation);
    }

    /// <summary>凍結済み JsonSerializerOptions を公開する宣言の記録</summary>
    /// <param name="context">initializer operation の解析文脈</param>
    internal void RecordFrozenJsonOptionsPublisher(OperationAnalysisContext context) =>
        EffectSystem.Analyzers.Facts.StorageMutability.StorageMutabilityFacts.RecordFrozenJsonOptionsPublisher(
            context.Operation,
            _jsonSerializerOptionsType,
            _frozenJsonOptionsMethods,
            _frozenJsonOptionsPublishers
        );

    /// <summary>変更可能な static member の全参照位置に対する診断</summary>
    /// <param name="context">compilation 終了時の解析文脈</param>
    /// <param name="rule">副作用の直接実行に対する診断規則</param>
    internal void ReportDiagnostics(CompilationAnalysisContext context, DiagnosticDescriptor rule)
    {
        foreach (var usage in _mutableGlobals.Values)
        {
            if (!usage.IsMutable || _frozenJsonOptionsPublishers.ContainsKey(usage.Member))
                continue;

            var description =
                usage.Member.ContainingType.ToDisplayString() + "." + usage.Member.Name;
            foreach (var location in usage.Locations)
            {
                context.ReportDiagnostic(Diagnostic.Create(rule, location, description));
            }
        }
    }

    /// <summary>可変グローバルメンバの参照位置と変更有無の記録</summary>
    /// <param name="member">記録対象のグローバルメンバ</param>
    private sealed class MutableGlobalUsage(ISymbol member)
    {
        /// <summary>変更を伴う参照が見つかったことを示す共有フラグ</summary>
        private int _isMutable;

        /// <summary>参照された static member</summary>
        internal ISymbol Member { get; } = member;

        /// <summary>診断対象となる参照位置の集合</summary>
        internal ConcurrentQueue<Location> Locations { get; } = new();

        /// <summary>member が変更可能と判明したかの判定</summary>
        internal bool IsMutable => Volatile.Read(ref _isMutable) != 0;

        /// <summary>可変 global 使用状況の更新</summary>
        /// <param name="location">記録する参照位置</param>
        /// <param name="isMutation">変更を伴う参照なら true</param>
        internal void Record(Location location, bool isMutation)
        {
            Locations.Enqueue(location);
            if (isMutation)
                Interlocked.Exchange(ref _isMutable, 1);
        }
    }
}
