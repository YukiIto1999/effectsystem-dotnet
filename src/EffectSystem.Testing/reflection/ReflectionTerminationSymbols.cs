using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Reflection;

/// <summary>reflection receiver 規則の必須 BCL symbol</summary>
internal sealed record ReflectionTerminationSymbols
{
    /// <summary>reflection receiver 規則の必須 BCL symbol の構築</summary>
    /// <param name="methodBase">MethodBase symbol</param>
    /// <param name="methodInvoker">MethodInvoker symbol</param>
    /// <param name="constructorInvoker">ConstructorInvoker symbol</param>
    /// <param name="propertyInfo">PropertyInfo symbol</param>
    /// <param name="fieldInfo">FieldInfo symbol</param>
    /// <param name="eventInfo">EventInfo symbol</param>
    /// <param name="activator">Activator symbol</param>
    /// <param name="typeDescriptor">TypeDescriptor symbol</param>
    /// <param name="type">Type symbol</param>
    /// <param name="delegateType">Delegate symbol</param>
    /// <param name="reflect">IReflect symbol</param>
    private ReflectionTerminationSymbols(
        INamedTypeSymbol methodBase,
        INamedTypeSymbol methodInvoker,
        INamedTypeSymbol constructorInvoker,
        INamedTypeSymbol propertyInfo,
        INamedTypeSymbol fieldInfo,
        INamedTypeSymbol eventInfo,
        INamedTypeSymbol activator,
        INamedTypeSymbol typeDescriptor,
        INamedTypeSymbol type,
        INamedTypeSymbol delegateType,
        INamedTypeSymbol reflect
    )
    {
        MethodBase = methodBase;
        MethodInvoker = methodInvoker;
        ConstructorInvoker = constructorInvoker;
        PropertyInfo = propertyInfo;
        FieldInfo = fieldInfo;
        EventInfo = eventInfo;
        Activator = activator;
        TypeDescriptor = typeDescriptor;
        Type = type;
        Delegate = delegateType;
        IReflect = reflect;
    }

    /// <summary>反射によるメンバー実行判定に使う基底型シンボル</summary>
    internal INamedTypeSymbol MethodBase { get; }

    /// <summary>高速メソッド実行の判定に使う型シンボル</summary>
    internal INamedTypeSymbol MethodInvoker { get; }

    /// <summary>高速コンストラクター実行の判定に使う型シンボル</summary>
    internal INamedTypeSymbol ConstructorInvoker { get; }

    /// <summary>プロパティ値への反射アクセス判定に使う型シンボル</summary>
    internal INamedTypeSymbol PropertyInfo { get; }

    /// <summary>フィールド値への反射アクセス判定に使う型シンボル</summary>
    internal INamedTypeSymbol FieldInfo { get; }

    /// <summary>イベントハンドラーへの反射操作判定に使う型シンボル</summary>
    internal INamedTypeSymbol EventInfo { get; }

    /// <summary>実行時型からのインスタンス生成判定に使う型シンボル</summary>
    internal INamedTypeSymbol Activator { get; }

    /// <summary>型記述子経由のインスタンス生成判定に使う型シンボル</summary>
    internal INamedTypeSymbol TypeDescriptor { get; }

    /// <summary>型メタデータ経由のメンバー実行判定に使う型シンボル</summary>
    internal INamedTypeSymbol Type { get; }

    /// <summary>動的デリゲート実行の判定に使う型シンボル</summary>
    internal INamedTypeSymbol Delegate { get; }

    /// <summary>独自リフレクション実装経由のメンバー実行判定に使う型シンボル</summary>
    internal INamedTypeSymbol IReflect { get; }

    /// <summary>compilation からの必須 symbol 解決</summary>
    /// <param name="compilation">BCL symbol を解決する compilation</param>
    /// <returns>解決済み reflection receiver symbols</returns>
    internal static ReflectionTerminationSymbols Resolve(Compilation compilation) =>
        new(
            Required(compilation, "System.Reflection.MethodBase"),
            Required(compilation, "System.Reflection.MethodInvoker"),
            Required(compilation, "System.Reflection.ConstructorInvoker"),
            Required(compilation, "System.Reflection.PropertyInfo"),
            Required(compilation, "System.Reflection.FieldInfo"),
            Required(compilation, "System.Reflection.EventInfo"),
            Required(compilation, "System.Activator"),
            Required(compilation, "System.ComponentModel.TypeDescriptor"),
            Required(compilation, "System.Type"),
            Required(compilation, "System.Delegate"),
            Required(compilation, "System.Reflection.IReflect")
        );

    /// <summary>metadata name に対応する必須 BCL type の解決</summary>
    /// <param name="compilation">type を解決する compilation</param>
    /// <param name="metadataName">解決対象の metadata name</param>
    /// <returns>解決した named type</returns>
    private static INamedTypeSymbol Required(Compilation compilation, string metadataName) =>
        compilation.GetTypeByMetadataName(metadataName)
        ?? throw new InvalidOperationException($"BCL type {metadataName} を解決できない");
}
