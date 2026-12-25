using System.Text;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Runs;

namespace CoopBots;

// Free-text co-op chat. The game only ships an eight-slot emote wheel; this
// message carries a short line of typed text between clients. It is a display-
// only message like BotCalloutMessage: no GameAction, no RunState write, no
// RNG, so it never enters RitsuLib's state checksum and cannot cause
// StateDivergence. Every human seat on the same CoopBuddy version sees the
// same bubble over the speaker.
public struct PlayerChatMessage : INetMessage, IPacketSerializable, IRunLocationTargetedMessage
{
    public string Text;
    public ulong Sender;
    public RunLocation Location { get; set; }
    public bool ShouldBroadcast => true;
    public bool ShouldBuffer => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteString(Text ?? "");
        writer.WriteULong(Sender);
        writer.Write(Location);
    }

    public void Deserialize(PacketReader reader)
    {
        Text = reader.ReadString();
        Sender = reader.ReadULong();
        Location = reader.Read<RunLocation>();
    }
}

internal static class PlayerChat
{
    internal const int MaxLength = 40;
    private const double BubbleSeconds = 4.5;
    private const long CooldownMs = 800;
    // Host-side throttle per remote sender: a client can only spend its own
    // cooldown, but a modified peer must not be able to flood every client.
    private const long RelayIntervalMs = 250;

    private static RunManager? manager;
    private static long lastSentAt;
    private static readonly Dictionary<ulong, long> lastRelayedAt = new();
    private static bool tWasDown;

    private static CanvasLayer? layer;
    private static LineEdit? input;

    internal static void Initialize(RunManager instance)
    {
        manager = instance;
        lastSentAt = 0;
        lastRelayedAt.Clear();
        tWasDown = false;
        Close();
        instance.RunLocationTargetedBuffer.RegisterMessageHandler<PlayerChatMessage>(Receive);
    }

    /// <summary>
    /// Polls the chat hotkey once per run frame. T is unbound in both keyboard
    /// maps (keyboard_mapping and keyboard_only_mapping); Enter-native actions
    /// stay untouched. Polling rather than a Harmony input patch keeps the mod
    /// out of the game's input pipeline.
    /// </summary>
    internal static void Tick()
    {
        if (manager is null) return;
        try
        {
            var down = Input.IsKeyPressed(Key.T) || Input.IsPhysicalKeyPressed(Key.T);
            var pressed = down && !tWasDown;
            tWasDown = down;
            if (!pressed || layer is not null || !CanOpen()) return;
            Open();
        }
        catch (Exception error)
        {
            // A broken chat widget must never take down the turn driver.
            Log.Warn("CoopBuddy chat input failed: " + error.GetType().Name + ": " + error.Message);
            Close();
        }
    }

    private static bool CanOpen()
    {
        var run = NRun.Instance;
        if (run is null || !GodotObject.IsInstanceValid(run)) return false;
        if (manager?.DebugOnlyGetState() is null) return false;
        // Do not steal T while another text field has focus (dev console, seed
        // entry, RitsuLib settings search, or a previous chat box).
        var viewport = run.GetViewport();
        if (viewport?.GuiGetFocusOwner() is LineEdit or TextEdit) return false;
        return true;
    }

    private static void Open()
    {
        var run = NRun.Instance;
        if (run is null || !GodotObject.IsInstanceValid(run)) return;
        var zh = BotUiTheme.Chinese();

        var newLayer = new CanvasLayer { Name = "CoopBuddyChatLayer", Layer = 50 };
        var root = new Control
        {
            Name = "Root",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Theme = run.Theme,
        };
        root.AnchorRight = 1f;
        root.AnchorBottom = 1f;
        newLayer.AddChild(root);

        var panel = BotUiTheme.Panel("CoopBuddyChatPanel");
        panel.AnchorLeft = 0.5f;
        panel.AnchorRight = 0.5f;
        panel.AnchorTop = 1f;
        panel.AnchorBottom = 1f;
        panel.OffsetLeft = -330;
        panel.OffsetRight = 330;
        panel.OffsetTop = -132;
        panel.OffsetBottom = -44;
        panel.GrowHorizontal = Control.GrowDirection.Both;
        panel.GrowVertical = Control.GrowDirection.Begin;

        var margin = BotUiTheme.Margin(10);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 4);
        var hint = BotUiTheme.Text(
            zh ? "聊天 · Enter 发送 · Esc 取消" : "Chat · Enter send · Esc cancel",
            11, BotUiTheme.Muted);
        hint.MouseFilter = Control.MouseFilterEnum.Ignore;
        column.AddChild(hint);

        var line = new LineEdit
        {
            Name = "CoopBuddyChatInput",
            PlaceholderText = zh ? "说点什么…（最多 40 字）" : "Say something (40 chars max)",
            MaxLength = MaxLength,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CaretBlink = true,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        line.AddThemeFontSizeOverride("font_size", 15);
        line.TextSubmitted += _ => Submit();
        line.GuiInput += ev =>
        {
            if (ev is not InputEventKey { Pressed: true } key) return;
            if (key.Keycode == Key.Escape)
            {
                line.AcceptEvent();
                Close();
            }
            else if (key.Keycode is Key.Enter or Key.KpEnter)
            {
                line.AcceptEvent();
                if (layer is not null) Submit();
            }
        };
        column.AddChild(line);
        margin.AddChild(column);
        panel.AddChild(margin);
        root.AddChild(panel);

        run.AddChild(newLayer);
        layer = newLayer;
        input = line;
        line.GrabFocus();
    }

