using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Gore;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Effects;

/// <summary>
/// v0.1.6 (shells, plan item 11; the owner: "add fully modeled round to the artillery units that you can follow the arc of through the sky for both bugs and humans"). Every
/// artillery round in the air, drawn as its own model on the rules' own flight: our howitzer's shell and the mortar's bomb (and their smoke kinds), from the pits and the
/// howitzer tank, and the Glue bug's grown pods. The rules give each round its muzzle, the moment it left, its burst and the moment it bursts (<see cref="ISimView.CopyRounds"/>);
/// between them it is where <see cref="RoundPath"/> has it, nose along its flight, spinning about it, at true size, and it ends in its burst at the burst's moment. So that
/// the arc reads from the commander's height, each also draws the faint streak of its own light (our tracers, a pod's glow) along the path it flew (<see cref="FxRoundTrails"/>).
/// The picture keeps its own copy of each round until its burst has been drawn (the rules let it go in the tick it bursts, while the frame drawn is up to a tick behind).
/// A pod is shown only where we watch (as everything of the bugs'). Numbers: planet.json look.rounds. Fixed lists, nothing allocated per frame or per round.
/// </summary>
public sealed partial class RoundsPart : ILivePart
{
    public string Name => "rounds";

    /// <summary>A round as the picture keeps it (map metres and seconds of battle, as the rules gave it).</summary>
    private struct Kept { public int Serial; public RoundKind Kind; public Side Side; public double FromX, FromZ, ToX, ToZ; public float FromY, ToY, Left, Lands, Seed; /* v0.3.10 (v0310-picture): its model (FxRounds.ModelOf; a bomb let go by a Sparrow has its own) */ public int Model; }

    private readonly LiveContext _c; private readonly FxRounds _pass; private readonly FxRoundTrails _trails;
    private readonly RoundView[] _sim; private readonly Kept[] _kept; private int _keptN, _lastSerial; private long _lastTick = -1;

    /// <summary>Rounds drawn last frame; rounds the picture had to leave out (more than look.rounds.most in the air).</summary>
    public int Drawn { get; private set; }
    public int Lost { get; private set; }

    public RoundsPart(LiveContext c)
    {
        _c = c; var look = Look(c); var most = Math.Clamp(look.Most, 16, 8192); _sim = new RoundView[most]; _kept = new Kept[most];
        _pass = new FxRounds(c.Gpu, c.Renderer.Lighting, c.Meshes, most);
        try { _trails = new FxRoundTrails(c.Gpu, c.Renderer.Lighting, most); } catch { _pass.Dispose(); throw; }
        try { _steam = new FxSmokeTrails(c.Gpu, c.Renderer.Lighting, MostDarts * Spots); } catch { _pass.Dispose(); _trails.Dispose(); throw; } // v0.3.10 (v0310-bugs-seen)
        c.Renderer.Opaque.Add(_pass); c.Renderer.Casters.Add(_pass); c.Renderer.Moving.Add(_pass); ParticleChain.Add(c.Renderer, _trails); ParticleChain.Add(c.Renderer, _steam);
    }

    private static BattleData.RoundsLook Look(LiveContext c) => (c.Sim as IChanging)?.Data.Look.Rounds ?? BattleData.GameLook.Rounds ?? new BattleData.RoundsLook();

    public void OnTick(LiveContext c)
    {
        if (c.Sim.Tick < _lastTick) { _keptN = 0; _lastSerial = 0; Array.Clear(_darts); } // the battle went back (a save loaded into the same picture): start again
        _lastTick = c.Sim.Tick; var n = c.Sim.CopyRounds(_sim);
        for (var i = 0; i < n; i++)
        {
            ref readonly var r = ref _sim[i]; if (r.Kind == RoundKind.Dart) { DartLeg(c, r); continue; } /* v0.3.10 (v0310-bugs-seen): a dart steers (FxRounds.Darts.cs) */ if (r.Serial <= _lastSerial) continue; _lastSerial = r.Serial;
            if (_keptN == _kept.Length) { Array.Copy(_kept, 1, _kept, 0, _keptN - 1); _keptN--; Lost++; } // full: the oldest goes
            _kept[_keptN++] = new Kept { Serial = r.Serial, Kind = r.Kind, Side = r.Side, FromX = r.FromX, FromY = r.FromY, FromZ = r.FromZ, ToX = r.ToX, ToY = r.ToY, ToZ = r.ToZ,
                Left = r.Left, Lands = r.Lands, Seed = (uint)r.Serial * 2654435761u / 4294967296f * MathF.Tau, Model = r.Kind == RoundKind.FlightBomb && FromSparrow(c, r) ? FxRounds.CraftBomb : FxRounds.ModelOf(r.Kind) /* v0.3.10 (v0310-picture) */ };
        }
        DartsGone(c); // v0.3.10 (v0310-bugs-seen)
        // It bursts on the ground as it is now: a crater dug at its spot since it left lowers its end with it (the burst is drawn there too).
        for (var i = 0; i < _keptN; i++) { ref var k = ref _kept[i]; if (k.Kind != RoundKind.Sky) k.ToY = c.Sim.Ground(k.ToX, k.ToZ) + 0.1f; } // v0.3.4 (v034-sky): a sky round bursts in the air, where its fuze says
    }

