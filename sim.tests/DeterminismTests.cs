using Xunit;

namespace Sim.Tests;

/// <summary>The sim half of the stage 1 gate as one scripted play, and the saves, replays and hashes that rest on it.</summary>
public class DeterminismTests
{
    static readonly Content Shipped = Content.Load();

    const int Tarrow = 0, Sellen = 1, Vigil = 2;
    const int Wharf = 0, Exchange = 1;
    const int Tern = 1;
    const int Ferrite = 0, Rime = 1;

    /// <summary>Ticks between two commands: about the time a player takes.</summary>
    const long Pause = 20;

    /// <summary>
    /// Mine at Tarrow and sell at the Wharf until the Tern is paid for, buy it, undock, jump to Vigil, mine rime,
    /// jump home through Tarrow to Sellen and sell there. Played live, so its log is what a player's would be.
    /// </summary>
    static Simulation Play()
    {
        var sim = new Simulation(42, Shipped);
        void Send(Command command)
        {
            sim.RunTo(sim.State.Tick + Pause);
            Assert.True(sim.Apply(command), $"refused at tick {sim.State.Tick}: {command}");
        }
        void FillCargo(int ore)
        {
            // Two-second beam reports, as the game sends while the beam stays on an asteroid.
            foreach (var asteroid in sim.Galaxy.System(sim.State.Pilot.System).Asteroids.Where(r => r.Ore == ore))
                while (sim.Sheet.Hold.Free > 0 && sim.OreLeft(asteroid.Id) > 0) Send(new Mine(asteroid.Id, 2_000, 0, 0));
        }
        void SellAll()
        {
            foreach (var (ore, units) in sim.State.Pilot.Cargo.ToArray()) Send(new Sell(ore, units));
        }

        var buy = new BuyShip(Tern, TradeIn: true);
        while (true)
        {
            FillCargo(Ferrite);
            Send(new Dock(Wharf));
            SellAll();
            if (sim.Progress.Check(buy).Ok) break;
            Send(new Undock());
        }
        Send(buy);
        Send(new Undock());
        Send(new Jump(Vigil));
        FillCargo(Rime);
        Send(new Jump(Tarrow));
        Send(new Jump(Sellen));
        Send(new Dock(Exchange));
        SellAll();
        return sim;
    }

    static readonly Simulation Played = Play();
    static readonly IReadOnlyList<Logged> Script = Played.Log;
    static readonly long End = Played.State.Tick + 100;

    [Fact]
    public void The_gate_play_ends_docked_at_Sellen_in_the_Tern_with_the_rime_sold()
    {
        var s = Played.State;
        Assert.Equal((Sellen, Exchange, Tern), (s.Pilot.System, s.Pilot.Docked, Played.Ship.Id));
        Assert.Empty(s.Pilot.Cargo);
        Assert.Contains(s.Mined.Keys, r => r.System == Vigil);
        Assert.Contains(s.Mined.Keys, r => r.System == Tarrow);
    }

    [Fact]
    public void The_state_hash_of_the_gate_play_is_pinned_so_another_chip_must_match_it()
    {
        var state = Simulation.Replay(42, Shipped, Script, End).State;
        Assert.Equal((3_060L, 9_524L, 148), (state.Tick, state.Pilot.Credits, Script.Count));
        // Every unit mined was sold, at one xp for each, and the Drifter was traded in for the Tern.
        Assert.Equal((2_040L, 2 * state.Mined.Values.Sum(m => m.Taken), 1), (state.Pilot.ResearchXp, state.Pilot.ResearchXp, state.Hangar.Ships.Count));
        Assert.Equal(0x3D35F30F8E72988EUL, state.Hash());
    }

    [Fact]
    public void The_same_seed_and_command_log_give_the_same_state_hash()
    {
        Assert.Equal(Simulation.Replay(42, Shipped, Script, End).State.Hash(), Simulation.Replay(42, Shipped, Script, End).State.Hash());
    }

    [Fact]
    public void The_gate_play_saved_and_loaded_at_its_end_has_the_same_hash()
    {
        var loaded = Saves.Read(Saves.Write(Played), Shipped)!;
        Assert.Equal(Played.State.Hash(), loaded.State.Hash());
        Assert.Equal(Played.State.ToBytes(), loaded.State.ToBytes());
    }

