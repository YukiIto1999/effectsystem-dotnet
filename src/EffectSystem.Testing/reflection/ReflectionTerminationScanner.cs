using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using EffectSystem.Testing.Scanning;

namespace EffectSystem.Testing.Reflection;

/// <summary>reflection 終端規則の source scanner</summary>
internal static class ReflectionTerminationScanner
{
    /// <summary>reflection 終端規則違反の列挙</summary>
    /// <param name="source">純粋核 source の semantic compilation</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>source 位置を保持する reflection 違反</returns>
    internal static IReadOnlyList<PureCoreSourceViolation> Scan(
        PureCoreSourceCompilation source,
        PureCoreSourceScan scan)
    {
        var symbols = ReflectionTerminationSymbols.Resolve(source.Compilation);
        var violations = new List<PureCoreSourceViolation>();

        foreach (var tree in source.Trees)
        {
            var model = source.Compilation.GetSemanticModel(tree);
            var root = tree.GetRoot();

            foreach (var (expression, primitive) in
                     DynamicBindingTerminationRule.Operations(root, model))
            {
                if (PureCoreSyntaxPolicy.Includes(model, expression, scan))
                {
                    violations.Add(PureCoreSourceViolation.At(
                        scan,
                        tree,
                        expression,
                        primitive));
                }
            }

            foreach (var reference in PureCoreExpressionReferences.Enumerate(root, model))
            {
                if (!PureCoreSyntaxPolicy.Includes(model, reference, scan) ||
                    model.GetSymbolInfo(reference).Symbol is not IMethodSymbol method)
                {
                    continue;
                }

                var target = method.ReducedFrom ?? method;
                var receiverType = ReflectionTerminationRule.ReceiverDeclaredType(
                    reference,
                    model,
                    target);
                if (!ReflectionTerminationRule.IsInvocationApi(target, receiverType, symbols))
                    continue;

                var primitive = $"{target.ContainingType.ToDisplayString()}.{target.Name}";
                violations.Add(PureCoreSourceViolation.At(
                    scan,
                    tree,
                    reference,
                    primitive));
            }
        }

        return violations;
    }
}