    public void Frame(LiveContext c)
    {
        var look = Look(c); var now = c.Time; var before = Math.Min(c.PreviousTime, now); var war = c.Sim as IWar; var keep = 0; _pass.Begin(); _trails.Begin(look);
        var tracer = Colour(look.TracerColour, new Vector3(1.0f, 0.42f, 0.12f)); var podLight = Colour(look.PodColour, new Vector3(1.0f, 0.72f, 0.30f));
        var marker = Colour(look.MarkerTrail, new Vector3(1.0f, 0.45f, 0.12f)); var orbit = Colour(look.OrbitTrail, new Vector3(0.95f, 0.90f, 0.80f)); // v0.3.2 (v032-orbit)
        for (var i = 0; i < _keptN; i++)
        {
            var k = _kept[i]; if (now > k.Lands) continue; _kept[keep++] = k; if (now < k.Left) continue; // burst already (it is gone), or not fired yet in the frame drawn
            var from = new Vector3((float)(k.FromX - c.OriginX), k.FromY, (float)(k.FromZ - c.OriginZ)); var to = new Vector3((float)(k.ToX - c.OriginX), k.ToY, (float)(k.ToZ - c.OriginZ));
            float flight = k.Lands - k.Left, t = (float)(now - k.Left), tb = MathF.Max(0, (float)(before - k.Left));
            var at = RoundPath.At(from, to, flight, t); var pod = k.Kind is >= RoundKind.Pod and <= RoundKind.PodResin; /* v0.3.2 (contract): only the bugs' pods; the kinds after them are orbit's */
            var stone = k.Kind == RoundKind.Stone; /* v0.3.3 (v033-bomber): a Mourner's stone, falling the whole way: the bugs', tumbling as their pods do, no glow, no trail */ if ((pod || stone) && war is not null && !war.WatchedAt((float)(at.X + c.OriginX), (float)(at.Z + c.OriginZ))) continue; // nothing of the bugs' where nobody of ours watches
            if (k.Kind is RoundKind.Sky or RoundKind.CraftCannon /* v0.3.10 (v0310-picture): a Sparrow's cannon shell too */) { _trails.Add(from, to, flight, t, new Vector4(tracer, look.TrailOurs)); continue; } // v0.3.4 (v034-sky): a 30 mm round is its tracer's streak only, no model (too small to see)
            if (k.Kind == RoundKind.Clinker) { DrawClinker(k, from, to, flight, t, tb, look); continue; } // v0.3.10 (v0310-bugs-seen)
            var spin = k.Kind switch { RoundKind.Shell or RoundKind.ShellSmoke => look.SpinShell, RoundKind.Bomb or RoundKind.BombSmoke => look.SpinBomb, RoundKind.OrbitShell or RoundKind.Plug /* v0.3.5 (v035-orders) */ => look.SpinOrbit, RoundKind.FlightBomb or RoundKind.SmallBomb or RoundKind.FireCan or RoundKind.SmokeCan or RoundKind.BigBomb /* v0.3.10 (v0310-picture): what a Sparrow lets go falls on its fins */ => look.SpinFlightBomb,
                RoundKind.Marker => look.SpinMarker, RoundKind.DropCrate or RoundKind.KitCrate => look.SpinDrop, _ => look.SpinPod } * MathF.Tau; // v0.3.2 (v032-orbit): the calls' rounds
            // The arc is its nose's (the fuze strikes the burst's point at the burst's moment, and the round leaves the muzzle nose first): the model's middle trails the nose by its length.
            var model = k.Model; if (!_pass.Has(model)) continue; /* v0.3.10 (v0310-picture): its file isn't there: nothing, never another round's model (said in the log at the start) */ var nose = _pass.Nose(model); var way = RoundPath.Way(from, to, flight, t); var wayWas = RoundPath.Way(from, to, flight, tb);
            var turn = Turn(way, k.Seed + spin * t); var turnWas = Turn(wayWas, k.Seed + spin * tb);
            var was = RoundPath.At(from, to, flight, tb) - Vector3.Transform(new Vector3(0, 0, nose), turnWas); at -= Vector3.Transform(new Vector3(0, 0, nose), turn);
            var tint = pod ? new Vector4(k.Kind switch { RoundKind.PodGas => Colour(look.Gas, new Vector3(0.62f, 0.80f, 0.48f)), RoundKind.PodCrude => Colour(look.Crude, new Vector3(0.20f, 0.13f, 0.06f)),
                RoundKind.PodResin => Colour(look.Resin, new Vector3(0.95f, 0.60f, 0.16f)), _ => Colour(look.Smoke, new Vector3(0.80f, 0.78f, 0.70f)) }, 1) : Vector4.Zero;
            var glow = pod ? new Vector4(podLight, look.PodGlow) : k.Kind is RoundKind.FlightBomb or RoundKind.Stone or RoundKind.Plug /* v0.3.5 (v035-orders): the bore charge, no glow */ || Dropped(k.Kind) ? Vector4.Zero : k.Kind == RoundKind.Marker ? new Vector4(marker, look.Tracer) : k.Kind is RoundKind.OrbitShell or RoundKind.DropCrate or RoundKind.KitCrate ? new Vector4(orbit, look.Tracer * 0.5f) : new Vector4(tracer, look.Tracer);
            _pass.Add(model, at, turn, was, turnWas, tint, glow);
            // The streak is the light left behind its base (the tracer's place): along the same arc, the round's length behind its nose. v0.3.2 (v032-orbit): a bomb let go from its craft has none;
            // the marker canister trails orange; shells and drops from orbit a pale streak of the air they burn through.
            if (k.Kind is RoundKind.FlightBomb or RoundKind.Stone || Dropped(k.Kind)) continue; var streak = pod ? new Vector4(podLight, look.TrailBugs) : k.Kind == RoundKind.Marker ? new Vector4(marker, look.TrailOurs * 1.5f) : k.Kind is RoundKind.OrbitShell or RoundKind.DropCrate or RoundKind.KitCrate or RoundKind.Plug /* v0.3.5 (v035-orders) */ ? new Vector4(orbit, look.TrailOurs) : new Vector4(tracer, look.TrailOurs);
            _trails.Add(from, to, flight, t - _pass.Length(model) / MathF.Max(1, way.Length()), streak);
        }
        _keptN = keep; DrawDarts(c, now, before, look); /* v0.3.10 (v0310-bugs-seen) */ if (war is not null) { Craft(c, war, now, before); Sections(c, now, before); /* v0.3.3 (v033-ages) */ } Drawn = _pass.Count;
    }

