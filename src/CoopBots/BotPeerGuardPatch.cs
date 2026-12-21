using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Transport.Steam;

namespace CoopBots;

/// <summary>
/// CoopBuddy bots are synthetic lobby entries with no Steam connection. Other
/// mods that iterate the lobby roster (RitsuLib's net-checksum join handshake
/// is one) sometimes try to send a message to every player id, including bots.
/// SteamHost then throws "Could not find connection for peer &lt;bot id&gt;",
/// which disconnects the real client that just tried to join. Dropping sends
/// addressed to synthetic bot ids is always correct: bots never receive network
/// traffic, they are driven locally from the shared run state.
/// </summary>
[HarmonyPatch(typeof(SteamHost), nameof(SteamHost.SendMessageToClient))]
internal static class BotPeerSendGuardPatch
{
    private static bool Prefix(ulong peerId)
    {
        if (!BotRegistry.IsBot(peerId))
            return true;

        BotPeerSendGuardPatch.LogDropped(peerId);
        return false;
    }

    private static readonly HashSet<ulong> Warned = [];

    private static void LogDropped(ulong peerId)
    {
        lock (Warned)
        {
            if (!Warned.Add(peerId))
                return;
        }
        MegaCrit.Sts2.Core.Logging.Log.Info(
            $"CoopBuddy: dropped outbound packet to synthetic bot peer {peerId} (bots have no connection).");
    }
}
