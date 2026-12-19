using System.Reflection;
using CoopBots;
using MegaCrit.Sts2.Core.Models;

/// <summary>
/// Static gate for the CoopBuddy cheat relic pool. The ID list is read directly
/// from <see cref="CheatBuffs.RelicPool"/> so the gate and the shipped pool can
/// never drift apart. Asserts every ID maps to a concrete relic type and that the
/// list has no blanks or duplicates; prints type metadata for manual review.
///
/// What this CANNOT check: character/pool restrictions live only in the live
/// game's ModelDb dictionaries, not in type metadata, so they are out of scope
/// for an offline gate. This tool never calls ModelDb catalogs.
/// </summary>
internal static class RelicAuditScenarios
{
    private static string Pascal(string id)
        => string.Concat(id.Split('_').Select(p =>
            p.Length == 0 ? p : char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant()));

    internal static void Run()
    {
        string[] ids = CheatBuffs.RelicPool;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in ids)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidOperationException("RelicPool contains a blank ID.");
            if (!seen.Add(id))
                throw new InvalidOperationException($"RelicPool has a duplicate ID: {id}");
            if (!id.All(c => char.IsUpper(c) || c == '_'))
                throw new InvalidOperationException($"RelicPool ID is not UPPER_SNAKE: {id}");
        }
        Console.WriteLine($"[relic-audit] pool size: {ids.Length} (unique, well-formed)");

        var asm = typeof(ModelDb).Assembly;
        var baseType = asm.GetTypes().First(t => t.Name == "RelicModel");
        var relicTypes = asm.GetTypes()
            .Where(t => baseType.IsAssignableFrom(t) && !t.IsAbstract)
            .ToArray();

        int found = 0;
        foreach (string id in ids)
        {
            string wanted = Pascal(id);
            var type = relicTypes.FirstOrDefault(t =>
                t.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase));
            if (type is null)
                throw new InvalidOperationException(
                    $"[relic-audit] {id}: no concrete relic type named '{wanted}' in {asm.GetName().Name}.");
            found++;

            var attrs = type.GetCustomAttributesData()
                .Select(a => a.AttributeType.Name).ToArray();
            var members = type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic
                                          | BindingFlags.Instance | BindingFlags.Static
                                          | BindingFlags.DeclaredOnly)
                .Where(m => m.Name.Contains("Character", StringComparison.OrdinalIgnoreCase)
                         || m.Name.Contains("Creature", StringComparison.OrdinalIgnoreCase)
                         || m.Name.Contains("Owner", StringComparison.OrdinalIgnoreCase)
                         || m.Name.Contains("Pool", StringComparison.OrdinalIgnoreCase)
                         || m.Name.Contains("Restrict", StringComparison.OrdinalIgnoreCase))
                .Select(m => $"{m.MemberType}:{m.Name}");
            Console.WriteLine($"[relic-audit] {id} -> {type.FullName} "
                + $"attrs=[{string.Join(",", attrs)}] members=[{string.Join(",", members)}]");
        }

        if (found != ids.Length)
            throw new InvalidOperationException($"[relic-audit] resolved {found}/{ids.Length} relic types.");
        Console.WriteLine($"[relic-audit] PASS: all {found} IDs map to concrete relic types. "
            + "Character/pool restrictions are runtime-only and not covered offline.");
    }
}
