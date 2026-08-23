using EffectSystem.Application;
using EffectSystem.Infrastructure;
using TypeModeling.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Tests;

/// <summary>host API を能力 port へ接続する adapter 契約</summary>
public sealed class AdapterContract
{
    /// <summary>呼出し前後の許容範囲に収まる UTC 時刻</summary>
    [Test]
    public async Task SystemClock_returns_a_value_near_UtcNow()
    {
        var tolerance = TimeSpan.FromSeconds(1);
        var before = DateTimeOffset.UtcNow;
        var actual = new SystemClock().Now();
        var after = DateTimeOffset.UtcNow;

        await Assert.That(actual >= before - tolerance && actual <= after + tolerance).IsTrue();
        await Assert.That(actual.Offset).IsEqualTo(TimeSpan.Zero);
    }

    /// <summary>SequentialId として再構築できる非空の UUID 第 7 版</summary>
    [Test]
    public async Task Version7IdMint_returns_a_version_7_value_accepted_by_SequentialId_Create()
    {
        var actual = new Version7IdMint().Mint();
        var recreated = SequentialId.Create(actual.Value);

        await Assert.That(actual.Value).IsNotEqualTo(Guid.Empty);
        await Assert.That(actual.Value.Version).IsEqualTo(7);
        await Assert.That(
            recreated is Result<SequentialId, SequentialIdFailure>.Succeeded { Value: var value } &&
            value == actual).IsTrue();
    }
}
