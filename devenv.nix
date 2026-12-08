{ pkgs, inputs, config, ... }:
{
  packages = [
    pkgs.dotnet-sdk_10
    pkgs.csharpier
    pkgs.nodejs_24
    pkgs.git
    pkgs.jq
    pkgs.coreutils
  ];

  env = {
    DOTNET_CLI_TELEMETRY_OPTOUT = "1";
    DOTNET_NOLOGO = "1";
    NX_DAEMON = "false";
    MUTATION_DOTNET_SOURCE = "${inputs.mutation-dotnet}";
    MUTATION_TYPEMODELING_SOURCE = "${inputs.mutation-dotnet-upstream}";
    MUTATION_TOOLS_ROOT = "${config.devenv.root}/.mutation-tools/${builtins.baseNameOf (toString inputs.mutation-dotnet)}-${builtins.baseNameOf (toString inputs.mutation-dotnet-upstream)}";
  };
}
