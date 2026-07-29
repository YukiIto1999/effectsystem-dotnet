namespace EffectSystem.Testing.Tests.Policies;

/// <summary>純粋方針閉包 probe の assembly source</summary>
internal static class PurePolicyProbeSources
{
    /// <summary>継承、generic、abstract、nested を含む contract assembly</summary>
    internal const string Contracts =
        """
        using System.Runtime.CompilerServices;

        [assembly: InternalsVisibleTo("Probe.Policy.Implementations")]

        namespace Probe.Domain
        {
            [System.AttributeUsage(System.AttributeTargets.Interface)]
            internal sealed class PurePolicyAttribute : System.Attribute;

            [PurePolicy]
            internal interface IAttributedPort
            {
                int Read();
            }

            internal interface IUnknown;

            internal interface IByRefPolicy
            {
                ref readonly int Current { get; }
                int Score(int value);
            }

            public interface IPublicPolicy
            {
                int Score(int value);
            }

            internal interface IBasePolicy
            {
                int Score(int value);
            }

            internal interface IPolicy<T> : IBasePolicy
            {
                T Normalize(T value);
            }

            internal abstract class AbstractPolicy<T> : IPolicy<T>
            {
                public abstract T Normalize(T value);
                public int Score(int value) => value;
            }

            internal static class Outer
            {
                internal interface INestedPolicy
                {
                    int Compare(int left, int right);
                }

                internal sealed class NestedPolicy : INestedPolicy
                {
                    public int Compare(int left, int right) =>
                        left == right ? 0 : left < right ? -1 : 1;
                }
            }
        }

        namespace Probe.Application
        {
            internal interface IApplicationPolicy
            {
                int Score(int value);
            }
        }
        """;

    /// <summary>同じ完全型名を別 assembly identity で宣言する contract</summary>
    internal const string SecondContracts =
        """
        namespace Probe.Domain;

        internal interface IBasePolicy
        {
            int Score(int value);
        }
        """;

    /// <summary>friend assembly が所有する generic implementer</summary>
    internal const string Implementations =
        """
        namespace Probe.Application;

        internal sealed class GenericPolicy<T> : Probe.Domain.AbstractPolicy<T>
        {
            public override T Normalize(T value) => value;
        }
        """;

    /// <summary>solution 閉包外 metadata assembly を friend に加える contract</summary>
    internal const string ContractsWithMetadataFriend =
        """
        using System.Runtime.CompilerServices;

        [assembly: InternalsVisibleTo("Probe.Policy.Implementations")]
        [assembly: InternalsVisibleTo("Probe.Policy.MetadataImplementation")]

        namespace Probe.Domain
        {
            [System.AttributeUsage(System.AttributeTargets.Interface)]
            internal sealed class PurePolicyAttribute : System.Attribute;

            [PurePolicy]
            internal interface IAttributedPort
            {
                int Read();
            }

            internal interface IUnknown;

            internal interface IByRefPolicy
            {
                ref readonly int Current { get; }
                int Score(int value);
            }

            public interface IPublicPolicy
            {
                int Score(int value);
            }

            internal interface IBasePolicy
            {
                int Score(int value);
            }

            internal interface IPolicy<T> : IBasePolicy
            {
                T Normalize(T value);
            }

            internal abstract class AbstractPolicy<T> : IPolicy<T>
            {
                public abstract T Normalize(T value);
                public int Score(int value) => value;
            }

            internal static class Outer
            {
                internal interface INestedPolicy
                {
                    int Compare(int left, int right);
                }

                internal sealed class NestedPolicy : INestedPolicy
                {
                    public int Compare(int left, int right) =>
                        left == right ? 0 : left < right ? -1 : 1;
                }
            }
        }

        namespace Probe.Application
        {
            internal interface IApplicationPolicy
            {
                int Score(int value);
            }
        }
        """;

    /// <summary>solution project に属さない metadata implementer</summary>
    internal const string MetadataImplementation =
        """
        namespace Probe.Application;

        internal sealed class MetadataPolicy<T> : Probe.Domain.AbstractPolicy<T>
        {
            public override T Normalize(T value) => value;
        }
        """;
}
