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

    // CoopBuddy: STS2 community nicknames, one per seat. Kept purely cosmetic —
    // the synthetic player id and network protocol are untouched.
    private static readonly string[] CommunityNames =
    [
        "鸡煲",   // 故障机器人 · 社区「第四强」
        "猎宝",   // 静默猎手 · 永远的 T0
        "战士鸽", // 铁甲战士
        "储君",   // 群星王座的继承人
        "骨妹",       // 亡灵契约师
        "黄色奶龙",   // The Fool
    ];

    /// <summary>CoopBuddy: the bare community nickname for a bot seat.</summary>
    public static string BotName(ulong playerId)
        => CommunityNames[Serial(playerId) % CommunityNames.Length];

    public static string DisplayName(ulong playerId)
    {
        var difficulty = Difficulty(playerId);
        // Nicknames stay Chinese community memes by design; only the tier
        // suffix follows the game's locale so an English client isn't half zh.
        var tier = BotUiTheme.Chinese() ? difficulty.Chinese() : difficulty.English();
        return $"{BotName(playerId)} · {tier}";
    }
}
