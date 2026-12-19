using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;

namespace CoopBots;

/// <summary>
/// CoopBuddy-only Cheated tier buffs, alongside the existing 5x gold.
/// Everything here is cosmetic to the network protocol: the flags already live
/// in the synthetic NetId, so every peer derives the same rules without a new
/// sync message. Random relics use a deterministic NetId hash so all clients
/// pick the SAME relic, and the actual grant goes through the native
/// RelicCmd.Obtain so the game replicates it normally.
/// </summary>
internal static class CheatBuffs
{
    // Strong, broadly-useful, shared-pool relics. Kept small and explicit:
    // a random pool-wide draw could hand a seat a character-locked relic the
    // simulator has no mirror for, which would desync predictions.
    private static readonly string[] RelicPool =
    [
        "ICE_CREAM",       // carry energy across turns
        "POTION_BELT",     // +1 potion slot
        "FROZEN_EGG",      // upgrade acquired powers
        "BAG_OF_PREPARATION",
        "RING_OF_THE_SNAKE",
        "ORICHALCUM",      // start combat with +1 strength
        "ANCHOR",          // 10 block turn 1
        "PENNANT",         // powered-up first turn
        "LANTERN",         // +1 energy turn 1
        "COFFEE_DRIP",     // +1 energy each turn, -1 max HP (offset by the +1 cap)
    ];

    private static readonly HashSet<ulong> Granted = [];
    private static RunState? lastRun;

    internal static void Tick(RunManager manager, RunState state)
    {
        if (!ReferenceEquals(lastRun, state))
        {
            lastRun = state;
            Granted.Clear();
        }
        // Only the submitting peer issues the native grant command; every other
        // client receives it through the normal synchronizer.
        if (!RunAuthority.IsSubmittingPeer(manager)) return;
        foreach (var player in state.Players)
        {
            if (!BotRegistry.IsCheated(player.NetId) || player.Creature is null) continue;
            if (!Granted.Add(player.NetId)) continue;
            GrantRelic(player);
        }
    }

    private static void GrantRelic(Player player)
    {
        // Deterministic per-seat choice: same NetId -> same index on every peer.
        var index = (int)((player.NetId >> 8) & 0xFF) % RelicPool.Length;
        var id = RelicPool[index];
        var relic = ModelDb.AllRelics.FirstOrDefault(r => r.Id.Entry == id);
        if (relic is null)
        {
            Log.Warn($"CoopBuddy cheat relic not found: {id}");
            return;
        }
        _ = RelicCmd.Obtain(relic.ToMutable(), player, -1);
        Log.Info($"CoopBuddy cheat: {BotRegistry.DisplayName(player.NetId)} obtained {id}");
    }
}

/// <summary>
/// +1 max energy on the live board for Cheated seats. Mirrored in the simulator
/// by CheatResolvers.MaxEnergyBonus (installed in ModEntry.RegisterKernelHooks).
/// Patching PlayerCombatState.get_MaxEnergy (NOT Player.MaxEnergy) means the
/// base character value is untouched: no stacking across save/load.
/// </summary>
[HarmonyPatch(typeof(PlayerCombatState), "get_MaxEnergy")]
internal static class BotMaxEnergyPatch
{
    private static void Postfix(PlayerCombatState __instance, ref int __result)
    {
        var playerField = AccessTools.Field(typeof(PlayerCombatState), "_player");
        if (playerField?.GetValue(__instance) is not Player player) return;
        if (BotRegistry.IsCheated(player.NetId)) __result += 1;
    }
}

/// <summary>
/// Drive the deterministic relic grant from the existing per-frame bot tick.
/// </summary>
[HarmonyPatch(typeof(NRun), nameof(NRun._Process))]
internal static class CheatBuffTickPatch
{
    private static void Postfix()
    {
        var manager = RunManager.Instance;
        if (!manager.IsInProgress) return;
        var state = manager.DebugOnlyGetState();
        if (state is not null) CheatBuffs.Tick(manager, state);
    }
}
