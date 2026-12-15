using TUnit.Core;

namespace EffectSystem.Analysis.Tests;

/// <summary>この走行の fixture の build が共有する compiler server</summary>
/// <remarks>
/// build ごとに compiler の process を起動し直す時間を省くため、走行の全ての build が一つの server で compile する。
/// 利用者の他の build と server を共有しないよう走行ごとの pipe 名で起こし、走行の終わりに止めて残さない。
/// </remarks>
public static class CompilerServer
{
    /// <summary>この走行の server の pipe 名</summary>
    internal static readonly string PipeName =
        "effectsystem-analysis-" + Guid.NewGuid().ToString("N");

    /// <summary>build の Csc が起こす server の停止を、SDK の VBCSCompiler に依頼する project</summary>
    private static readonly string StopProject = $"""
        <Project>
          <Target Name="StopCompilerServer">
            <Exec Command="&quot;$(DOTNET_HOST_PATH)&quot; exec &quot;$(RoslynTargetsPath)/bincore/VBCSCompiler.dll&quot; -shutdown -pipename:{PipeName}" />
          </Target>
        </Project>
        """;

    /// <summary>走行の終わりの、この走行の server の停止。server が起きていなければ何もしない</summary>
    /// <returns>停止の完了</returns>
    [After(HookType.TestSession)]
    public static async Task StopAsync()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "effectsystem-analysis-stop-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(directory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "Stop.proj"), StopProject)
                .ConfigureAwait(false);
            var result = await ConsumerFixture
                .RunAsync(directory, "Stop.proj", ["-t:StopCompilerServer"], null)
                .ConfigureAwait(false);
            if (!result.Succeeded)
                throw new InvalidOperationException(
                    $"compiler server {PipeName} を止められない\n{result.Describe()}"
                );
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
