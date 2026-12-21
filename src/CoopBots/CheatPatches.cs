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

    private static readonly HashSet<ulong> Granted = [];
    private static readonly HashSet<string> GrantedRelicIds = new(StringComparer.Ordinal);
    private static RunState? lastRun;

    internal static void Tick(RunManager manager, RunState state)
    {
        if (!ReferenceEquals(lastRun, state))
        {
            lastRun = state;
            Granted.Clear();
            GrantedRelicIds.Clear();
        }
        // CoopBuddy: every peer grants the SAME deterministic relic locally.
        // Calling RelicCmd.Obtain only on the host did not replicate to clients
        // (it is not inside a synchronized action), which made bot relic lists
        // diverge. Every peer derives the same pick from (run seed, bot NetId),
        // so running it on all peers converges without a network message.
        foreach (var player in state.Players.OrderBy(candidate => candidate.NetId))
        {
            if (!BotRegistry.IsCheated(player.NetId) || player.Creature is null) continue;
            if (!Granted.Add(player.NetId)) continue;
            GrantRelic(player, state);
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

    private static void GrantRelic(Player player, RunState state)
    {
        // Mix the current RUN's seed with the seat NetId: the NetId alone is
        // constant for a seat (difficulty/serial/slot), which handed every new
        // run the exact same relic. The run seed is shared by every peer, so
        // the pick still matches once per run without a network message.
        ulong h = player.NetId ^ RunSalt(state);
        h ^= h >> 33;
        h *= 0xff51afd7ed558ccdUL;
        h ^= h >> 33;
        var start = (int)(h % (ulong)RelicPool.Length);

        // Pickup-time relics can be granted again by the game but a second
        // Pandora's Box / Archaic Tooth would rewrite the deck twice. Skip
        // anything the seat already owns and anything already handed to another
        // cheated seat this run; probing order is deterministic too.
        var owned = player.Relics.Select(r => r.Id.Entry)
            .ToHashSet(StringComparer.Ordinal);
        string? id = null;
        for (var step = 0; step < RelicPool.Length; step++)
        {
            var candidate = RelicPool[(start + step) % RelicPool.Length];
            if (owned.Contains(candidate) || GrantedRelicIds.Contains(candidate)) continue;
            id = candidate;
            break;
        }
        if (id is null) return;
        GrantedRelicIds.Add(id);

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

    private static RunState? lastRun;
    private static readonly Dictionary<ulong, int> PotionTargets = new();
    private static readonly HashSet<ulong> GoldDone = [];

    internal static void Tick(RunState state)
    {
        if (!ReferenceEquals(lastRun, state))
        {
            lastRun = state;
            PotionTargets.Clear();
            GoldDone.Clear();
        }

        foreach (var player in state.Players.OrderBy(candidate => candidate.NetId))
        {
            if (!BotRegistry.IsCheated(player.NetId) || player.Creature is null) continue;

            var changed = false;
            var beforeEnergy = player.MaxEnergy;
            var beforePotions = player.MaxPotionCount;
            var beforeGold = player.Gold;

            // Re-assert every frame while the synced state sits at base. The
            // host and client apply this at different moments during run start,
            // and the game's player-state sync can overwrite one side's early
            // write with the other side's not-yet-boosted value. A one-shot
            // "Applied" guard left those two sides permanently different (the
            // exact divergence RitsuLib reported at Neow/act transitions).
            if (player.MaxEnergy <= BaseMaxEnergy)
                player.MaxEnergy = BaseMaxEnergy + ExtraEnergy;

            // Target = first observed slot count + 2 (2 -> 4 on the current
            // build, 3 -> 5 under effects that add a base slot). Only top up
            // when a sync overwrite drops it below target; never stacks.
            if (!PotionTargets.TryGetValue(player.NetId, out var potionTarget))
            {
                potionTarget = player.MaxPotionCount <= BasePotionSlots
                    ? player.MaxPotionCount + ExtraPotionSlots
                    : player.MaxPotionCount;
                PotionTargets[player.NetId] = potionTarget;
            }
            if (player.MaxPotionCount < potionTarget)
                player.AddToMaxPotionCount(potionTarget - player.MaxPotionCount);

            // Starting gold: keep bumping base 99 -> 495 until some other value
            // appears (reward/shop/event). If a sync resets 495 back to 99 before
            // that, the next frame restores it on both peers.
            if (!GoldDone.Contains(player.NetId))
            {
                if (player.Gold == BaseStartingGold)
                    player.Gold = BaseStartingGold * GoldMultiplier;
                else if (player.Gold != BaseStartingGold * GoldMultiplier)
                    GoldDone.Add(player.NetId);
            }

            changed = beforeEnergy != player.MaxEnergy
                || beforePotions != player.MaxPotionCount
                || beforeGold != player.Gold;
            if (changed)
            {
                Log.Info($"CoopBuddy cheat: {BotRegistry.DisplayName(player.NetId)} baseline "
                    + $"energy={player.MaxEnergy}, potionSlots={player.MaxPotionCount}, gold={player.Gold}");
            }
        }
    }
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
        CheatBaseline.Tick(state);
        CheatBuffs.Tick(manager, state);
    }
}
