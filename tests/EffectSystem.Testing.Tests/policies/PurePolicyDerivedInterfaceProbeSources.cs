namespace EffectSystem.Testing.Tests.Policies;

/// <summary>派生方針 interface の implementer assembly source</summary>
internal static class PurePolicyDerivedInterfaceProbeSources
{
    internal const string Application =
        """
        namespace Probe.Application;

        internal interface IImpurePolicy : Probe.Domain.IBasePolicy;
        """;

    internal const string Infrastructure =
        """
        namespace Probe.Infrastructure;

        internal interface IImpurePolicy : Probe.Domain.IBasePolicy;
        """;

    internal const string DomainWithMetadataFriend =
        """
        using System.Runtime.CompilerServices;

        [assembly: InternalsVisibleTo("Probe.Policy.TransitiveMetadata")]

        namespace Probe.Domain;

        internal interface IDerivedPolicy : IBasePolicy;
        """;

    internal const string ConstructedSurfaces =
        """
        namespace Probe.Application
        {
            internal interface IApplicationPort
            {
                int Read();
            }
        }

        namespace Probe.Domain
        {
            internal interface IGenericPolicy<T> : IBasePolicy
            {
                T Normalize(T value);
            }

            internal static class GenericOuter<T>
            {
                internal interface INestedPolicy : IBasePolicy;
            }

            internal static class MemberOuter<T>
            {
                internal sealed class Token;
            }

            internal interface IContainer
            {
                sealed class Token;
            }

            internal interface ILeakyPolicy :
                IGenericPolicy<Probe.Application.IApplicationPort>;

            internal interface ILeakyNestedPolicy :
                GenericOuter<Probe.Application.IApplicationPort>.INestedPolicy;

            internal interface ILeakyMemberPolicy : IBasePolicy
            {
                int Transform(
                    MemberOuter<Probe.Application.IApplicationPort>.Token value);
            }

            internal interface IContainerMemberPolicy : IBasePolicy
            {
                int Transform(IContainer.Token value);
            }

            internal sealed class ConcretePort :
                Probe.Application.IApplicationPort
            {
                public int Read() => 0;
            }

            internal sealed class ConstrainedCarrier<T>
                where T : Probe.Application.IApplicationPort;

            internal interface ILeakyMemberConstraintPolicy : IBasePolicy
            {
                int Transform(ConstrainedCarrier<ConcretePort> value);
            }
        }
        """;

    internal const string ZeroArgumentCapabilityParameter =
        """
        namespace Probe.Domain
        {
            internal interface IPort
            {
                int Read();
            }

            internal interface IPolicy
            {
                int Score(IPort port);
            }
        }

        namespace Probe.Application
        {
            internal static class Consumer
            {
                internal static int Use(
                    Probe.Domain.IPolicy policy,
                    Probe.Domain.IPort port) =>
                    policy.Score(port);
            }
        }
        """;
}
