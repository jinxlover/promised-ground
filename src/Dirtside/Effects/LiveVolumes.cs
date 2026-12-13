using System.Numerics;
using Dirtside.Assets;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside.Effects;

/// <summary>
/// The marched explosions, fires and smoke of the live battle: a fixed set of slots over the volume files, filled as things happen.
/// Nothing is allocated after loading. When all slots are taken, the least visible volume gives way (or the new one does, and the
/// caller draws it as puffs). A slot's light grid is made again every frame while the flash is young and ever more rarely after.
/// Every copy has its own turn, mirror, size, speed, detail noise, colour and lean, so no two look the same.
/// </summary>
public sealed class LiveVolumes : VolumePass.IFeed
{
    /// <summary>The big bursts made for the live battle (tools/blender/live_volumes.py): up to fourteen seconds, unevenly spaced frames.</summary>
    private static readonly string[] Bursts = ["burst_1", "burst_2", "burst_3"];
    private const string Ground = "blast_ground", Flat = "blast_directional", Column = "blast_column", Air = "airburst", White = "smoke_grenade", Blaze = "blaze";
    private static readonly string[] Small = ["dyn_autocannon#10", "dyn_grenade#10", "dyn_mortar#10", "dyn_mortar#4"];
    private static readonly float[] SmallKg = [0.05f, 0.24f, 1f, 1f];

    public const float BurstSeconds = 11.8f;

    private enum Play : byte { Burst, Once, Loop }

    private struct Slot
    {
        public bool Used;
        public byte Asset;
        public Play Play;
        public bool Mirror;
        public Vector3 At;
        public double Start;
        /// <summary>v0.1.7 (item 6, review): how far the air had gone when it was born (<see cref="WindNow.Travelled"/>); it drifts the way the air has gone since.</summary>
        public Vector2 Air;
        /// <summary>Share of its thickness that is drawn, and how much it is stretched upwards.</summary>
        public float Thin, Tall;
        /// <summary>v0.1.6 (item 7): its smoke leaves nothing to linger (a smoke grenade's cloud shows all of it).</summary>
        public bool NoHaze;
        public float Life, Rate, Scale, Yaw, Seed, Kind, Glow, Light, Drift, Lean, Weight;
        public Vector3 Tint;
        /// <summary>A later blast has shoved it: where it had got to, and the shove since (it dies away).</summary>
        public Vector3 Moved, Shove;
        public double ShoveAt;
        public int Lit;
        public int Owner;
        /// <summary>Its smoke has been handed to the fog grid (it goes on there once the marched cloud fades).</summary>
        public bool Handed;
    }

    private struct Glare { public float Power, Radius; public Vector3 At, Colour; }

    private readonly Slot[] _slots = new Slot[FrameLighting.MaxVolumes];
    private readonly Glare[] _glare = new Glare[FrameLighting.MaxVolumes];
    private readonly VolumePass _pass;
    private readonly string[] _names;
    private readonly int[] _bursts, _small;
    private readonly int _ground, _flat, _column, _air, _white, _blaze;
    private int _frame;
    private Vector3 _eye;
    private float _pixels = 3400f; // pixels per (metre / distance)

    public Vector3 Wind { get; set; }
    public double Now { get; set; }
    /// <summary>track/render-perf: where smoke goes on once its marched cloud fades, gives up its slot, or never had one (null: it just ends).</summary>
    public FogGrid? Fog { get; set; }
    /// <summary>v0.3.3 (v033-perf 3a): how many light grids are redone a frame (planet.json look.frames), set each frame by the effects.</summary>
    public Sim.Battle.BattleData.FramesLook Frames { get; set; } = DefaultFrames;
    public static readonly Sim.Battle.BattleData.FramesLook DefaultFrames = new();
    // v0.3.3 (v033-perf 3a): this frame's clouds wanting light, made once (one slot each at most).
    private readonly int[] _newAt = new int[FrameLighting.MaxVolumes], _dueAt = new int[FrameLighting.MaxVolumes];
    private readonly float[] _newSize = new float[FrameLighting.MaxVolumes], _dueScore = new float[FrameLighting.MaxVolumes], _dueSize = new float[FrameLighting.MaxVolumes];
    public int Dropped { get; private set; }
    public int Most { get; private set; }
    public int Used { get; private set; }
    /// <summary>Share of the picture the marched smoke covered last frame (roughly: each cloud's circle on the screen).</summary>
    public float Covered { get; private set; }

