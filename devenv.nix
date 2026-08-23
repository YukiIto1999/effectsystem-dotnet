{ pkgs, ... }:

{
  packages = [
    pkgs.dotnet-sdk_10
    pkgs.just
    pkgs.git
  ];

  env = {
    DOTNET_CLI_TELEMETRY_OPTOUT = "1";
    DOTNET_NOLOGO = "1";
  };

  scripts.verify.exec = ''
    set -euo pipefail

    DOTNET_PROCESSOR_COUNT=1 dotnet build EffectSystem.slnx --no-restore

    for test_assembly in \
      tests/EffectSystem.Tests/bin/Debug/net10.0/EffectSystem.Tests.dll \
      tests/EffectSystem.Analyzers.Tests/bin/Debug/net10.0/EffectSystem.Analyzers.Tests.dll \
      tests/EffectSystem.Testing.Tests/bin/Debug/net10.0/EffectSystem.Testing.Tests.dll
    do
      dotnet "$test_assembly" --no-ansi --disable-logo --no-progress
    done

    # mutation testing は隣接 checkout の mutation-dotnet をゲートに使う
    dotnet build ../mutation-dotnet/Mutation.slnx --nologo --verbosity quiet
    dotnet ../mutation-dotnet/src/Mutation.Cli/bin/Debug/net10.0/Mutation.Cli.dll run \
      --project src/EffectSystem/EffectSystem.csproj \
      --test-project tests/EffectSystem.Tests/EffectSystem.Tests.csproj \
      --output .mutation-output --with-baseline --break-at 60 \
      --ignore-methods ConfigureAwait
  '';
}
