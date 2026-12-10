namespace Sim;

/// <summary>The only way to change the sim. The player, bots, replays and later co-op guests all send these.</summary>
public abstract record Command;

/// <summary>
/// An outcome the engine reports: how long the mining beam was inside the inner ring, between the rings and outside them
/// on an asteroid (D61). The sim decides the yield, the strain and whether the rock bursts.
/// </summary>
public sealed record Mine(AsteroidId Asteroid, int InnerMs, int OuterMs, int OffMs) : Command;

/// <summary>Range is the engine's call; the sim checks the station is in this system.</summary>
public sealed record Dock(int Station) : Command;

public sealed record Undock : Command;

public sealed record Sell(int Ore, long Units) : Command;

public sealed record Jump(int System) : Command;

/// <summary>
/// A developer's grant (D62): adds credits and research xp, or takes them away when negative, never below zero. Only a
/// debug build of the game offers it; the log keeps it like any other command, so a replay still runs.
/// </summary>
public sealed record Grant(long Credits, long Xp) : Command;

/// <summary>A developer's grant of ore into the cargo, up to the hold's free room, or out of it when negative (D62).</summary>
public sealed record GrantOre(int Ore, long Units) : Command;

/// <summary>A command with the tick the host applied it on. A list of these and a seed is a replay.</summary>
public readonly record struct Logged(long Tick, Command Command);
