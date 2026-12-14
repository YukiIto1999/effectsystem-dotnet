using Microsoft.CodeAnalysis;

namespace EffectSystem.Testing.Unsafe;

/// <summary>unsafe 終端規則の必須 BCL symbol</summary>
internal sealed record UnsafeTerminationSymbols
{
    /// <summary>unsafe 終端規則の必須 BCL symbol の構築</summary>
    /// <param name="unsafeType">Unsafe symbol</param>
    /// <param name="runtimeHelpers">RuntimeHelpers symbol</param>
    /// <param name="assemblyLoadContext">AssemblyLoadContext symbol</param>
    /// <param name="ilGenerator">ILGenerator symbol</param>
    /// <param name="opCodes">OpCodes symbol</param>
    /// <param name="libraryImportAttribute">LibraryImportAttribute symbol</param>
    /// <param name="typedReference">TypedReference symbol</param>
    /// <param name="argIterator">ArgIterator symbol</param>
    /// <param name="runtimeArgumentHandle">RuntimeArgumentHandle symbol</param>
    private UnsafeTerminationSymbols(
        INamedTypeSymbol unsafeType,
        INamedTypeSymbol runtimeHelpers,
        INamedTypeSymbol assemblyLoadContext,
        INamedTypeSymbol ilGenerator,
        INamedTypeSymbol opCodes,
        INamedTypeSymbol libraryImportAttribute,
        INamedTypeSymbol typedReference,
        INamedTypeSymbol argIterator,
        INamedTypeSymbol runtimeArgumentHandle
    )
    {
        Unsafe = unsafeType;
        RuntimeHelpers = runtimeHelpers;
        AssemblyLoadContext = assemblyLoadContext;
        ILGenerator = ilGenerator;
        OpCodes = opCodes;
        LibraryImportAttribute = libraryImportAttribute;
        TypedReference = typedReference;
        ArgIterator = argIterator;
        RuntimeArgumentHandle = runtimeArgumentHandle;
    }

    /// <summary>型安全性を迂回するメモリ操作の判定に使う型シンボル</summary>
    internal INamedTypeSymbol Unsafe { get; }

    /// <summary>型安全性を迂回するランタイム補助処理の判定に使う型シンボル</summary>
    internal INamedTypeSymbol RuntimeHelpers { get; }

    /// <summary>ネイティブライブラリ読み込みの判定に使う型シンボル</summary>
    internal INamedTypeSymbol AssemblyLoadContext { get; }

    /// <summary>間接呼び出し命令の生成判定に使う型シンボル</summary>
    internal INamedTypeSymbol ILGenerator { get; }

    /// <summary>間接呼び出しオペコード参照の判定に使う型シンボル</summary>
    internal INamedTypeSymbol OpCodes { get; }

    /// <summary>ソース生成 PInvoke 宣言の判定に使う属性型シンボル</summary>
    internal INamedTypeSymbol LibraryImportAttribute { get; }

    /// <summary>型付き参照プリミティブの判定に使う型シンボル</summary>
    internal INamedTypeSymbol TypedReference { get; }

    /// <summary>可変引数走査プリミティブの判定に使う型シンボル</summary>
    internal INamedTypeSymbol ArgIterator { get; }

    /// <summary>可変引数ハンドルプリミティブの判定に使う型シンボル</summary>
    internal INamedTypeSymbol RuntimeArgumentHandle { get; }

    /// <summary>compilation からの必須 symbol 解決</summary>
    /// <param name="compilation">BCL symbol を解決する compilation</param>
    /// <returns>解決済み unsafe termination symbols</returns>
    internal static UnsafeTerminationSymbols Resolve(Compilation compilation) =>
        new(
            Required(compilation, "System.Runtime.CompilerServices.Unsafe"),
            Required(compilation, "System.Runtime.CompilerServices.RuntimeHelpers"),
            Required(compilation, "System.Runtime.Loader.AssemblyLoadContext"),
            Required(compilation, "System.Reflection.Emit.ILGenerator"),
            Required(compilation, "System.Reflection.Emit.OpCodes"),
            Required(compilation, "System.Runtime.InteropServices.LibraryImportAttribute"),
            Required(compilation, "System.TypedReference"),
            Required(compilation, "System.ArgIterator"),
            Required(compilation, "System.RuntimeArgumentHandle")
        );

    /// <summary>metadata name に対応する必須 BCL type の解決</summary>
    /// <param name="compilation">type を解決する compilation</param>
    /// <param name="metadataName">解決対象の metadata name</param>
    /// <returns>解決した named type</returns>
    private static INamedTypeSymbol Required(Compilation compilation, string metadataName) =>
        compilation.GetTypeByMetadataName(metadataName)
        ?? throw new InvalidOperationException($"BCL type {metadataName} を解決できない");
}
