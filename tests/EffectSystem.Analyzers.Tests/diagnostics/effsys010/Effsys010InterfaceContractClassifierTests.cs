using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>能力、data carrier、純粋方針 contract の分類診断</summary>
public sealed class Effsys010InterfaceContractClassifierTests
{
    private const string ProbeSource = """
        using EffectSystem.Domain;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;

        namespace Probe.Domain
        {
            internal interface IBasePolicy
            {
                int Score(int value);
            }

            internal interface IScorePolicy : IBasePolicy;

            internal interface IComparer<T>
            {
                int Compare(T left, T right);
            }

            public interface IPublicPolicy
            {
                int Score(int value);
            }

            internal interface IVoidPolicy
            {
                void Apply(int value);
            }

            internal interface IAsyncPolicy
            {
                Task Start(int value);
                Task<int> Read(int value);
                ValueTask Stop(int value);
                ValueTask<int> Load(int value);
            }

            internal delegate void EffectCallback(int value);

            internal interface ICallbackPolicy
            {
                int Apply(EffectCallback callback, int value);
            }

            internal interface IPropertyPolicy
            {
                Task<int> Pending { get; }
            }

            internal interface IEventPolicy
            {
                event EffectCallback Changed;
            }

            internal interface IEffectPolicy
            {
                Effect<NoRequirements, string, int> Apply(int value);
            }

            internal interface ISyncValuePort
            {
                int Read();
            }

            internal interface IUnknown;

            internal interface IPort
            {
                Effect<NoRequirements, string, int> Read();
            }

            internal interface IConstrainedPolicy<T>
                where T : IPort
            {
                int Score(int value);
            }

            internal interface IGenericMethodPolicy
            {
                int Score<T>(int value) where T : IPort;
            }

            internal interface IRequirePort : IEffectRequirements;

            internal static class Contracts
            {
                internal static int Allowed(
                    IEnumerable<int> source,
                    System.Collections.Generic.IComparer<int> genericComparer,
                    System.Collections.IComparer nonGenericComparer,
                    System.Collections.Generic.IEqualityComparer<int> genericEquality,
                    System.Collections.IEqualityComparer nonGenericEquality,
                    IScorePolicy policy,
                    IOrderedEnumerable<int> orderedParameter)
                {
                    IOrderedEnumerable<int> orderedLocal =
                        source.OrderByDescending(value => value, genericComparer);
                    return policy.Score(orderedLocal.Count()) +
                        nonGenericComparer.Compare(0, 0) +
                        (genericEquality.Equals(0, 0) ? 1 : 0) +
                        (nonGenericEquality.Equals(0, 0) ? 1 : 0) +
                        orderedParameter.Count();
                }

                internal static void Prohibited(
                    IOrderedEnumerable<IPort> capabilityCarrier,
                    IComparer<int> sameNameComparer,
                    IPublicPolicy publicPolicy,
                    IVoidPolicy voidPolicy,
                    IAsyncPolicy asyncPolicy,
                    ICallbackPolicy callbackPolicy,
                    IPropertyPolicy propertyPolicy,
                    IEventPolicy eventPolicy,
                    IEffectPolicy effectPolicy,
                    ISyncValuePort syncValuePort,
                    IUnknown unknown,
                    IConstrainedPolicy<IPort> constrainedPolicy,
                    IGenericMethodPolicy genericMethodPolicy,
                    IRequirePort requirements,
                    IEffectRequirements marker)
                {
                }

                internal static void ProhibitedCarrier<T>(
                    IOrderedEnumerable<T> constrainedCarrier)
                    where T : IPort
                {
                }
            }
        }

        namespace Probe.Application
        {
            internal interface IApplicationPolicy
            {
                int Score(int value);
            }

            internal static class Use
            {
                internal static void Prohibited(IApplicationPolicy applicationPolicy)
                {
                }
            }
        }
        """;

    /// <summary>純粋な carrier と方針の許可と、能力 contract だけの報告</summary>
    [Test]
    public async Task Effsys010_classifies_interfaces_by_contract()
    {
        var diagnostics = await RunAnalyzer(ProbeSource);

        var names = await DiagnosticSourcesAsync(diagnostics, "EFFSYS010");
        await Assert
            .That(string.Join(",", names))
            .IsEqualTo(
                "applicationPolicy,asyncPolicy,callback,callbackPolicy,"
                    + "capabilityCarrier,constrainedCarrier,constrainedPolicy,"
                    + "effectPolicy,eventPolicy,genericMethodPolicy,propertyPolicy,"
                    + "publicPolicy,requirements,sameNameComparer,syncValuePort,"
                    + "unknown,voidPolicy"
            );
    }

    private static async Task<string[]> DiagnosticSourcesAsync(
        IEnumerable<Microsoft.CodeAnalysis.Diagnostic> diagnostics,
        string diagnosticId
    )
    {
        var sources = new List<string>();
        foreach (var diagnostic in diagnostics.Where(candidate => candidate.Id == diagnosticId))
        {
            sources.Add(await DiagnosticSourceAsync(diagnostic, CancellationToken.None));
        }

        sources.Sort(StringComparer.Ordinal);
        return [.. sources];
    }
}
