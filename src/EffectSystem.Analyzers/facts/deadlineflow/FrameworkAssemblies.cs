using System.Linq;
using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>署名付きの assembly identity による .NET framework の判定</summary>
internal static class FrameworkAssemblies
{
    /// <summary>.NET の framework assembly が使う署名鍵の公開鍵 token</summary>
    private static readonly byte[][] PublicKeyTokens =
    [
        [0xb0, 0x3f, 0x5f, 0x7f, 0x11, 0xd5, 0x0a, 0x3a],
        [0x7c, 0xec, 0x85, 0xd7, 0xbe, 0xa7, 0x79, 0x8e],
        [0xcc, 0x7b, 0x13, 0xff, 0xcd, 0x2d, 0xdd, 0x51],
    ];

    /// <summary>assembly が .NET framework の署名鍵で署名されているかの判定</summary>
    /// <param name="assembly">判定する assembly</param>
    /// <returns>framework の署名鍵の公開鍵 token を持つなら true。名前だけの一致は認めない</returns>
    internal static bool IsFramework(IAssemblySymbol? assembly)
    {
        if (assembly is null)
            return false;

        var token = assembly.Identity.PublicKeyToken;
        return PublicKeyTokens.Any(candidate => token.SequenceEqual(candidate));
    }
}
