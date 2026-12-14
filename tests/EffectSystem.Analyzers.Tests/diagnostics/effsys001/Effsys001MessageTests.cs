using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>EFFSYS001 の message の表記</summary>
public sealed class Effsys001MessageTests
{
    /// <summary>EFFSYS001 の message に出る method 名と property 名の表記</summary>
    [Test]
    public async Task Effsys001_message_names_the_method_with_parentheses_and_the_property_without()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Names
            {
                internal static string Read(string p) => System.IO.File.ReadAllText(p);

                internal static System.DateTime Now() => System.DateTime.Now;
            }
            """
        );

        var messages = diagnostics
            .Where(candidate => candidate.Id == "EFFSYS001")
            .Select(candidate =>
                candidate.GetMessage(System.Globalization.CultureInfo.InvariantCulture)
            )
            .ToArray();
        await Assert.That(messages.Length).IsEqualTo(2);
        await Assert
            .That(messages.Count(message => message.Contains("System.IO.File.ReadAllText()")))
            .IsEqualTo(1);
        await Assert
            .That(messages.Count(message => message.Contains("System.DateTime.Now")))
            .IsEqualTo(1);
    }
}