    public static TheoryData<int> SavePoints => new() { 0, Script.Count / 3, Script.Count * 2 / 3, Script.Count - 1 };

    [Theory]
    [MemberData(nameof(SavePoints))]
    public void A_save_loaded_midway_reaches_the_same_hash_as_an_unbroken_run(int command)
    {
        var saveTick = Script[command].Tick;
        var unbroken = Simulation.Replay(42, Shipped, Script, End);

        var before = Simulation.Replay(42, Shipped, Script.Where(e => e.Tick < saveTick), saveTick);
        var loaded = Saves.Read(Saves.Write(before), Shipped)!;
        foreach (var entry in Script.Where(e => e.Tick >= saveTick))
        {
            loaded.RunTo(entry.Tick);
            Assert.True(loaded.Apply(entry.Command));
        }
        loaded.RunTo(End);

        Assert.Equal(unbroken.State.Hash(), loaded.State.Hash());
    }

    [Fact]
    public void No_save_gives_no_game()
    {
        Assert.Null(Saves.Read(null, Shipped));
        Assert.Null(Saves.Read([], Shipped));
    }

    [Fact]
    public void A_save_with_another_layout_version_is_refused_with_a_clear_message()
    {
        var save = Saves.Write(Played);
        BitConverter.GetBytes(State.SchemaVersion + 1).CopyTo(save, 0);
        var error = Assert.Throws<InvalidDataException>(() => Saves.Read(save, Shipped));
        Assert.Contains("layout version", error.Message);
    }

    [Fact]
    public void A_save_cut_short_or_naming_what_no_table_change_explains_is_refused()
    {
        var save = Saves.Write(Played);
        Assert.Throws<InvalidDataException>(() => Saves.Read(save[..^3], Shipped));
        Assert.Throws<InvalidDataException>(() => Saves.Read([.. save, 0], Shipped));

        var docked = new Simulation(42, Shipped);
        docked.State.Pilot.Docked = Exchange;
        var error = Assert.Throws<InvalidDataException>(() => Saves.Read(docked.State.ToBytes(), Shipped));
        Assert.Contains("docked", error.Message);

        var elsewhere = new Simulation(42, Shipped);
        elsewhere.State.mined[new AsteroidId(99, 0)] = new MinedAsteroid(5, 0);
        Assert.Throws<InvalidDataException>(() => Saves.Read(elsewhere.State.ToBytes(), Shipped));

        var unknownOre = new Simulation(42, Shipped);
        unknownOre.State.Pilot.cargo[99] = 5;
        Assert.Throws<InvalidDataException>(() => Saves.Read(unknownOre.State.ToBytes(), Shipped));

        var unknownShip = new Simulation(42, Shipped);
        unknownShip.State.Hangar.Active = new ShipId(99);
        Assert.Throws<InvalidDataException>(() => Saves.Read(unknownShip.State.ToBytes(), Shipped));
    }

    [Fact]
    public void A_save_still_loads_when_asteroids_shrink_and_ore_left_stays_at_zero_or_more()
    {
        var poorer = Shipped with { Galaxy = Shipped.Galaxy with { Layout = Shipped.Galaxy.Layout with { AsteroidUnitsPerSizeM = 1 } } };
        var loaded = Saves.Read(Saves.Write(Played), poorer)!;
        Assert.All(loaded.State.Mined.Keys, a => Assert.InRange(loaded.OreLeft(a), 0, long.MaxValue));
        Assert.Contains(loaded.State.Mined.Keys, a => loaded.OreLeft(a) == 0);
        Assert.Equal(Played.State.ToBytes(), Saves.Write(loaded));
    }

    [Fact]
    public void A_save_still_loads_when_the_ship_carries_less_and_mining_waits_until_there_is_room()
    {
        var sim = new Simulation(42, Shipped);
        var asteroid = sim.Galaxy.System(Tarrow).Asteroids.First(a => a.Units > 200).Id;
        while (sim.Sheet.Hold.Free > 0)
        {
            sim.RunTo(sim.State.Tick + 20);
            Assert.True(sim.Apply(new Mine(asteroid, 2_000, 0, 0)));
        }
        // The Drifter's frame 60 lighter leaves half its hold.
        var halved = Shipped with { Ships = Shipped.Ships with { Hulls = Shipped.Ships.Hulls.Select(h => h with
        {
            Base = h.Base.Select(e => e.Stat == Stat.MassCapacity ? e with { Add = e.Add - 60 } : e).ToArray(),
        }).ToArray() } };

        var loaded = Saves.Read(Saves.Write(sim), halved)!;

        Assert.Equal(120, loaded.CargoUsed);
        Assert.Equal(60, loaded.Sheet.Hold.Limit);
        loaded.RunTo(loaded.State.Tick + 20);
        Assert.False(loaded.Apply(new Mine(asteroid, 2_000, 0, 0)));
        Assert.True(loaded.Apply(new Dock(Wharf)));
        Assert.True(loaded.Apply(new Sell(Ferrite, 100)));
        Assert.True(loaded.Apply(new Undock()));
        loaded.RunTo(loaded.State.Tick + 20);
        Assert.True(loaded.Apply(new Mine(asteroid, 2_000, 0, 0)));
    }

