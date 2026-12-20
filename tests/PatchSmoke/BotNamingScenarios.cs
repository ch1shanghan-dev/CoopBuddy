using CoopBots;

/// <summary>
/// Static gate for CoopBuddy's cosmetic bot names: a bot's nickname must come
/// from the pool of the CHARACTER it plays (a Defect bot is never called
/// 猎宝/战士鸽/储君), and the player-visible name carries no "· 作弊" tier
/// suffix anymore.
/// </summary>
internal static class BotNamingScenarios
{
    public static void Run()
    {
        var cases = new (string Character, string[] Pool)[]
        {
            ("DEFECT", ["鸡煲", "我已启动", "机宝"]),
            ("SILENT", ["猎宝", "猎姐", "哈基米"]),
            ("IRONCLAD", ["战士鸽", "战士哥", "红裤衩"]),
            ("REGENT", ["储君", "君乐宝", "君宝"]),
            ("NECROBINDER", ["骨妹", "骨人", "骨宝"]),
            ("FOOL", ["黄色奶龙", "奶龙", "愚者"]),
        };

        foreach (var (character, pool) in cases)
        {
            if (pool.Length != 3 || pool.Distinct().Count() != 3)
                throw new InvalidOperationException($"{character} must have exactly 3 distinct nicknames.");
        }

        foreach (var (character, pool) in cases)
        {
            for (var serial = 1; serial <= 5; serial++)
            {
                var id = BotRegistry.CreateId(BotDifficulty.Cheated, serial, serial);
                BotRegistry.RegisterCharacter(id, character);
                var name = BotRegistry.BotName(id);
                if (!pool.Contains(name))
                    throw new InvalidOperationException(
                        $"{character} serial {serial} got '{name}', expected one of: {string.Join("/", pool)}");

                var display = BotRegistry.DisplayName(id);
                if (display != name)
                    throw new InvalidOperationException(
                        $"DisplayName('{display}') must equal the bare nickname '{name}' (no tier suffix).");
                if (display.Contains('·') || display.Contains("作弊") || display.Contains("Cheated"))
                    throw new InvalidOperationException($"DisplayName still carries a tier suffix: '{display}'");

                BotRegistry.ForgetCharacter(id);
            }
        }

        // Three Defect bots must all get Defect nicknames, deterministically:
        // serial 1 -> 鸡煲, serial 2 -> 我已启动, serial 3 -> 机宝 (then wrap).
        var first = BotRegistry.CreateId(BotDifficulty.Pro, 1, 1);
        var second = BotRegistry.CreateId(BotDifficulty.Pro, 2, 2);
        var third = BotRegistry.CreateId(BotDifficulty.Pro, 3, 3);
        BotRegistry.RegisterCharacter(first, "DEFECT");
        BotRegistry.RegisterCharacter(second, "defect"); // case-insensitive
        BotRegistry.RegisterCharacter(third, "Defect");
        if (BotRegistry.BotName(first) != "鸡煲"
            || BotRegistry.BotName(second) != "我已启动"
            || BotRegistry.BotName(third) != "机宝")
            throw new InvalidOperationException(
                $"Defect pool order broken: '{BotRegistry.BotName(first)}', '{BotRegistry.BotName(second)}', '{BotRegistry.BotName(third)}'");

        // Unknown character: must fall back to a neutral label, never another
        // character's nickname.
        var unknown = BotRegistry.CreateId(BotDifficulty.Pro, 4, 4);
        var fallback = BotRegistry.BotName(unknown);
        if (fallback != $"Bot {BotRegistry.Serial(unknown)}")
            throw new InvalidOperationException($"Unknown-character fallback changed: '{fallback}'");

        Console.WriteLine(
            "PASS bot-naming: 3 character-bound nicknames per character "
            + "(Defect=[鸡煲,我已启动,机宝] etc.), tier suffix removed, unknown character falls back to neutral.");
    }
}