    /// <summary>What the public download ships instead of assets/volumes: only what a battle uses, packed, and the small ones already made. The compiled shaders too.</summary>
    public static int Pack(string to)
    {
        DynamicFx.CacheFolder = Path.Combine(to, "made"); var all = Load(); var own = Path.Combine(AssetFolder.Find(), "volumes");
        foreach (var (name, path, read) in all) { var small = !path.StartsWith(own, StringComparison.OrdinalIgnoreCase); if (small) read(); var file = Path.Combine(to, "volumes", small ? "dynamic" : "", Path.GetFileName(path)); VolumeFile.Pack(path, file); Console.WriteLine($"{name}: {new FileInfo(path).Length >> 10} KB, packed {new FileInfo(file).Length >> 10} KB"); }
        Directory.Delete(DynamicFx.CacheFolder, true); Console.WriteLine($"{Gfx.ShaderLoader.CompileAll(Path.Combine(to, "compiled"))} shaders"); return 0;
    }

    /// <summary>v0.3.11 (load): the same for the build the owner plays (tools/publish_play.py), the big volumes alone: 1.3 GB raw were read from the disk at every battle's start, 38 s of it on a cold
    /// one. One already packed in <paramref name="to"/>, and not older than its file, is left.</summary>
    public static int PackVolumes(string to)
    {
        foreach (var n in new[] { Ground, Flat, Column, Air, White, Blaze }.Concat(Bursts))
        {
            var from = Path.Combine(AssetFolder.Find(), "volumes", n + ".wlvol"); var file = Path.Combine(to, n + ".wlvol"); if (!File.Exists(from)) { Console.Error.WriteLine($"{from} is missing"); return 1; }
            if (File.Exists(file) && File.GetLastWriteTimeUtc(file) >= File.GetLastWriteTimeUtc(from)) continue;
            var part = file + ".part"; VolumeFile.Pack(from, part); File.Move(part, file, overwrite: true); Console.WriteLine($"{n}: {new FileInfo(from).Length >> 20} MB, packed {new FileInfo(file).Length >> 10} KB");
        }
        return 0;
    }

    /// <param name="small">Half the voxels each way: an eighth of the memory, softer clouds.</param>
    public static List<(string Name, string Path, Func<VolumeSequence> Read)> Load(bool small = false)
    {
        var folder = Path.Combine(AssetFolder.Find(), "volumes"); var list = new List<(string, string, Func<VolumeSequence>)>();
        foreach (var n in new[] { Ground, Flat, Column, Air, White, Blaze }.Concat(Bursts))
        {
            var path = Path.Combine(folder, n + ".wlvol");
            if (Bursts.Contains(n) && !File.Exists(path)) { Console.WriteLine($"effects: {path} is missing, an older one stands in (make it with tools/blender/live_volumes.py)"); continue; }
            list.Add((n, path, () => small ? VolumeAsset.Read(path).Halved() : VolumeAsset.Read(path)));
        }
        foreach (var n in Small) list.Add((n, DynamicFx.CachePath(n), () => DynamicFx.Load(n).Sequence));
        return list;
    }

    public LiveVolumes(VolumePass pass)
    {
        _pass = pass; _names = [.. pass.Assets.Select(a => a.Name)];
        int Find(string n) => Array.IndexOf(_names, n);
        _ground = Find(Ground); _flat = Find(Flat); _column = Find(Column); _air = Find(Air); _white = Find(White); _blaze = Find(Blaze);
        _bursts = [.. Bursts.Select(Find).Where(i => i >= 0)]; if (_bursts.Length == 0) _bursts = [_ground];
        _small = [.. Small.Select(Find)];
    }

    /// <summary>Which frame of a big burst is <paramref name="t"/> seconds after it (the inverse of frame_time in live_volumes.py).</summary>
    public static float FrameAt(float t)
    {
        if (t <= 0) return 0;
        var f = MathF.Min(t * 40f, 95f * MathF.Cbrt(t / 11.6f));
        for (var i = 0; i < 4; i++)
        {
            var s = f / 95f; var g = (f + 0.6f) / 40f + 11.6f * s * s * s - t;
            f -= g / (1f / 40f + 3f * 11.6f / 95f * s * s);
        }
        return Math.Clamp(f, 0f, 95f);
    }

