using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace EffectSystem.Analyzers.Facts;

/// <summary>効果規律 analyzer の解析範囲判定</summary>
/// <remarks>層 namespace、EffectSystem 定義 assembly、test project の除外条件の集約</remarks>
internal static class AnalyzerScope
{
    /// <summary>EffectSystem の定義を含むアセンブリ名</summary>
    internal const string EffectSystemAssemblyName = "EffectSystem";

    /// <summary>operation 解析対象の所属名前空間</summary>
    /// <param name="context">解析中の operation 文脈</param>
    /// <returns>所属名前空間の完全修飾名</returns>
    internal static string NamespaceOf(OperationAnalysisContext context) =>
        context.ContainingSymbol.ContainingNamespace?.ToDisplayString() ?? string.Empty;

    /// <summary>シンボルの所属名前空間</summary>
    /// <param name="symbol">所属を調べるシンボル</param>
    /// <returns>所属名前空間の完全修飾名</returns>
    internal static string NamespaceOf(ISymbol symbol) =>
        symbol.ContainingNamespace?.ToDisplayString() ?? string.Empty;

    /// <summary>シンボルが EffectSystem アセンブリで定義されているかの判定</summary>
    /// <param name="symbol">所属を調べるシンボル</param>
    /// <returns>EffectSystem アセンブリで定義されている場合は <c>true</c></returns>
    internal static bool IsEffectSystemDefinitionSymbol(ISymbol symbol) =>
        symbol.ContainingAssembly?.Name == EffectSystemAssemblyName &&
        NamespaceOf(symbol) == "EffectSystem.Domain";

    /// <summary>診断を除外する test project の識別</summary>
    /// <param name="compilation">判定対象の compilation</param>
    /// <returns>除外対象の test project なら true</returns>
    internal static bool IsTestProject(Compilation compilation)
    {
        var assemblyName = compilation.AssemblyName ?? string.Empty;
        return assemblyName.IndexOf(".Tests", StringComparison.OrdinalIgnoreCase) >= 0 ||
            assemblyName.EndsWith(".Test", StringComparison.OrdinalIgnoreCase) ||
            assemblyName == "EffectSystem.Integration";
    }

    /// <summary>純粋核として解析する名前空間の識別</summary>
    /// <param name="containingNamespace">判定対象の名前空間</param>
    /// <returns>純粋核に属する名前空間なら true</returns>
    internal static bool IsPureCore(string containingNamespace)
    {
        var isPureCore = false;
        foreach (var segment in containingNamespace.Split('.'))
        {
            if (segment is "Infrastructure" or "Composition")
                return false;
            if (segment is "Domain" or "Application")
                isPureCore = true;
        }

        return isPureCore;
    }

    /// <summary>domain 層が所有する名前空間の識別</summary>
    /// <param name="containingNamespace">判定対象の名前空間</param>
    /// <returns>Domain segment を持ち外側の効果層でなければ true</returns>
    internal static bool IsDomain(string containingNamespace)
    {
        var isDomain = false;
        foreach (var segment in containingNamespace.Split('.'))
        {
            if (segment is "Application" or "Infrastructure" or "Composition")
                return false;
            if (segment == "Domain")
                isDomain = true;
        }

        return isDomain;
    }

    /// <summary>Deadline を自分で作る境界になり得る外側の入口の識別</summary>
    /// <param name="containingNamespace">判定対象の名前空間</param>
    /// <returns>Domain、Application、Infrastructure の区分を持たない名前空間、または global 名前空間なら true</returns>
    internal static bool IsOuterEntry(string containingNamespace)
    {
        var segments = containingNamespace.Split('.');
        for (var index = 0; index < segments.Length; index++)
        {
            if (segments[index] is "Domain" or "Application" or "Infrastructure")
                return false;
        }

        return true;
    }

    /// <summary>runtime 実行を禁じるライブラリ層の識別</summary>
    /// <param name="containingNamespace">判定対象の名前空間</param>
    /// <returns>実行禁止層に属する名前空間なら true</returns>
    internal static bool IsLibsLayer(string containingNamespace) =>
        IsPureCore(containingNamespace) ||
        containingNamespace.IndexOf(".Infrastructure", StringComparison.Ordinal) >= 0;
}
