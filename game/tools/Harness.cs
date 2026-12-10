using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Game;

/// <summary>A scene the tools can put into a named, repeatable view.</summary>
public interface IPosed
{
    string[] Poses { get; }
    void Pose(string name);
}

/// <summary>A scene the tools can fly along a scripted path, one fixed step a frame.</summary>
public interface IFlown
{
    double Duration { get; }
    void Fly(double seconds);
}

/// <summary>
/// The capture tool and the frame budget gate. Does nothing unless the game starts with --shots or --budget after "--".
/// Both draw the game off screen at the asked size and force every frame themselves, so nothing has to show:
/// the window sits off the desktop and never takes focus, as harness.sh sets it up.
/// </summary>
public partial class Harness : Node
{
    record Shot(string Name, string Scene, string Pose, int Detail = 100, bool Hud = false);
    record ShotList(int[][] Sizes, Shot[] Shots);
    record Timed(string Name, string Scene, string Pose);
    record BudgetFile(double BudgetMs, double MaxBudgetMs, double BlockMs, double HitchMs, int[] Size, int Detail, double WarmSeconds, double MeasureSeconds, double SlowerPercent, double SlowerMs, int Rounds, int Rechecks, Timed[] Shots);
    record Measured(string Shot, double BestMs, double WallMs, double WallP95Ms, double CpuMs, int Frames);
    record BudgetRun(string Size, int Detail, double BudgetMs, string? Accepted, Measured[] Shots, string Preset = "high", string Thermal = "nominal");

    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    static string ToolsDir => ProjectSettings.GlobalizePath("res://tools/");
    static string RepoDir => Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), ".."));

    SubViewport? stage;
    Camera3D? stageCamera;
    RenderingDevice device = null!;
    Rid syncTexture;

    public override void _Ready()
    {
        // After the scene, so the off-screen camera copies this frame's view, not the last one's.
        ProcessPriority = 1000;
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--shots")) Run(() => Shots(args));
        else if (args.Contains("--budget")) Run(() => Budget(args));
        else if (args.Contains("--sequence")) Run(() => Sequence(args));
    }

    public override void _Process(double delta)
    {
        if (stageCamera == null || GetViewport().GetCamera3D() is not { } camera) return;
        stageCamera.GlobalTransform = camera.GlobalTransform;
        stageCamera.Fov = camera.Fov;
        stageCamera.Near = camera.Near;
        stageCamera.Far = camera.Far;
        stageCamera.Environment = camera.Environment;
        stageCamera.Attributes = camera.Attributes;
    }

    async void Run(Func<Task<int>> tool)
    {
        var code = 2;
        try
        {
            // Autoloads are ready before the first scene is; give it two frames.
            for (var i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            code = await tool();
        }
        catch (Exception e)
        {
            GD.PrintErr($"harness: {e}");
        }
        if (syncTexture.IsValid) device.FreeRid(syncTexture);
        // The wrapper reads this line: a pipe hides the engine's own exit code.
        GD.Print($"harness exit {code}");
        GetTree().Quit(code);
    }

    static string? Arg(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>--detail N draws the full-detail shots at N% render scale, to show two scenes at the same cost.</summary>
    static int? DetailArg(string[] args) => Arg(args, "--detail") is { } text ? int.Parse(text) : null;

    /// <summary>Moves the 3D picture and the HUD into an off-screen viewport of exactly this size.</summary>
    void Stage(Vector2I size)
    {
        if (stage == null)
        {
            var window = GetViewport();
            stage = new SubViewport
            {
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                Msaa3D = window.Msaa3D,
                ScreenSpaceAA = window.ScreenSpaceAA,
                UseTaa = window.UseTaa,
                UseDebanding = window.UseDebanding,
            };
            AddChild(stage);
            stageCamera = new Camera3D { Current = true };
            stage.AddChild(stageCamera);
            window.Disable3D = true;
            Hud.Instance.Reparent(stage);
            Detail.Instance.Target = stage;

            // The engine stops drawing a window nobody can see, so the tools draw each frame themselves.
            RenderingServer.RenderLoopEnabled = false;
            device = RenderingServer.GetRenderingDevice();
            var format = new RDTextureFormat
            {
                Width = 1,
                Height = 1,
                Format = RenderingDevice.DataFormat.R8G8B8A8Unorm,
                UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanCopyFromBit | RenderingDevice.TextureUsageBits.CanUpdateBit,
            };
            syncTexture = device.TextureCreate(format, new RDTextureView(), [new byte[4]]);
        }
        stage.Size = size;
    }

    /// <summary>Draws one frame without showing it and waits until the GPU has finished it. Returns the milliseconds that took.</summary>
    double DrawSynced()
    {
        var start = Time.GetTicksUsec();
        RenderingServer.ForceDraw(false);
        // Reading any texture back makes the engine wait for every frame it has sent to the GPU.
        device.TextureGetData(syncTexture, 0);
        return (Time.GetTicksUsec() - start) / 1000.0;
    }

    async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            DrawSynced();
        }
    }

    async Task<IPosed> Open(string scene)
    {
        if (GetTree().CurrentScene?.SceneFilePath != scene)
        {
            GetTree().ChangeSceneToFile(scene);
            await Frames(2);
        }
        return GetTree().CurrentScene as IPosed ?? throw new InvalidOperationException($"{scene} has no poses (IPosed)");
    }

    async Task<int> Shots(string[] args)
    {
        var list = JsonSerializer.Deserialize<ShotList>(File.ReadAllText(Path.Combine(ToolsDir, "shots.json")), Json)!;
        var outDir = Arg(args, "--out") ?? Path.Combine(RepoDir, "out", "shots");
        Directory.CreateDirectory(outDir);
        // --only a,b shoots just those shots.
        var only = Arg(args, "--only")?.Split(',');

        foreach (var size in list.Sizes)
        {
            Stage(new Vector2I(size[0], size[1]));
            foreach (var shot in list.Shots)
            {
                if (only != null && !only.Contains(shot.Name)) continue;
                var scene = await Open(shot.Scene);
                scene.Pose(shot.Pose);
                Detail.Instance.Set(shot.Detail == Detail.Max ? DetailArg(args) ?? shot.Detail : shot.Detail);
                Hud.Instance.Visible = shot.Hud;
                await Frames(6);
                var image = stage!.GetTexture().GetImage();
                var path = Path.Combine(outDir, $"{shot.Name}-{image.GetWidth()}x{image.GetHeight()}.png");
                image.SavePng(path);
                GD.Print($"shot {path}");
            }
        }
        return 0;
    }

    async Task<int> Budget(string[] args)
    {
        var budgetPath = Path.Combine(ToolsDir, "budget.json");
        var file = JsonSerializer.Deserialize<BudgetFile>(File.ReadAllText(budgetPath), Json)!;
        // --only a,b times just those shots, to chase one shot's cost; such a run is never a baseline.
        var only = Arg(args, "--only")?.Split(',');
        if (only != null)
        {
            if (args.Contains("--save") || args.Contains("--calibrate")) throw new ArgumentException("--only cannot save a baseline or calibrate");
            file = file with { Shots = file.Shots.Where(t => only.Contains(t.Name)).ToArray() };
        }
        var preset = Arg(args, "--preset") ?? "high";
        var budgetMs = BudgetFor(file, preset);
        // A stage gate heats the laptop on purpose, so it is held to the budget alone (D13).
        var warmed = args.Contains("--warm");
        // Between stage gates a shot over budget is reported, and only a structure-sized miss fails (D29).
        var strict = warmed || args.Contains("--strict");
        var reportOnly = preset == "max";
        var warm = double.Parse(Arg(args, "--warm") ?? file.WarmSeconds.ToString());
        var seconds = double.Parse(Arg(args, "--seconds") ?? file.MeasureSeconds.ToString());
        var load = args.Contains("--load");
        var calibrate = args.Contains("--calibrate");
        var rounds = calibrate ? Math.Max(file.Rounds, CalibrationRounds) : file.Rounds;

        var detail = DetailArg(args) ?? file.Detail;
        Stage(new Vector2I(file.Size[0], file.Size[1]));
        Detail.Instance.Set(detail);
        Hud.Instance.Visible = true;
        var view = stage!.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(view, true);
        await Frames(10);

        var wall = file.Shots.ToDictionary(t => t.Name, _ => new List<double>());
        var cpu = file.Shots.ToDictionary(t => t.Name, _ => new List<double>());
        var best = file.Shots.ToDictionary(t => t.Name, _ => double.MaxValue);
        var roundMedians = file.Shots.ToDictionary(t => t.Name, _ => new List<double>());
        var thermal = ThermalState();

        async Task<double> Measure(Timed timed)
        {
            var scene = await Open(timed.Scene);
            scene.Pose(timed.Pose);
            if (load) AddLoad();
            var until = Time.GetTicksUsec() + (ulong)(warm * 1e6);
            while (Time.GetTicksUsec() < until)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DrawSynced();
            }

            var samples = new List<double>();
            until = Time.GetTicksUsec() + (ulong)(seconds * 1e6);
            while (Time.GetTicksUsec() < until)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                samples.Add(DrawSynced());
                cpu[timed.Name].Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(view) + RenderingServer.GetFrameSetupTimeCpu());
            }
            wall[timed.Name].AddRange(samples);
            var median = Median(samples);
            best[timed.Name] = Math.Min(best[timed.Name], median);
            thermal = Math.Max(thermal, ThermalState());
            return median;
        }

        var baselinePath = Path.Combine(ToolsDir, preset == "high" ? "budget-baseline.json" : $"budget-baseline-{preset}.json");
        var baseline = File.Exists(baselinePath) ? JsonSerializer.Deserialize<BudgetRun>(File.ReadAllText(baselinePath), Json) : null;
        var sizeName = $"{file.Size[0]}x{file.Size[1]}";
        if (baseline != null && (baseline.Size != sizeName || baseline.Detail != detail))
        {
            GD.Print($"budget: the baseline was saved at {baseline.Size} and {baseline.Detail}% detail, so this run is not compared with it");
            baseline = null;
        }

        bool Over(Timed t) => best[t.Name] > budgetMs;
        bool Fails(Timed t) => !reportOnly && best[t.Name] > (strict ? budgetMs : file.BlockMs);
        bool Slower(Timed t) =>
            baseline?.Shots.FirstOrDefault(p => p.Shot == t.Name) is { } was &&
            best[t.Name] > was.BestMs * (1 + file.SlowerPercent / 100) && best[t.Name] > was.BestMs + file.SlowerMs;

        // Rounds interleave the shots, and the best round is what gets compared: heat and other programs
        // only ever make a frame slower. A shot that still fails is measured again before it counts.
        for (var round = 0; round < rounds; round++)
            foreach (var timed in file.Shots) roundMedians[timed.Name].Add(await Measure(timed));

        // A throttled laptop reads slower for reasons the change did not cause, so it is not compared (D13).
        var throttled = thermal > 0;
        if (warmed || throttled)
        {
            if (baseline != null) GD.Print(warmed ? "budget: a warm run is held to the budget alone" : $"budget: the laptop was throttled ({ThermalName(thermal)}), so this run is not compared with the baseline");
            baseline = null;
        }
        for (var recheck = 0; recheck < file.Rechecks; recheck++)
            foreach (var timed in file.Shots.Where(t => Over(t) || Slower(t)).ToArray()) await Measure(timed);

        var results = file.Shots.Select(t => new Measured(
            t.Name, best[t.Name], Median(wall[t.Name]), Percentile(wall[t.Name], 0.95), Median(cpu[t.Name]), wall[t.Name].Count)).ToArray();
        var run = new BudgetRun(sizeName, detail, budgetMs, Arg(args, "--accept"), results, preset, ThermalName(thermal));
        var outDir = Path.Combine(RepoDir, "out", "budget");
        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, preset == "high" ? "last.json" : $"last-{preset}.json"), JsonSerializer.Serialize(run, Json));

        GD.Print($"budget at {run.Size}, detail {run.Detail}%, preset {preset}: {budgetMs:0.0} ms a frame, " +
                 (reportOnly ? "reported only" : strict ? "held to the budget" : $"fails over {file.BlockMs:0.0} ms") + $", thermal state {run.Thermal}");
        foreach (var timed in file.Shots)
        {
            var r = results.First(x => x.Shot == timed.Name);
            var was = baseline?.Shots.FirstOrDefault(p => p.Shot == timed.Name);
            var verdict = Fails(timed) ? (strict ? "OVER BUDGET" : "OVER THE BLOCK") : Slower(timed) ? "SLOWER" : Over(timed) ? "over budget, reported" : "ok";
            var before = was != null ? $"baseline {was.BestMs:0.00}" : "no baseline";
            GD.Print($"  {r.Shot,-8} best {r.BestMs,6:0.00} ms  median {r.WallMs,6:0.00}  95th {r.WallP95Ms,6:0.00}  cpu {r.CpuMs:0.00}  {r.Frames} frames  {before}  {verdict}");
        }

        var anyOver = file.Shots.Any(Fails);
        var anySlower = file.Shots.Any(Slower);
        if ((args.Contains("--save") || calibrate) && throttled && !warmed)
        {
            GD.Print($"budget: not saved. The laptop was throttled ({run.Thermal}); run again when it is cool");
            return 3;
        }
        if (calibrate) return Calibrate(budgetPath, file, roundMedians, Arg(args, "--accept"));
        if (args.Contains("--save"))
        {
            if (anySlower && run.Accepted == null)
            {
                GD.Print("budget: not saved. A slower baseline needs its decision: --save --accept D<n> (docs/decisions.md)");
                return 1;
            }
            File.WriteAllText(baselinePath, JsonSerializer.Serialize(run, Json));
            GD.Print("budget: saved as the baseline");
            return anyOver ? 1 : 0;
        }
        return anyOver || anySlower ? 1 : 0;
    }

    const int CalibrationRounds = 5;
    const double MarginFloorPercent = 3;

    static double BudgetFor(BudgetFile file, string preset) => preset switch
    {
        "high" => file.BudgetMs,
        "max" => file.MaxBudgetMs,
        _ => throw new ArgumentException($"No preset {preset}: high or max"),
    };

    /// <summary>
    /// Sets the margin to twice the worst spread between rounds of one shot, never under 3%, rounded up to half a percent.
    /// A narrower margin is written at once; a wider one only with its decision (D13), as a slower baseline is.
    /// </summary>
    static int Calibrate(string budgetPath, BudgetFile file, Dictionary<string, List<double>> roundMedians, string? accepted)
    {
        var spreads = roundMedians.ToDictionary(p => p.Key, p => (p.Value.Max() - p.Value.Min()) / p.Value.Min() * 100);
        foreach (var (shot, spread) in spreads) GD.Print($"  {shot,-8} spread {spread:0.0}% over {roundMedians[shot].Count} rounds");
        var margin = Math.Max(MarginFloorPercent, Math.Ceiling(spreads.Values.Max() * 2 * 2) / 2);
        GD.Print($"budget: measured margin {margin:0.0}%, now {file.SlowerPercent:0.0}%");
        if (margin > file.SlowerPercent && accepted == null)
        {
            GD.Print("budget: not written. A wider margin needs its decision: --calibrate --accept D<n> (docs/decisions.md)");
            return 1;
        }
        var text = File.ReadAllText(budgetPath);
        var updated = System.Text.RegularExpressions.Regex.Replace(text, "\"slowerPercent\": [0-9.]+", $"\"slowerPercent\": {margin:0.0}");
        File.WriteAllText(budgetPath, updated);
        GD.Print($"budget: slowerPercent set to {margin:0.0}% in budget.json");
        return 0;
    }

    [DllImport("/usr/lib/libobjc.A.dylib")]
    static extern IntPtr objc_getClass(string name);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    static extern IntPtr sel_registerName(string name);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    static extern IntPtr Send(IntPtr target, IntPtr selector);

    /// <summary>macOS's own thermal state: 0 nominal, 1 fair, 2 serious, 3 critical. Anything above 0 means the chip is held back.</summary>
    static int ThermalState()
    {
        if (!OperatingSystem.IsMacOS()) return 0;
        var info = Send(objc_getClass("NSProcessInfo"), sel_registerName("processInfo"));
        return (int)Send(info, sel_registerName("thermalState"));
    }

    static string ThermalName(int state) => state switch { 0 => "nominal", 1 => "fair", 2 => "serious", _ => "critical" };

    record SequenceRun(string Size, int Detail, double BudgetMs, double HitchMs, int Frames, double MedianMs, double P95Ms, double P99Ms, double MaxMs, double MaxAtSeconds, int OverBudget, int Hitches, double[] FrameMs);

    /// <summary>
    /// Flies the scene's path at 60 steps a second. First every frame is timed at the budget size, so a hitch on the way
    /// down shows; then, with --frames, each frame is written as a JPEG at the frame size for a video.
    /// </summary>
    async Task<int> Sequence(string[] args)
    {
        const int Fps = 60;
        var file = JsonSerializer.Deserialize<BudgetFile>(File.ReadAllText(Path.Combine(ToolsDir, "budget.json")), Json)!;
        var seqPreset = Arg(args, "--preset") ?? "high";
        var budgetMs = BudgetFor(file, seqPreset);
        var HitchMs = file.HitchMs;
        var seqStrict = args.Contains("--strict");
        var scene = Arg(args, "--scene") ?? "res://space/space.tscn";
        var outDir = Arg(args, "--out") ?? Path.Combine(RepoDir, "out", "sequence");
        Directory.CreateDirectory(outDir);

        async Task<IFlown> Fresh()
        {
            // A fresh scene, so what the first pass streamed in does not help the second.
            GetTree().ChangeSceneToFile(scene);
            await Frames(2);
            return GetTree().CurrentScene as IFlown ?? throw new InvalidOperationException($"{scene} cannot fly a path (IFlown)");
        }

        async Task<int> Fly(IFlown flown, Func<int, Task> after, bool record = false)
        {
            var count = (int)(flown.Duration * Fps) + 1;
            // The first view may load for a while; that is a loading screen's job, not the path's.
            flown.Fly(0);
            await Frames(30);
            // The sound track starts with the first frame of the film.
            if (record) Sound.Recording = new List<short>();
            for (var i = 0; i < count; i++)
            {
                flown.Fly(i / (double)Fps);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await after(i);
            }
            return count;
        }

        var detail = DetailArg(args) ?? file.Detail;
        Stage(new Vector2I(file.Size[0], file.Size[1]));
        Detail.Instance.Set(detail);
        Hud.Instance.Visible = true;
        var ms = new List<double>();
        await Fly(await Fresh(), _ => { ms.Add(DrawSynced()); return Task.CompletedTask; });

        var worst = ms.IndexOf(ms.Max());
        var run = new SequenceRun($"{file.Size[0]}x{file.Size[1]}", detail, budgetMs, Math.Round(HitchMs, 2), ms.Count,
            Median(ms), Percentile(ms, 0.95), Percentile(ms, 0.99), Math.Round(ms[worst], 3), Math.Round(worst / (double)Fps, 2),
            ms.Count(m => m > budgetMs), ms.Count(m => m > HitchMs), ms.Select(m => Math.Round(m, 3)).ToArray());
        File.WriteAllText(Path.Combine(outDir, "timing.json"), JsonSerializer.Serialize(run, Json));
        GD.Print($"sequence at {run.Size}, detail {run.Detail}%: {run.Frames} frames, median {run.MedianMs:0.00} ms, 95th {run.P95Ms:0.00}, 99th {run.P99Ms:0.00}, " +
                 $"worst {run.MaxMs:0.00} at {run.MaxAtSeconds:0.00} s; {run.OverBudget} over the {run.BudgetMs:0.0} ms budget, {run.Hitches} over {run.HitchMs:0.0} ms");

        if (args.Contains("--frames"))
        {
            var size = (Arg(args, "--frame-size") ?? "1440x900").Split('x').Select(int.Parse).ToArray();
            var frameDir = Path.Combine(outDir, "frames");
            if (Directory.Exists(frameDir)) Directory.Delete(frameDir, true);
            Directory.CreateDirectory(frameDir);
            Stage(new Vector2I(size[0], size[1]));
            Detail.Instance.Set(DetailArg(args) ?? Detail.Max);
            Hud.Instance.Visible = false;
            await Fly(await Fresh(), i =>
            {
                DrawSynced();
                stage!.GetTexture().GetImage().SaveJpg(Path.Combine(frameDir, $"{i:D5}.jpg"), 0.92f);
                return Task.CompletedTask;
            }, record: true);
            if (Sound.Recording is { Count: > 0 } track) WriteWav(Path.Combine(outDir, "sound.wav"), track);
            Sound.Recording = null;
            GD.Print($"sequence frames in {frameDir}");
        }

        if (seqPreset == "max") return 0;
        return run.P99Ms > (seqStrict ? budgetMs : file.BlockMs) || run.MaxMs > HitchMs ? 1 : 0;
    }

    /// <summary>Writes 16-bit stereo samples at 44.1 kHz as a WAV file, for sequence.sh to put under the film.</summary>
    static void WriteWav(string path, List<short> samples)
    {
        using var w = new BinaryWriter(File.Create(path));
        const int rate = 44100, channels = 2;
        w.Write("RIFF"u8.ToArray());
        w.Write(36 + samples.Count * 2);
        w.Write("WAVEfmt "u8.ToArray());
        w.Write(16);
        w.Write((short)1);
        w.Write((short)channels);
        w.Write(rate);
        w.Write(rate * channels * 2);
        w.Write((short)(channels * 2));
        w.Write((short)16);
        w.Write("data"u8.ToArray());
        w.Write(samples.Count * 2);
        foreach (var v in samples) w.Write(v);
    }

    /// <summary>A known extra cost, to check that the gate notices a slower frame: budget.sh --load must report SLOWER.</summary>
    void AddLoad()
    {
        stage!.Msaa3D = Viewport.Msaa.Msaa4X;
        var world = GetTree().CurrentScene.FindChildren("*", nameof(WorldEnvironment), true, false).OfType<WorldEnvironment>().FirstOrDefault();
        if (world?.Environment is not { } environment) return;
        environment.SsaoEnabled = true;
        environment.SsilEnabled = true;
        environment.VolumetricFogEnabled = true;
        environment.GlowEnabled = true;
    }

    static double Median(List<double> values) => Percentile(values, 0.5);

    static double Percentile(List<double> values, double p)
    {
        var sorted = values.OrderBy(v => v).ToArray();
        return sorted.Length == 0 ? 0 : Math.Round(sorted[(int)Math.Min(sorted.Length - 1, p * sorted.Length)], 3);
    }
}
