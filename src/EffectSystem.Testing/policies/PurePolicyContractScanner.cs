using System.Reflection;
using System.Runtime.CompilerServices;
using EffectSystem.Testing.Scanning;
using TypeModeling.Testing.Closure;

namespace EffectSystem.Testing.Policies;

/// <summary>solution 閉包の純粋方針 contract と implementer の走査</summary>
internal static class PurePolicyContractScanner
{
    private static readonly HashSet<string> EmptyNamespaces = [];

    /// <summary>contract、friend assembly、implementer の閉包走査</summary>
    internal static PurePolicyContractScan Scan(LoadedSolutionClosure closure)
    {
        var projectsByAssembly = closure.Projects
            .GroupBy(
                project => project.Assembly.GetName().Name ??
                    project.AssemblyName,
                StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.ToArray(),
                StringComparer.OrdinalIgnoreCase);
        var sourceAssemblies = closure.Projects
            .Select(project => project.Assembly)
            .ToHashSet();
        var facts = new ReflectionPurePolicyFacts(sourceAssemblies);
        var contracts = closure.ReflectionTypes
            .Where(facts.IsPurePolicy)
            .Select(type => new PurePolicyContract(
                type,
                PurePolicyLedgerKey.Contract(type)))
            .DistinctBy(contract => contract.Key)
            .OrderBy(contract => contract.Key, StringComparer.Ordinal)
            .ToArray();
        var violations = new List<string>();

        foreach (var contract in contracts)
        {
            violations.AddRange(FriendViolations(
                contract,
                projectsByAssembly));
            violations.AddRange(ImplementerViolations(
                contract,
                closure.ReflectionTypes,
                projectsByAssembly,
                facts));
        }

        return new PurePolicyContractScan(
            contracts,
            closure.ReflectionTypes
                .Select(PurePolicyLedgerKey.Contract)
                .ToHashSet(StringComparer.Ordinal),
            Stable(violations));
    }

    private static IEnumerable<string> FriendViolations(
        PurePolicyContract contract,
        Dictionary<string, LoadedSolutionProject[]> projectsByAssembly) =>
        contract.Type.Assembly
            .GetCustomAttributes<InternalsVisibleToAttribute>()
            .Select(attribute => FriendViolation(
                contract,
                attribute.AssemblyName,
                projectsByAssembly))
            .OfType<string>();

    private static string? FriendViolation(
        PurePolicyContract contract,
        string friendIdentity,
        Dictionary<string, LoadedSolutionProject[]> projectsByAssembly)
    {
        AssemblyName friend;
        try
        {
            friend = new AssemblyName(friendIdentity);
        }
        catch (Exception exception)
        {
            return $"{contract.Key}: friend assembly identity を解釈できない " +
                $"({exception.GetType().Name})";
        }

        var friendName = friend.Name;
        var owner = contract.Type.Assembly.GetName();
        var matches = friendName is not null &&
            projectsByAssembly.TryGetValue(friendName, out var projects) &&
            projects.Any(project => FriendAssemblyIdentity.MatchesDeclaration(
                owner,
                friendIdentity,
                project.Assembly.GetName()));
        return !matches
            ? $"{contract.Key}: friend assembly {friendName ?? friendIdentity} が solution 閉包外"
            : null;
    }

    private static IEnumerable<string> ImplementerViolations(
        PurePolicyContract contract,
        IReadOnlyList<Type> reflectionTypes,
        Dictionary<string, LoadedSolutionProject[]> projectsByAssembly,
        ReflectionPurePolicyFacts facts)
    {
        foreach (var implementer in reflectionTypes.Where(type =>
                     Implements(type, contract.Type)))
        {
            var assemblyName = implementer.Assembly.GetName().Name ?? "<unknown>";
            var display = $"{assemblyName}::{implementer.FullName ?? implementer.Name}";
            if (!projectsByAssembly.ContainsKey(assemblyName))
            {
                yield return $"{contract.Key} <- {display}: implementer assembly が solution 閉包外";
                continue;
            }

            if (implementer.IsInterface)
            {
                if (!facts.IsPurePolicy(implementer))
                {
                    yield return $"{contract.Key} <- {display}: " +
                        "派生 interface が純粋方針 contract でない";
                }

                continue;
            }

            if (!PureCoreNamespacePolicy.Includes(
                    implementer.Namespace ?? string.Empty,
                    EmptyNamespaces))
            {
                yield return $"{contract.Key} <- {display}: implementer が純粋 namespace 外";
            }
        }
    }

    private static bool Implements(Type candidate, Type contract)
    {
        var definition = contract.IsGenericType
            ? contract.GetGenericTypeDefinition()
            : contract;
        return candidate.GetInterfaces().Any(inherited =>
            inherited == definition ||
            (inherited.IsGenericType &&
             inherited.GetGenericTypeDefinition() == definition));
    }

    private static string[] Stable(IEnumerable<string> violations) =>
        violations
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
}
