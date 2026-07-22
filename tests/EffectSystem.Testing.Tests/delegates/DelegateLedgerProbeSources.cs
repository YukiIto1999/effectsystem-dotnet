namespace EffectSystem.Testing.Tests.Delegates;

/// <summary>delegate 台帳の境界を固定する probe source</summary>
internal static partial class DelegateLedgerProbeSources
{
    /// <summary>宣言面にある値返し delegate seam</summary>
    internal const string DeclarationSeams =
        """
        using System;
        using System.Collections.Immutable;
        using EffectSystem.Domain;

        namespace Probe.Application;

        internal sealed record Seam(
            Func<int, bool> Undeclared,
            ImmutableArray<Func<int, bool>> Nested,
            Func<int, Effect<NoRequirements, string, int>> Effectful,
            ImmutableArray<Func<int, Effect<NoRequirements, string, int>>> NestedEffectful);

        internal delegate bool UndeclaredDelegate(int value);
        internal delegate Effect<NoRequirements, string, int> EffectfulDelegate(int value);

        internal sealed class SignatureSeams
        {
            internal static Func<int, bool> Make() => throw null!;
            internal static Func<int, Effect<NoRequirements, string, int>> MakeEffectful() => throw null!;

            internal static int UseLocals()
            {
                Func<int, bool> UndeclaredLocal() => throw null!;
                Func<int, Effect<NoRequirements, string, int>> EffectfulLocal() => throw null!;
                _ = EffectfulLocal();
                return UndeclaredLocal()(0) ? 1 : 0;
            }

            internal static event Func<int, bool>? UndeclaredEvent;
            internal static event Func<int, Effect<NoRequirements, string, int>>? EffectfulEvent;

            internal static event Func<int, bool> UndeclaredCustomEvent
            {
                add { }
                remove { }
            }

            internal static event Func<int, Effect<NoRequirements, string, int>> EffectfulCustomEvent
            {
                add { }
                remove { }
            }

            internal Func<int, bool> this[int index] => throw null!;

            public static Func<int, bool> operator +(SignatureSeams left, SignatureSeams right) =>
                throw null!;

            public static implicit operator Func<int, bool>(SignatureSeams value) =>
                throw null!;
        }

        internal sealed class EffectfulSignatureSeams
        {
            internal Func<int, Effect<NoRequirements, string, int>> this[int index] => throw null!;

            public static Func<int, Effect<NoRequirements, string, int>> operator +(
                EffectfulSignatureSeams left,
                EffectfulSignatureSeams right) => throw null!;

            public static implicit operator Func<int, Effect<NoRequirements, string, int>>(
                EffectfulSignatureSeams value) => throw null!;
        }
        """;

    /// <summary>走査外の値返し delegate 参照</summary>
    internal const string UseSiteSeams =
        """
        using System;
        using System.Threading.Tasks;
        using EffectSystem.Domain;

        namespace Probe.Infrastructure
        {
            internal sealed class ExternalSeams
            {
                internal static Func<int, bool> PredicateField = value => value > 0;
                internal static Func<int, bool> NameOnlyPredicateField = value => value > 0;
                internal static Func<int, bool> PredicateProperty => value => value > 0;
                internal static Func<int, bool> MakePredicate() => value => value > 0;
                internal static bool Predicate(int value) => value > 0;
                internal static Func<int, Effect<NoRequirements, string, int>> MakeEffectful() =>
                    value => default;
                internal static Effect<NoRequirements, string, int> Effectful(int value) => default;
                internal static Action ActionField = () => { };
                internal static Task RunAsync() => Task.CompletedTask;
                internal Func<int, bool> this[int index] => value => value > index;
            }
        }

        namespace Probe.Application
        {
            internal static class Consumer
            {
                internal static void Use()
                {
                    _ = Infrastructure.ExternalSeams.PredicateField;
                    _ = Infrastructure.ExternalSeams.PredicateProperty;
                    _ = Infrastructure.ExternalSeams.MakePredicate();
                    Func<int, bool> predicate = Infrastructure.ExternalSeams.Predicate;
                    _ = Infrastructure.ExternalSeams.MakeEffectful();
                    Func<int, Effect<NoRequirements, string, int>> effectful =
                        Infrastructure.ExternalSeams.Effectful;
                    _ = Infrastructure.ExternalSeams.ActionField;
                    Func<Task> runAsync = Infrastructure.ExternalSeams.RunAsync;
                    var seams = new Infrastructure.ExternalSeams();
                    _ = seams[0];
                    _ = new Lazy<int>(() => 1).Value;
                    _ = nameof(Infrastructure.ExternalSeams.NameOnlyPredicateField);
                    _ = predicate;
                    _ = effectful;
                    _ = runAsync;
                }
            }
        }
        """;

    /// <summary>delegate seam を持たない純粋核 source</summary>
    internal const string Empty =
        """
        namespace Probe.Application;

        internal static class Empty;
        """;

    /// <summary>追加指定で純粋核になる namespace の source</summary>
    internal const string AdditionalPureNamespace =
        """
        using System;

        namespace Probe.Flat;

        internal static class FlatSeam
        {
            internal static Func<int, bool> Predicate => value => value > 0;
        }
        """;

}