    // ---- v0.3.2 (v032-orbit, G01): the bombing craft of each bombing run on its way, drawn from the call alone (CallNow: the run's line, the second the lead craft is over its start,
    // its speed and height; the rest from war.json overhead). They come down from orbit along the line from flightIn before its start, level off at flightHeight before the first bomb
    // leaves, fly the line, and climb out to flightOut after its end. The rules never move them (nothing ticks for them); the bombs leave from where the craft are (BattleSim.War.Overhead.cs).
    private readonly CallNow[] _calls = new CallNow[16];

    private void Craft(LiveContext c, IWar war, double now, double before)
    {
        var n = war.CopyCalls(_calls); if (n == 0) return; var o = (c.Sim as IChanging)?.Data.Overhead ?? new BattleData.OverheadData(); var model = FxRounds.Craft;
        for (var i = 0; i < n; i++)
        {
            ref readonly var call = ref _calls[i]; if (call.Kind != CallKind.Bombing || call.Stage is not (CallStage.Coming or CallStage.Landing) || call.Over <= 0) continue;
            float dx = call.ToX - call.X, dz = call.ToZ - call.Z, len = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); var along = new Vector2(dx / len, dz / len); var across = new Vector2(along.Y, -along.X);
            var craft = Math.Max(1, o.FlightCraft); var speed = MathF.Max(10, call.Speed); var high = MathF.Max(5, call.Height); var fall = MathF.Sqrt(2 * high / global::Dirtside.Sim.Planet.Gravity);
            for (var k = 0; k < craft; k++)
            {
                var m = k - (craft - 1) * 0.5f; var side = m * o.FlightGap; var behind = MathF.Abs(m) * o.FlightGap * 0.8f;
                var s = (float)(now - call.Over) * speed - behind; var sWas = (float)(before - call.Over) * speed - behind; if (s < -o.FlightIn || s > len + o.FlightOut) continue;
                var at = CraftAt(c, call, along, across, side, s, len, high, fall * speed, o); var was = CraftAt(c, call, along, across, side, sWas, len, high, fall * speed, o);
                var ahead = CraftAt(c, call, along, across, side, s + 2, len, high, fall * speed, o) - at; var turn = Turn(ahead, 0); var turnWas = turn;
                _pass.Add(model, at, turn, was, turnWas, Vector4.Zero, Vector4.Zero);
            }
        }
    }

    // ---- v0.3.3 (v033-ages, H02): a section of the ship falling from orbit on its engines, drawn from the war's AgeNow alone (SectionFall: where, its turn, the light and fire).
    // Upright, turned to its yaw, braking all the way; its engine bells glow hot (the model's Diffuse alpha) in the orbit colour. No trail.
    private void Sections(LiveContext c, double now, double before)
    {
        if (!SectionFall.Falling(c, out var a, out var landsAt, out var name) || name.Length == 0) return; var model = FxRounds.FallOf(name); if (model < 0) return; var look = Look(c);
        var (at, turn, _) = SectionFall.Where(c, a, landsAt, now); var (was, turnWas, _) = SectionFall.Where(c, a, landsAt, before);
        _pass.Add(model, at, turn, was, turnWas, Vector4.Zero, new Vector4(Colour(look.OrbitTrail, new Vector3(0.95f, 0.90f, 0.80f)), MathF.Max(1, look.Tracer)));
    }

    /// <summary>Where a craft is s metres along its run (negative: before the start), side metres across: coming down to its height before the first bomb leaves, climbing out after the end.</summary>
    private static Vector3 CraftAt(LiveContext c, in CallNow call, Vector2 along, Vector2 across, float side, float s, float len, float high, float lead, BattleData.OverheadData o)
    {
        var p = new Vector2(call.X, call.Z) + along * s + across * side; var level = -lead - 40; var dive = MathF.Max(0, o.FlightDive);
        var up = s < level ? dive * Math.Clamp((level - s) / MathF.Max(1, o.FlightIn + level), 0, 1) : s > len + 40 ? dive * Math.Clamp((s - len - 40) / MathF.Max(1, o.FlightOut - 40), 0, 1) : 0;
        var half = c.Sim.HalfSize; var ground = c.Sim.Ground(Math.Clamp(p.X, -half, half), Math.Clamp(p.Y, -half, half));
        return new Vector3((float)(p.X - c.OriginX), MathF.Max(ground + 20, c.Sim.Ground(call.X, call.Z) + high) + up, (float)(p.Y - c.OriginZ));
    }

    /// <summary>The turn that points the model's nose (+Z) along <paramref name="way"/>, its top kept up, then spun <paramref name="roll"/> radians about its own axis.</summary>
    private static Quaternion Turn(Vector3 way, float roll)
    {
        var f = way.LengthSquared() > 1e-8f ? Vector3.Normalize(way) : -Vector3.UnitY; var r = Vector3.Cross(Vector3.UnitY, f);
        r = r.LengthSquared() > 1e-6f ? Vector3.Normalize(r) : Vector3.UnitX; var u = Vector3.Cross(f, r);
        var m = new Matrix4x4(r.X, r.Y, r.Z, 0, u.X, u.Y, u.Z, 0, f.X, f.Y, f.Z, 0, 0, 0, 0, 1);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(m) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll));
    }

    private static Vector3 Colour(float[]? c, Vector3 or) => c is { Length: 3 } ? new Vector3(c[0], c[1], c[2]) : or;

    public string? Summary => Lost > 0 ? $"rounds: {Lost} left out (more than look.rounds.most in the air)" : null;

    public void Dispose()
    {
        _c.Renderer.Opaque.Remove(_pass); _c.Renderer.Casters.Remove(_pass); _c.Renderer.Moving.Remove(_pass); _pass.Dispose(); _trails.Dispose(); _steam?.Dispose(); // the particle chain goes with the renderer
    }
}

