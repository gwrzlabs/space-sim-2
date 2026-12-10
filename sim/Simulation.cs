namespace Sim;

/// <summary>A station's buy row: the ore and its price now.</summary>
public readonly record struct MarketRow(int Ore, long Price);

/// <summary>A ship for sale, its price, and what the flown ship fetches against it here.</summary>
public readonly record struct ShipyardRow(int Ship, long Price, long TradeIn);

public enum Factor { Resale, Demand }

/// <summary>What a ship would sell for: what was paid for it times each factor, a whole percent with its reason.</summary>
public sealed record SaleEstimate(long Paid, IReadOnlyList<(Factor Why, int Percent)> Factors, long Amount);

/// <summary>The sim: a generated galaxy, the state the player changed, and the commands that change it.</summary>
public sealed class Simulation
{
    readonly Content content;
    readonly List<Logged> log = new();
    readonly Dictionary<int, PlanetMap> planets = new();

    public Galaxy Galaxy { get; }
    public State State { get; }
    public Progress Progress { get; }
    internal Content Content => content;
    public IReadOnlyList<Logged> Log => log;

    /// <summary>The save this session was loaded from, or null for a new game. A replay starts from it.</summary>
    public byte[]? Start { get; }


    Pilot Pilot => State.Pilot;

    /// <summary>A new player, from the tables' start block.</summary>
    public Simulation(ulong seed, Content content) : this(Started(seed, content), content, null) { }

    /// <summary>
    /// Takes a state from a save or a start. Refuses only what no table change can explain: an unknown system, station,
    /// ship or ore, a station in another system, or numbers no command can make. What a retune can explain loads as it
    /// is: ore left never goes below 0, and cargo above the ship's capacity stays until it is sold.
    /// </summary>
    internal Simulation(State state, Content content, byte[]? start)
    {
        this.content = content;
        Galaxy = Galaxy.Generate(state.Seed, content);
        State = state;
        Start = start;
        Progress = new Progress(this);
        ShipRules.Migrate(state.Hangar, content);
        var problem = Invalid();
        if (problem is not null) throw new InvalidDataException($"The state does not fit this galaxy: {problem}.");
    }

    static State Started(ulong seed, Content content)
    {
        var start = content.Galaxy.Start;
        var state = new State { GeneratorVersion = Galaxy.GeneratorVersion, ContentVersion = content.ContentVersion, Seed = seed };
        state.Pilot.System = start.System;
        state.Pilot.Docked = start.Docked;
        Ledger.Earn(state.Pilot, 0, start.Credits);
        ShipRules.Begin(state.Hangar, content);
        return state;
    }

    /// <summary>Runs a seed and a command log to a tick, as a replay or a bot does.</summary>
    public static Simulation Replay(ulong seed, Content content, IEnumerable<Logged> commands, long untilTick) =>
        Run(new Simulation(seed, content), commands, untilTick);

    internal static Simulation Run(Simulation sim, IEnumerable<Logged> commands, long untilTick)
    {
        foreach (var entry in commands.OrderBy(e => e.Tick))
        {
            sim.RunTo(entry.Tick);
            sim.Apply(entry.Command);
        }
        sim.RunTo(untilTick);
        return sim;
    }

    public void Step() => State.Tick++;

    public void RunTo(long tick)
    {
        while (State.Tick < tick) Step();
    }

    /// <summary>A landable planet's coarse map, generated from the seed on first use and never saved.</summary>
    public PlanetMap Planet(int id)
    {
        if (planets.TryGetValue(id, out var map)) return map;
        var planet = Galaxy.Planet(id) ?? throw new ArgumentOutOfRangeException(nameof(id), $"no planet {id}");
        var planetClass = content.Class(planet.Class)!;
        if (!planetClass.Landable) throw new ArgumentException($"planet {id} is a {planetClass.Name}, which has no grid", nameof(id));
        return planets[id] = PlanetMap.Generate(State.Seed, id, planet.RadiusM, planetClass);
    }

    // Queries

    /// <summary>The flown hull's row, for its name and model. Every number comes from <see cref="Sheet"/>.</summary>
    public ShipRow Ship => content.Ship(State.Hangar.Flown.Hull)!;

    /// <summary>The flown ship's sheet.</summary>
    public Sheet Sheet => Progress.SheetOf(State.Hangar.Active);

    public long CargoUsed => Pilot.cargo.Values.Sum();

