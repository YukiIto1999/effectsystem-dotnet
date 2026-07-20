using TypeModeling.Domain;

namespace EffectSystem.Application;

/// <summary>生成順に単調増加する時間順序つきの検証済みの識別子</summary>
/// <remarks>空の値の排除と追記したイベントの時間順の整列の基準</remarks>
[ValueObject<Guid>]
public sealed partial record SequentialId
{
    /// <summary>外部表現が空でないことの検証</summary>
    /// <param name="raw">検証していない外部表現</param>
    /// <returns>空でない識別子または空であることを表す失敗</returns>
    private static Result<Guid, SequentialIdFailure> Parse(Guid raw) =>
        raw == Guid.Empty
            ? new Result<Guid, SequentialIdFailure>.Failed(new SequentialIdFailure.Empty())
            : new Result<Guid, SequentialIdFailure>.Succeeded(raw);
}

/// <summary>時間順序つき識別子の検証に失敗した理由を表す閉じた階層</summary>
[ClosedUnion]
public abstract record SequentialIdFailure
{
    /// <summary>空以外の失敗理由の追加を閉じる基底の構築</summary>
    private SequentialIdFailure()
    {
    }

    /// <summary>識別子が空であることを表す失敗</summary>
    public sealed record Empty : SequentialIdFailure;
}
