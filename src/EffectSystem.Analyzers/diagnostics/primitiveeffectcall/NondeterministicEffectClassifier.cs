using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>時刻、乱数、新しい識別子など、呼び出すたびに結果が変わる操作の判定</summary>
internal static class NondeterministicEffectClassifier
{
    /// <summary>乱数状態を消費するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> RandomMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "GetHexString",
        "GetItems",
        "GetString",
        "Next",
        "NextBytes",
        "NextDouble",
        "NextInt64",
        "NextSingle",
        "Sample",
        "Shuffle"
    );

    /// <summary>メソッド結果の非決定性判定</summary>
    /// <param name="method">呼び出されたメソッド</param>
    /// <param name="type">定義型の完全名</param>
    /// <param name="name">メソッド名</param>
    /// <returns>結果が非決定的なら true</returns>
    internal static bool IsMethod(IMethodSymbol method, string type, string name) =>
        (type == "System.Guid" && name == "NewGuid")
        || (type == "System.Guid" && name == "CreateVersion7")
        || (IsTypeOrBase(method.ContainingType, "System.Random") && RandomMethods.Contains(name))
        || (
            type == "System.Security.Cryptography.RandomNumberGenerator"
            && (
                name == "Fill"
                || name == "GetBytes"
                || name == "GetHexString"
                || name == "GetInt32"
                || name == "GetItems"
                || name == "GetString"
                || name == "Shuffle"
            )
        )
        || (type == "System.Threading.Tasks.Task" && name == "Delay")
        || (type == "System.Threading.Thread" && name == "Sleep")
        || (
            IsTypeOrBase(method.ContainingType, "System.TimeProvider")
            && (
                name == "GetElapsedTime"
                || name == "GetLocalNow"
                || name == "GetTimestamp"
                || name == "GetUtcNow"
                || name == "CreateTimer"
            )
        )
        || (type == "System.Threading.ITimer" && name == "Change");

    /// <summary>プロパティが非決定的な共有状態を返すかの判定</summary>
    /// <remarks>Random.Shared は既知の可変型を返す static property として可変 global の規則が判定する</remarks>
    /// <param name="type">定義型の完全名</param>
    /// <param name="name">プロパティ名</param>
    /// <returns>非決定的な共有状態を返すなら true</returns>
    internal static bool IsProperty(string type, string name)
    {
        var member = type + "." + name;
        return member == "System.DateTime.Now"
            || member == "System.DateTime.UtcNow"
            || member == "System.DateTime.Today"
            || member == "System.DateTimeOffset.Now"
            || member == "System.DateTimeOffset.UtcNow"
            || member == "System.TimeProvider.System";
    }

    /// <summary>構築が非決定的な状態源を生成する型かの判定</summary>
    /// <param name="type">構築対象型の完全名</param>
    /// <returns>非決定的な状態源なら true</returns>
    internal static bool IsConstruction(string? type) =>
        type == "System.Random"
        || type == "System.Threading.Timer"
        || type == "System.Threading.PeriodicTimer"
        || type == "System.Timers.Timer";
}
