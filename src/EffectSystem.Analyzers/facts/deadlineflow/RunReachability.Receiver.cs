using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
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
        InterfaceImplementation(receiver, exact, interfaceMember) is { } implementation
        && IsMethodRunFree(implementation, visited);

    /// <summary>compiler が選んだ interface の member を受信側の型が実行時に実装する method</summary>
    /// <param name="receiver">呼び出される値の静的な型</param>
    /// <param name="exact">値の実行時の型が <paramref name="receiver"/> に確定している真偽</param>
    /// <param name="interfaceMember">compiler が呼ぶ interface の member</param>
    /// <returns>受信側の型が確定せず利用側の型が framework の実装を継承する場合は <c>null</c> となる実装</returns>
    private static IMethodSymbol? InterfaceImplementation(
        ITypeSymbol receiver,
        bool exact,
        IMethodSymbol interfaceMember
    ) =>
        DeterminedType(receiver, exact) is { } named
        && named.FindImplementationForInterfaceMember(interfaceMember)
            is IMethodSymbol implementation
        && !InheritsFrameworkImplementation(named, implementation)
            ? implementation
            : null;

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

    /// <summary>using の資源ごとの静的な型と実行時型と解放 pattern の束縛位置の確定</summary>
    /// <param name="resources">資源を宣言した operation か資源の式</param>
    /// <returns>宣言した変数か式ごとの資源の記録</returns>
    private static IEnumerable<ResourceReceiver> ResourceReceivers(IOperation resources) =>
        resources is IVariableDeclarationGroupOperation declarationGroup
            ? declarationGroup
                .Declarations.SelectMany(declaration => declaration.Declarators)
                .Select(declarator => DeclaredReceiver(declarator))
            : new[] { ExpressionReceiver(resources) };

    /// <summary>宣言した変数の資源の記録</summary>
    /// <param name="declarator">資源を宣言した変数</param>
    /// <returns>変数の型を静的な型とし変数の名前で解放 pattern を束縛する資源の記録</returns>
    private static ResourceReceiver DeclaredReceiver(IVariableDeclaratorOperation declarator)
    {
        var declared = declarator.Symbol.Type;
        var (dispatch, exact) = ReceiverOf(declared, declarator.Initializer?.Value);
        return new ResourceReceiver(
            declared,
            dispatch,
            exact,
            SyntaxFactory.IdentifierName(declarator.Symbol.Name),
            declarator.SemanticModel,
            declarator.Syntax.SpanStart
        );
    }

    /// <summary>式で与えた資源の記録</summary>
    /// <param name="resource">資源の式</param>
    /// <returns>式の型を静的な型とし式の source で解放 pattern を束縛する資源の記録</returns>
    private static ResourceReceiver ExpressionReceiver(IOperation resource)
    {
        var (dispatch, exact) = ReceiverOf(resource.Type, resource);
        return new ResourceReceiver(
            resource.Type,
            dispatch,
            exact,
            resource.Syntax as ExpressionSyntax,
            resource.SemanticModel,
            resource.Syntax.SpanStart
        );
    }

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
