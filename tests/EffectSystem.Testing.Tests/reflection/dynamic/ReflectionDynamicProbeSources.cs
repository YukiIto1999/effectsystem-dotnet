namespace EffectSystem.Testing.Tests.Reflection.Dynamic;

/// <summary>動的束縛終端規則の検査用ソース</summary>
internal static class ReflectionTerminationProbeSources
{
    /// <summary>dynamic invocation の発火 source</summary>
    internal const string DynamicInvocation =
        """
        namespace Probe.Application;

        internal static class DynamicProbe
        {
            internal static object? Run(dynamic target) => target.Execute();
        }
        """;

    /// <summary>dynamic runtime binding の全 operation source</summary>
    internal const string DynamicOperations =
        """
        namespace Probe.Application;

        internal static class DynamicOperationProbe
        {
            internal static object Read(dynamic target) => target.Value;
            internal static object Index(dynamic target) => target[0];
            internal static object Add(dynamic target) => target + 1;
            internal static object Negate(dynamic target) => -target;
            internal static int Convert(dynamic target) => (int)target;
            internal static object Increment(dynamic target) => target++;
            internal static object Compound(dynamic target) => target += 1;
            internal static DynamicTarget Create(dynamic value) => new DynamicTarget(value);
        }

        internal sealed class DynamicTarget
        {
            internal DynamicTarget(int value) { }
            internal DynamicTarget(string value) { }
        }
        """;
}
