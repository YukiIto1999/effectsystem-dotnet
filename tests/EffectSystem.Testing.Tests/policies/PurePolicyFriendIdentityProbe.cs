using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using TypeModeling.Testing.Closure;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>friend identity の solution 閉包 probe</summary>
internal static class PurePolicyFriendIdentityProbe
{
    internal const string ContractKey = "Probe.Policy.StrongContracts::Probe.Domain.IStrongPolicy";
    internal const string UnsignedContractKey =
        "Probe.Policy.UnsignedContracts::Probe.Domain.IUnsignedPolicy";

    internal static LoadedSolutionClosure CreateWithMismatchedFriendKey()
    {
        var contractKey = StrongNameKey();
        var friendKey = (byte[])contractKey.Clone();
        friendKey[^1] ^= byte.MaxValue;
        var friendIdentity =
            $"Probe.Policy.StrongFriend, PublicKey={Convert.ToHexString(contractKey)}";
        var contractAssembly = DynamicAssembly("Probe.Policy.StrongContracts", contractKey);
        contractAssembly.SetCustomAttribute(
            new CustomAttributeBuilder(
                typeof(InternalsVisibleToAttribute).GetConstructor([typeof(string)])
                    ?? throw new InvalidOperationException("IVT constructor がない"),
                [friendIdentity]
            )
        );
        var module = contractAssembly.DefineDynamicModule("Contracts");
        var contractType = module
            .DefineType(
                "Probe.Domain.IStrongPolicy",
                TypeAttributes.Interface | TypeAttributes.Abstract
            )
            .DefinePolicyMethod()
            .CreateType();
        var friendAssembly = DynamicAssembly("Probe.Policy.StrongFriend", friendKey);
        var friendType = friendAssembly
            .DefineDynamicModule("Friend")
            .DefineType("Probe.Friend.Marker")
            .CreateType();
        var projects = new[] { Project(contractType.Assembly), Project(friendType.Assembly) };
        return new LoadedSolutionClosure(
            projects.Select(project => project.ProjectPath).ToArray(),
            projects,
            [contractType]
        );
    }

    internal static LoadedSolutionClosure CreateUnsignedOwnerWithSignedFriend()
    {
        var contractAssembly = DynamicAssembly("Probe.Policy.UnsignedContracts");
        contractAssembly.SetCustomAttribute(
            new CustomAttributeBuilder(
                typeof(InternalsVisibleToAttribute).GetConstructor([typeof(string)])
                    ?? throw new InvalidOperationException("IVT constructor がない"),
                ["Probe.Policy.SignedFriend"]
            )
        );
        var contractType = contractAssembly
            .DefineDynamicModule("Contracts")
            .DefineType(
                "Probe.Domain.IUnsignedPolicy",
                TypeAttributes.Interface | TypeAttributes.Abstract
            )
            .DefinePolicyMethod()
            .CreateType();
        var friendType = DynamicAssembly("Probe.Policy.SignedFriend", StrongNameKey())
            .DefineDynamicModule("Friend")
            .DefineType("Probe.Friend.Marker")
            .CreateType();
        var projects = new[] { Project(contractType.Assembly), Project(friendType.Assembly) };
        return new LoadedSolutionClosure(
            projects.Select(project => project.ProjectPath).ToArray(),
            projects,
            [contractType]
        );
    }

    private static AssemblyBuilder DynamicAssembly(string name, byte[]? publicKey = null)
    {
        var identity = new AssemblyName(name);
        if (publicKey is not null)
            identity.SetPublicKey(publicKey);
        return AssemblyBuilder.DefineDynamicAssembly(identity, AssemblyBuilderAccess.RunAndCollect);
    }

    private static LoadedSolutionProject Project(Assembly assembly)
    {
        var name =
            assembly.GetName().Name
            ?? throw new InvalidOperationException("probe assembly 名がない");
        return new LoadedSolutionProject(
            $"src/{name}/{name}.csproj",
            name,
            $"{name}.dll",
            assembly.ManifestModule.ModuleVersionId,
            assembly
        );
    }

    private static byte[] StrongNameKey() =>
        typeof(object).Assembly.GetName().GetPublicKey() is { Length: > 0 } key
            ? key
            : throw new InvalidOperationException("runtime public key がない");

    private static TypeBuilder DefinePolicyMethod(this TypeBuilder type)
    {
        type.DefineMethod(
            "Map",
            MethodAttributes.Public
                | MethodAttributes.Abstract
                | MethodAttributes.Virtual
                | MethodAttributes.NewSlot
                | MethodAttributes.HideBySig,
            typeof(int),
            [typeof(int)]
        );
        return type;
    }
}
