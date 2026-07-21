using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.UnconstructedEffect;

/// <summary>未構築 Effect 配列の分類器</summary>
internal static class UnconstructedEffectArrayClassifier
{
    /// <summary>配列が未構築 Effect 要素を生成するかの判定</summary>
    /// <param name="creation">検査する array creation</param>
    /// <returns>非空の未初期化 Effect 配列なら true</returns>
    internal static bool IsUninitializedEffectArray(IArrayCreationOperation creation) =>
        creation.Type is IArrayTypeSymbol arrayType &&
        IsEffectType(arrayType.ElementType) &&
        creation.Initializer is null &&
        !HasZeroDimension(creation);

    /// <summary>配列が未初期化の型 parameter 要素を生成するかの判定</summary>
    /// <param name="creation">検査する array creation</param>
    /// <param name="returnType">generic member の戻り値型</param>
    /// <returns>非空の未初期化 generic 配列なら true</returns>
    internal static bool IsZeroInitializedGenericArray(
        IArrayCreationOperation creation,
        ITypeSymbol returnType) =>
        creation.Type is IArrayTypeSymbol arrayType &&
        creation.Initializer is null &&
        SymbolEqualityComparer.Default.Equals(arrayType.ElementType, returnType) &&
        !HasZeroDimension(creation);

    /// <summary>配列に長さゼロの次元があるかの判定</summary>
    /// <param name="creation">検査する array creation</param>
    /// <returns>ゼロ次元を含むなら true</returns>
    private static bool HasZeroDimension(IArrayCreationOperation creation)
    {
        return creation.DimensionSizes
            .Select(dimension => dimension.ConstantValue)
            .Any(constant =>
                constant.HasValue &&
                constant.Value is int value &&
                value == 0);
    }
}