    /// <summary>Linear size against the 6.8 kg burst the volumes were drawn for (cube root of the charge).</summary>
    public static float SizeOf(float kg) => MathF.Cbrt(MathF.Max(kg, 0.01f) / Munitions.ReferenceFillKg);

    /// <summary>A charge went off. False: no slot was worth giving it (draw it as puffs).</summary>
    public bool Blast(Vector3 at, float kg, Vector3 from, float lift, double start, ref Sim.Dice d, Vector3 earth)
    {
        var k = SizeOf(kg); var s = new Slot { Used = true, At = at, Start = start, Air = WindNow.Travelled, Yaw = d.Range(0, MathF.Tau), Mirror = d.Chance(0.5f), Seed = d.Range(1, 4000), Glow = 1, Light = 1, Lit = -1, Owner = -1, Thin = 1, Tall = 1 };
        // The file's browns are for winter soil; each burst takes a little of the ground it tore up.
        s.Tint = (Vector3.One + (earth / new Vector3(0.21f, 0.145f, 0.092f) - Vector3.One) * 0.25f) * d.Range(0.5f, 1.08f);
        if (kg < 2.6f)
        {
            // The spikes of earth are the particles'; the volume is only the dust at their foot. Any of the files will do, turned, mirrored and stretched.
            var i = kg < 0.12f ? d.Below(2) : d.Below(4); s.Thin = d.Range(0.13f, 0.25f); s.Tall = d.Range(0.36f, 0.62f); s.Tint *= new Vector3(0.78f, 0.70f, 0.60f); s.Weight = 0.3f;
            s.Asset = (byte)_small[i]; s.Play = Play.Once; s.Scale = MathF.Cbrt(kg / SmallKg[i]) * d.Range(0.88f, 1.2f); s.Rate = d.Range(0.85f, 1.15f) / MathF.Sqrt(s.Scale); s.Kind = 0.25f; s.Drift = 0.5f;
        }
        else
        {
            var flat = from.LengthSquared() > 0.01f && MathF.Abs(Vector3.Normalize(from).Y) < 0.5f; var pick = d.Unit();
            if (lift > 1.5f) { s.Asset = (byte)_air; s.Play = Play.Once; s.Kind = 0.25f; s.At.Y -= 3f * k; }
            else if (flat && pick < 0.6f) { s.Asset = (byte)_flat; s.Play = Play.Once; s.Kind = 0.25f; s.Yaw = MathF.Atan2(-from.Z, from.X) + d.Range(-0.3f, 0.3f); }
            else if (pick > 0.93f) { s.Asset = (byte)_column; s.Play = Play.Once; s.Kind = 0.25f; }
            else { s.Asset = (byte)_bursts[d.Below(_bursts.Length)]; s.Play = _bursts[0] == _ground ? Play.Once : Play.Burst; s.Kind = 0.25f; }
            s.Scale = BlastLook.ReferenceScale * MathF.Pow(k, 0.88f) * d.Range(0.9f, 1.12f); s.Rate = d.Range(0.9f, 1.12f) * MathF.Pow(k, -0.35f); s.Drift = 0.6f; s.Glow = d.Range(0.9f, 1.15f); s.Tall = s.Play == Play.Burst ? d.Range(1.22f, 1.5f) : d.Range(1f, 1.2f);
        }
        s.Lean = d.Range(0.6f, 1.3f); s.At.Y -= 0.12f * s.Scale;
        var length = _pass.Assets[s.Asset].Life; s.Life = (s.Play == Play.Burst ? BurstSeconds : Tail(length)) / s.Rate;
        // The shock shoves smoke that already hangs near.
        var reach = 16f * k;
        for (var i = 0; i < _slots.Length; i++)
        {
            ref var o = ref _slots[i]; if (!o.Used || o.Play == Play.Loop) continue;
            var away = o.At + o.Moved - at; away.Y = 0; var dist = away.Length(); if (dist > reach || dist < 0.5f) continue;
            o.Moved += Shoved(o, start); o.Shove = away / dist * (3.2f * k * (1 - dist / reach)); o.ShoveAt = start;
        }
        return Take(s, true);
    }