    /// <summary>Ore an asteroid still holds; 0 for one that does not exist or has burst, and never below 0 after a retune.</summary>
    public long OreLeft(AsteroidId asteroid)
    {
        var worked = State.mined.GetValueOrDefault(asteroid);
        return worked.Burst ? 0 : Math.Max(0, (Galaxy.Asteroid(asteroid)?.Units ?? 0) - worked.Taken);
    }

    /// <summary>An asteroid's grade, which sets its rings, wander and strain.</summary>
    public GradeRow Grade(AsteroidId asteroid) => content.Grade(Galaxy.Asteroid(asteroid)?.Grade ?? throw new ArgumentOutOfRangeException(nameof(asteroid), $"no asteroid {asteroid}"))!;

    /// <summary>An asteroid's rings on the work patch now, closed by the share of its ore taken.</summary>
    public (int Inner, int Outer) Rings(AsteroidId asteroid) =>
        Mining.Rings(Grade(asteroid), State.mined.GetValueOrDefault(asteroid).Taken, Galaxy.Asteroid(asteroid)!.Units);

    /// <summary>An asteroid's strain in millionths of full, which never cools.</summary>
    public long Strain(AsteroidId asteroid) => State.mined.GetValueOrDefault(asteroid).Strain;

    /// <summary>
    /// What a station pays for an ore now, or null when it does not buy it: the base price moved by a draw of up to
    /// the drift either way, held for one price window.
    /// </summary>
    public long? Price(int station, int ore)
    {
        var buy = content.Station(station)?.Buys.FirstOrDefault(b => b.Ore == ore);
        if (buy is null) return null;
        var galaxy = content.Galaxy;
        var window = (ulong)(State.Tick / galaxy.PriceHoldTicks);
        var draw = Draw.Hash(Draw.Hash(State.Seed, Stream.StationPrice, (ulong)station), (ulong)ore, window);
        return buy.Price * (100 + Draw.Range(draw, -galaxy.DriftPercent, galaxy.DriftPercent)) / 100;
    }

    /// <summary>The docked station's buy rows, by ore id; empty when undocked.</summary>
    public IReadOnlyList<MarketRow> Market() =>
        Pilot.Docked == State.NotDocked
            ? []
            : content.Station(Pilot.Docked)!.Buys.Select(b => b.Ore).Order().Select(ore => new MarketRow(ore, Price(Pilot.Docked, ore)!.Value)).ToArray();

    /// <summary>The docked station's ships for sale, by ship id; empty when undocked.</summary>
    public IReadOnlyList<ShipyardRow> Shipyard() =>
        Pilot.Docked == State.NotDocked
            ? []
            : content.Station(Pilot.Docked)!.Sells.Order().Select(h => new ShipyardRow(h, content.Ship(h)!.Price, Estimate(State.Hangar.Active, Pilot.Docked).Amount)).ToArray();

    /// <summary>
    /// What an owned ship would sell for at a station: what was paid, times the base resale percent, times the station's
    /// demand for the hull's class, drawn per station, class and price window as ore prices are.
    /// </summary>
    public SaleEstimate Estimate(ShipId ship, int station)
    {
        var owned = State.Hangar.Ships[ship];
        var hullClass = content.Ship(owned.Hull)!.Class;
        var resale = content.Ships.Resale;
        var lean = content.Station(station)?.Demand.FirstOrDefault(d => d.Class == hullClass)?.Percent ?? 0;
        var classKey = hullClass.Aggregate(0UL, (hash, c) => Draw.Hash(hash, c));
        var draw = Draw.Hash(Draw.Hash(State.Seed, Stream.ShipDemand, (ulong)station), classKey, (ulong)(State.Tick / content.Galaxy.PriceHoldTicks));
        var demand = 100 + lean + (int)Draw.Range(draw, -resale.DemandDriftPercent, resale.DemandDriftPercent);
        return new SaleEstimate(owned.Paid, [(Factor.Resale, resale.Percent), (Factor.Demand, demand)], owned.Paid * resale.Percent * demand / 10_000);
    }

    /// <summary>
    /// A copy of the sim with the command applied, or null when it is refused, so a bot can look several steps ahead.
    /// The copy is a load from the save bytes.
    /// </summary>
    public Simulation? Try(Command command)
    {
        var copy = new Simulation(State.FromBytes(State.ToBytes()), content, Start);
        return copy.Apply(command) ? copy : null;
    }

    /// <summary>The systems the flown ship can jump to from here, by id.</summary>
    public IReadOnlyList<int> JumpTargets()
    {
        var range = Sheet[Stat.JumpRange];
        return Galaxy.Systems
            .Where(s => s.Id != Pilot.System && Galaxy.DistanceSquaredCly(Pilot.System, s.Id) <= range * range)
            .Select(s => s.Id)
            .ToArray();
    }

