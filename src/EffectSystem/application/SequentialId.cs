using TypeModeling.Domain;

namespace EffectSystem.Application;

/// <summary>空の値を許可しない <see cref="Guid"/> 形式の識別子</summary>
/// <remarks><see cref="EffectSystem.Infrastructure.Version7IdMint"/> を使うと、生成時刻を含むUUID第7版の値を作成できる</remarks>
[ValueObject<Guid>]
public sealed partial record SequentialId
{
    /// <summary>指定された値が空でないことを検証する</summary>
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
    /// <summary>定義済みの失敗理由以外を派生させない</summary>
    private SequentialIdFailure()
    {
    }

    /// <summary>指定された値が <see cref="Guid.Empty"/> だったことを表す</summary>
    public sealed record Empty : SequentialIdFailure;
}