/// <summary>v0.1.6 (shells): the rounds' push constants (shaders/round_common.glsl RoundPush).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct RoundPush { public Matrix4x4 ViewProj; public Vector4 Material, Tint, More; }

/// <summary>
/// v0.1.6 (shells): the rounds' models, drawn as moving things: the prepass with velocity (TAA follows them), the colour pass with their own sets and their glow, and the sun's
/// cascades. One instanced draw per model, level and part; the levels picked by size on the screen. Fills <see cref="RoundsPart"/> each frame; nothing allocated after start.
/// </summary>
public sealed unsafe partial class FxRounds : IMovingPass, IOpaquePass, Dirtside.Render.Rt.IRayCaster, IDisposable
{
    /// <summary>The models, by <see cref="ModelOf"/>.</summary>
    public static readonly string[] Models = ["round_shell", "round_shell_smoke", "round_bomb", "round_bomb_smoke", "round_pod",
        "round_orbit_shell", "round_flight_bomb", "round_marker", "round_drop_crate", "round_kit_crate", "flight_craft", "held_stone", // v0.3.2 (v032-orbit): the calls' rounds and the bombing craft; v0.3.3 (v033-bomber): a Mourner's stone (index 11, RoundKind.Stone in Model below)
        "fall_section_quarters", "fall_section_foundry", "fall_section_mast", // v0.3.3 (v033-ages): the ship's sections falling on their engines (tools/blender/war/build_sections.py)
        "round_orbit_plug", /* v0.3.10 (v0310-bugs-seen): a Rocket bug's dart */ "round_dart",
        "round_air_bomb", "round_air_bomblet", "round_air_firebomb", "round_air_smoke", "round_air_bigbomb", "round_clinker"]; /* v0.3.10 (v0310-picture): what our aircraft drop (FxRounds.Craft.cs) */ // v0.3.5 (v035-orders, C12): the Plug's bore charge (tools/blender/war/build_orbit.py)
    /// <summary>v0.3.10 (v0310-picture): what our aircraft drop: the last models of the list, the only ones that may be missing (they come with the aircraft's art).</summary>
    internal static readonly int CraftBomb = Array.IndexOf(Models, "round_air_bomb"), Bomblet = Array.IndexOf(Models, "round_air_bomblet"), FireBomb = Array.IndexOf(Models, "round_air_firebomb"),
        SmokeBomb = Array.IndexOf(Models, "round_air_smoke"), BigBomb = Array.IndexOf(Models, "round_air_bigbomb"), ClinkerLump = Array.IndexOf(Models, "round_clinker");
    /// <summary>v0.3.3 (v033-ages): the falling model of a section (its war.json building name), -1 none.</summary>
    public static int FallOf(string building) => building switch { "section_quarters" => FallQuarters, "section_foundry" => FallFoundry, "section_mast" => FallMast, _ => -1 };
    internal static readonly int DartModel = Array.IndexOf(Models, "round_dart"); // v0.3.10 (v0310-bugs-seen)
    private static readonly int PlugModel = Array.IndexOf(Models, "round_orbit_plug"); // v0.3.5 (v035-orders)
    private static readonly int FallQuarters = Array.IndexOf(Models, "fall_section_quarters"), FallFoundry = Array.IndexOf(Models, "fall_section_foundry"), FallMast = Array.IndexOf(Models, "fall_section_mast"); // by name: the list may grow
    public static int ModelOf(RoundKind kind) => kind switch { RoundKind.Shell => 0, RoundKind.ShellSmoke => 1, RoundKind.Bomb => 2, RoundKind.BombSmoke => 3, RoundKind.OrbitShell => 5, RoundKind.FlightBomb => 6,
        RoundKind.Marker => 7, RoundKind.DropCrate => 8, RoundKind.KitCrate => 9, RoundKind.Stone => 11 /* v0.3.3 (v033-bomber) */, RoundKind.Plug => PlugModel /* v0.3.5 (v035-orders) */,
        RoundKind.SmallBomb => Bomblet, RoundKind.FireCan => FireBomb, RoundKind.SmokeCan => SmokeBomb, RoundKind.BigBomb => BigBomb, RoundKind.Clinker => ClinkerLump /* v0.3.10 (v0310-picture) */, _ => 4 };
    /// <summary>v0.3.2 (v032-orbit): the bombing craft's model.</summary>
    public const int Craft = 10;
    /// <summary>A round whose model is smaller than this many pixels in radius is drawn at its far level.</summary>
    public const float NearPixels = 7f;

