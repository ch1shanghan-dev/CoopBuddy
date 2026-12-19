namespace CoopBots.Kernel.Vendor;

/// <summary>
/// CoopBuddy: public bridge so the main assembly can install per-seat cheat
/// rules that the internal simulator code reads back. Kept out of the internal
/// types to avoid widening their accessibility.
/// </summary>
public static class CheatResolvers
{
    /// <summary>Extra max energy for a seat, mirrored live and in simulation.</summary>
    public static Func<ulong, decimal> MaxEnergyBonus { get; set; } = static _ => 0m;
}
