using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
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
    /// <summary>ファイルシステムを操作する File メソッド名集合</summary>
    private static readonly ImmutableHashSet<string> FileMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal, "AppendAllLines", "AppendAllLinesAsync", "AppendAllText",
        "AppendAllTextAsync", "Copy", "CreateSymbolicLink", "Decrypt", "Delete", "Encrypt",
        "Exists", "GetAttributes", "GetCreationTime", "GetCreationTimeUtc", "GetLastAccessTime",
        "GetLastAccessTimeUtc", "GetLastWriteTime", "GetLastWriteTimeUtc", "GetUnixFileMode",
        "Move", "ReadAllBytes", "ReadAllBytesAsync", "ReadAllLines", "ReadAllLinesAsync",
        "ReadAllText", "ReadAllTextAsync", "ReadLines", "Replace", "ResolveLinkTarget", "SetAttributes",
        "SetCreationTime", "SetCreationTimeUtc", "SetLastAccessTime", "SetLastAccessTimeUtc",
        "SetLastWriteTime", "SetLastWriteTimeUtc", "SetUnixFileMode", "WriteAllBytes",
        "WriteAllBytesAsync", "WriteAllLines", "WriteAllLinesAsync", "WriteAllText",
        "WriteAllTextAsync");

    /// <summary>ディレクトリ状態を操作するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> DirectoryMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal, "CreateDirectory", "CreateTempSubdirectory", "Delete",
        "EnumerateDirectories", "EnumerateFiles", "EnumerateFileSystemEntries", "Exists",
        "GetCreationTime", "GetCreationTimeUtc", "GetCurrentDirectory", "GetDirectories",
        "GetFiles", "GetFileSystemEntries", "GetLastAccessTime", "GetLastAccessTimeUtc",
        "GetLastWriteTime", "GetLastWriteTimeUtc", "GetLogicalDrives", "Move",
        "ResolveLinkTarget", "SetCreationTime", "SetCreationTimeUtc", "SetCurrentDirectory",
        "SetLastAccessTime", "SetLastAccessTimeUtc", "SetLastWriteTime", "SetLastWriteTimeUtc");

    /// <summary>ファイル情報から入出力へ到達するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> FileInfoMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal, "CopyTo", "Decrypt", "Delete", "Encrypt", "MoveTo", "Replace");

    /// <summary>ディレクトリ情報から入出力へ到達するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> DirectoryInfoMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal, "Create", "CreateSubdirectory", "Delete", "EnumerateDirectories",
        "EnumerateFiles", "EnumerateFileSystemInfos", "GetDirectories", "GetFiles",
        "GetFileSystemInfos", "MoveTo");

    /// <summary>ファイルシステム要素を変更する共通メソッド名集合</summary>
    private static readonly ImmutableHashSet<string> FileSystemInfoMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal, "CreateAsSymbolicLink", "Refresh", "ResolveLinkTarget");

    /// <summary>ファイルシステム状態を読む共通プロパティ名集合</summary>
    private static readonly ImmutableHashSet<string> FileSystemInfoStateProperties =
        ImmutableHashSet.Create(StringComparer.Ordinal, "Attributes", "CreationTime", "CreationTimeUtc",
            "Exists", "LastAccessTime", "LastAccessTimeUtc", "LastWriteTime", "LastWriteTimeUtc",
            "LinkTarget", "UnixFileMode");
    /// <summary>ファイル固有状態を読むプロパティ名集合</summary>
    private static readonly ImmutableHashSet<string> FileInfoStateProperties =
        ImmutableHashSet.Create(StringComparer.Ordinal, "IsReadOnly", "Length");

    /// <summary>stream に対する入出力メソッド名集合</summary>
    private static readonly ImmutableHashSet<string> StreamMethods =
        ImmutableHashSet.Create(StringComparer.Ordinal, "CopyTo", "CopyToAsync", "Flush", "FlushAsync",
            "Read", "ReadAsync", "ReadAtLeast", "ReadAtLeastAsync", "ReadByte", "ReadExactly",
            "ReadExactlyAsync", "Seek", "SetLength", "Write", "WriteAsync", "WriteByte");
    /// <summary>文字 stream を読み取るメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> StreamReaderMethods =
        ImmutableHashSet.Create(StringComparer.Ordinal, "Peek", "Read", "ReadAsync", "ReadBlock",
            "ReadBlockAsync", "ReadLine", "ReadLineAsync", "ReadToEnd", "ReadToEndAsync");
    /// <summary>文字 stream へ書き込むメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> StreamWriterMethods =
        ImmutableHashSet.Create(StringComparer.Ordinal, "Flush", "FlushAsync", "Write", "WriteAsync",
            "WriteLine", "WriteLineAsync");

    /// <summary>メソッドがファイル入出力を行うかの判定</summary>
    /// <param name="method">呼び出されたメソッド</param>
    /// <param name="receiverType">呼出し receiver の静的型</param>
    /// <param name="type">定義型の完全名</param>
    /// <param name="name">メソッド名</param>
    /// <returns>ファイル入出力を行うなら true</returns>
    internal static bool IsMethod(IMethodSymbol method, ITypeSymbol? receiverType, string type, string name) =>
        (type == "System.IO.File" && FileMethods.Contains(name)) ||
        (type == "System.IO.Directory" && DirectoryMethods.Contains(name)) ||
        (type == "System.IO.Path" && (name == "GetTempFileName" || name == "GetRandomFileName" ||
            name == "GetTempPath" || (name == "GetFullPath" && method.Parameters.Length == 1))) ||
        (type == "System.IO.FileInfo" && FileInfoMethods.Contains(name)) ||
        (type == "System.IO.DirectoryInfo" && DirectoryInfoMethods.Contains(name)) ||
        (type == "System.IO.FileSystemInfo" && FileSystemInfoMethods.Contains(name)) ||
        (IsTypeOrBase(method.ContainingType, "System.IO.Stream") && StreamMethods.Contains(name)) ||
        (IsTypeOrBase(receiverType, "System.IO.StreamReader") && StreamReaderMethods.Contains(name)) ||
        (IsTypeOrBase(receiverType, "System.IO.StreamWriter") && StreamWriterMethods.Contains(name));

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
        var isBclFileSystemInfoProperty = type == "System.IO.FileSystemInfo" ||
            type == "System.IO.FileInfo" || type == "System.IO.DirectoryInfo";
        return isBclFileSystemInfoProperty &&
            ((declarationType == "System.IO.FileSystemInfo" &&
              FileSystemInfoStateProperties.Contains(name)) ||
             (declarationType == "System.IO.FileInfo" && FileInfoStateProperties.Contains(name)));
    }

    /// <summary>構築がファイルシステム資源へ接続する型かの判定</summary>
    /// <remarks>FileStream、StreamReader、StreamWriter の構築は Stream、TextReader、TextWriter への派生で
    /// <see cref="OsResourceAcquisitionClassifier"/> が判定する</remarks>
    /// <param name="type">構築対象型の完全名</param>
    /// <returns>ファイルシステム資源へ接続する型なら true</returns>
    internal static bool IsConstruction(string? type) =>
        type == "System.IO.FileInfo" || type == "System.IO.DirectoryInfo" ||
        type == "System.IO.FileSystemWatcher";
}
