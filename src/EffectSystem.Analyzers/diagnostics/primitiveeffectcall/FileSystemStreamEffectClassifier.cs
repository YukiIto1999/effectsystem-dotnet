using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall.FileSystemMemberNames;
using static EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall.StreamMemberNames;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>ファイルやストリームへ入出力するメソッドとプロパティの判定</summary>
/// <remarks>
/// Stream、TextReader、TextWriter、SafeHandle を返すメソッド(File.Open、FileInfo.OpenText など)は、戻り値の型で
/// <see cref="OsResourceAcquisitionClassifier"/> が判定するので、ここに挙げない。FileSystemInfo だけが宣言する
/// メソッド(CreateAsSymbolicLink、ResolveLinkTarget)は FileSystemInfo の集合で判定する
/// </remarks>
internal static class FileSystemStreamEffectClassifier
{
    /// <summary>メソッドがファイル入出力を行うかの判定</summary>
    /// <param name="method">呼び出されたメソッド</param>
    /// <param name="receiverType">呼出し receiver の静的型</param>
    /// <param name="type">定義型の完全名</param>
    /// <param name="name">メソッド名</param>
    /// <returns>ファイル入出力を行うなら true</returns>
    internal static bool IsMethod(
        IMethodSymbol method,
        ITypeSymbol? receiverType,
        string type,
        string name
    ) =>
        (type == "System.IO.File" && FileMethods.Contains(name))
        || (type == "System.IO.Directory" && DirectoryMethods.Contains(name))
        || (
            type == "System.IO.Path"
            && (
                name == "GetTempFileName"
                || name == "GetRandomFileName"
                || name == "GetTempPath"
                || (name == "GetFullPath" && method.Parameters.Length == 1)
            )
        )
        || (type == "System.IO.FileInfo" && FileInfoMethods.Contains(name))
        || (type == "System.IO.DirectoryInfo" && DirectoryInfoMethods.Contains(name))
        || (type == "System.IO.FileSystemInfo" && FileSystemInfoMethods.Contains(name))
        || (IsTypeOrBase(method.ContainingType, "System.IO.Stream") && StreamMethods.Contains(name))
        || (
            IsTypeOrBase(receiverType, "System.IO.StreamReader")
            && StreamReaderMethods.Contains(name)
        )
        || (
            IsTypeOrBase(receiverType, "System.IO.StreamWriter")
            && StreamWriterMethods.Contains(name)
        );

    /// <summary>プロパティがファイルシステム状態を読むかの判定</summary>
    /// <param name="property">参照されたプロパティ</param>
    /// <param name="type">receiver 型の完全名</param>
    /// <param name="name">プロパティ名</param>
    /// <returns>ファイルシステム状態を読むなら true</returns>
    internal static bool IsProperty(IPropertySymbol property, string type, string name)
    {
        var declaration = property;
        while (declaration.OverriddenProperty is { } overridden)
            declaration = overridden;
        var declarationType = declaration.ContainingType?.ToDisplayString() ?? string.Empty;
        var isBclFileSystemInfoProperty =
            type == "System.IO.FileSystemInfo"
            || type == "System.IO.FileInfo"
            || type == "System.IO.DirectoryInfo";
        return isBclFileSystemInfoProperty
            && (
                (
                    declarationType == "System.IO.FileSystemInfo"
                    && FileSystemInfoStateProperties.Contains(name)
                )
                || (
                    declarationType == "System.IO.FileInfo"
                    && FileInfoStateProperties.Contains(name)
                )
            );
    }

    /// <summary>構築がファイルシステム資源へ接続する型かの判定</summary>
    /// <remarks>FileStream、StreamReader、StreamWriter の構築は Stream、TextReader、TextWriter への派生で
    /// <see cref="OsResourceAcquisitionClassifier"/> が判定する</remarks>
    /// <param name="type">構築対象型の完全名</param>
    /// <returns>ファイルシステム資源へ接続する型なら true</returns>
    internal static bool IsConstruction(string? type) =>
        type == "System.IO.FileInfo"
        || type == "System.IO.DirectoryInfo"
        || type == "System.IO.FileSystemWatcher";
}
