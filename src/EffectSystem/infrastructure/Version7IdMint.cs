using System.Diagnostics;
using EffectSystem.Application;
using TypeModeling.Domain;

namespace EffectSystem.Infrastructure;

/// <summary>UUID 第 7 版の値から <see cref="SequentialId"/> を生成する <see cref="IIdMint"/> の実装</summary>
public sealed class Version7IdMint : IIdMint
{
    /// <summary><see cref="Guid.CreateVersion7()"/> での新しい識別子の生成</summary>
    /// <returns>生成時刻を含む UUID 第 7 版の識別子</returns>
    public SequentialId Mint() =>
        SequentialId.Create(Guid.CreateVersion7()) switch
        {
            Result<SequentialId, SequentialIdFailure>.Succeeded succeeded => succeeded.Value,
            Result<SequentialId, SequentialIdFailure>.Failed => throw new UnreachableException(),
        };
}