    private static void Close()
    {
        var old = layer;
        layer = null;
        input = null;
        if (old is not null && GodotObject.IsInstanceValid(old)) old.QueueFree();
    }

    private static void Submit()
    {
        var text = input?.Text ?? "";
        Close();
        Publish(text);
    }

    /// <summary>Send a chat line from this peer. Displayed locally at once; every
    /// other modded peer shows the same bubble after the network round trip.</summary>
    internal static void Publish(string raw)
    {
        if (manager is null || !manager.IsInProgress) return;
        var text = Sanitize(raw);
        if (text.Length == 0) return;
        var now = System.Environment.TickCount64;
        if (now - lastSentAt < CooldownMs) return;
        lastSentAt = now;
        var local = manager.NetService.NetId;
        var message = new PlayerChatMessage
        {
            Text = text,
            Sender = local,
            Location = manager.RunLocationTargetedBuffer.CurrentLocation,
        };
        Log.Info($"[Chat] local {local}: {text}");
        Show(local, text);
        if (manager.NetService.Type is NetGameType.Host or NetGameType.Client)
            manager.NetService.SendMessage(message);
    }

    private static void Receive(PlayerChatMessage message, ulong sender)
    {
        if (manager is null) return;
        var service = manager.NetService;
        if (service.Type == NetGameType.Host)
        {
            // Client -> host: the transport sender is the author. Host relays the
            // clean line to every client, then shows it locally.
            if (sender == service.NetId || !IsHumanPlayer(sender)) return;
            var text = Sanitize(message.Text);
            if (text.Length == 0) return;
            var now = System.Environment.TickCount64;
            if (lastRelayedAt.TryGetValue(sender, out var previous) && now - previous < RelayIntervalMs) return;
            lastRelayedAt[sender] = now;
            var clean = new PlayerChatMessage
            {
                Text = text,
                Sender = sender,
                Location = manager.RunLocationTargetedBuffer.CurrentLocation,
            };
            Log.Info($"[Chat] relay {sender}: {text}");
            service.SendMessage(clean);
            Show(sender, text);
            return;
        }

        // Only the host relays client messages; ignore anything else so a stray
        // peer cannot spoof another player's bubble.
        if (service.Type != NetGameType.Client) return;
        if (service is not NetClientGameService client || sender != client.HostNetId) return;
        if (message.Sender == service.NetId) return; // own echo, already shown
        if (!IsHumanPlayer(message.Sender)) return;
        var relayed = Sanitize(message.Text);
        if (relayed.Length == 0) return;
        Log.Info($"[Chat] recv {message.Sender}: {relayed}");
        Show(message.Sender, relayed);
    }

    private static bool IsHumanPlayer(ulong netId)
    {
        var players = manager?.DebugOnlyGetState()?.Players;
        if (players is null) return false;
        foreach (var player in players)
            if (player.NetId == netId && !BotRegistry.IsBot(netId)) return true;
        return false;
    }

    /// <summary>
    /// Shows the line with the game's own NSpeechBubbleVfx over the speaker's
    /// creature. Outside combat there is no NCreature node and no vfx container,
    /// so the same bubble node is anchored to a fixed spot on the run screen.
    /// </summary>
    private static void Show(ulong sender, string text)
    {
        try
        {
            var state = manager?.DebugOnlyGetState();
            var player = state?.Players.FirstOrDefault(candidate => candidate.NetId == sender);
            if (player?.Creature is not { } creature) return;
            var bubble = NSpeechBubbleVfx.Create(text, creature, BubbleSeconds, VfxColor.White);
            if (bubble is null) return;
            var container = creature.GetVfxContainer();
            if (container is not null && GodotObject.IsInstanceValid(container))
            {
                GodotTreeExtensions.AddChildSafely(container, bubble);
                return;
            }
            var run = NRun.Instance;
            if (run is null || !GodotObject.IsInstanceValid(run)) return;
            // Absolute-position overload: park it above the bottom UI, left of
            // centre, where it cannot cover the hand or the combat panel.
            var size = run.GetViewportRect().Size;
            var anchored = NSpeechBubbleVfx.Create(text, DialogueSide.Left,
                new Vector2(300f, Mathf.Max(220f, size.Y - 280f)), BubbleSeconds, VfxColor.White);
            if (anchored is null) return;
            GodotTreeExtensions.AddChildSafely(run, anchored);
        }
        catch (Exception error)
        {
            Log.Warn("CoopBuddy chat bubble failed: " + error.GetType().Name + ": " + error.Message);
        }
    }

    /// <summary>
    /// One-line, bracket-free, length-capped user text. NSpeechBubbleVfx feeds the
    /// string straight into a MegaRichTextLabel BBCode template
    /// ("[center][fly_in ...]TEXT[/fly_in][/center]"), so user-typed square
    /// brackets are stripped rather than escaped: that removes BBCode injection
    /// without depending on the game's RichTextLabel parser quirks.
    /// </summary>
    internal static string Sanitize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var builder = new StringBuilder(Math.Min(raw.Length, MaxLength + 4));
        var count = 0;
        var lastWasSpace = true;
        foreach (var rune in raw.EnumerateRunes())
        {
            var value = rune.Value;
            if (value is '[' or ']') continue;
            if (Rune.IsControl(rune) || Rune.IsWhiteSpace(rune))
            {
                if (!lastWasSpace) { builder.Append(' '); lastWasSpace = true; }
                continue;
            }
            builder.Append(rune.ToString());
            lastWasSpace = false;
            if (++count >= MaxLength) break;
        }
        return builder.ToString().Trim();
    }
}