    // Commands

    /// <summary>Applies a command on the current tick and logs it. False means the command made no sense and changed nothing.</summary>
    public bool Apply(Command command)
    {
        var applied = command switch
        {
            Mine c => ApplyMine(c),
            Dock c => ApplyDock(c),
            Undock => ApplyUndock(),
            Sell c => ApplySell(c),
            Jump c => ApplyJump(c),
            Grant c => ApplyGrant(c),
            GrantOre c => ApplyGrantOre(c),
            ProgressCommand c => Progress.Apply(c),
            _ => false,
        };
        if (applied) log.Add(new Logged(State.Tick, command));
        return applied;
    }

    bool Docked => Pilot.Docked != State.NotDocked;

    /// <summary>
    /// The beam time a report may claim is the time since the last accepted report plus one tick, capped by the table,
    /// so a report can never take more than the beam could have cut; a longer report is scaled down band by band. Yield
    /// and strain are linear in the bands and the part of a unit carries to the next report, so many short reports give
    /// what one long one does. The ore is taken before the strain, so the report that bursts a rock still yields.
    /// </summary>
    bool ApplyMine(Mine c)
    {
        if (Docked || c.InnerMs < 0 || c.OuterMs < 0 || c.OffMs < 0 || c.Asteroid.System != Pilot.System) return false;
        long inner = c.InnerMs, outer = c.OuterMs, off = c.OffMs, beam = inner + outer + off;
        if (beam <= 0) return false;
        var asteroid = Galaxy.Asteroid(c.Asteroid);
        if (asteroid is null) return false;
        var sheet = Sheet;
        long left = OreLeft(c.Asteroid), room = sheet.Hold.Free, rate = sheet[Stat.MiningRate];
        if (left <= 0 || room <= 0 || rate <= 0) return false;

        long allowed = content.Galaxy.MineReportMaxMs;
        if (Pilot.LastMineTick != Pilot.NeverMined) allowed = Math.Min(allowed, (State.Tick - Pilot.LastMineTick + 1) * content.TickMs);
        if (beam > allowed) (inner, outer, off) = (inner * allowed / beam, outer * allowed / beam, off * allowed / beam);

        var parts = Pilot.MineRemainder + Mining.Yield(content.Mining, rate, inner, outer);
        var units = parts / Mining.UnitParts;
        var taken = Math.Min(units, Math.Min(left, room));
        // Ore the asteroid or the cargo could not take is lost with its part of a unit.
        Pilot.MineRemainder = taken == units ? parts % Mining.UnitParts : 0;
        Pilot.LastMineTick = State.Tick;

        var was = State.mined.GetValueOrDefault(c.Asteroid);
        var worked = new MinedAsteroid(was.Taken + taken, Math.Min(Mining.FullStrain, was.Strain + Mining.Strain(Grade(c.Asteroid), outer, off)));
        if (worked != was) State.mined[c.Asteroid] = worked;
        if (worked.Burst) Pilot.MineRemainder = 0;
        if (taken == 0) return true;
        Pilot.cargo[asteroid.Ore] = Pilot.cargo.GetValueOrDefault(asteroid.Ore) + taken;
        Ledger.Earn(Pilot, taken * content.Upgrades.Xp.OreMined, 0);
        return true;
    }

    bool ApplyDock(Dock c)
    {
        if (Docked || Galaxy.System(Pilot.System).Station?.Id != c.Station) return false;
        Pilot.Docked = c.Station;
        return true;
    }

    bool ApplyUndock()
    {
        if (!Docked) return false;
        Pilot.Docked = State.NotDocked;
        return true;
    }

    bool ApplySell(Sell c)
    {
        if (!Docked || Price(Pilot.Docked, c.Ore) is not long price) return false;
        var sold = Math.Min(c.Units, Pilot.cargo.GetValueOrDefault(c.Ore));
        if (sold <= 0) return false;
        var left = Pilot.cargo[c.Ore] - sold;
        if (left == 0) Pilot.cargo.Remove(c.Ore);
        else Pilot.cargo[c.Ore] = left;
        Ledger.Earn(Pilot, sold * content.Upgrades.Xp.OreSold, sold * price);
        return true;
    }

    bool ApplyJump(Jump c)
    {
        if (Docked || !JumpTargets().Contains(c.System)) return false;
        Pilot.System = c.System;
        return true;
    }

