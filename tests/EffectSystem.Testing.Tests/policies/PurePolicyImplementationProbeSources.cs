namespace EffectSystem.Testing.Tests.Policies;

/// <summary>方針 implementer の probe source</summary>
internal static class PurePolicyImplementationProbeSources
{
    /// <summary>純粋 namespace 外に置いた抽象 implementer と具象 implementer</summary>
    internal const string Impure =
        """
        namespace Probe.Infrastructure;

        internal abstract class AbstractPolicy<T> :
            Probe.Domain.AbstractPolicy<T>
        {
        }

        internal sealed class GenericPolicy<T> : AbstractPolicy<T>
        {
            public override T Normalize(T value) => value;
        }
        """;
}
