using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace EffectSystem.Testing.Tests.Reflection.CurrentReceivers;

/// <summary>現行受信型終端規則の検査用ソース</summary>
internal static class ReflectionTerminationProbeSources
{
    /// <summary>現行 BCL receiver family の全 public overload を束縛する source 生成</summary>
    /// <returns>生成 source と API 別の期待違反件数</returns>
    internal static (
        string Source,
        IReadOnlyDictionary<string, int> ExpectedCounts
    ) CurrentReceiverFamilyMethodGroups()
    {
        var compilation = CSharpCompilation.Create(
            "ReflectionTerminationSurface",
            references: References(),
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
        var sourceState = new ProbeSourceState();

        foreach (var family in ReceiverFamilies(compilation))
            AppendFamily(family, compilation, sourceState);

        return (BuildSource(sourceState), sourceState.ExpectedCounts);
    }

    private static (
        INamedTypeSymbol Receiver,
        string Variable,
        Func<string, bool> IsFamily
    )[] ReceiverFamilies(CSharpCompilation compilation) =>
        [
            (
                Required(compilation, "System.Reflection.MethodBase"),
                "methodBase",
                name => name.StartsWith("Invoke", StringComparison.Ordinal)
            ),
            (
                Required(compilation, "System.Reflection.MethodInvoker"),
                "methodInvoker",
                name => name.StartsWith("Invoke", StringComparison.Ordinal)
            ),
            (
                Required(compilation, "System.Reflection.ConstructorInvoker"),
                "constructorInvoker",
                name => name.StartsWith("Invoke", StringComparison.Ordinal)
            ),
            (
                Required(compilation, "System.Reflection.IReflect"),
                "reflect",
                name => name.StartsWith("Invoke", StringComparison.Ordinal)
            ),
            (
                Required(compilation, "System.Reflection.PropertyInfo"),
                "property",
                name =>
                    name.StartsWith("GetValue", StringComparison.Ordinal)
                    || name.StartsWith("SetValue", StringComparison.Ordinal)
            ),
            (
                Required(compilation, "System.Reflection.FieldInfo"),
                "field",
                name =>
                    name.StartsWith("GetValue", StringComparison.Ordinal)
                    || name.StartsWith("SetValue", StringComparison.Ordinal)
            ),
            (
                Required(compilation, "System.Reflection.EventInfo"),
                "eventInfo",
                name =>
                    name.StartsWith("AddEventHandler", StringComparison.Ordinal)
                    || name.StartsWith("RemoveEventHandler", StringComparison.Ordinal)
            ),
            (
                Required(compilation, "System.Activator"),
                "activator",
                name => name.StartsWith("CreateInstance", StringComparison.Ordinal)
            ),
            (
                Required(compilation, "System.ComponentModel.TypeDescriptor"),
                "typeDescriptor",
                name => name.StartsWith("CreateInstance", StringComparison.Ordinal)
            ),
            (
                Required(compilation, "System.Type"),
                "type",
                name => name.StartsWith("InvokeMember", StringComparison.Ordinal)
            ),
            (
                Required(compilation, "System.Delegate"),
                "callback",
                name => name.StartsWith("DynamicInvoke", StringComparison.Ordinal)
            ),
        ];

    private static void AppendFamily(
        (INamedTypeSymbol Receiver, string Variable, Func<string, bool> IsFamily) family,
        CSharpCompilation compilation,
        ProbeSourceState sourceState
    )
    {
        var (receiver, variable, isFamily) = family;
        var api =
            $"{receiver.ToDisplayString()}.{receiver.Name switch
        {
            "PropertyInfo" => "GetValue",
            "FieldInfo" => "GetValue",
            "EventInfo" => "AddEventHandler",
            "Activator" or "TypeDescriptor" => "CreateInstance",
            "Type" or "IReflect" => "InvokeMember",
            "Delegate" => "DynamicInvoke",
            _ => "Invoke",
        }}";
        sourceState.ExpectedCounts.TryAdd(api, 0);
        var methods = receiver
            .GetMembers()
            .OfType<IMethodSymbol>()
            .Where(method => method.DeclaredAccessibility == Accessibility.Public)
            .Where(method => isFamily(method.Name))
            .ToArray();
        if (methods.Any(method => !method.IsStatic))
            sourceState.Parameters.Add($"{TypeName(receiver)} {variable}");

        foreach (var definition in methods)
            AppendMethodBinding(definition, receiver, variable, compilation, sourceState);
    }

