namespace Sim;

/// <summary>The save file: the three versions, then the state (<see cref="State.ToBytes"/>).</summary>
public static class Saves
{
    public static byte[] Write(Simulation sim) => sim.State.ToBytes();

    /// <summary>
    /// The saved game, or null when there is no save. Another layout version is refused. A save from another generator
    /// or content version loads as it is and keeps its versions, so a migration can hook in on them.
    /// </summary>
    public static Simulation? Read(byte[]? save, Content content)
    {
        if (save is null || save.Length == 0) return null;
        return new Simulation(State.FromBytes(save), content, save);
    }
}

/// <summary>
/// A replay: the seed, the save it began from (null for a new game) and the command log since. Its file carries the
/// versions it was recorded with, and runs only on those.
/// </summary>
public sealed record ReplayFile(ulong Seed, byte[]? Start, IReadOnlyList<Logged> Log)
{
    // Wire tags, one per command type, never reused. 5 was the buy-ship command without a trade-in choice.
    const byte MineTag = 1, DockTag = 2, UndockTag = 3, SellTag = 4, JumpTag = 6, ResearchTag = 7, BuyTag = 8, FitTag = 9,
        UnfitTag = 10, BuyShipTag = 11, BoardTag = 12, SellShipTag = 13, BuyBerthTag = 14, GrantTag = 15, GrantOreTag = 16;

    /// <summary>The session so far, from where it began.</summary>
    public static ReplayFile Of(Simulation sim) => new(sim.State.Seed, sim.Start, sim.Log.ToArray());

    /// <summary>Runs the replay from its start to a tick.</summary>
    public Simulation Run(Content content, long untilTick) =>
        Simulation.Run(Saves.Read(Start, content) ?? new Simulation(Seed, content), Log, untilTick);

    public byte[] ToBytes(Content content)
    {
        using var bytes = new MemoryStream();
        using var w = new BinaryWriter(bytes);
        w.Write(State.SchemaVersion);
        w.Write(Galaxy.GeneratorVersion);
        w.Write(content.ContentVersion);
        w.Write(Seed);
        w.Write(Start?.Length ?? 0);
        if (Start is not null) w.Write(Start);
        w.Write(Log.Count);
        foreach (var (tick, command) in Log)
        {
            w.Write(tick);
            switch (command)
            {
                case Mine c: w.Write(MineTag); w.Write(c.Asteroid.System); w.Write(c.Asteroid.Index); w.Write(c.InnerMs); w.Write(c.OuterMs); w.Write(c.OffMs); break;
                case Dock c: w.Write(DockTag); w.Write(c.Station); break;
                case Undock: w.Write(UndockTag); break;
                case Sell c: w.Write(SellTag); w.Write(c.Ore); w.Write(c.Units); break;
                case Jump c: w.Write(JumpTag); w.Write(c.System); break;
                // Ship numbers start at 1, so 0 stands for a module's missing ship.
                case Research c: w.Write(ResearchTag); w.Write(c.Node.Value); w.Write(c.Ship?.Value ?? 0); break;
                case Buy c: w.Write(BuyTag); w.Write(c.Node.Value); w.Write(c.Ship?.Value ?? 0); break;
                case Fit c: w.Write(FitTag); w.Write(c.Ship.Value); w.Write(c.Node.Value); break;
                case Unfit c: w.Write(UnfitTag); w.Write(c.Ship.Value); w.Write(c.Line.Value); break;
                case BuyShip c: w.Write(BuyShipTag); w.Write(c.Hull); w.Write(c.TradeIn); break;
                case Board c: w.Write(BoardTag); w.Write(c.Ship.Value); break;
                case SellShip c: w.Write(SellShipTag); w.Write(c.Ship.Value); break;
                case BuyBerth: w.Write(BuyBerthTag); break;
                case Grant c: w.Write(GrantTag); w.Write(c.Credits); w.Write(c.Xp); break;
                case GrantOre c: w.Write(GrantOreTag); w.Write(c.Ore); w.Write(c.Units); break;
                default: throw new ArgumentException($"no wire tag for {command.GetType().Name}");
            }
        }
        w.Flush();
        return bytes.ToArray();
    }

    static ShipId? Holder(int ship) => ship == 0 ? null : new ShipId(ship);

    /// <summary>Refuses a replay recorded with any other schema, generator or content version.</summary>
    public static ReplayFile Read(byte[] replay, Content content)
    {
        try
        {
            using var r = new BinaryReader(new MemoryStream(replay));
            int schema = r.ReadInt32(), generator = r.ReadInt32(), contentVersion = r.ReadInt32();
            if (schema != State.SchemaVersion || generator != Galaxy.GeneratorVersion || contentVersion != content.ContentVersion)
                throw new InvalidDataException(
                    $"This replay was recorded with layout {schema}, generator {generator} and content {contentVersion}; " +
                    $"this build is layout {State.SchemaVersion}, generator {Galaxy.GeneratorVersion} and content {content.ContentVersion}, so it cannot run it.");
            var seed = r.ReadUInt64();
            var startLength = r.ReadInt32();
            if (startLength < 0) throw new InvalidDataException("The replay's start has a negative length.");
            var start = startLength == 0 ? null : r.ReadBytes(startLength);
            if (start is not null && start.Length != startLength) throw new EndOfStreamException();
            var count = r.ReadInt32();
            var log = new List<Logged>();
            for (var i = 0; i < count; i++)
            {
                var tick = r.ReadInt64();
                var tag = r.ReadByte();
                Command command = tag switch
                {
                    MineTag => new Mine(new AsteroidId(r.ReadInt32(), r.ReadInt32()), r.ReadInt32(), r.ReadInt32(), r.ReadInt32()),
                    DockTag => new Dock(r.ReadInt32()),
                    UndockTag => new Undock(),
                    SellTag => new Sell(r.ReadInt32(), r.ReadInt64()),
                    JumpTag => new Jump(r.ReadInt32()),
                    ResearchTag => new Research(new NodeId(r.ReadString()), Holder(r.ReadInt32())),
                    BuyTag => new Buy(new NodeId(r.ReadString()), Holder(r.ReadInt32())),
                    FitTag => new Fit(new ShipId(r.ReadInt32()), new NodeId(r.ReadString())),
                    UnfitTag => new Unfit(new ShipId(r.ReadInt32()), new LineId(r.ReadString())),
                    BuyShipTag => new BuyShip(r.ReadInt32(), r.ReadBoolean()),
                    BoardTag => new Board(new ShipId(r.ReadInt32())),
                    SellShipTag => new SellShip(new ShipId(r.ReadInt32())),
                    BuyBerthTag => new BuyBerth(),
                    GrantTag => new Grant(r.ReadInt64(), r.ReadInt64()),
                    GrantOreTag => new GrantOre(r.ReadInt32(), r.ReadInt64()),
                    _ => throw new InvalidDataException($"The replay has an unknown command tag {tag}."),
                };
                log.Add(new Logged(tick, command));
            }
            if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("The replay has bytes after its end.");
            return new ReplayFile(seed, start, log);
        }
        catch (EndOfStreamException)
        {
            throw new InvalidDataException("The replay is cut short.");
        }
    }
}
