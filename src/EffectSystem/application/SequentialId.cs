using TypeModeling.Domain;

namespace EffectSystem.Application;

/// <summary>空の値を許可しない <see cref="Guid"/> 形式の識別子</summary>
/// <remarks><see cref="EffectSystem.Infrastructure.Version7IdMint"/> を使うと作成できる、生成時刻を含む UUID 第 7 版の値</remarks>
[ValueObject<Guid>]
public sealed partial record SequentialId
{
    /// <summary>指定された値が空でないことの検証</summary>
    /// <param name="raw">識別子として検証する値</param>
    /// <returns>空でない値から作った識別子。空の場合は <see cref="SequentialIdFailure.Empty"/></returns>
    private static Result<Guid, SequentialIdFailure> Parse(Guid raw) =>
        raw == Guid.Empty
            ? new Result<Guid, SequentialIdFailure>.Failed(new SequentialIdFailure.Empty())
            : new Result<Guid, SequentialIdFailure>.Succeeded(raw);
}

/// <summary><see cref="SequentialId"/> の作成に失敗した理由を表す基底型</summary>
[ClosedUnion]
public abstract record SequentialIdFailure
{
    /// <summary>定義済みの失敗理由以外を派生させない基底の構築</summary>
    private SequentialIdFailure()
    {
    }

    /// <summary>指定された値が <see cref="Guid.Empty"/> だったことを表す失敗理由</summary>
    public sealed record Empty : SequentialIdFailure;
}
