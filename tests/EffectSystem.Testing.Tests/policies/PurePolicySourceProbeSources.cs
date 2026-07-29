namespace EffectSystem.Testing.Tests.Policies;

/// <summary>純粋方針の宣言面と use-site 面を持つ probe source</summary>
internal static class PurePolicySourceProbeSources
{
    internal const string PolicySeams =
        """
        using System.Collections.Generic;

        namespace Probe.Domain
        {
            internal interface IScorePolicy
            {
                int Score(int value);
            }
        }

        namespace Probe.Infrastructure
        {
            internal static class ExternalPolicy
            {
                internal static Probe.Domain.IScorePolicy Policy => throw null!;
                internal static IComparer<int> Comparer => Comparer<int>.Default;
            }
        }

        namespace Probe.Application
        {
            internal sealed record Seam(
                Probe.Domain.IScorePolicy Policy,
                IComparer<int> Comparer);

            internal static class Consumer
            {
                internal static int Use(
                    Probe.Domain.IScorePolicy policy,
                    IComparer<int> comparer)
                {
                    var externalPolicy = Infrastructure.ExternalPolicy.Policy;
                    var externalComparer = Infrastructure.ExternalPolicy.Comparer;
                    return policy.Score(0) +
                        externalPolicy.Score(0) +
                        comparer.Compare(0, 0) +
                        externalComparer.Compare(0, 0);
                }
            }
        }
        """;

    internal const string Empty =
        """
        namespace Probe.Application;

        internal static class Empty;
        """;

    internal const string RecursivePolicy =
        """
        namespace Probe.Domain
        {
            internal interface IRecursivePolicy
            {
                int Score(IRecursivePolicy next, int value);
            }
        }

        namespace Probe.Application
        {
            internal static class Consumer
            {
                internal static int Use(Probe.Domain.IRecursivePolicy policy) =>
                    policy.Score(policy, 0);
            }
        }
        """;

    internal const string OverloadedPolicySurfaces =
        """
        namespace Probe.Domain
        {
            internal interface IPolicy
            {
                int Score(int value);
            }
        }

        namespace Probe.Infrastructure
        {
            internal static class ExternalFactory
            {
                internal static Probe.Domain.IPolicy Get(int value) => throw null!;
                internal static Probe.Domain.IPolicy Get(string value) => throw null!;
                internal static Probe.Domain.IPolicy Get(ref int value) => throw null!;
                internal static ExternalIndexers Indexers => new();
            }

            internal sealed class ExternalIndexers
            {
                internal Probe.Domain.IPolicy this[int value] => throw null!;
                internal Probe.Domain.IPolicy this[string value] => throw null!;
            }
        }

        namespace Probe.Application
        {
            internal static class DeclarationFactory
            {
                internal static Probe.Domain.IPolicy Get(int value) => throw null!;
                internal static Probe.Domain.IPolicy Get(string value) => throw null!;
                internal static Probe.Domain.IPolicy Get(ref int value) => throw null!;
            }

            internal sealed class DeclarationIndexers
            {
                internal Probe.Domain.IPolicy this[int value] => throw null!;
                internal Probe.Domain.IPolicy this[string value] => throw null!;
            }

            internal static class Consumer
            {
                internal static int Use(int value) =>
                    Infrastructure.ExternalFactory.Get(0).Score(0) +
                    Infrastructure.ExternalFactory.Get("").Score(0) +
                    Infrastructure.ExternalFactory.Get(ref value).Score(0) +
                    Infrastructure.ExternalFactory.Indexers[0].Score(0) +
                    Infrastructure.ExternalFactory.Indexers[""].Score(0);
            }
        }
        """;

    internal const string ConversionPolicySurfaces =
        """
        namespace Probe.Domain
        {
            internal interface IPolicy
            {
                int Score(int value);
            }
        }

        namespace Probe.Application
        {
            internal readonly record struct FirstHolder<T>(T Value);
            internal readonly record struct SecondHolder<T>(T Value);

            internal readonly struct Source
            {
                public static implicit operator FirstHolder<Probe.Domain.IPolicy>(
                    Source value) => throw null!;

                public static implicit operator SecondHolder<Probe.Domain.IPolicy>(
                    Source value) => throw null!;
            }
        }
        """;
}
