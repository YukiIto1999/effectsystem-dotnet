using EffectSystem.Application;
using EffectSystem.Domain;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;

namespace EffectSystem.Tests;

/// <summary>実行時環境を遅延参照する能力 accessor 契約</summary>
public sealed class CapabilityContract
{
    /// <summary>時計能力の実行時遅延参照</summary>
    [Test]
    public async Task Clock_Now_reads_the_environment_lazily_and_returns_the_port_value()
    {
        var expected = new DateTimeOffset(2026, 7, 24, 12, 34, 56, TimeSpan.Zero);
        var clock = new FakeClock(expected);
        var requirements = new ClockRequirements(clock);

        var effect = Clock.Now<ClockRequirements, string>();

        await Assert.That(requirements.ClockReads).IsEqualTo(0);
        await Assert.That(clock.NowCalls).IsEqualTo(0);

        var exit = await EffectTestExecution.Run(effect, requirements, CancellationToken.None);

        await Assert.That(requirements.ClockReads).IsEqualTo(1);
        await Assert.That(clock.NowCalls).IsEqualTo(1);
        await Assert
            .That(
                exit is EffectExit<string, DateTimeOffset>.Succeeded { Value: var value }
                    && value == expected
            )
            .IsTrue();
    }

    /// <summary>識別子採番能力の実行時遅延参照</summary>
    [Test]
    public async Task IdMint_Mint_reads_the_environment_lazily_and_returns_the_port_value()
    {
        var expected = CreateSequentialId(new Guid("01982c12-3456-7abc-8def-0123456789ab"));
        var idMint = new FakeIdMint(expected);
        var requirements = new IdMintRequirements(idMint);

        var effect = IdMint.Mint<IdMintRequirements, string>();

        await Assert.That(requirements.IdMintReads).IsEqualTo(0);
        await Assert.That(idMint.MintCalls).IsEqualTo(0);

        var exit = await EffectTestExecution.Run(effect, requirements, CancellationToken.None);

        await Assert.That(requirements.IdMintReads).IsEqualTo(1);
        await Assert.That(idMint.MintCalls).IsEqualTo(1);
        await Assert
            .That(
                exit is EffectExit<string, SequentialId>.Succeeded { Value: var value }
                    && ReferenceEquals(value, expected)
            )
            .IsTrue();
    }

    private static SequentialId CreateSequentialId(Guid value) =>
        SequentialId.Create(value).Value switch
        {
            Succeeded<SequentialId>(var identifier) => identifier,
            Failed<SequentialIdFailure>(var failure) => throw new InvalidOperationException(
                $"The contract fixture is invalid: {failure}"
            ),
        };

    private sealed class ClockRequirements(IClock clock) : IRequireClock
    {
        public int ClockReads { get; private set; }

        public IClock Clock
        {
            get
            {
                ClockReads++;
                return clock;
            }
        }
    }

    private sealed class IdMintRequirements(IIdMint idMint) : IRequireIdMint
    {
        public int IdMintReads { get; private set; }

        public IIdMint IdMint
        {
            get
            {
                IdMintReads++;
                return idMint;
            }
        }
    }

    private sealed class FakeClock(DateTimeOffset now) : IClock
    {
        public int NowCalls { get; private set; }

        public DateTimeOffset Now()
        {
            NowCalls++;
            return now;
        }
    }

    private sealed class FakeIdMint(SequentialId next) : IIdMint
    {
        public int MintCalls { get; private set; }

        public SequentialId Mint()
        {
            MintCalls++;
            return next;
        }
    }
}