    /// <summary>Through the ledger, as every balance change is; a negative grant stops at zero, and one that changes nothing is refused.</summary>
    bool ApplyGrant(Grant c)
    {
        long credits = Math.Max(c.Credits, -Pilot.Credits), xp = Math.Max(c.Xp, -Pilot.ResearchXp);
        if (credits == 0 && xp == 0) return false;
        Ledger.Earn(Pilot, xp, credits);
        return true;
    }

    /// <summary>Adds up to the hold's free room, or takes away up to what is carried.</summary>
    bool ApplyGrantOre(GrantOre c)
    {
        if (content.Ore(c.Ore) is null) return false;
        var held = Pilot.cargo.GetValueOrDefault(c.Ore);
        var units = c.Units >= 0 ? Math.Min(c.Units, Math.Max(0, Sheet.Hold.Free)) : Math.Max(c.Units, -held);
        if (units == 0) return false;
        if (held + units == 0) Pilot.cargo.Remove(c.Ore);
        else Pilot.cargo[c.Ore] = held + units;
        return true;
    }

    /// <summary>Why the state cannot stand in this galaxy whatever the tables say, or null when it can.</summary>
    string? Invalid()
    {
        var s = State;
        var p = Pilot;
        if (s.Tick < 0) return $"tick {s.Tick} is negative";
        if (p.Credits < 0) return $"credits {p.Credits} are negative";
        if (p.MineRemainder is < 0 or >= Mining.UnitParts) return $"a mining remainder of {p.MineRemainder} parts";
        if (p.LastMineTick != Pilot.NeverMined && (p.LastMineTick < 0 || p.LastMineTick > s.Tick)) return $"a last mine at tick {p.LastMineTick}";
        if (Galaxy.Find(p.System) is null) return $"no system {p.System}";
        if (p.ResearchXp < 0) return $"research xp {p.ResearchXp} is negative";
        if (p.Docked != State.NotDocked && Galaxy.System(p.System).Station?.Id != p.Docked) return $"docked at {p.Docked}, which is not the station of system {p.System}";
        foreach (var (ore, units) in p.cargo)
            if (content.Ore(ore) is null || units <= 0) return $"the cargo has {units} of ore {ore}";
        foreach (var (asteroid, worked) in s.mined)
            if (Galaxy.Find(asteroid.System) is null || asteroid.Index < 0 || worked.Taken < 0 || worked.Strain is < 0 or > Mining.FullStrain || worked == default)
                return $"{worked.Taken} taken with strain {worked.Strain} from asteroid {asteroid}";
        return Unmade();
    }

    /// <summary>
    /// What no command can make in the hangar: an unknown hull or node, a node in the wrong kind of line or place, a part
    /// owned but not researched or fitted but not owned, a stored stock node, a ship number never given out, a count of
    /// zero or less, a flown ship not owned. A loadout over a limit or more ships than berths is what a retune looks like, and loads.
    /// </summary>
    string? Unmade()
    {
        var h = State.Hangar;
        var u = content.Upgrades;
        bool Is(NodeId node, LineKind kind) => u.LineOf(node)?.Kind == kind;
        if (!h.Ships.ContainsKey(h.Active)) return $"the flown {h.Active} is not owned";
        if (h.BerthsBought < 0) return $"{h.BerthsBought} berths bought";
        foreach (var node in h.Tech.Concat(h.Stores.Keys))
            if (!Is(node, LineKind.Tech)) return $"{node} is not a module";
        foreach (var (node, count) in h.Stores)
            if (count <= 0) return $"{count} of {node} in the stores";
        foreach (var ship in h.Ships.Values)
        {
            if (ship.Id.Value < 1 || ship.Id.Value > h.ShipsBought || ship.Paid < 0) return $"{ship.Id} of {h.ShipsBought} bought, paid {ship.Paid}";
            if (content.Ship(ship.Hull) is not { } hull) return $"{ship.Id} has no hull {ship.Hull}";
            foreach (var node in ship.Research.Concat(ship.Owned))
                if (!Is(node, LineKind.Core) || ShipRules.IsStock(content, ship, node)) return $"{ship.Id} holds {node}, which is no part or its stock";
            foreach (var node in ship.Owned)
                if (!ship.Research.Contains(node)) return $"{ship.Id} owns {node} without its research";
            foreach (var (line, node) in ship.Fitted)
                if (u.LineOf(node)?.Id != line || (Is(node, LineKind.Core) && !ship.Owned.Contains(node))) return $"{ship.Id} has {node} fitted in {line} without owning it there";
        }
        return null;
    }
}
