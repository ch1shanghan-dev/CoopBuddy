using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;

namespace CoopBots;

/// <summary>
/// ShowMore's teammate HUD resolves names through its own helper and falls back
/// to player.NetId.ToString() when the platform lookup doesn't yield a name.
/// In the game's host process that lookup can bypass our PlatformUtil prefix,
/// so bots showed as raw synthetic ids on the host while the vanilla HUD on the
/// client showed nicknames. Patch ShowMore's helper directly when ShowMore is
/// installed (optional, no compile-time dependency).
/// </summary>
internal static class ShowMoreNameBridge
{
    internal static void Install(Harmony harmony)
    {
        try
        {
            var type = AccessTools.TypeByName("CardReminder.Scripts.MultiplayerPlayerInfo");
            if (type is null) return;
            var target = AccessTools.Method(type, "GetPlayerDisplayName", new[] { typeof(Player) });
            if (target is null) return;
            var postfix = new HarmonyMethod(typeof(ShowMoreNameBridge)
                .GetMethod(nameof(Postfix), BindingFlags.NonPublic | BindingFlags.Static)!);
            harmony.Patch(target, postfix: postfix);
            MegaCrit.Sts2.Core.Logging.Log.Info("CoopBuddy: ShowMore teammate name bridge installed.");
        }
        catch (Exception ex)
        {
            MegaCrit.Sts2.Core.Logging.Log.Warn("CoopBuddy: ShowMore name bridge skipped: " + ex.Message);
        }
    }

    private static void Postfix(Player player, ref string __result)
    {
        try
        {
            if (player is not null && BotRegistry.IsBot(player.NetId))
                __result = BotRegistry.DisplayName(player.NetId);
        }
        catch
        {
            // Never break ShowMore's HUD over a cosmetic name.
        }
    }
}
