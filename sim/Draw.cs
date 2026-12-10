namespace Sim;

/// <summary>Every random value in the sim. A draw is a hash of the seed and fixed ids, so it has no state and no order to get wrong.</summary>
public static class Draw
{
    public static ulong Hash(ulong seed, ulong a, ulong b = 0)
    {
        var x = seed ^ (a * 0x9E3779B97F4A7C15UL) ^ (b * 0xC2B2AE3D27D4EB4FUL);
        x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL;
        x ^= x >> 27; x *= 0x94D049BB133111EBUL;
        x ^= x >> 31;
        return x;
    }

    /// <summary>A whole number from min to max, both included.</summary>
    public static long Range(ulong hash, long min, long max) =>
        min + (long)(hash % (ulong)(max - min + 1));
}

/// <summary>Stream ids for Draw.Hash, so two features never share a draw.</summary>
public static class Stream
{
    // 1 drew the stage 0 toy asteroids; it stays unused so an old draw never comes back under a new meaning.
    public const ulong StationPrice = 2;
    public const ulong Planet = 3;
    public const ulong PlanetHeight = 4;
    public const ulong PlanetMoisture = 5;
    public const ulong PlanetLake = 6;

    /// <summary>Plus the feature kind, so 16 to 31 are taken.</summary>
    public const ulong PlanetSite = 16;

    // 32 to 39, 41 to 43, 45 to 47 and 49 drew orbits, radii, angles and the field's place and size before the layout
    // was placed by hand; they stay unused.
    public const ulong AsteroidOre = 40;
    public const ulong AsteroidSize = 44;
    public const ulong AsteroidPlace = 48;
    public const ulong ShipDemand = 50;
    public const ulong AsteroidGrade = 51;
}
