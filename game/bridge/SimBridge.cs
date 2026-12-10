using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Sim;

namespace Game;

/// <summary>
/// Where the ship is in its system and how it moves: engine state (D3), kept beside the save so a restart puts it back.
/// </summary>
public sealed record ShipPlace(int System, double X, double Y, double Z, float Qx, float Qy, float Qz, float Qw,
    float Vx, float Vy, float Vz, float Throttle);

/// <summary>
/// The game's only door to the sim. It is the host: it steps the ticks, stamps each command with the current one, and
/// writes and reads the save. The last-seen time and the ship's place go in a file beside the save, outside the hash.
/// </summary>
public partial class SimBridge : Node
{
    public static SimBridge Instance { get; private set; } = null!;

    const ulong Seed = 42;
    public const string SaveName = "save.bin";
    public const string SideName = "save.json";

    record SideFile(long LastSeenUnixMs, ShipPlace? Place);

    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    Content content = null!;
    Simulation sim = null!;
    double owedMs;

    /// <summary>The folder saves go to, or null when a tool runs and nothing may be saved or loaded.</summary>
    string? saveDir;

    public State State => sim.State;
    public Pilot Pilot => sim.State.Pilot;
    public Galaxy Galaxy => sim.Galaxy;
    public Content Content => content;
    public FlightTable Flight => content.Flight;
    public StarSystem Here => sim.Galaxy.System(sim.State.Pilot.System);
    public bool Docked => sim.State.Pilot.Docked != State.NotDocked;
    public ShipRow Ship => sim.Ship;

    /// <summary>The flown ship's numbers: flight, hold, mining and jump range.</summary>
    public Sheet Sheet => sim.Sheet;

    public Progress Progress => sim.Progress;
    public long CargoUsed => sim.CargoUsed;
    public long CargoFree => sim.Sheet.Hold.Free;
    public long OreLeft(AsteroidId asteroid) => sim.OreLeft(asteroid);
    public IReadOnlyList<MarketRow> Market() => sim.Market();
    public IReadOnlyList<ShipyardRow> Shipyard() => sim.Shipyard();
    public IReadOnlyList<int> JumpTargets() => sim.JumpTargets();
    public PlanetMap Planet(int id) => sim.Planet(id);
    public long? Price(int station, int ore) => sim.Price(station, ore);

    /// <summary>The folder saves go to on disk, or null when a tool runs that saves nothing.</summary>
    public string? SaveFolder => saveDir is null ? null : ProjectSettings.GlobalizePath(saveDir);

    /// <summary>The ship's place read with the save, for the scene to use once; null when there is none or it does not fit.</summary>
    public ShipPlace? LoadedPlace { get; private set; }

    /// <summary>Real time since the game last saw this save, from the file beside it; 0 for a new game.</summary>
    public TimeSpan Away { get; private set; }

    /// <summary>A message the player should see once, such as a save that could not be loaded.</summary>
    public string? Notice { get; set; }

    /// <summary>Called with each command the sim refused. The smoke bot fails on one it did not expect.</summary>
    public event Action<Command>? Refused;

    /// <summary>A command was applied, so screens that show the state redraw.</summary>
    public event Action? Changed;

    public static bool ToolRun => OS.GetCmdlineUserArgs().Any(a => a is "--shots" or "--budget" or "--sequence" or "--smoke");

    public override void _Ready()
    {
        Instance = this;
        content = Content.Load();
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--smoke"))
        {
            saveDir = "user://smoke/";
            Clear(saveDir);
        }
        else if (!ToolRun) saveDir = "user://";
        sim = LoadOrStart();
    }

