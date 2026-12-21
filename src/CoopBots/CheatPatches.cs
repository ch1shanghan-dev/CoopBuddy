using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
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
    // User-picked pool. IDs resolved against the game's zh_CN title table, so
    // the Chinese names map 1:1 to ModelDb relic entries. Mixed combat and
    // pickup-time effects on purpose; see README for the risk notes.
    internal static readonly string[] RelicPool =
    [
        "MINIATURE_TENT",   // 微型帐篷
        "DRAGON_FRUIT",     // 火龙果
        "BIZARRE_LAMP",     // 奇怪的灯
        "MEMBERSHIP_CARD",  // 会员卡
        "TOOLBOX",          // 工具箱
        "MOLTEN_EGG",       // 熔火之蛋
        "TOXIC_EGG",        // 毒素之蛋
        "ICE_CREAM",        // 冰淇淋
        "SHOVEL",           // 铲子
        "FROZEN_EGG",       // 冻结之蛋
        "GAMBLING_CHIP",    // 赌博筹码
        "VEXING_PUZZLEBOX", // 烦人机关盒
        "STURDY_CLAMP",     // 坚固钳子
        "STONE_CALENDAR",   // 历石
        "DEMON_TONGUE",     // 恶魔之舌
        "DOWSING_ROD",      // 寻龙尺
        "SAND_CASTLE",      // 沙堡
        "ARCHAIC_TOOTH",    // 古老牙齿
        "NUTRITIOUS_SOUP",  // 营养汤
        "GLITTER",          // 亮片
        "WAR_HAMMER",       // 战锤
        "BLACK_STAR",       // 黑星
        "RUNIC_PYRAMID",    // 符文金字塔
        "PANDORAS_BOX",     // 潘多拉魔盒
    ];

    private static RunState? lastRun;
    private static readonly Dictionary<ulong, string> Targets = new();
    private static readonly Dictionary<ulong, DateTime> LastAttemptUtc = new();
    private const double RetrySeconds = 0.5;

    private static DateTime _nextScanUtc = DateTime.MinValue;

    internal static void Tick(RunManager manager, RunState state)
    {
        if (!ReferenceEquals(lastRun, state))
        {
            lastRun = state;
            Targets.Clear();
            LastAttemptUtc.Clear();
            _nextScanUtc = DateTime.MinValue;
        }
        // Multiplayer throttles this to 4 Hz: the target list is fixed for the
        // run and the per-player relic scan does not need 60 Hz on every peer.
        if (DateTime.UtcNow < _nextScanUtc) return;
        _nextScanUtc = DateTime.UtcNow.AddMilliseconds(250);

        var bots = state.Players
            .Where(candidate => BotRegistry.IsCheated(candidate.NetId) && candidate.Creature is not null)
            .OrderBy(candidate => candidate.NetId)
            .ToList();
        if (bots.Count == 0) return;

        if (Targets.Count != bots.Count || bots.Any(bot => !Targets.ContainsKey(bot.NetId)))
            BuildTargets(bots, state);

        foreach (var player in bots)
        {
            if (!Targets.TryGetValue(player.NetId, out var id)) continue;

            // Idempotent convergence: the game's opening PlayerData sync can
            // overwrite an early local grant on the host (observed: host called
            // RelicCmd.Obtain before "All player data received" and lost the
            // relic, while the client kept it). All peers compute the same
            // target from (run seed, bot NetId); any peer missing it re-grants.
            if (player.Relics.Any(relic => relic.Id.Entry == id))
                continue;
            if (LastAttemptUtc.TryGetValue(player.NetId, out var last)
                && (DateTime.UtcNow - last).TotalSeconds < RetrySeconds)
                continue;
            LastAttemptUtc[player.NetId] = DateTime.UtcNow;

            var model = ModelDb.AllRelics.FirstOrDefault(relic => relic.Id.Entry == id);
            if (model is null)
            {
                Log.Warn($"CoopBuddy cheat relic not found: {id}");
                continue;
            }
            _ = RelicCmd.Obtain(model.ToMutable(), player, -1);
            Log.Info($"CoopBuddy cheat: {BotRegistry.DisplayName(player.NetId)} obtained {id}");
        }
    }

    private static ulong RunSalt(RunState state)
    {
        string? seed = null;
        try { seed = state.Rng?.StringSeed; }
        catch { /* no seed available: fall back to the NetId-only pick */ }
        if (string.IsNullOrEmpty(seed)) return 0;
        ulong h = 14695981039346656037UL; // FNV-1a offset basis
        foreach (var c in seed)
        {
            h ^= c;
            h *= 1099511628211UL;
        }
        h ^= h >> 33;
        return h;
    }

    private static void BuildTargets(IReadOnlyList<Player> bots, RunState state)
    {
        Targets.Clear();
        LastAttemptUtc.Clear();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var salt = RunSalt(state);
        foreach (var player in bots)
        {
            ulong h = player.NetId ^ salt;
            h ^= h >> 33;
            h *= 0xff51afd7ed558ccdUL;
            h ^= h >> 33;
            var start = (int)(h % (ulong)RelicPool.Length);

            var owned = player.Relics.Select(relic => relic.Id.Entry)
                .ToHashSet(StringComparer.Ordinal);
            string? chosen = null;
            for (var step = 0; step < RelicPool.Length; step++)
            {
                var candidate = RelicPool[(start + step) % RelicPool.Length];
                if (taken.Contains(candidate) || owned.Contains(candidate)) continue;
                chosen = candidate;
                break;
            }
            if (chosen is null) continue;
            Targets[player.NetId] = chosen;
            taken.Add(chosen);
        }
    }
}

