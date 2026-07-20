using System.Diagnostics;
using EffectSystem.Application;
using TypeModeling.Domain;

namespace EffectSystem.Infrastructure;

/// <summary>UUID 第7版で時間順序つきの識別子を採番する <see cref="IIdMint"/> の adapter</summary>
/// <remarks>composition が配線で構築する唯一の採番の供給点</remarks>
public sealed class Version7IdMint : IIdMint
{
    /// <summary>生成時刻を先頭に持つ UUID 第7版による次の識別子の採番</summary>
    /// <returns>時間順に整列できる新しい識別子</returns>
    public SequentialId Mint() =>
        SequentialId.Create(Guid.CreateVersion7()) switch
        {
            Result<SequentialId, SequentialIdFailure>.Succeeded succeeded => succeeded.Value,
            Result<SequentialId, SequentialIdFailure>.Failed => throw new UnreachableException(),
        };
}
