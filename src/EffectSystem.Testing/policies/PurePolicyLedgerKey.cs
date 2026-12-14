using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Policies;

/// <summary>比較や値変換に関する宣言の、アセンブリ名を含むキーへの変換</summary>
internal static class PurePolicyLedgerKey
{
    private static readonly SymbolDisplayFormat ParameterTypeFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Included,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
            | SymbolDisplayMiscellaneousOptions.ExpandNullable
            | SymbolDisplayMiscellaneousOptions.ExpandValueTuple
    );

    /// <summary>reflection contract の key 生成</summary>
    internal static string Contract(Type type) =>
        $"{AssemblyName(type.Assembly)}::{type.FullName ?? type.Name}";

    /// <summary>source symbol の宣言 key 生成</summary>
    internal static string Declaration(ISymbol symbol)
    {
        var member = symbol is ILocalSymbol or IParameterSymbol ? symbol.ContainingSymbol : symbol;
        var container = member.ContainingType is { } containingType
            ? MetadataFullName(containingType)
            : NamespaceName(member.ContainingNamespace);
        var memberName = MemberName(member);
        var declarationName = SymbolEqualityComparer.Default.Equals(symbol, member)
            ? string.Empty
            : $"::{symbol.MetadataName}";
        return $"{symbol.ContainingAssembly.Identity.Name}::{symbol.Kind}::"
            + $"{container}::{memberName}{declarationName}";
    }

    private static string MemberName(ISymbol member) =>
        member switch
        {
            IMethodSymbol { MethodKind: MethodKind.Conversion } conversion =>
                $"{member.MetadataName}`{conversion.Arity}("
                    + $"{Parameters(conversion.Parameters)})->{TypeName(conversion.ReturnType)}",
            IMethodSymbol method =>
                $"{member.MetadataName}`{method.Arity}({Parameters(method.Parameters)})",
            IPropertySymbol { Parameters.Length: > 0 } property =>
                $"{member.MetadataName}({Parameters(property.Parameters)})",
            _ => member.MetadataName,
        };

    private static string Parameters(IEnumerable<IParameterSymbol> parameters) =>
        string.Join(",", parameters.Select(Parameter));

    private static string Parameter(IParameterSymbol parameter) =>
        $"{ReferenceKind(parameter.RefKind)}:" + TypeName(parameter.Type);

    private static string TypeName(ITypeSymbol type) => type.ToDisplayString(ParameterTypeFormat);

    private static string ReferenceKind(RefKind refKind) =>
        refKind switch
        {
            RefKind.None => "value",
            RefKind.Ref => "ref",
            RefKind.Out => "out",
            RefKind.In => "in",
            RefKind.RefReadOnly or RefKind.RefReadOnlyParameter => "ref-readonly",
            _ => throw new ArgumentOutOfRangeException(nameof(refKind), refKind, null),
        };

    private static string AssemblyName(System.Reflection.Assembly assembly) =>
        assembly.GetName().Name ?? throw new InvalidOperationException("assembly 名がない");

    private static string MetadataFullName(INamedTypeSymbol type)
    {
        var names = new Stack<string>();
        for (
            INamedTypeSymbol? current = type.OriginalDefinition;
            current is not null;
            current = current.ContainingType?.OriginalDefinition
        )
        {
            names.Push(current.MetadataName);
        }

        var namespaceName = NamespaceName(type.ContainingNamespace);
        var typeName = string.Join("+", names);
        return namespaceName.Length == 0 ? typeName : $"{namespaceName}.{typeName}";
    }

    private static string NamespaceName(INamespaceSymbol? symbol) =>
        symbol is null || symbol.IsGlobalNamespace ? string.Empty : symbol.ToDisplayString();
}
