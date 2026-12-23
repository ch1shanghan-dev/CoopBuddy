using System.Reflection;
using CoopBots.Kernel.Vendor;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;

/// <summary>
/// Regression for the 2026-12-24 live deadlock: DevotedSculptor._ritualGain is a
/// public static const int. Instance-only reflection threw MissingMemberException
/// from BotSingleCardSelectPatch.Prefix inside CombatManager.SetupPlayerTurn, so
/// the awaited CardSelectCmd task never completed (cards visible, no End Turn).
/// </summary>
internal static class MonsterStaticMemberScenarios
{
    public static void Run()
    {
        var type = typeof(DevotedSculptor);
        const string name = "_ritualGain";
        var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Static
            | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Expected game field {type.Name}.{name} to exist.");
        if (!field.IsStatic || !field.IsLiteral)
            throw new InvalidOperationException($"{type.Name}.{name} must be a static literal, got static={field.IsStatic} literal={field.IsLiteral}.");

        var gain = (int)(field.GetValue(null) ?? throw new InvalidOperationException("Null literal value."));
        // The reader only needs the concrete runtime type; avoid ModelDb setup
        // so this gate stays a fast, self-contained console check.
        var monster = (DevotedSculptor)System.Runtime.CompilerServices.RuntimeHelpers
            .GetUninitializedObject(type);
        var read = MonsterValueReader.ReadInt(monster, name);
        if (read != gain)
            throw new InvalidOperationException($"MonsterValueReader.ReadInt returned {read}, expected {gain}.");
        var fromStaticValues = MonsterMoveEffects.CaptureStaticIntValues(monster);
        if (!fromStaticValues.TryGetValue(name, out var captured) || captured != gain)
            throw new InvalidOperationException($"CaptureStaticIntValues missed {name}: got {captured}, expected {gain}.");

        // A genuinely missing member must still throw from the reader itself;
        // the containment happens at CaptureStaticIntValues / the choice prefix.
        var missing = false;
        try { MonsterValueReader.ReadInt(monster, "NoSuchMemberForRegression"); }
        catch (MissingMemberException) { missing = true; }
        if (!missing) throw new InvalidOperationException("MonsterValueReader must reject unknown members.");

        Console.WriteLine($"PASS monster-static-member: {type.Name}.{name}={gain} read via static literal reflection.");
    }
}
