using System.Reflection;
using System.Runtime.CompilerServices;
using EffectSystem.Testing.Policies;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>friend assembly の完全 identity 閉包</summary>
public sealed class PurePolicyFriendIdentityConformanceTests
{
    /// <summary>署名 owner は friend の完全公開鍵を候補 assembly と照合すること</summary>
    [Test]
    public async Task Signed_friend_requires_the_exact_full_public_key()
    {
        var key = StrongNameKey();
        var otherKey = (byte[])key.Clone();
        otherKey[^1] ^= byte.MaxValue;
        var owner = Identity("Probe.Owner", key);
        var exactFriend = Identity("Probe.Friend", key);

        await Assert
            .That(FriendAssemblyIdentity.Matches(owner, exactFriend, Identity("Probe.Friend", key)))
            .IsTrue();
        await Assert
            .That(
                FriendAssemblyIdentity.Matches(
                    owner,
                    exactFriend,
                    Identity("Probe.Friend", otherKey)
                )
            )
            .IsFalse();
        await Assert
            .That(
                FriendAssemblyIdentity.Matches(
                    owner,
                    new AssemblyName("Probe.Friend"),
                    Identity("Probe.Friend", key)
                )
            )
            .IsFalse();
    }

    /// <summary>unsigned friend は候補の署名を問わず単純名で照合すること</summary>
    [Test]
    public async Task Unsigned_friend_uses_simple_name_and_rejects_qualified_identities()
    {
        var owner = new AssemblyName("Probe.Owner");
        var unsignedFriend = new AssemblyName("Probe.Friend");
        var key = StrongNameKey();

        await Assert
            .That(
                FriendAssemblyIdentity.Matches(
                    owner,
                    unsignedFriend,
                    new AssemblyName("Probe.Friend")
                )
            )
            .IsTrue();
        await Assert
            .That(
                FriendAssemblyIdentity.Matches(owner, unsignedFriend, Identity("Probe.Friend", key))
            )
            .IsTrue();
        await Assert
            .That(
                FriendAssemblyIdentity.Matches(
                    owner,
                    new AssemblyName("Probe.Friend, Version=1.0.0.0"),
                    new AssemblyName("Probe.Friend")
                )
            )
            .IsFalse();
        await Assert
            .That(
                FriendAssemblyIdentity.Matches(
                    owner,
                    new AssemblyName("Probe.Friend, Culture=neutral"),
                    new AssemblyName("Probe.Friend")
                )
            )
            .IsFalse();
        await Assert
            .That(
                FriendAssemblyIdentity.Matches(
                    owner,
                    new AssemblyName("Probe.Friend, PublicKeyToken=b03f5f7f11d50a3a"),
                    new AssemblyName("Probe.Friend")
                )
            )
            .IsFalse();
        await Assert
            .That(
                FriendAssemblyIdentity.MatchesDeclaration(
                    owner,
                    "Probe.Friend, PublicKeyToken=null",
                    new AssemblyName("Probe.Friend")
                )
            )
            .IsFalse();
    }

    /// <summary>unsigned owner の単純名 IVT は signed project を閉包内とみなすこと</summary>
    [Test]
    public async Task Contract_violations_accept_signed_project_for_unsigned_friend_reference()
    {
        var closure = PurePolicyFriendIdentityProbe.CreateUnsignedOwnerWithSignedFriend();
        var contract = closure.Projects.Single(project =>
            project.AssemblyName == "Probe.Policy.UnsignedContracts"
        );
        var friend = closure.Projects.Single(project =>
            project.AssemblyName == "Probe.Policy.SignedFriend"
        );
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [PurePolicyFriendIdentityProbe.UnsignedContractKey] = "unsigned owner の値変換方針",
        };

        var violations = PurePolicyConformance.ContractViolations(closure, ledger);

        await Assert
            .That(contract.Assembly.GetName().GetPublicKey() is not { Length: > 0 })
            .IsTrue();
        await Assert.That(friend.Assembly.GetName().GetPublicKey() is { Length: > 0 }).IsTrue();
        await Assert.That(violations).IsEmpty();
    }

    /// <summary>同じ単純名でも公開鍵が異なる friend project の拒否</summary>
    [Test]
    public async Task Contract_violations_reject_friend_with_mismatched_full_public_key()
    {
        var closure = PurePolicyFriendIdentityProbe.CreateWithMismatchedFriendKey();
        var ledger = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [PurePolicyFriendIdentityProbe.ContractKey] = "strong-named 値変換方針",
        };
        var contractAssembly = closure
            .Projects.Single(project => project.AssemblyName == "Probe.Policy.StrongContracts")
            .Assembly;
        var candidateIdentity = closure
            .Projects.Single(project => project.AssemblyName == "Probe.Policy.StrongFriend")
            .Assembly.GetName();
        var declaredIdentity = new AssemblyName(
            contractAssembly.GetCustomAttribute<InternalsVisibleToAttribute>()?.AssemblyName
                ?? throw new InvalidOperationException("friend identity がない")
        );
        var scan = PurePolicyContractScanner.Scan(closure);

        var violations = PurePolicyConformance.ContractViolations(closure, ledger);

        await Assert.That(declaredIdentity.Name).IsEqualTo(candidateIdentity.Name);
        await Assert
            .That(declaredIdentity.GetPublicKey()!.SequenceEqual(candidateIdentity.GetPublicKey()!))
            .IsFalse();
        await Assert
            .That(scan.Contracts.Select(contract => contract.Key))
            .IsEquivalentTo([PurePolicyFriendIdentityProbe.ContractKey]);
        await Assert
            .That(
                scan.Violations.Any(violation =>
                    violation.Contains("Probe.Policy.StrongFriend", StringComparison.Ordinal)
                )
            )
            .IsTrue();
        await Assert
            .That(
                violations.Any(violation =>
                    violation.Contains("Probe.Policy.StrongFriend", StringComparison.Ordinal)
                    && violation.Contains("閉包外", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    private static AssemblyName Identity(string name, byte[] publicKey)
    {
        var identity = new AssemblyName(name);
        identity.SetPublicKey(publicKey);
        return identity;
    }

    private static byte[] StrongNameKey() =>
        typeof(object).Assembly.GetName().GetPublicKey() is { Length: > 0 } key
            ? key
            : throw new InvalidOperationException("runtime public key がない");
}
