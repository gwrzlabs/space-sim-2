namespace Sim;

/// <summary>
/// The mining game's rules (D61), as pure functions the sim applies and the game calls to draw the rings and the strain
/// between reports, so each rule is written once.
/// </summary>
public static class Mining
{
    /// <summary>Full strain, in millionths: at this the rock bursts and its ore is lost.</summary>
    public const long FullStrain = 1_000_000;

    /// <summary>Yield is counted in hundred-thousandths of a unit, so half a rate over any split of beam time sums exactly.</summary>
    public const long UnitParts = 100_000;

    /// <summary>The rings' radii on the work patch for a rock with <paramref name="taken"/> of its <paramref name="units"/> taken.</summary>
    public static (int Inner, int Outer) Rings(GradeRow grade, long taken, long units)
    {
        var share = units <= 0 ? 1000 : Math.Clamp(taken * 1000 / units, 0, 1000);
        var scale = 100_000 - grade.ClosePercent * share;
        return ((int)(grade.InnerRing * scale / 100_000), (int)(grade.OuterRing * scale / 100_000));
    }

    /// <summary>The strain, in millionths, that beam time between the rings and outside them adds.</summary>
    public static long Strain(GradeRow grade, long outerMs, long offMs) => outerMs * grade.OuterStrain + offMs * grade.OffStrain;

    /// <summary>Hundred-thousandths of a unit cut at <paramref name="rate"/> units a second over the beam time inside and between the rings.</summary>
    public static long Yield(MiningTable table, long rate, long innerMs, long outerMs) =>
        rate * (innerMs * table.InnerYieldPercent + outerMs * table.OuterYieldPercent);
}
