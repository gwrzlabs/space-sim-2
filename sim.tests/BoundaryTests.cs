using System.Text.RegularExpressions;
using Xunit;

namespace Sim.Tests;

public class BoundaryTests
{
    [Fact]
    public void The_sim_library_references_no_engine()
    {
        var engine = typeof(Simulation).Assembly.GetReferencedAssemblies()
            .Where(a => a.Name!.StartsWith("Godot", StringComparison.OrdinalIgnoreCase))
            .Select(a => a.Name);
        Assert.Empty(engine);
    }

    // The banned-symbol analyzer does not see the float and double keywords, so this reads the source.
    [Fact]
    public void No_float_appears_anywhere_in_the_sim_source()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "space-sim-2.sln"))) root = root.Parent!;
        var files = Directory.GetFiles(Path.Combine(root.FullName, "sim"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains("/obj/") && !f.Contains("/bin/")).ToArray();
        Assert.NotEmpty(files);

        var floats = new List<string>();
        foreach (var file in files)
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var code = Regex.Replace(lines[i], "//.*$|\"(\\\\.|[^\"\\\\])*\"", "");
                if (Regex.IsMatch(code, @"\b(float|double|Single|Double|MathF|Half)\b|\b\d+\.\d+|\b\d+[fFdD]\b"))
                    floats.Add($"{Path.GetFileName(file)}:{i + 1}: {lines[i].Trim()}");
            }
        }
        Assert.Empty(floats);
    }
}

public class StateShapeTests
{
    static IEnumerable<string> Writable(Type type) =>
        type.GetProperties().Where(p => p.SetMethod is { IsPublic: true }).Select(p => $"{type.Name}.{p.Name}")
            .Concat(type.GetFields().Where(f => !f.IsLiteral).Select(f => $"{type.Name}.{f.Name}"));

    [Fact]
    public void Code_outside_the_sim_cannot_write_the_state()
    {
        Assert.Empty(new[] { typeof(State), typeof(Pilot), typeof(Hangar), typeof(OwnedShip) }.SelectMany(Writable));

        var sim = new Simulation(42, Content.Load());
        Assert.Throws<NotSupportedException>(() => ((IDictionary<int, long>)sim.State.Pilot.Cargo)[0] = 5);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<AsteroidId, MinedAsteroid>)sim.State.Mined)[new AsteroidId(0, 0)] = new MinedAsteroid(5, 0));
    }

    [Fact]
    public void A_pilot_s_fields_live_in_one_pilot_inside_the_state()
    {
        Assert.Equal(
            ["Cargo", "Credits", "Docked", "LastMineTick", "MineRemainder", "ResearchXp", "System"],
            typeof(Pilot).GetProperties().Select(p => p.Name).Order());
        Assert.Equal(
            ["ContentVersion", "GeneratorVersion", "Hangar", "Mined", "Pilot", "Seed", "Tick"],
            typeof(State).GetProperties().Select(p => p.Name).Order());
    }
}
