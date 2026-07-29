namespace EffectSystem.Testing.Tests.Policies;

/// <summary>具象 comparer provider の宣言面と use-site 面を持つ probe source</summary>
internal static class PurePolicyProviderProbeSources
{
    internal const string Seams =
        """
        using System.Collections.Generic;

        namespace Probe.Domain
        {
            internal sealed class OrdinalComparer : IComparer<string>
            {
                public int Compare(string? left, string? right) =>
                    string.CompareOrdinal(left, right);
            }
        }

        namespace Probe.Infrastructure
        {
            internal sealed class CurrentCultureComparer : IComparer<string>
            {
                public int Compare(string? left, string? right) =>
                    string.Compare(left, right);
            }
        }

        namespace Probe.Application
        {
            internal static class Consumer
            {
                internal static int Compare(string left, string right)
                {
                    var current = Comparer<string>.Default;
                    return current.Compare(left, right) +
                        new Probe.Domain.OrdinalComparer().Compare(left, right) +
                        new Probe.Infrastructure.CurrentCultureComparer()
                            .Compare(left, right);
                }
            }
        }
        """;

    internal const string ValuesOnly =
        """
        namespace Probe.Application;

        internal static class Consumer
        {
            internal static int Compare(string left, string right)
            {
                var length = left.Length + right.Length;
                var text = left + right;
                return length + text.Length;
            }
        }
        """;

    internal const string Spoof =
        """
        namespace System.Collections.Generic
        {
            internal interface IComparer<T>
            {
                int Compare(T left, T right);
            }
        }

        namespace Probe.Domain
        {
            internal sealed class SpoofComparer :
                System.Collections.Generic.IComparer<int>
            {
                public int Compare(int left, int right) => left - right;
            }
        }

        namespace Probe.Application
        {
            internal static class Consumer
            {
                internal static int Compare(int left, int right)
                {
                    var comparer = new Probe.Domain.SpoofComparer();
                    return comparer.Compare(left, right);
                }
            }
        }
        """;
}
