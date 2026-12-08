using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Analysis.Tests;

/// <summary>隣の checkout の既定の名と違う名で置いた、改変の無い EffectSystem と TypeModeling の写しが、置き場の宣言だけで build できること</summary>
/// <remarks>利用側が libs/effectsystem と libs/typemodeling に写しを置く取り込みに当たる</remarks>
[NotInParallel]
public sealed class CheckoutLayoutTests
{
    /// <summary>EffectSystem を使う利用側の source。TypeModeling の型は、参照した TypeModeling の runtime から来る</summary>
    private const string RuntimeSource = """
        namespace Fixture.Consumer.Domain
        {
            using EffectSystem.Domain;

            internal static class Answer
            {
                internal static Effect<NoRequirements, string, int> Compute() =>
                    new EffectContext<NoRequirements, string>().Succeed(42);
            }
        }
        """;

    /// <summary>写しと同じ親に置いた EffectSystem.Layout.props の TypeModelingCheckout で、runtime の参照、analyzer の取り込み、solution の検査が別の名の TypeModeling に届き、solution に載せた TypeModeling の写しの project を届いていない project に数えないこと</summary>
    [Test]
    public async Task Copies_under_other_names_build_with_the_layout_declaration_beside_them()
    {
        var libs = Path.Combine(
            Path.GetTempPath(),
            "effectsystem-layout-" + Guid.NewGuid().ToString("N"),
            "libs"
        );
        try
        {
            var checkout = CheckoutCopy.CreateWithRuntime(
                ConsumerFixture.CurrentCheckout(),
                libs,
                "effectsystem",
                "typemodeling"
            );
            await File.WriteAllTextAsync(
                Path.Combine(libs, "EffectSystem.Layout.props"),
                """
                <Project>
                  <PropertyGroup>
                    <TypeModelingCheckout>../typemodeling</TypeModelingCheckout>
                  </PropertyGroup>
                </Project>
                """
            );
            var runtime = Path.Combine(checkout, "src", "EffectSystem", "EffectSystem.csproj");
            using var fixture = new ConsumerFixture(checkout);
            fixture.WriteProject(
                $"""<ItemGroup><ProjectReference Include="{runtime}" /></ItemGroup>"""
            );
            fixture.WriteSource(RuntimeSource);
            fixture.WriteSolution(
                "consumer/Consumer.csproj",
                Path.Combine(libs, "typemodeling", "src", "TypeModeling", "TypeModeling.csproj")
            );

            var result = await fixture.BuildSolutionAsync();

            await Assert.That(result.Succeeded).IsTrue().Because(result.Describe());
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(libs)!, recursive: true);
        }
    }
}