    public override void _Process(double delta)
    {
        owedMs += delta * 1000.0;
        while (owedMs >= content.TickMs)
        {
            owedMs -= content.TickMs;
            sim.Step();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Quitting?.Invoke();
    }

    /// <summary>Raised when the window closes, so the scene saves the ship's place before the game ends.</summary>
    public event Action? Quitting;

    /// <summary>Reports an outcome or a choice to the sim. False means the sim refused it.</summary>
    public bool Send(Command command)
    {
        var applied = sim.Apply(command);
        if (applied) Changed?.Invoke();
        else Refused?.Invoke(command);
        return applied;
    }

    Simulation LoadOrStart()
    {
        LoadedPlace = null;
        Away = TimeSpan.Zero;
        if (saveDir is null) return new Simulation(Seed, content);
        var path = ProjectSettings.GlobalizePath(saveDir + SaveName);
        if (!File.Exists(path)) return new Simulation(Seed, content);
        try
        {
            var loaded = Saves.Read(File.ReadAllBytes(path), content) ?? new Simulation(Seed, content);
            ReadSide(loaded);
            return loaded;
        }
        catch (InvalidDataException e)
        {
            // Kept, not deleted, so a later build with a migration can still read it.
            File.Move(path, $"{path}.refused.{Guid.NewGuid():N}");
            Notice = $"Your save could not be loaded, so a new game has started. {e.Message}";
            GD.Print($"save refused: {e.Message}");
            return new Simulation(Seed, content);
        }
    }

    void ReadSide(Simulation loaded)
    {
        var side = ProjectSettings.GlobalizePath(saveDir + SideName);
        if (!File.Exists(side)) return;
        // The side file only holds the time and where the ship is; without it the ship starts beside the station.
        if (ParseSide(File.ReadAllText(side)) is not { } file) return;
        Away = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds(file.LastSeenUnixMs);
        if (Away < TimeSpan.Zero) Away = TimeSpan.Zero;
        if (file.Place is { } place && place.System == loaded.State.Pilot.System && loaded.State.Pilot.Docked == State.NotDocked)
            LoadedPlace = place;
    }

    /// <summary>The side file, or null when a field is missing, of the wrong kind or out of range.</summary>
    static SideFile? ParseSide(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var lastSeen = root.GetProperty("lastSeenUnixMs").GetInt64();
            if (lastSeen <= 0 || lastSeen > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()) return null;
            var p = root.GetProperty("place");
            if (p.ValueKind == JsonValueKind.Null) return new SideFile(lastSeen, null);
            double D(string name) => p.GetProperty(name).GetDouble();
            float F(string name) => p.GetProperty(name).GetSingle();
            var place = new ShipPlace(p.GetProperty("system").GetInt32(), D("x"), D("y"), D("z"), F("qx"), F("qy"), F("qz"), F("qw"),
                F("vx"), F("vy"), F("vz"), F("throttle"));
            double[] all = [place.X, place.Y, place.Z, place.Qx, place.Qy, place.Qz, place.Qw, place.Vx, place.Vy, place.Vz, place.Throttle];
            var turn = (double)place.Qx * place.Qx + (double)place.Qy * place.Qy + (double)place.Qz * place.Qz + (double)place.Qw * place.Qw;
            // A saved turn is a unit quaternion; one far from length 1 was not written by the game.
            if (!all.All(double.IsFinite) || Math.Abs(turn - 1) > 0.01 || place.Throttle is < 0 or > 1) return null;
            return new SideFile(lastSeen, place);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary>Writes the save and, beside it, the time and the ship's place. Does nothing while a measuring tool runs.</summary>
    public void Save(ShipPlace? place)
    {
        if (saveDir is null) return;
        var dir = ProjectSettings.GlobalizePath(saveDir);
        Directory.CreateDirectory(dir);
        WriteAtomically(Path.Combine(dir, SaveName), Saves.Write(sim));
        var side = new SideFile(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), place);
        WriteAtomically(Path.Combine(dir, SideName), JsonSerializer.SerializeToUtf8Bytes(side, Json));
    }

    static void WriteAtomically(string path, byte[] bytes)
    {
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, true);
    }

    /// <summary>Throws the save away and starts again from the tables' start.</summary>
    public void NewGame()
    {
        if (saveDir is not null) Clear(saveDir);
        sim = new Simulation(Seed, content);
        LoadedPlace = null;
        Away = TimeSpan.Zero;
        owedMs = 0;
        Changed?.Invoke();
    }

    /// <summary>Reads the save back as a new game would, without replacing this one: the smoke bot's check that a restart restores what was saved.</summary>
    public (ulong Hash, ShipPlace? Place)? ReadBack()
    {
        if (saveDir is null) return null;
        var path = ProjectSettings.GlobalizePath(saveDir + SaveName);
        if (!File.Exists(path)) return null;
        var loaded = Saves.Read(File.ReadAllBytes(path), content)!;
        var keep = (LoadedPlace, Away);
        ReadSide(loaded);
        var place = LoadedPlace;
        (LoadedPlace, Away) = keep;
        return (loaded.State.Hash(), place);
    }

    public ulong Hash() => sim.State.Hash();

    /// <summary>Loads the save again, as a fresh launch would. The scene must be reloaded after it.</summary>
    public void Reload()
    {
        sim = LoadOrStart();
        owedMs = 0;
        Changed?.Invoke();
    }

    /// <summary>
    /// A tool's pose: a fresh game that starts in this system, in this ship, docked or not. It goes through the tables'
    /// start block, as a new player's game does, so the state is one the sim accepts.
    /// </summary>
    public void StartPose(int system, int ship, long credits, bool docked)
    {
        var station = docked ? Galaxy.System(system).Station!.Id : State.NotDocked;
        var start = content with { Galaxy = content.Galaxy with { Start = content.Galaxy.Start with { System = system, Ship = ship, Credits = credits, Docked = station } } };
        sim = new Simulation(Seed, start);
        Changed?.Invoke();
    }

    /// <summary>A tool's pose: lets this much game time pass in the sim, as the game's own clock would.</summary>
    public void PassTime(long ms)
    {
        for (var t = 0L; t < ms; t += content.TickMs) sim.Step();
    }

    static void Clear(string dir)
    {
        var path = ProjectSettings.GlobalizePath(dir);
        foreach (var name in new[] { SaveName, SideName })
            if (File.Exists(Path.Combine(path, name))) File.Delete(Path.Combine(path, name));
    }
}