/// <summary>
/// CoopBuddy-only Cheated tier starting baseline: +1 max energy, +2 potion
/// slots and 5x starting gold. Written through the game's own mutable state on
/// every peer (Player.MaxEnergy / Player.AddToMaxPotionCount / Player.Gold) so
/// the combat hook, the reward forecast and the simulator all read the same
/// values without side-channel patches. Each guard is a no-op once a save
/// already carries the upgraded value, so reloading cannot stack the bonuses.
/// </summary>
internal static class CheatBaseline
{
    internal const int BaseMaxEnergy = 3;
    internal const int BasePotionSlots = 3;
    internal const int BaseStartingGold = 99;
    internal const int ExtraEnergy = 1;
    internal const int ExtraPotionSlots = 2;
    internal const int GoldMultiplier = 5;

    /// <summary>
    /// Applied at Player construction / deserialization, not per frame. Both the
    /// host and every client build bot Player objects from the same run data or
    /// the same serialized state, so the boosted values are present from birth
    /// and every later sync carries the same numbers. Guards make the call
    /// idempotent: a state that already carries the bonus (serialized from the
    /// host, or loaded from a newer save) is left untouched and never stacks.
    /// </summary>
    internal static void Apply(Player player)
    {
        if (player is null || !BotRegistry.IsCheated(player.NetId)) return;
        var changed = false;

        if (player.MaxEnergy <= BaseMaxEnergy)
        {
            player.MaxEnergy = BaseMaxEnergy + ExtraEnergy;
            changed = true;
        }

        if (player.MaxPotionCount <= BasePotionSlots)
        {
            player.AddToMaxPotionCount(ExtraPotionSlots);
            changed = true;
        }

        if (player.Gold == BaseStartingGold)
        {
            player.Gold = BaseStartingGold * GoldMultiplier;
            changed = true;
        }

        if (changed)
        {
            Log.Info($"CoopBuddy cheat: {BotRegistry.DisplayName(player.NetId)} baseline "
                + $"energy={player.MaxEnergy}, potionSlots={player.MaxPotionCount}, gold={player.Gold}");
        }
    }
}

[HarmonyPatch]
internal static class CheatBaselineCtorPatch
{
    // Player has both a parameterless constructor and the full run-data one.
    // Patch every constructor so whichever path creates the player gets the
    // baseline; the guards make double application impossible.
    private static IEnumerable<MethodBase> TargetMethods() =>
        typeof(Player).GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static void Postfix(Player __instance) => CheatBaseline.Apply(__instance);
}

[HarmonyPatch(typeof(Player), nameof(Player.FromSerializable))]
internal static class CheatBaselineLoadPatch
{
    private static void Postfix(Player __result)
    {
        if (__result is not null) CheatBaseline.Apply(__result);
    }
}

[HarmonyPatch(typeof(Player), nameof(Player.SyncWithSerializedPlayer))]
internal static class CheatBaselineSyncPatch
{
    private static void Postfix(Player __instance) => CheatBaseline.Apply(__instance);
}

/// <summary>
/// Forced potion reward for Cheated bots, implemented at the same hook the game
/// and the reward predictor both consult. That keeps live rolls and the
/// simulator's forecast identical without touching any relic.
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.ShouldForcePotionReward))]
internal static class BotForcePotionRewardPatch
{
    private static void Postfix(Player player, ref bool __result)
    {
        if (!__result && BotRegistry.IsCheated(player.NetId))
            __result = true;
    }
}

/// <summary>
/// Drive the deterministic relic grant and potion-slot grant from the existing
/// per-frame bot tick.
/// </summary>
[HarmonyPatch(typeof(NRun), nameof(NRun._Process))]
internal static class CheatBuffTickPatch
{
    private static void Postfix()
    {
        var manager = RunManager.Instance;
        if (!manager.IsInProgress) return;
        var state = manager.DebugOnlyGetState();
        if (state is null) return;
        CheatBuffs.Tick(manager, state);
    }
}
