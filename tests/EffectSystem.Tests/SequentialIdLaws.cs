using CsCheck;
using EffectSystem.Application;
using TypeModeling.Domain;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>SequentialId 生成条件の property-based 検査</summary>
public sealed class SequentialIdLaws
{
    /// <summary>任意の非空 Guid に対する生成成功</summary>
    [Test]
    public void Create_succeeds_for_every_non_empty_identifier()
    {
        Gen.Guid.Where(raw => raw != Guid.Empty).Sample(raw =>
            SequentialId.Create(raw) is Result<SequentialId, SequentialIdFailure>.Succeeded succeeded &&
            succeeded.Value.Value == raw);
    }

    /// <summary>空 Guid に対する Empty 失敗</summary>
    [Test]
    public void Create_fails_with_Empty_for_the_empty_identifier()
    {
        Gen.Const(Guid.Empty).Sample(raw =>
            SequentialId.Create(raw) is Result<SequentialId, SequentialIdFailure>.Failed
            {
                Failure: SequentialIdFailure.Empty,
            });
    }
}
