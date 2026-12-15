using System.Reflection;

namespace EffectSystem.Testing.Policies;

/// <summary>CLR の friend assembly identity 規則</summary>
internal static class FriendAssemblyIdentity
{
    /// <summary>IVT 文字列が CLR の friend assembly 規則を満たすかの判定</summary>
    internal static bool MatchesDeclaration(
        AssemblyName owner,
        string declaration,
        AssemblyName candidate
    ) =>
        !DeclaresQualifier(declaration, "PublicKeyToken")
        && Matches(owner, new AssemblyName(declaration), candidate);

    /// <summary>friend 宣言が owner と候補 assembly の署名条件を満たすかの判定</summary>
    internal static bool Matches(AssemblyName owner, AssemblyName friend, AssemblyName candidate)
    {
        if (
            !string.Equals(friend.Name, candidate.Name, StringComparison.OrdinalIgnoreCase)
            || friend.Version is not null
            || friend.CultureName is not null
        )
        {
            return false;
        }

        var friendKey = friend.GetPublicKey();
        if (HasStrongName(owner))
        {
            return friendKey is { Length: > 0 }
                && candidate.GetPublicKey() is { Length: > 0 } candidateKey
                && friendKey.AsSpan().SequenceEqual(candidateKey);
        }

        return friendKey is not { Length: > 0 }
            && friend.GetPublicKeyToken() is not { Length: > 0 };
    }

    private static bool HasStrongName(AssemblyName identity) =>
        identity.GetPublicKey() is { Length: > 0 }
        || identity.GetPublicKeyToken() is { Length: > 0 };

    private static bool DeclaresQualifier(string declaration, string qualifier) =>
        declaration
            .Split(',')
            .Skip(1)
            .Any(component =>
                string.Equals(
                    component.Split('=', 2)[0].Trim(),
                    qualifier,
                    StringComparison.OrdinalIgnoreCase
                )
            );
}