    [StructLayout(LayoutKind.Sequential)]
    public struct Gpu { public Vector4 Place; public Quaternion Turn; public Vector4 Before; public Quaternion TurnBefore; public Vector4 Tint, Glow; }
    private struct One { public byte Model; public Vector3 At, Was; public Quaternion Turn, TurnWas; public Vector4 Tint, Glow; }
    private readonly record struct Piece(int FirstIndex, int IndexCount, int VertexOffset, int Set, RoundPush Push);
    private sealed class Level(GpuBuffer vertices, GpuBuffer indices, Piece[] pieces) { public readonly GpuBuffer Vertices = vertices, Indices = indices; public readonly Piece[] Pieces = pieces; }

    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly MeshPass _meshes;
    private readonly Level[][] _levels; private readonly float[] _radius, _nose, _length;
    private readonly VkPipelineLayout _layout; private readonly VkPipeline _colour, _velocity, _shadow;
    private readonly LiveBuffer<Gpu> _gpuList; private readonly One[] _ones; private int _n; private bool _hadAny;
    private readonly int[] _first, _count; private long _version;

    public FxRounds(GpuContext gpu, FrameLighting frame, MeshPass meshes, int most)
    {
        _gpu = gpu; _frame = frame; _meshes = meshes; _ones = new One[most]; _gpuList = new LiveBuffer<Gpu>(gpu, most, VkBufferUsageFlags.VertexBufferBit);
        var folder = Path.Combine(AssetFolder.Find(), "models"); _levels = new Level[Models.Length][]; _radius = new float[Models.Length]; _nose = new float[Models.Length]; _length = new float[Models.Length];
        _first = new int[Models.Length * 2]; _count = new int[Models.Length * 2];
        try
        {
            for (var m = 0; m < Models.Length; m++)
            {
                var file = Path.Combine(folder, Models[m] + ".glb"); if (m >= CraftBomb && !File.Exists(file)) { _levels[m] = []; GameLog.Say(Area.Graphics, $"{Models[m]}.glb is missing: what an aircraft drops of that kind is not drawn"); continue; } // v0.3.10 (v0310-picture)
                var model = GlbLoader.Load(file); RaysOf(m, model); _radius[m] = model.Radius; _nose[m] = MathF.Max(0, model.BoundsMax.Z); _length[m] = MathF.Max(0, model.BoundsMax.Z - model.BoundsMin.Z); _levels[m] = new Level[Math.Min(2, model.Lods.Count)];
                for (var l = 0; l < _levels[m].Length; l++) _levels[m][l] = Upload(model, model.Lods[l]);
            }
            var stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
            var push = new VkPushConstantRange { StageFlags = stages, Offset = ByteSize.Zero, Size = ByteSize.Of<RoundPush>() };
            _layout = gpu.Device.CreatePipelineLayout([frame.Layout, meshes.MaterialSets.Layout], [push], null);
            var input = Input();
            _colour = Pipelines.CreateGraphics(gpu, _layout, "round.vert", "round.frag", input, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit, GraphicsOptions.TestOnly);
            _velocity = Pipelines.CreateGraphics(gpu, _layout, "round.vert", "round_velocity.frag", input, SceneTargets.VelocityFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit, GraphicsOptions.Default);
            _shadow = Pipelines.CreateGraphics(gpu, _layout, "round.vert", "round_none.frag", input, VkFormat.Undefined, VkFormat.D32SFloat, VkCullModeFlags.None, ShadowPass.CasterOptions);
        }
        catch { Dispose(); throw; }
    }

