using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;

namespace CoopBots;

/// <summary>
/// Native co-op player rows (NMultiplayerPlayerState._Ready) set the nameplate
/// from PlatformUtil.GetPlayerNameRaw. That tiny method can be JIT-inlined at
/// the call site, bypassing our PlatformUtil prefix in some processes (seen on
/// the host: bots rendered as raw synthetic NetIds while the client showed
/// nicknames). Rewrite the nameplate directly after the native _Ready runs so
/// the row always shows the CoopBuddy nickname, independent of any other mod.
/// </summary>
[HarmonyPatch(typeof(NMultiplayerPlayerState), nameof(NMultiplayerPlayerState._Ready))]
internal static class NativeBotNameplatePatch
{
    private static readonly FieldInfo? NameplateField =
        AccessTools.Field(typeof(NMultiplayerPlayerState), "_nameplateLabel");
    private static readonly PropertyInfo? PlayerProperty =
        AccessTools.Property(typeof(NMultiplayerPlayerState), "Player");

    private static void Postfix(NMultiplayerPlayerState __instance)
    {
        try
        {
            var player = (PlayerProperty?.GetValue(__instance)
                ?? AccessTools.Field(typeof(NMultiplayerPlayerState), "<Player>k__BackingField")?.GetValue(__instance)) as Player;
            if (player is null || !BotRegistry.IsBot(player.NetId))
                return;

            var label = NameplateField?.GetValue(__instance);
            if (label is null)
                return;

            var setText = label.GetType().GetMethod("SetTextAutoSize", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null)
                ?? label.GetType().GetMethod("SetText", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null);
            setText?.Invoke(label, new object[] { BotRegistry.DisplayName(player.NetId) });
        }
        catch
        {
            // Cosmetic only; never break the native player row.
        }
    }
}
