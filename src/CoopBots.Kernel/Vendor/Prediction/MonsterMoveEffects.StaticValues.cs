using System.Collections.Concurrent;
using System.Reflection;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace CoopBots.Kernel.Vendor;

internal static partial class MonsterMoveEffects
{
    private static readonly ConcurrentDictionary<string, byte> ReportedMissingMembers = new();

    private static readonly IReadOnlyDictionary<string, string[]> StaticIntMembers =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["LivingFog"] = ["BloatAmount"],
            ["ToughEgg"] = ["HatchlingMinHp", "HatchlingMaxHp"],
            ["TestSubject"] = ["BurningGrowlBurnCount", "BurningGrowlStrengthGain"],
            ["BowlbugEgg"] = ["ProtectBlock"],
            ["InfestedPrism"] = ["VitalSparkAmount"],
            ["KinFollower"] = ["DanceStrength"],
            ["KinPriest"] = ["RitualStrength"],
            ["KnowledgeDemon"] = ["PonderStrength"],
            ["LagavulinMatriarch"] = ["Slash2Block"],
            ["Myte"] = ["SuckStrength"],
            ["Nibbit"] = ["SliceBlock", "HissStrengthGain"],
            ["MagiKnight"] = ["PowerShieldBlock"],
            ["Seapunk"] = ["BubbleBlock", "BubbleStr"],
            ["BowlbugNectar"] = ["BuffStrengthGain"],
            ["CorpseSlug"] = ["GoopFrailAmt"],
            ["SoulFysh"] = ["ScreamMoveAmount", "GazeMoveAmount"],
            ["TheLost"] = ["DebilitatingSmogStrengthStealAmount"],
            ["CalcifiedCultist"] = ["IncantationAmount"],
            ["DampCultist"] = ["IncantationAmount"],
            ["CeremonialBeast"] = ["PlowStrength", "CrushStrength", "PlowAmount"],
            ["Ovicopter"] = ["NutritionalPasteStrengthAmount"],
            ["SkulkingColony"] = ["InertiaStrengthGain"],
            ["TheInsatiable"] = ["SalivateStrength"],
            ["TheObscura"] = ["HardeningStrikeBlock"],
            ["TheForgotten"] = ["DebilitatingSmogDexStealAmount"],
            ["LouseProgenitor"] = ["CurlBlock", "GrowStrength"],
            ["Tunneler"] = ["BlockGain"],
            ["Crusher"] = ["AdaptStrengthGain"],
            ["Rocket"] = ["ChargeUpStrengthGain"],
            ["PhantasmalGardener"] = ["EnlargeStr"],
            ["Axebot"] = ["BootUpBlock", "BootUpStrGain", "RespawnCount"],
            ["Aeonglass"] = ["EbbBlock", "WitherAmount", "IncreasingIntensityBaseStrength"],
            ["AxeRubyRaider"] = ["SwingBlock"],
            ["DevotedSculptor"] = ["_ritualGain"],
            ["WaterfallGiant"] = ["PressurizeAmount", "SiphonHeal", "PressureGunIncrease"],
        };

    internal static IReadOnlyDictionary<string, int> CaptureStaticIntValues(MonsterModel monster)
    {
        if (!StaticIntMembers.TryGetValue(monster.GetType().Name, out string[]? members))
            return new Dictionary<string, int>(0, StringComparer.Ordinal);
        Dictionary<string, int> values = new(members.Length, StringComparer.Ordinal);
        Type type = monster.GetType();
        foreach (string member in members)
        {
            // A future game update can rename or remove one monster constant. The
            // simulator may then mis-forecast that move, but it must never throw
            // out of capture into the native turn-start card-selection prefix.
            try
            {
                values.Add(member, MonsterValueReader.ReadInt(monster, member));
            }
            catch (Exception ex) when (ex is MissingMemberException or InvalidOperationException
                                       or FieldAccessException or TargetException)
            {
                if (ReportedMissingMembers.TryAdd(type.Name + "." + member, 0))
                    Log.Warn($"CoopBots kernel: monster static int unavailable "
                        + $"{type.Name}.{member} ({ex.GetType().Name}: {ex.Message}); forecast degraded.");
            }
        }
        return values;
    }
}
