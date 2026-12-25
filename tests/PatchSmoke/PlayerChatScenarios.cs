using CoopBots;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

/// <summary>
/// Contract checks for the v0.17 typed chat: the text sanitizer (BBCode-safe,
/// single-line, 40-rune cap) and the message's display-only network shape.
/// </summary>
internal static class PlayerChatScenarios
{
    public static void Run()
    {
        static void Equal(string expected, string actual, string label)
        {
            if (expected != actual)
                throw new InvalidOperationException($"{label}: expected [{expected}], got [{actual}].");
        }

        Equal("", PlayerChat.Sanitize(null), "null");
        Equal("", PlayerChat.Sanitize("   \t\n "), "whitespace");
        Equal("color=redhi/color", PlayerChat.Sanitize("[color=red]hi[/color]"), "bbcode brackets stripped");
        Equal("a b", PlayerChat.Sanitize(" a\r\n\n\tb "), "control folded to single space");
        Equal("你好世界", PlayerChat.Sanitize("你好世界"), "cjk preserved");
        var capped = PlayerChat.Sanitize(new string('x', 60));
        if (capped.Length != PlayerChat.MaxLength || capped != new string('x', PlayerChat.MaxLength))
            throw new InvalidOperationException($"40-rune cap broken: length={capped.Length}.");
        // The 40-char cap counts runes, not UTF-16 code units: emoji and
        // wildcard etc. must come through intact rather than split in half.
        Equal("hi😀", PlayerChat.Sanitize("hi😀"), "emoji preserved");
        Equal("", PlayerChat.Sanitize("[[]]"), "brackets only is empty");
        Equal("color/color", PlayerChat.Sanitize("[color][/color]"), "tag bodies stay as inert text");

        var type = typeof(PlayerChatMessage);
        if (!typeof(INetMessage).IsAssignableFrom(type) || !typeof(IPacketSerializable).IsAssignableFrom(type)
            || !typeof(IRunLocationTargetedMessage).IsAssignableFrom(type))
            throw new InvalidOperationException("PlayerChatMessage must be a serializable, location-targeted INetMessage.");
        var message = new PlayerChatMessage { Text = "hi", Sender = 7UL };
        if (!message.ShouldBroadcast || message.Mode != NetTransferMode.Reliable)
            throw new InvalidOperationException("Chat message must broadcast reliably.");
        if (!message.ShouldBuffer)
            throw new InvalidOperationException("Chat message should buffer like other run-location messages.");

        Console.WriteLine("PASS player-chat: sanitizer + display-only network message verified.");
    }
}