    /// <summary>One level of a model into the card: its parts in one vertex and one index buffer, each part with its own set (own.body) and push constants.</summary>
    private Level Upload(Model model, ModelLod lod)
    {
        var vertices = new List<MeshVertex>(); var indices = new List<uint>(); var pieces = new List<Piece>();
        foreach (var part in lod.Parts)
        {
            if (part.Vertices.Length == 0 || part.Indices.Length < 3) continue; var (set, push, _) = _meshes.Resolve(model, part.Material);
            pieces.Add(new Piece(indices.Count, part.Indices.Length, vertices.Count, set, new RoundPush { Material = push.Material, Tint = push.Tint }));
            vertices.AddRange(part.Vertices); indices.AddRange(part.Indices);
        }
        return new Level(GpuBuffer.CreateStatic<MeshVertex>(_gpu, CollectionsMarshal.AsSpan(vertices), VkBufferUsageFlags.VertexBufferBit),
            GpuBuffer.CreateStatic<uint>(_gpu, CollectionsMarshal.AsSpan(indices), VkBufferUsageFlags.IndexBufferBit), [.. pieces]);
    }

    private static VertexInput Input()
    {
        var input = new VertexInput(2, 11).AddBinding(0, ByteSize.Of<MeshVertex>(), VkVertexInputRate.Vertex).AddBinding(1, ByteSize.Of<Gpu>(), VkVertexInputRate.Instance)
            .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Position))).AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Normal)))
            .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Tangent))).AddAttribute(3, 0, VkFormat.R32G32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Uv)))
            .AddAttribute(4, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Color)));
        for (var k = 0; k < 6; k++) input = input.AddAttribute(5 + k, 1, VkFormat.R32G32B32A32SFloat, (ByteSize)(k * 16));
        return input;
    }

    /// <summary>How far the model's nose is ahead of its middle (m).</summary>
    public float Nose(int model) => _nose[model];
    /// <summary>The model's length, nose to tail (m).</summary>
    public float Length(int model) => _length[model];

    /// <summary>Rounds put in this frame.</summary>
    public int Count => _n;
    public void Begin() => _n = 0;

    /// <summary>One round this frame: its model, where it is and its turn, the same at the frame before, its contents' tint and its glow.</summary>
    public void Add(int model, Vector3 at, Quaternion turn, Vector3 was, Quaternion turnWas, Vector4 tint, Vector4 glow)
    {
        if (_n < _ones.Length) _ones[_n++] = new One { Model = (byte)model, At = at, Was = was, Turn = turn, TurnWas = turnWas, Tint = tint, Glow = glow };
    }

    public bool HasContent => _n > 0;
    public long ShadowVersion => _version;

    /// <summary>Each round's level by its size on the screen, and the card's list sorted by model and level.</summary>
    public void Prepare(in FrameInfo frame)
    {
        Array.Clear(_count); if (_n == 0) { if (_hadAny) { _hadAny = false; _version++; } return; } _hadAny = true; _version++;   // once more on the frame the last one lands, so the shadow redraws without it
        var eye = frame.CameraPosition; var ppr = frame.PixelsPerRadian;
        for (var i = 0; i < _n; i++) { ref var o = ref _ones[i]; var far = _levels[o.Model].Length > 1 && _radius[o.Model] / MathF.Max(0.1f, Vector3.Distance(eye, o.At)) * ppr < NearPixels; _count[o.Model * 2 + (far ? 1 : 0)]++; }
        var at = 0; for (var g = 0; g < _count.Length; g++) { _first[g] = at; at += _count[g]; }
        Span<int> next = stackalloc int[_first.Length]; _first.CopyTo(next);
        for (var i = 0; i < _n; i++)
        {
            ref var o = ref _ones[i]; var far = _levels[o.Model].Length > 1 && _radius[o.Model] / MathF.Max(0.1f, Vector3.Distance(eye, o.At)) * ppr < NearPixels;
            _gpuList.Data[next[o.Model * 2 + (far ? 1 : 0)]++] = new Gpu { Place = new Vector4(o.At, 1), Turn = o.Turn, Before = new Vector4(o.Was, 0), TurnBefore = o.TurnWas, Tint = o.Tint, Glow = o.Glow };
        }
        _gpuList.Flush(0, _n);
    }

    private void Record(CommandBuffer c, VkPipeline pipeline, Matrix4x4 viewProj, bool sets)
    {
        c.BindPipeline(VkPipelineBindPoint.Graphics, pipeline); c.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set], []); var stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
        for (var g = 0; g < _count.Length; g++)
        {
            if (_count[g] == 0) continue; var lv = _levels[g / 2][Math.Min(g % 2, _levels[g / 2].Length - 1)];
            c.BindVertexBuffers(0, [lv.Vertices.Buffer, _gpuList.Buffer], [new ByteSize64(0), new ByteSize64((ulong)_first[g] * (ulong)sizeof(Gpu))]); c.BindIndexBuffer(lv.Indices.Buffer, new ByteSize64(0), VkIndexType.UInt32);
            foreach (var p in lv.Pieces)
            {
                if (sets) c.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 1, [_meshes.MaterialSets[p.Set]], []);
                c.PushConstants(_layout, stages, ByteSize.Zero, p.Push with { ViewProj = viewProj }); c.DrawIndexed(p.IndexCount, _count[g], p.FirstIndex, p.VertexOffset, 0);
            }
        }
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind) { if (kind == DepthPassKind.Shadow && _n > 0) Record(commands, _shadow, viewProj, false); }
    public void DrawVelocityPrepass(CommandBuffer commands, in FrameInfo frame) { if (_n > 0) Record(commands, _velocity, frame.ViewProj, false); }
    public void Draw(CommandBuffer commands, in FrameInfo frame) { if (_n > 0) Record(commands, _colour, frame.ViewProj, true); }

    public void Dispose()
    {
        var d = _gpu.Device; foreach (var p in new[] { _colour, _velocity, _shadow }) if (!p.IsNull()) d.DestroyPipeline(p, null); if (!_layout.IsNull()) d.DestroyPipelineLayout(_layout, null);
        if (_levels is not null) foreach (var m in _levels) if (m is not null) foreach (var l in m) if (l is not null) { l.Vertices.Dispose(); l.Indices.Dispose(); }
        _gpuList?.Dispose(); foreach (var r in _rays) r?.Dispose(); // v0.3.10 (v0310-picture)
    }
}