    private static void AppendMethodBinding(
        IMethodSymbol definition,
        INamedTypeSymbol receiver,
        string variable,
        CSharpCompilation compilation,
        ProbeSourceState sourceState
    )
    {
        var method = ConstructedMethod(definition, compilation);
        var delegateName = $"SurfaceDelegate{sourceState.DelegateIndex++}";
        sourceState
            .Declarations.Append("    private unsafe delegate ")
            .Append(ReturnType(method))
            .Append(' ')
            .Append(delegateName)
            .Append('(')
            .Append(string.Join(", ", method.Parameters.Select(Parameter)))
            .AppendLine(");");
        var receiverExpression = method.IsStatic ? TypeName(receiver) : variable;
        var typeArguments = method.IsGenericMethod
            ? $"<{string.Join(", ", method.TypeArguments.Select(TypeName))}>"
            : string.Empty;
        sourceState
            .Bindings.Append("            _ = new ")
            .Append(delegateName)
            .Append('(')
            .Append(receiverExpression)
            .Append('.')
            .Append(method.Name)
            .Append(typeArguments)
            .AppendLine(");");

        var methodApi = $"{definition.ContainingType.ToDisplayString()}.{definition.Name}";
        sourceState.ExpectedCounts[methodApi] =
            sourceState.ExpectedCounts.GetValueOrDefault(methodApi) + 1;
    }

    private static string BuildSource(ProbeSourceState sourceState) =>
        new StringBuilder()
            .AppendLine("#pragma warning disable CS0618, SYSLIB0050")
            .AppendLine("namespace Probe.Application;")
            .AppendLine()
            .AppendLine("internal static unsafe class CurrentReceiverFamilyProbe")
            .AppendLine("{")
            .Append(sourceState.Declarations)
            .AppendLine()
            .AppendLine("    internal static void Bind(")
            .Append("        ")
            .Append(string.Join(",\n        ", sourceState.Parameters))
            .AppendLine(")")
            .AppendLine("    {")
            .Append(sourceState.Bindings)
            .AppendLine("    }")
            .AppendLine("}")
            .ToString();

    /// <summary>generic method を具体化した overload symbol</summary>
    /// <param name="method">具体化する method symbol</param>
    /// <param name="compilation">型引数を解決する compilation</param>
    /// <returns>非 generic method または Int32 で具体化した method</returns>
    private static IMethodSymbol ConstructedMethod(
        IMethodSymbol method,
        CSharpCompilation compilation
    ) =>
        method.IsGenericMethod
            ? method.Construct(
                Enumerable
                    .Repeat(
                        compilation.GetSpecialType(SpecialType.System_Int32),
                        method.TypeParameters.Length
                    )
                    .ToArray()
            )
            : method;

    /// <summary>delegate parameter の C# 表現</summary>
    /// <param name="parameter">変換する parameter symbol</param>
    /// <returns>ref kind を含む parameter 宣言</returns>
    private static string Parameter(IParameterSymbol parameter)
    {
        var modifier = parameter.RefKind switch
        {
            RefKind.Ref => "ref ",
            RefKind.Out => "out ",
            RefKind.In or RefKind.RefReadOnlyParameter => "in ",
            _ => string.Empty,
        };
        return $"{modifier}{TypeName(parameter.Type)} parameter{parameter.Ordinal}";
    }

    /// <summary>delegate return type の C# 表現</summary>
    /// <param name="method">変換する method symbol</param>
    /// <returns>ref kind を含む return type</returns>
    private static string ReturnType(IMethodSymbol method)
    {
        string modifier;
        if (method.ReturnsByRefReadonly)
            modifier = "ref readonly ";
        else if (method.ReturnsByRef)
            modifier = "ref ";
        else
            modifier = string.Empty;

        return modifier + TypeName(method.ReturnType);
    }

    /// <summary>symbol type の完全修飾 C# 表現</summary>
    /// <param name="type">変換する type symbol</param>
    /// <returns>global alias から始まる type 名</returns>
    private static string TypeName(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    /// <summary>metadata name に対応する必須 BCL type の解決</summary>
    /// <param name="compilation">type を解決する compilation</param>
    /// <param name="metadataName">解決対象の metadata name</param>
    /// <returns>解決した named type</returns>
    private static INamedTypeSymbol Required(Compilation compilation, string metadataName) =>
        compilation.GetTypeByMetadataName(metadataName)
        ?? throw new InvalidOperationException($"BCL type {metadataName} を解決できない");

    /// <summary>現行 platform assembly の metadata reference 列挙</summary>
    /// <returns>重複を除いた metadata reference</returns>
    private static IEnumerable<MetadataReference> References() =>
        ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path));

    private sealed class ProbeSourceState
    {
        internal StringBuilder Declarations { get; } = new();

        internal StringBuilder Bindings { get; } = new();

        internal List<string> Parameters { get; } = [];

        internal Dictionary<string, int> ExpectedCounts { get; } = new(StringComparer.Ordinal);

        internal int DelegateIndex { get; set; }
    }
}