    /// <summary>A fire that lasts (<paramref name="seconds"/>), <paramref name="size"/> metres across, with its black column. Told again for the
    /// same owner it just goes on. False: drawn as puffs instead.</summary>
    public bool Fire(Vector3 at, float size, float seconds, double start, int owner, ref Sim.Dice d)
    {
        var scale = Math.Clamp(size / 2.6f, 0.35f, 3f);
        return Lasting(_blaze, at - new Vector3(0, 0.15f, 0), scale, d.Range(0.9f, 1.15f), seconds, start, owner, new Vector3(0.6f), 1, 0.28f, 0.25f, 0.17f, ref d);
    }

    /// <summary>Smoke that lasts: white screen smoke, or black from something that smoulders. <paramref name="haze"/> false: nothing lingers after it (v0.1.6 item 7: a smoke
    /// grenade's own cloud already shows all of its smoke).</summary>
    public bool Smoke(Vector3 at, float size, float seconds, bool black, double start, int owner, ref Sim.Dice d, bool haze = true) =>
        Lasting(black ? _blaze : _white, at - new Vector3(0, 0.2f, 0), black ? Math.Clamp(size / 4f, 0.25f, 3f) : Math.Clamp(size / 6f, 0.4f, 2.5f), d.Range(0.85f, 1.15f), seconds, start, owner,
            black ? new Vector3(0.9f) : Vector3.One, black ? 0 : 1, black ? 0.28f : 0.22f, 0, black ? 0.17f : 0.25f, ref d, haze: haze);

    /// <summary>v0.3.2 (v032-orbit): the marker's orange smoke: the white smoke tinted, standing tall and narrow, and nothing lingering after it (it means one thing: a call is coming).</summary>
    public bool Marker(Vector3 at, float size, float seconds, Vector3 tint, double start, ref Sim.Dice d) =>
        Lasting(_white, at - new Vector3(0, 0.2f, 0), Math.Clamp(size / 6f, 0.4f, 2.5f), d.Range(0.85f, 1.15f), seconds, start, -1, tint, 1, 0.22f, 0, 0.12f, ref d, tall: 1.8f, haze: false);

    /// <summary>Gas that lasts: the white smoke, pale straw, flattened and low.</summary>
    public bool Gas(Vector3 at, float size, float seconds, double start, int owner, ref Sim.Dice d) =>
        Lasting(_white, at - new Vector3(0, 0.45f, 0), Math.Clamp(size / 6f, 0.4f, 2.5f), d.Range(0.7f, 0.9f), seconds, start, owner, new Vector3(0.95f, 0.92f, 0.72f), 1, 0.22f, 0, 0.25f, ref d, tall: 0.45f);

