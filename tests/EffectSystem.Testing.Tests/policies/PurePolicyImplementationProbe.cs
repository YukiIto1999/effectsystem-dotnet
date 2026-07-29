namespace EffectSystem.Testing.Tests.Policies;

/// <summary>純粋方針 implementer assembly の probe 面</summary>
internal enum PurePolicyImplementationProbe
{
    Normal,
    ImpureClass,
    ApplicationDerivedInterface,
    InfrastructureDerivedInterface,
    DomainDerivedContractWithMetadataFriend,
    ConstructedSurfaceInterfaces,
    ZeroArgumentCapabilityParameter,
}