/// <summary>
/// v0.1.6 (shells): the faint streaks of the rounds' own light along the paths they flew (shaders/round_trail.vert, .frag), drawn additively in the particle place, depth-tested,
/// never written. One instanced draw: each round's record holds its muzzle, burst, flight and age; the card lays the ribbon along the rules' arc itself.
/// </summary>
public sealed unsafe class FxRoundTrails : IParticleEffect, IDisposable
{
    public const int Segments = 20;
    [StructLayout(LayoutKind.Sequential)] private struct Gpu { public Vector4 From, To, Colour; }

    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly VkPipelineLayout _layout; private readonly VkPipeline _pipeline;
    private readonly LiveBuffer<Gpu> _list; private int _n; private Vector4 _more;

    public FxRoundTrails(GpuContext gpu, FrameLighting frame, int most)
    {
        _gpu = gpu; _frame = frame; _list = new LiveBuffer<Gpu>(gpu, most, VkBufferUsageFlags.VertexBufferBit);
        try
        {
            var stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
            _layout = gpu.Device.CreatePipelineLayout([frame.Layout], [new VkPushConstantRange { StageFlags = stages, Offset = ByteSize.Zero, Size = ByteSize.Of<RoundPush>() }], null);
            var input = new VertexInput(1, 3).AddBinding(0, ByteSize.Of<Gpu>(), VkVertexInputRate.Instance).AddAttribute(0, 0, VkFormat.R32G32B32A32SFloat, (ByteSize)0)
                .AddAttribute(1, 0, VkFormat.R32G32B32A32SFloat, (ByteSize)16).AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, (ByteSize)32);
            _pipeline = Pipelines.CreateGraphics(gpu, _layout, "round_trail.vert", "round_trail.frag", input, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.Particles);
        }
        catch { Dispose(); throw; }
    }

    public void Begin(BattleData.RoundsLook look) { _n = 0; _more = new Vector4(0, MathF.Max(0, look.TrailPixels), MathF.Max(0, look.TrailWidth), MathF.Max(0, look.TrailSeconds)); }

    /// <summary>One round's streak: muzzle and burst (picture space), its flight and its age now (s), its light (rgb, w brightness).</summary>
    public void Add(Vector3 from, Vector3 to, float flight, float age, Vector4 light)
    {
        if (_n < _list.Length && light.W > 0 && _more.W > 0) _list.Data[_n++] = new Gpu { From = new Vector4(from, flight), To = new Vector4(to, age), Colour = light };
    }

    public void Prepare(in FrameInfo frame) { _more.X = frame.PixelsPerRadian; if (_n > 0) _list.Flush(0, _n); }
    public void RecordCompute(CommandBuffer commands, in FrameInfo frame) { }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        if (_n == 0) return; var stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _pipeline); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set], []);
        commands.PushConstants(_layout, stages, ByteSize.Zero, new RoundPush { ViewProj = frame.ViewProj, More = _more }); commands.BindVertexBuffers(0, [_list.Buffer], [new ByteSize64(0)]);
        commands.Draw(Segments * 6, _n, 0, 0);
    }

    public void Dispose()
    {
        var d = _gpu.Device; if (!_pipeline.IsNull()) d.DestroyPipeline(_pipeline, null); if (!_layout.IsNull()) d.DestroyPipelineLayout(_layout, null); _list?.Dispose();
    }
}
