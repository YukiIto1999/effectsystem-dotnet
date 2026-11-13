using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>暗黙の interface 呼出しの実行時型による Run 非到達の判定</summary>
internal sealed partial class RunReachability
{
    /// <summary>compiler が選んだ interface の member の呼出し先が受信側の型で確定し Run へ到達しないことの判定</summary>
    /// <param name="receiver">呼び出される値の静的な型</param>
    /// <param name="exact">値の実行時の型が <paramref name="receiver"/> に確定している真偽</param>
    /// <param name="interfaceMember">compiler が呼ぶ interface の member</param>
    /// <param name="visited">探索済みの単位の symbol</param>
    /// <returns>実行時の呼出し先を確定して Run への非到達を証明できた場合に true</returns>
    /// <remarks>
    /// 非 sealed な参照型の派生先による interface の再実装の可能性
    /// framework の継承先で override された hook への到達の可能性
    /// </remarks>
    private bool IsInterfaceCallRunFree(
        ITypeSymbol receiver,
        bool exact,
        IMethodSymbol interfaceMember,
        HashSet<ISymbol> visited
    ) =>
        receiver is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } named
        && (exact || named.IsSealed || named.IsValueType)
        && named.FindImplementationForInterfaceMember(interfaceMember)
            is IMethodSymbol implementation
        && !InheritsFrameworkImplementation(named, implementation)
        && IsMethodRunFree(implementation, visited);

    /// <summary>利用側の型が framework の基底型から実装を継承する判定</summary>
    /// <param name="receiver">受信側の型</param>
    /// <param name="implementation">interface の member の実装</param>
    /// <returns>利用側の型が framework の実装を継承している場合に true</returns>
    private static bool InheritsFrameworkImplementation(
        INamedTypeSymbol receiver,
        IMethodSymbol implementation
    ) =>
        FrameworkAssemblies.IsFramework(implementation.ContainingAssembly)
        && !FrameworkAssemblies.IsFramework(receiver.ContainingAssembly);

    /// <summary>using の資源ごとの実行時型の確定</summary>
    /// <param name="resources">資源を宣言した operation か資源の式</param>
    /// <returns>宣言した変数か式ごとの型と確定の真偽</returns>
    private static IEnumerable<(ITypeSymbol? Type, bool Exact)> ResourceReceivers(
        IOperation resources
    ) =>
        resources is IVariableDeclarationGroupOperation declarationGroup
            ? declarationGroup
                .Declarations.SelectMany(declaration => declaration.Declarators)
                .Select(declarator =>
                    ReceiverOf(declarator.Symbol.Type, declarator.Initializer?.Value)
                )
            : new[] { ReceiverOf(resources.Type, resources) };

    /// <summary>資源の値の実行時の型が確定する場合の受信側の型</summary>
    /// <param name="declared">宣言した変数か式の静的な型</param>
    /// <param name="origin">初期化子が無ければ <c>null</c> となる資源への代入式</param>
    /// <returns>確定した実行時型か未確定の静的型を持つ判定結果</returns>
    private static (ITypeSymbol? Type, bool Exact) ReceiverOf(
        ITypeSymbol? declared,
        IOperation? origin
    ) => origin is null ? (declared, false) : ReceiverOfValue(declared, UnconvertedValue(origin));

    /// <summary>変換を除いた資源の値から決まる受信側の型</summary>
    /// <param name="declared">宣言した変数か式の静的な型</param>
    /// <param name="value">変換と括弧を除いた資源の値</param>
    /// <returns>確定した実行時型か未確定の静的型を持つ判定結果</returns>
    private static (ITypeSymbol? Type, bool Exact) ReceiverOfValue(
        ITypeSymbol? declared,
        IOperation value
    ) =>
        value switch
        {
            IObjectCreationOperation { Type: { } created } => (created, true),
            IInvocationOperation { Type: { } produced } invocation
                when RunFreeFrameworkCatalog.IsFrameworkResourceFactory(invocation.TargetMethod) =>
                (produced, true),
            _ => (declared, false),
        };

    /// <summary>実行時の型を変えない変換と括弧を除いた式</summary>
    /// <param name="operation">資源へ入る式</param>
    /// <returns>利用側の変換演算子を経ない変換と括弧を外した式</returns>
    private static IOperation UnconvertedValue(IOperation operation)
    {
        var current = operation;
        while (true)
        {
            switch (current)
            {
                case IParenthesizedOperation parenthesized:
                    current = parenthesized.Operand;
                    break;
                case IConversionOperation { OperatorMethod: null } conversion:
                    current = conversion.Operand;
                    break;
                default:
                    return current;
            }
        }
    }
}