    [Fact]
    public void A_save_keeps_the_generator_and_content_versions_it_was_written_with()
    {
        var save = Saves.Write(Played);
        BitConverter.GetBytes(1).CopyTo(save, 4);
        BitConverter.GetBytes(Shipped.ContentVersion - 1).CopyTo(save, 8);

        var loaded = Saves.Read(save, Shipped)!;

        Assert.Equal((1, Shipped.ContentVersion - 1), (loaded.State.GeneratorVersion, loaded.State.ContentVersion));
        Assert.Equal(save, Saves.Write(loaded));
    }

    [Fact]
    public void A_replay_file_of_a_new_game_runs_back_to_the_same_hash()
    {
        var file = ReplayFile.Read(ReplayFile.Of(Played).ToBytes(Shipped), Shipped);
        Assert.Equal(42UL, file.Seed);
        Assert.Null(file.Start);
        Assert.Equal(Script, file.Log);
        Assert.Equal(Played.State.Hash(), file.Run(Shipped, Played.State.Tick).State.Hash());
    }

    [Fact]
    public void A_replay_written_after_a_load_starts_from_that_save_and_reaches_the_live_hash()
    {
        var first = new Simulation(42, Shipped);
        var asteroid = first.Galaxy.System(Tarrow).Asteroids[0].Id;
        first.RunTo(30);
        Assert.True(first.Apply(new Mine(asteroid, 2_000, 0, 0)));
        first.RunTo(60);

        var live = Saves.Read(Saves.Write(first), Shipped)!;
        live.RunTo(90);
        Assert.True(live.Apply(new Mine(asteroid, 1_300, 0, 0)));
        live.RunTo(120);
        Assert.True(live.Apply(new Mine(asteroid, 2_000, 0, 0)));
        live.RunTo(150);

        var file = ReplayFile.Read(ReplayFile.Of(live).ToBytes(Shipped), Shipped);
        Assert.Equal(Saves.Write(first), file.Start);
        Assert.Equal(live.State.Hash(), file.Run(Shipped, live.State.Tick).State.Hash());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(8)]
    public void A_replay_with_any_other_version_is_refused(int offset)
    {
        var replay = ReplayFile.Of(Played).ToBytes(Shipped);
        replay[offset]++;
        var error = Assert.Throws<InvalidDataException>(() => ReplayFile.Read(replay, Shipped));
        Assert.Contains("cannot run it", error.Message);
    }

    [Fact]
    public void A_replay_recorded_under_other_content_is_refused()
    {
        var replay = ReplayFile.Of(Played).ToBytes(Shipped with { ContentVersion = Shipped.ContentVersion + 1 });
        Assert.Throws<InvalidDataException>(() => ReplayFile.Read(replay, Shipped));
    }

    [Fact]
    public void The_state_hash_covers_the_versions()
    {
        var a = new Simulation(42, Shipped);
        var b = new Simulation(42, Shipped with { ContentVersion = Shipped.ContentVersion + 1 });
        Assert.NotEqual(a.State.Hash(), b.State.Hash());
    }

    [Fact]
    public void Another_seed_gives_another_galaxy()
    {
        var a = new Simulation(42, Shipped).Galaxy.System(Tarrow).Asteroids;
        var b = new Simulation(43, Shipped).Galaxy.System(Tarrow).Asteroids;
        var differing = a.Zip(b).Count(p => (p.First.X, p.First.Z) != (p.Second.X, p.Second.Z));
        Assert.True(differing > a.Count / 2, $"only {differing} of {a.Count} asteroids moved between seeds");
    }
}
