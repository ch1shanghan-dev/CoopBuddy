namespace CoopBots;

/// <summary>
/// Bot configuration is encoded into a reserved synthetic player id. The id is
/// included in the game's own lobby/run messages, so every peer can recover the
/// same difficulty without adding a second network protocol.
/// </summary>
public static class BotRegistry
{
    private const ulong Prefix = 0xB07B_0000_0000_0000UL;
    private const ulong PrefixMask = 0xFFFF_0000_0000_0000UL;
    // Bits 16-17 hold the speed tier; bit 18 is a separate cheat flag. Keeping
    // the flag out of the tier field means an old save that encoded Smart=2 or
    // Genius=3 can never be read back as the new cheated tier.
    private const int TierShift = 16;
    private const ulong CheatMask = 1UL << 18;

    public static bool IsBot(ulong playerId) => (playerId & PrefixMask) == Prefix;

    public static BotDifficulty Difficulty(ulong playerId)
    {
        if (!IsBot(playerId))
            return BotDifficulty.Pro;

        if ((playerId & CheatMask) != 0)
            return BotDifficulty.Cheated;

        // 0 = Flash, 1 = Pro. Values 2 and 3 only exist in saves written before
        // the tier rework (Smart/Genius); both were full-strength bots, so they
        // clamp to Pro rather than silently becoming a cheat.
        return ((playerId >> TierShift) & 0x3UL) == 0 ? BotDifficulty.Flash : BotDifficulty.Pro;
    }

    public static bool IsCheated(ulong playerId) => IsBot(playerId) && (playerId & CheatMask) != 0;

    public static int Serial(ulong playerId) => (int)((playerId >> 8) & 0xFFUL);

    public static ulong CreateId(BotDifficulty difficulty, int serial, int slot)
    {
        var tier = difficulty == BotDifficulty.Flash ? 0UL : 1UL;
        var cheat = difficulty.Cheats() ? CheatMask : 0UL;
        return Prefix | (tier << TierShift) | cheat
            | ((ulong)(serial & 0xFF) << 8) | (uint)(slot & 0xFF);
    }

    // CoopBuddy: STS2 community nicknames belong to the CHARACTER a bot plays,
    // never to its seat slot. The old seat-indexed table handed a Defect bot the
    // Silent/Ironclad/Regent nicknames just because it sat in slot 1/2/3.
    // Pools accept more entries later; the pick is derived from the bot's
    // serial so every peer shows the same name. Purely cosmetic: the synthetic
    // player id and network protocol are untouched.
    private static readonly Dictionary<string, string[]> CommunityNamesByCharacter =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["DEFECT"] = ["鸡煲", "我已启动", "机宝"],
            ["SILENT"] = ["猎宝", "猎姐", "哈基米"],
            ["IRONCLAD"] = ["战士鸽", "战士哥", "红裤衩"],
            ["REGENT"] = ["储君", "君乐宝", "君宝"],
            ["NECROBINDER"] = ["骨妹", "骨人", "骨宝"],
            ["FOOL"] = ["黄色奶龙", "奶龙", "愚者"],   // The Fool
        };

    private static readonly Dictionary<ulong, string> CharacterByNetId = new();
    private static readonly object CharacterGate = new();

    /// <summary>Remember which character a bot seat plays, so its display name can be
    /// chosen from that character's nickname pool on every screen.</summary>
    public static void RegisterCharacter(ulong playerId, string? characterId)
    {
        if (!IsBot(playerId)) return;
        var character = NormalizeCharacter(characterId);
        if (character is null) return;
        lock (CharacterGate)
            CharacterByNetId[playerId] = character;
    }

    public static void ForgetCharacter(ulong playerId)
    {
        lock (CharacterGate)
            CharacterByNetId.Remove(playerId);
    }

    private static string? NormalizeCharacter(string? characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId)) return null;
        var value = characterId.Trim();
        if (value.Equals("THE_FOOL", StringComparison.OrdinalIgnoreCase))
            return "FOOL";
        return value.ToUpperInvariant();
    }

    private static string? ResolveCharacter(ulong playerId)
    {
        lock (CharacterGate)
        {
            if (CharacterByNetId.TryGetValue(playerId, out var known))
                return known;
        }

        // Clients that did not add the bot (everyone except the host) learn its
        // character from the synchronized run state.
        try
        {
            var player = MegaCrit.Sts2.Core.Runs.RunManager.Instance?
                .DebugOnlyGetState()?.Players?
                .FirstOrDefault(candidate => candidate.NetId == playerId);
            var character = NormalizeCharacter(player?.Character?.Id.Entry);
            if (character is not null)
            {
                lock (CharacterGate)
                    CharacterByNetId[playerId] = character;
                return character;
            }
        }
        catch
        {
            // Outside a run (or before the run state exists): fall through.
        }
        return null;
    }

    /// <summary>CoopBuddy: the bare community nickname for a bot, from its character's pool.</summary>
    public static string BotName(ulong playerId, string? characterId = null)
    {
        var character = NormalizeCharacter(characterId) ?? ResolveCharacter(playerId);
        if (character is not null
            && CommunityNamesByCharacter.TryGetValue(character, out var pool)
            && pool.Length > 0)
        {
            var index = (Math.Max(1, Serial(playerId)) - 1) % pool.Length;
            return pool[index];
        }
        // Never hand out another character's nickname when the character is not
        // known yet (e.g. a remote client's lobby frame before the run starts).
        return $"Bot {Serial(playerId)}";
    }

    public static string DisplayName(ulong playerId) => BotName(playerId);
}
