namespace EffectSystem.Testing.Tests.Policies;

/// <summary>constructed outer の型引数を走査する純粋方針 probe source</summary>
internal static class PurePolicyConstructedContainingProbeSources
{
    internal const string Policy =
        """
        namespace Probe.Domain
        {
            internal interface IPolicy
            {
                int Score(int value);
            }

            internal sealed class Outer<T>
            {
                internal sealed class Token;
            }
        }

        namespace Probe.Infrastructure
        {
            internal static class External
            {
                internal static Probe.Domain.Outer<Probe.Domain.IPolicy>.Token Token =>
                    throw null!;
            }
        }

        namespace Probe.Application
        {
            internal static class Consumer
            {
                internal static Probe.Domain.Outer<Probe.Domain.IPolicy>.Token Read(
                    Probe.Domain.Outer<Probe.Domain.IPolicy>.Token token) =>
                    Probe.Infrastructure.External.Token;
            }
        }
        """;

    internal const string CapabilitySurface =
        """
        namespace Probe.Domain
        {
            internal interface IPort
            {
                int Read();
            }

            internal sealed class Outer<T>
            {
                internal sealed class Token;
            }

            internal interface IPolicy
            {
                int Transform(Outer<IPort>.Token token);
            }
        }

        namespace Probe.Application
        {
            internal static class Consumer
            {
                internal static void Use(Probe.Domain.IPolicy policy)
                {
                }
            }
        }
        """;

    internal const string NonGenericInterfaceSurface =
        """
        namespace Probe.Domain
        {
            internal interface IContainer
            {
                sealed class Token;
            }

            internal interface IPolicy
            {
                int Transform(IContainer.Token token);
            }
        }

        namespace Probe.Application
        {
            internal static class Consumer
            {
                internal static void Use(Probe.Domain.IPolicy policy)
                {
                }
            }
        }
        """;

    internal const string ConstrainedMemberSurface =
        """
        namespace Probe.Domain
        {
            internal interface IPort
            {
                int Read();
            }

            internal sealed class ConcretePort : IPort
            {
                public int Read() => 0;
            }

            internal sealed class Carrier<T>
                where T : IPort;

            internal interface IPolicy
            {
                int Transform(Carrier<ConcretePort> value);
            }
        }

        namespace Probe.Application
        {
            internal static class Consumer
            {
                internal static void Use(Probe.Domain.IPolicy policy)
                {
                }
            }
        }
        """;
}
