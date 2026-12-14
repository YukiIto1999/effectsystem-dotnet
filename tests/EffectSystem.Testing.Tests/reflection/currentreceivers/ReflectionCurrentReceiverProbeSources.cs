using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static EffectSystem.Testing.Tests.Reflection.CurrentReceivers.ReceiverProbeSymbolText;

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
            Family(compilation, "System.Reflection.MethodBase", "methodBase", "Invoke"),
            Family(compilation, "System.Reflection.MethodInvoker", "methodInvoker", "Invoke"),
            Family(
                compilation,
                "System.Reflection.ConstructorInvoker",
                "constructorInvoker",
                "Invoke"
            ),
            Family(compilation, "System.Reflection.IReflect", "reflect", "Invoke"),
            Family(
                compilation,
                "System.Reflection.PropertyInfo",
                "property",
                "GetValue",
                "SetValue"
            ),
            Family(compilation, "System.Reflection.FieldInfo", "field", "GetValue", "SetValue"),
            Family(
                compilation,
                "System.Reflection.EventInfo",
                "eventInfo",
                "AddEventHandler",
                "RemoveEventHandler"
            ),
            Family(compilation, "System.Activator", "activator", "CreateInstance"),
            Family(
                compilation,
                "System.ComponentModel.TypeDescriptor",
                "typeDescriptor",
                "CreateInstance"
            ),
            Family(compilation, "System.Type", "type", "InvokeMember"),
            Family(compilation, "System.Delegate", "callback", "DynamicInvoke"),
        ];

    /// <summary>名前の接頭辞で method を選ぶ receiver family</summary>
    /// <param name="compilation">receiver を解決する compilation</param>
    /// <param name="metadataName">receiver の metadata name</param>
    /// <param name="variable">生成 source の receiver 変数名</param>
    /// <param name="prefixes">family に含める method 名の接頭辞</param>
    /// <returns>receiver、変数名、method 名の判定</returns>
    private static (INamedTypeSymbol Receiver, string Variable, Func<string, bool> IsFamily) Family(
        CSharpCompilation compilation,
        string metadataName,
        string variable,
        params string[] prefixes
    ) =>
        (
            Required(compilation, metadataName),
            variable,
            name => prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
        );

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
