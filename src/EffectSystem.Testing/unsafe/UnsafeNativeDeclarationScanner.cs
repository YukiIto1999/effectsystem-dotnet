using EffectSystem.Testing.Scanning;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EffectSystem.Testing.Unsafe;

/// <summary>純粋核の extern member 宣言 scanner</summary>
internal static class UnsafeNativeDeclarationScanner
{
    /// <summary>extern member 宣言違反の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <param name="tree">宣言を含む構文木</param>
    /// <param name="model">宣言 symbol を解決する semantic model</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>extern 宣言を anchor とする違反</returns>
    internal static IEnumerable<PureCoreSourceViolation> Scan(
        SyntaxNode root,
        SyntaxTree tree,
        SemanticModel model,
        PureCoreSourceScan scan
    )
    {
        foreach (var declaration in Declarations(root))
        {
            if (!PureCoreSyntaxPolicy.Includes(model, declaration, scan))
                continue;

            if (DeclaredMethods(model, declaration).Any(method => method.IsExtern))
            {
                yield return PureCoreSourceViolation.At(scan, tree, declaration, "extern");
            }
        }
    }

    /// <summary>native member となり得る宣言 node の列挙</summary>
    /// <param name="root">走査する構文木 root</param>
    /// <returns>method と property と event の宣言 node</returns>
    private static IEnumerable<SyntaxNode> Declarations(SyntaxNode root) =>
        root.DescendantNodes()
            .Where(node =>
                node
                    is BaseMethodDeclarationSyntax
                        or BasePropertyDeclarationSyntax
                        or LocalFunctionStatementSyntax
            )
            .Concat(
                root.DescendantNodes()
                    .OfType<EventFieldDeclarationSyntax>()
                    .SelectMany(declaration => declaration.Declaration.Variables)
            );

    /// <summary>宣言 node が所有する method symbol の列挙</summary>
    /// <param name="model">宣言 symbol を解決する semantic model</param>
    /// <param name="declaration">method 面を所有する宣言 node</param>
    /// <returns>method または accessor の symbol 列</returns>
    private static IEnumerable<IMethodSymbol> DeclaredMethods(
        SemanticModel model,
        SyntaxNode declaration
    ) =>
        model.GetDeclaredSymbol(declaration) switch
        {
            IMethodSymbol method => [method],
            IPropertySymbol property => OptionalMethods(property.GetMethod, property.SetMethod),
            IEventSymbol @event => OptionalMethods(
                @event.AddMethod,
                @event.RemoveMethod,
                @event.RaiseMethod
            ),
            _ => [],
        };

    /// <summary>null を除いた method symbol の列挙</summary>
    /// <param name="methods">候補となる method symbols</param>
    /// <returns>null を含まない method symbol 列</returns>
    private static IEnumerable<IMethodSymbol> OptionalMethods(params IMethodSymbol?[] methods) =>
        methods.OfType<IMethodSymbol>();
}
