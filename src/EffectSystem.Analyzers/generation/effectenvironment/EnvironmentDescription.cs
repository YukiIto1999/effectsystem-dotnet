using System;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Generation.EffectEnvironment;

/// <summary>効果環境の生成記述</summary>
/// <param name="Model">生成可能な効果環境のモデル</param>
/// <param name="Diagnostic">生成を妨げる宣言の診断</param>
/// <param name="Location">診断対象の位置</param>
/// <param name="MessageArguments">診断メッセージへ埋め込む値</param>
internal sealed record EnvironmentDescription(
    EnvironmentModel? Model,
    DiagnosticDescriptor? Diagnostic,
    Location Location,
    object[] MessageArguments)
{
    /// <summary>生成可能な環境モデルを成功記述へ包む処理</summary>
    /// <param name="model">生成可能な効果環境モデル</param>
    /// <returns>診断を持たない成功記述</returns>
    internal static EnvironmentDescription Succeeded(
        EnvironmentModel model) =>
        new(model, null, Location.None, Array.Empty<object>());

    /// <summary>生成を止める診断を失敗記述へ包む処理</summary>
    /// <param name="descriptor">報告する診断の記述子</param>
    /// <param name="location">診断を報告する位置</param>
    /// <param name="messageArguments">診断メッセージへ埋め込む値</param>
    /// <returns>環境モデルを持たない失敗記述</returns>
    internal static EnvironmentDescription Failed(
        DiagnosticDescriptor descriptor,
        Location location,
        params object[] messageArguments) =>
        new(null, descriptor, location, messageArguments);
}
