using System.Diagnostics;
using EffectSystem.Application;
using TypeModeling.Domain;

namespace EffectSystem.Infrastructure;

/// <summary>UUID第7版の値から <see cref="SequentialId"/> を生成する <see cref="IIdMint"/> の実装</summary>
public sealed class Version7IdMint : IIdMint
{
    /// <summary><see cref="Guid.CreateVersion7()"/> で新しい識別子を生成する</summary>
    /// <returns>生成時刻を含むUUID第7版の識別子</returns>
    public SequentialId Mint() =>
        SequentialId.Create(Guid.CreateVersion7()) switch
        {
            Result<SequentialId, SequentialIdFailure>.Succeeded succeeded => succeeded.Value,
            Result<SequentialId, SequentialIdFailure>.Failed => throw new UnreachableException(),
        };
}
