using System;
using System.Collections.Immutable;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>stream へ入出力するメソッド名の表</summary>
/// <remarks><see cref="FileSystemStreamEffectClassifier"/> が receiver の型ごとに照合する</remarks>
internal static class StreamMemberNames
{
    /// <summary>stream に対する入出力メソッド名集合</summary>
    internal static readonly ImmutableHashSet<string> StreamMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "CopyTo",
        "CopyToAsync",
        "Flush",
        "FlushAsync",
        "Read",
        "ReadAsync",
        "ReadAtLeast",
        "ReadAtLeastAsync",
        "ReadByte",
        "ReadExactly",
        "ReadExactlyAsync",
        "Seek",
        "SetLength",
        "Write",
        "WriteAsync",
        "WriteByte"
    );

    /// <summary>文字 stream を読み取るメソッド名集合</summary>
    internal static readonly ImmutableHashSet<string> StreamReaderMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Peek",
        "Read",
        "ReadAsync",
        "ReadBlock",
        "ReadBlockAsync",
        "ReadLine",
        "ReadLineAsync",
        "ReadToEnd",
        "ReadToEndAsync"
    );

    /// <summary>文字 stream へ書き込むメソッド名集合</summary>
    internal static readonly ImmutableHashSet<string> StreamWriterMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Flush",
        "FlushAsync",
        "Write",
        "WriteAsync",
        "WriteLine",
        "WriteLineAsync"
    );
}
