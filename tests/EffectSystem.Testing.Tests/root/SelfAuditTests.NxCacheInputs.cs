using System.Text.Json;
using TUnit.Core;

namespace EffectSystem.Testing.Tests;

/// <summary>Nx の test 結果の再利用が依存の出力を鍵に拾う宣言の監査</summary>
public sealed partial class SelfAuditTests
{
    /// <summary>dependentTasksOutputFiles の directory を依存の target が wildcard 無しの outputs で名指すことの検証</summary>
    /// <remarks>Nx は wildcard の outputs の file を dependentTasksOutputFiles の鍵に拾わず、test の実行ファイルが変わっても古い結果を再利用する</remarks>
    [Test]
    public void Dependent_task_output_inputs_are_declared_as_literal_outputs_of_the_dependencies()
    {
        using var project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(RepoRoot(), "project.json"))
        );
        var targets = project.RootElement.GetProperty("targets");
        var violations = targets
            .EnumerateObject()
            .SelectMany(target =>
                DependentOutputPatterns(target.Value).Select(pattern => (target, pattern))
            )
            .Where(entry => !NamedByDependency(targets, entry.target.Value, entry.pattern))
            .Select(entry =>
                entry.target.Name
                + " の入力 "
                + entry.pattern
                + " の directory を依存の outputs が wildcard 無しで名指さない"
            )
            .ToList();

        RequireNoViolations("Nx の dependentTasksOutputFiles と依存の outputs", violations);
    }

    /// <summary>target の inputs が宣言する dependentTasksOutputFiles の pattern</summary>
    /// <param name="target">project.json の target</param>
    /// <returns>dependentTasksOutputFiles の pattern</returns>
    private static IEnumerable<string> DependentOutputPatterns(JsonElement target) =>
        target.TryGetProperty("inputs", out var inputs)
            ? inputs
                .EnumerateArray()
                .Where(input => input.ValueKind == JsonValueKind.Object)
                .Select(input =>
                    input.TryGetProperty("dependentTasksOutputFiles", out var pattern)
                        ? pattern.GetString()
                        : null
                )
                .OfType<string>()
            : [];

    /// <summary>pattern の wildcard より前の directory を依存の target が literal の outputs で名指すかの判定</summary>
    /// <param name="targets">project.json の targets</param>
    /// <param name="target">pattern を入力に持つ target</param>
    /// <param name="pattern">dependentTasksOutputFiles の pattern</param>
    /// <returns>名指す依存があれば true</returns>
    private static bool NamedByDependency(JsonElement targets, JsonElement target, string pattern)
    {
        var expected =
            "{workspaceRoot}/"
            + string.Join(
                '/',
                pattern
                    .Split('/')
                    .TakeWhile(segment => segment.IndexOfAny(['*', '?', '[', '{']) < 0)
            );
        return target.TryGetProperty("dependsOn", out var dependsOn)
            && dependsOn
                .EnumerateArray()
                .Any(dependency =>
                    targets.TryGetProperty(dependency.GetString() ?? "", out var dependencyTarget)
                    && dependencyTarget.TryGetProperty("outputs", out var outputs)
                    && outputs.EnumerateArray().Any(output => output.GetString() == expected)
                );
    }
}
