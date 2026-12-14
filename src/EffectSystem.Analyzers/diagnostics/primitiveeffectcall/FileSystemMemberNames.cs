using System;
using System.Collections.Immutable;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>ファイルシステムへ入出力する member 名の表</summary>
/// <remarks><see cref="FileSystemStreamEffectClassifier"/> が型ごとに照合する</remarks>
internal static class FileSystemMemberNames
{
    /// <summary>ファイルシステムを操作する File メソッド名集合</summary>
    internal static readonly ImmutableHashSet<string> FileMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "AppendAllLines",
        "AppendAllLinesAsync",
        "AppendAllText",
        "AppendAllTextAsync",
        "Copy",
        "CreateSymbolicLink",
        "Decrypt",
        "Delete",
        "Encrypt",
        "Exists",
        "GetAttributes",
        "GetCreationTime",
        "GetCreationTimeUtc",
        "GetLastAccessTime",
        "GetLastAccessTimeUtc",
        "GetLastWriteTime",
        "GetLastWriteTimeUtc",
        "GetUnixFileMode",
        "Move",
        "ReadAllBytes",
        "ReadAllBytesAsync",
        "ReadAllLines",
        "ReadAllLinesAsync",
        "ReadAllText",
        "ReadAllTextAsync",
        "ReadLines",
        "Replace",
        "ResolveLinkTarget",
        "SetAttributes",
        "SetCreationTime",
        "SetCreationTimeUtc",
        "SetLastAccessTime",
        "SetLastAccessTimeUtc",
        "SetLastWriteTime",
        "SetLastWriteTimeUtc",
        "SetUnixFileMode",
        "WriteAllBytes",
        "WriteAllBytesAsync",
        "WriteAllLines",
        "WriteAllLinesAsync",
        "WriteAllText",
        "WriteAllTextAsync"
    );

    /// <summary>ディレクトリ状態を操作するメソッド名集合</summary>
    internal static readonly ImmutableHashSet<string> DirectoryMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "CreateDirectory",
        "CreateTempSubdirectory",
        "Delete",
        "EnumerateDirectories",
        "EnumerateFiles",
        "EnumerateFileSystemEntries",
        "Exists",
        "GetCreationTime",
        "GetCreationTimeUtc",
        "GetCurrentDirectory",
        "GetDirectories",
        "GetFiles",
        "GetFileSystemEntries",
        "GetLastAccessTime",
        "GetLastAccessTimeUtc",
        "GetLastWriteTime",
        "GetLastWriteTimeUtc",
        "GetLogicalDrives",
        "Move",
        "ResolveLinkTarget",
        "SetCreationTime",
        "SetCreationTimeUtc",
        "SetCurrentDirectory",
        "SetLastAccessTime",
        "SetLastAccessTimeUtc",
        "SetLastWriteTime",
        "SetLastWriteTimeUtc"
    );

    /// <summary>ファイル情報から入出力へ到達するメソッド名集合</summary>
    internal static readonly ImmutableHashSet<string> FileInfoMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "CopyTo",
        "Decrypt",
        "Delete",
        "Encrypt",
        "MoveTo",
        "Replace"
    );

    /// <summary>ディレクトリ情報から入出力へ到達するメソッド名集合</summary>
    internal static readonly ImmutableHashSet<string> DirectoryInfoMethods =
        ImmutableHashSet.Create(
            StringComparer.Ordinal,
            "Create",
            "CreateSubdirectory",
            "Delete",
            "EnumerateDirectories",
            "EnumerateFiles",
            "EnumerateFileSystemInfos",
            "GetDirectories",
            "GetFiles",
            "GetFileSystemInfos",
            "MoveTo"
        );

    /// <summary>ファイルシステム要素を変更する共通メソッド名集合</summary>
    internal static readonly ImmutableHashSet<string> FileSystemInfoMethods =
        ImmutableHashSet.Create(
            StringComparer.Ordinal,
            "CreateAsSymbolicLink",
            "Refresh",
            "ResolveLinkTarget"
        );

    /// <summary>ファイルシステム状態を読む共通プロパティ名集合</summary>
    internal static readonly ImmutableHashSet<string> FileSystemInfoStateProperties =
        ImmutableHashSet.Create(
            StringComparer.Ordinal,
            "Attributes",
            "CreationTime",
            "CreationTimeUtc",
            "Exists",
            "LastAccessTime",
            "LastAccessTimeUtc",
            "LastWriteTime",
            "LastWriteTimeUtc",
            "LinkTarget",
            "UnixFileMode"
        );

    /// <summary>ファイル固有状態を読むプロパティ名集合</summary>
    internal static readonly ImmutableHashSet<string> FileInfoStateProperties =
        ImmutableHashSet.Create(StringComparer.Ordinal, "IsReadOnly", "Length");
}