    /// <summary>v0.3.10 (v0310-cover): the white smoke (or the gas) that stands here is gone in so many seconds, if it wasn't sooner. None stands here: nothing. The orange marker, told by its height, stays.</summary>
    public void BlownAway(Vector3 at, float seconds, bool gas, double start)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            ref var o = ref _slots[i]; if (!o.Used || o.Play != Play.Loop || o.Asset != _white || (gas ? o.Tall >= 1 : o.Tall != 1) || Vector2.DistanceSquared(new(o.At.X, o.At.Z), new(at.X, at.Z)) >= 4) continue; o.Life = MathF.Min(o.Life, (float)(start - o.Start) + seconds);
        }
    }

    /// <summary>v0.3.10: the fire that burns here was put out: it dies down in so many seconds, if it wasn't out sooner. One that belongs to a body, and smoke that only smoulders, stay. None here: nothing.</summary>
    public void PutOut(Vector3 at, float seconds, double start)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            ref var o = ref _slots[i]; if (!o.Used || o.Play != Play.Loop || o.Asset != _blaze || o.Light <= 0 || o.Owner >= 0 || Vector2.DistanceSquared(new(o.At.X, o.At.Z), new(at.X, at.Z)) >= 4) continue; o.Life = MathF.Min(o.Life, (float)(start - o.Start) + seconds);
        }
    }

    private bool Lasting(int asset, Vector3 at, float scale, float rate, float seconds, double start, int owner, Vector3 tint, float glow, float kind, float light, float lean, ref Sim.Dice d, float tall = 1, bool haze = true)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            ref var o = ref _slots[i];
            if (o.Used && o.Play == Play.Loop && o.Asset == asset && (owner >= 0 ? o.Owner == owner : Vector3.DistanceSquared(o.At, at) < 4)) { o.Life = (float)(start - o.Start) + seconds; return true; }
        }
        var s = new Slot
        {
            Used = true, Asset = (byte)asset, Play = Play.Loop, At = at, Start = start, Air = WindNow.Travelled, Life = seconds, Rate = rate, Scale = scale, Yaw = asset == _white ? MathF.Atan2(-Wind.Z, Wind.X) + d.Range(-0.25f, 0.25f) : d.Range(0, MathF.Tau), // the white file was drawn drifting along +X
            Seed = d.Range(1, 4000), Kind = kind, Glow = glow, Light = light, Lean = lean, Tint = tint * d.Range(0.9f, 1.1f), Lit = -1, Owner = owner, Thin = 1, Tall = tall, NoHaze = !haze,
        };
        return Take(s, false);
    }

    private bool Take(Slot s, bool blast)
    {
        var free = -1; var least = float.MaxValue; var at = -1;
        for (var i = 0; i < _slots.Length; i++)
        {
            if (!_slots[i].Used) { free = i; break; }
            var w = Weigh(_slots[i], Math.Max(Now, s.Start)); if (w < least) { least = w; at = i; }
        }
        if (free < 0)
        {
            Dropped++;
            if (Weigh(s, s.Start) <= least) { Hang(s, s.Start, 1, delay: 1.2f); return false; }
            free = at;
        }
        // Too small on the screen to tell a marched cloud from puffs: leave the slot (its smoke hangs in the fog grid).
        if (blast && Apparent(s) < 7f) { Hang(s, s.Start, 1, delay: 1.2f); return false; }
        // A cloud that gives its slot up goes on in the fog grid.
        if (_slots[free].Used && !_slots[free].Handed) Hang(_slots[free], Math.Max(Now, s.Start), 1 - Math.Clamp((float)(Math.Max(Now, s.Start) - _slots[free].Start) / _slots[free].Life, 0f, 1f));
        _slots[free] = s; Used = 0; foreach (ref readonly var x in _slots.AsSpan()) if (x.Used) Used++; Most = Math.Max(Most, Used);
        return true;
    }

    /// <summary>Radius on the screen, pixels.</summary>
    private float Apparent(in Slot s) => _pass.Assets[s.Asset].BoxMetres.Y * 0.35f * s.Scale * _pixels / MathF.Max(Vector3.Distance(_eye, s.At), 1f);

    private float Weigh(in Slot s, double now)
    {
        var left = s.Play == Play.Loop ? 1.2f : 1f - Math.Clamp((float)(now - s.Start) / s.Life, 0f, 1f); var r = Apparent(s); return r * r * left * left * s.Weight switch { 0 => 1f, var w => w };
    }

    /// <summary>The file plays at its own speed for a second and a half, then ever slower, so the smoke hangs: how long until it is done.</summary>
    private static float Tail(float length) => MathF.Min(1.5f, length) + 2.4f * MathF.Max(length - 1.5f, 0.1f);
    private static float Slowed(float t, float length) { var a = MathF.Min(1.5f, length); var rest = MathF.Max(length - a, 0.1f); return t < a ? t : a + rest * (1 - MathF.Exp(-(t - a) / rest)); }
    private static Vector3 Shoved(in Slot s, double now) => s.Shove * (1 - MathF.Exp(-1.6f * MathF.Max((float)(now - s.ShoveAt), 0f)));

    public void Shift(Vector3 by) { for (var i = 0; i < _slots.Length; i++) _slots[i].At += by; }

    private static float Smooth(float a, float b, float x) { var t = Math.Clamp((x - a) / (b - a), 0f, 1f); return t * t * (3 - 2 * t); }

    public void Fill(in FrameInfo frame, VolumePass pass, Span<VolumePass.VolumeGpu> table, Span<Matrix4x4> toUnit, out uint inUse, out uint relight, ref FrameConstants constants)
    {
        _frame++; _eye = frame.CameraPosition; _pixels = frame.PixelsPerRadian;
        inUse = relight = 0; int glares = 0, used = 0, fresh = 0, due = 0; float covered = 0;
        for (var i = 0; i < _slots.Length; i++)
        {
            ref var s = ref _slots[i]; if (!s.Used) continue;
            var t = (float)(Now - s.Start); if (t > s.Life) { s.Used = false; continue; }
            used++; if (t < 0) continue;
            var asset = pass.Assets[s.Asset]; float at, fade, look; int a, b; float blend; var share = t / s.Life;
            if (s.Play == Play.Burst)
            {
                var own = t * s.Rate; at = FrameAt(own); look = own < 1.2f ? own * 0.65f : 0.78f + (own - 1.2f) * 0.22f; fade = 1 - Smooth(0.3f, 1f, share);
                a = Math.Min((int)at, asset.FrameCount - 1); b = Math.Min(a + 1, asset.FrameCount - 1);
            }
            else if (s.Play == Play.Once)
            {
                var own = Slowed(t * s.Rate, asset.Life); at = own * asset.Fps; look = s.Thin < 1 ? MathF.Min(own, 0.9f + 0.15f * own) : own < 1 ? own : 1 + (own - 1) * 0.8f; fade = 1 - Smooth(0.45f, 1f, share);
                a = Math.Min((int)at, asset.FrameCount - 1); b = Math.Min(a + 1, asset.FrameCount - 1);
            }
            else
            {
                at = t * s.Rate % asset.Life * asset.Fps; look = s.Asset == _white ? 1.4f : 1.5f; fade = Smooth(0, 2.5f, t) * (1 - Smooth(s.Life - 3f, s.Life, t));
                a = Math.Min((int)at, asset.FrameCount - 1); b = (a + 1) % asset.FrameCount;
            }
            blend = Math.Clamp(at - a, 0f, 1f);
            // As the marched cloud starts to fade, its smoke is handed to the fog grid, which fades in as it fades out and hangs on after.
            if (!s.Handed && (s.Play == Play.Loop ? t > s.Life - 3f : share > 0.5f)) { s.Handed = true; Hang(s, Now, 1); }
            // Wind: the cloud travels and its top runs ahead of its foot.
            var along = s.Moved + Shoved(s, Now) + WindNow.Along(Wind, s.Air) * (s.Drift * (t - 1.5f * (1 - MathF.Exp(-t / 1.5f)))); var lean = s.Play == Play.Loop ? s.Lean : MathF.Min(s.Lean * 0.028f * t, 0.5f);
            fade *= s.Thin; var size = asset.BoxMetres * s.Scale * new Vector3(1, s.Tall, 1);
            var world = Matrix4x4.CreateTranslation(-(s.At + along)) * Shear(Wind.X * lean, Wind.Z * lean) * Matrix4x4.CreateRotationY(-s.Yaw)
                * Matrix4x4.CreateScale((s.Mirror ? -1f : 1f) / size.X, 1f / size.Y, 1f / size.Z) * Matrix4x4.CreateTranslation(0.5f, 0f, 0.5f);
            var flicker = VolumePass.Flicker((float)(Now % 1000), (int)s.Seed); var radius = Apparent(s);
            var middle = Vector4.Transform(new Vector4(s.At + along + new Vector3(0, size.Y * 0.35f, 0), 1), frame.ViewProj); if (middle.W > 0 && MathF.Abs(middle.X) < 1.4f * middle.W && MathF.Abs(middle.Y) < 1.6f * middle.W) covered += radius * radius;
            // Old thin smoke is smooth: longer steps. Small on the screen: longer steps too.
            var step = (s.Play == Play.Loop ? 1.5f : 1f + 3.2f * Smooth(0.15f, 0.55f, share)) * Math.Clamp(s.Scale, 0.7f, 1.8f) * Math.Clamp(420f / MathF.Max(radius, 1f), 0.62f, 1f); // large on the screen: short steps, or they show
            table[i] = new VolumePass.VolumeGpu
            {
                WorldToUnit = world, Frames = new Vector4(a, b, blend, fade), Asset = new Vector4(asset.Packed(pass.SlotOf(_names[s.Asset])), asset.Stacked, asset.DimZ, asset.DensityMax),
                Params = new Vector4(asset.TemperatureMax, look, s.Seed, s.Scale), Box = new Vector4(size, asset.VoxelMetres * s.Scale), Look = new Vector4(s.Kind, share, flicker, 1f / s.Scale),
                Tint = new Vector4(s.Tint, s.Glow), BoundsMin = new Vector4(Vector3.Min(asset.Bounds[a].Min, asset.Bounds[b].Min), t * (s.Play == Play.Loop ? 1f : MathF.Max(0.22f, 1f - 0.25f * t) * 0.8f)),
                BoundsMax = new Vector4(Vector3.Max(Vector3.Max(asset.Bounds[a].Max, asset.Bounds[b].Max), new Vector3(0.01f)), step),
            };
            toUnit[i] = world; inUse |= 1u << i;
            // Light grids: new ones first, young ones every frame, old ones seldom; a few a frame in all (picked after the loop).
            var every = s.Play == Play.Loop ? 5 : t < 0.5f ? 1 : t < 1.6f ? 2 : t < 4f ? 5 : 9; if (radius < 60) every *= 2; if (s.Thin < 1) every = every * 2 + 1; // dust: its own shadow hardly shows
            if (s.Lit < 0) { _newAt[fresh] = i; _newSize[fresh++] = radius; }
            else if (_frame - s.Lit >= every) { _dueAt[due] = i; _dueScore[due] = (_frame - s.Lit) / (float)every; _dueSize[due++] = radius; }
            if (!asset.Burns || s.Light <= 0) continue;
            var e = (asset.Emission[a] * (1 - blend) + asset.Emission[b] * blend) / asset.PeakEmission; if (e < 0.003f) continue;
            Matrix4x4.Invert(world, out var out_); var centre = Vector3.Transform(Vector3.Lerp(asset.HotCentre[a], asset.HotCentre[b], blend), out_) + new Vector3(0, 0.5f * s.Scale, 0);
            var power = MathF.Pow(e, 0.6f) * fade * flicker * MathF.Min(s.Glow, 1.5f) * s.Light; if (s.Play != Play.Loop) power *= 1 + 1.8f * MathF.Exp(-t / 0.05f);
            var reach = s.Scale * (asset.BoxMetres.X / 18f); reach *= reach; if (s.Play == Play.Loop) reach *= 3;
            _glare[glares++] = new Glare { Power = power * reach, At = centre, Radius = (s.Play == Play.Loop ? 22f : 34f * asset.BoxMetres.X / 18f) * s.Scale, Colour = Vector3.Lerp(new Vector3(1f, 0.42f, 0.13f), new Vector3(1f, 0.72f, 0.42f), MathF.Min(e * 1.3f, 1f)) * (340f * reach * power) };
        }
        Used = used;
        Relit(ref inUse, ref relight, fresh, due);
        // The brightest take the lights there are.
        for (var slot = (int)constants.Jitter.W; slot < FrameLighting.MaxPointLights && glares > 0; slot++)
        {
            var best = 0; for (var i = 1; i < glares; i++) if (_glare[i].Power > _glare[best].Power) best = i;
            var g = _glare[best]; _glare[best] = _glare[--glares];
            constants.PointLights[slot * 2] = new Vector4(g.At, g.Radius); constants.PointLights[slot * 2 + 1] = new Vector4(g.Colour, 0); constants.Jitter.W = slot + 1;
        }
        // The march no longer switches to half resolution when smoke fills the picture (the jump showed): it always fills a quarter of the
        // pixels a frame and keeps the rest from its own history (VolumePass, volume_composite.comp). How much smoke covers the picture is kept for the log.
        Covered = covered * MathF.PI / (frame.ScreenWidth * (float)frame.ScreenHeight);
    }

    /// <summary>
    /// v0.3.3 (v033-perf 3a): which clouds get their light grid redone this frame (each is one pass over a whole grid on the card). New clouds go first,
    /// biggest on the screen first: the first <see cref="Sim.Battle.BattleData.FramesLook.RelightNew"/> cost nothing, the rest come out of
    /// <see cref="Sim.Battle.BattleData.FramesLook.Relight"/>. A new cloud left without light is not drawn this frame (its grid still holds the slot's last
    /// cloud's light); it goes first next frame. Then the clouds most overdue, while the budget lasts; those that wait keep last frame's grid.
    /// </summary>
    private void Relit(ref uint inUse, ref uint relight, int fresh, int due)
    {
        var budget = Math.Max(0, Frames.Relight); var free = Math.Max(0, Frames.RelightNew);
        Sort(_newAt, _newSize, _newSize, fresh);
        for (var j = 0; j < fresh; j++)
        {
            var i = _newAt[j];
            if (j < free || budget-- > 0) { relight |= 1u << i; _slots[i].Lit = _frame; }
            else inUse &= ~(1u << i);
        }
        if (budget <= 0) return;
        Sort(_dueAt, _dueScore, _dueSize, due);
        for (var j = 0; j < due && budget > 0; j++, budget--) { var i = _dueAt[j]; relight |= 1u << i; _slots[i].Lit = _frame; }
    }

    /// <summary>Highest <paramref name="key"/> first, ties bigger <paramref name="size"/> first, then lower slot first (at most 32: an insertion sort, nothing made).</summary>
    private static void Sort(int[] at, float[] key, float[] size, int n)
    {
        for (var a = 1; a < n; a++)
        {
            var (ia, ka, sa) = (at[a], key[a], size[a]); var b = a - 1;
            while (b >= 0 && (key[b] < ka || key[b] == ka && (size[b] < sa || size[b] == sa && at[b] > ia))) { at[b + 1] = at[b]; key[b + 1] = key[b]; size[b + 1] = size[b]; b--; }
            at[b + 1] = ia; key[b + 1] = ka; size[b + 1] = sa;
        }
    }

    /// <summary>The smoke of <paramref name="s"/> as it will hang: a puff in the fog grid where its cloud is at <paramref name="now"/> (centred a third of the
    /// way up), a share of the cloud's width, thin, darker for blasts and fires and pale for white smoke. v0.1.6 (items 3, 7): how thick, how long and how wide are
    /// planet.json look.linger (the owner: build-up cut by 70%, gone twice as fast, 60% smaller); a smoke grenade's cloud leaves none.
    /// <paramref name="strength"/>: how much of it is left (0..1); <paramref name="delay"/>: seconds before it shows (a blast's own puffs first).</summary>
    private void Hang(in Slot s, double now, float strength, float delay = 0)
    {
        if (Fog is null || strength <= 0.05f || s.NoHaze) return;
        var linger = Sim.Battle.BattleData.GameLook.Linger ?? new Sim.Battle.BattleData.LingerLook();
        var asset = _pass.Assets[s.Asset]; var t = (float)(now - s.Start);
        var along = s.Moved + Shoved(s, now) + WindNow.Along(Wind, s.Air) * (s.Drift * MathF.Max(0, t - 1.5f * (1 - MathF.Exp(-t / 1.5f))));
        var size = asset.BoxMetres * s.Scale * new Vector3(1, s.Tall, 1);
        var white = s.Asset == _white; var dust = s.Thin < 1;
        var albedo = white ? new Vector3(0.62f, 0.62f, 0.6f) * s.Tint : new Vector3(0.2f, 0.18f, 0.16f) * s.Tint;
        var density = (white ? linger.ThickWhite : dust ? linger.ThickDust : linger.Thick) * strength * MathF.Max(s.Thin, 0.35f);
        var radius = MathF.Max(size.X, size.Z) * (dust ? linger.WidthDust : linger.Width);
        var life = (dust ? linger.Dust : s.Play == Play.Loop ? linger.Lasting : linger.Blast) * (0.85f + 0.3f * (s.Seed % 1000) / 1000f);
        Fog.Add(s.At + along + new Vector3(0, size.Y * 0.3f, 0), radius, density, albedo, life, now + delay, grow: dust ? 1.5f : 2f, rise: white ? 0.15f : 0.35f, ragged: 0.85f, seed: s.Seed);
    }

    private static Matrix4x4 Shear(float x, float z) { var m = Matrix4x4.Identity; m.M21 = -x; m.M23 = -z; return m; }
}
