using System.Numerics;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Effects;

/// <summary>
/// Explosions, gunfire, hits, fires and smoke, live from <see cref="ISimView.Happenings"/>. Blasts are marched volumes
/// (<see cref="LiveVolumes"/>) with earth, sparks and dust over them (<see cref="FxParticles"/>); everything else is particles and lights.
/// Nothing is allocated per event. What it reads:
/// <list type="bullet">
/// <item>Blast: Size = kg of explosive, Lift over 1.5 m = in the air, From = the way the shell flew (or up, or nothing).</item>
/// <item>Shot: From = direction, Size = calibre in mm, Other = the body shot at (where a tracer ends). Hit: the body's look says iron or not.</item>
/// <item>Fire: Size = metres across (0 = 2.6), What = seconds it lasts (0 = 25). Smoke: the same (0 = 6 m, 20 s), white;
/// black with a Lift below 0 (its height is then -Lift). Told again with the same Body, or at the same spot, it goes on.</item>
/// </list>
/// Heave (Build 4): dust jumping off ground that heaves over a tunnel; From up: the bug hole breaks open.
/// Spray, PartOff and Death are the gore's; Ground is the ground's.
/// Build 4 (item 5, the rocket look): a Shot with What = 2 is a rocket leaving the tube (To the mouth, From its raised way): it flies on the card (<see cref="FxRockets"/>) with
/// its trail, launch smoke and back-blast until its Blast (What = the rocket, Body = the shooter) ends it. Every blast, the rocket's, the howitzer's, the howitzer tank's
/// and the Ox's alike, looks at what it struck (<see cref="Judge"/>: the body in Other, a building standing there, or the air) and throws earth, a wall's grit and chips,
/// shell splinters or metal sparks, with a flash of light. Cannon: a tank round leaving the gun (muzzle flash and the dust it lifts).
/// v0.1.2 (lasers W2, B16 3): every small arm is a laser. Its Shot (What 0, 1, 12, 13, 14) shows only the emitter's short coloured bloom (no smoke, no orange flash, no tracer; a
/// sleeve hot from a long burst glows dull orange and steams); each Bolt flies on the bolt card (<see cref="FxBolts"/>: drawn after TAA, lit as line lights) and where it ends
/// it sparks in its colour: a spit and a wisp off flesh, a splash and a glowing pit off iron or a wall, a hiss and a glowing dot on the ground. A body a bolt killed smoulders.
/// </summary>
public sealed partial class EffectsPart : ILivePart, IFrameLights
{
    private const int MaxFlashes = 256, FlashLights = 5;
    /// <summary>The wind over the whole field (m/s). v0.1.7 (item 6): the one wind, turning slowly (Render/WindNow.cs, look.wind).</summary>
    public static Vector3 Wind => WindNow.Low;
    private static readonly Vector3 Earth = FxParticles.LookDust(); // Build 5 (look-wire): the planet's own dust, planet.json look "dust"
    /// <summary>Freshly dug earth: pale clay (ART.md: "holes, stumps, pale clay"); Build 5 (look-wire): pale dug tephra, times look tephra over stoneChalk as the ground draws it.</summary>
    private static readonly Vector3 Clay = new Vector3(0.30f, 0.24f, 0.17f) * Tephra();
    private static Vector3 Tephra() { var k = Sim.Battle.BattleData.GameLook; return new Vector3(k.Tephra[0], k.Tephra[1], k.Tephra[2]) / Vector3.Max(new Vector3(k.StoneChalk[0], k.StoneChalk[1], k.StoneChalk[2]), new Vector3(1e-4f)); }

    private struct Flash { public double At; public Vector3 Place; public float Size, Life; }
    /// <summary>Build 4: a Shot's What when a rocket left the tube (BattleSim.Rockets.cs); the rocket's munition, a Blast's What (BattleSim.Munitions).</summary>
    private const ushort RocketShot = 2, RocketBurst = 3;
    /// <summary>Build 5 (the Sower, BattleSim.Rockets.cs): a Shot's What when a rocket leaves its rack (flown with weapons.json salvo's motor), and its Blast's What.</summary>
    private const ushort SalvoShot = 11, SalvoBurst = 10;
    /// <summary>v0.3.10 (v0310-picture): an aircraft's rocket leaves as a Sower's (SalvoShot) and bursts as its own (the rules' CraftRocket).</summary>
    private const ushort CraftRocketBurst = 27;
    /// <summary>Build 4: the grey of a wall's or building's grit; a bug's shell; the red of the back-blast wedge.</summary>
    private static readonly Vector3 Grit = new(0.30f, 0.29f, 0.27f), Chitin = new(0.25f, 0.21f, 0.16f), Iron = new(0.2f, 0.19f, 0.18f);
    /// <summary>Build 4: what a burst struck, as the picture shows it.</summary>
    public enum Struck : byte { Ground, Hard, Air, Shell, Metal, Man }

    private readonly VolumePass _pass;
    /// <summary>track/render-perf: far and old smoke as a lit grid (what outlives a marched cloud, or never had a slot).</summary>
    private readonly FogGrid _fog = null!;
    private readonly LiveVolumes _volumes;
    private readonly FxParticles _particles;
    private readonly FxBolts _bolts = null!;
    /// <summary>v0.1.2 (lasers W2): how hot each shooter's sleeve is (picture only), in a fixed table by his number: 0 cold, 1 glowing.</summary>
    private readonly int[] _heatId = new int[1024]; private readonly float[] _heat = new float[1024]; private readonly double[] _heatAt = new double[1024];
    private readonly Flash[] _flashes = new Flash[MaxFlashes];
    private readonly Func<float, float, float> _ground;
    private readonly LiveContext _c;
    private int _nextFlash, _blasts, _shots, _hits, _rockets;
    private int[] _where = new int[16384];
    private bool _mapped;
    private double _originX, _originZ;
    private Dice _d;

    public static EffectsPart? Current { get; private set; }
    public int VolumesNow => _volumes.Used;
    /// <summary>For the log: clouds that gave way to newer ones, frames whose particles were full, particles now.</summary>
    public (int Volumes, int Frames, int Particles) Given => (_volumes.Dropped, _particles.Skipped, _particles.LastBlocks * 64);
    public string Name => "effects";
    public int Order => 200;

    public EffectsPart(LiveContext c)
    {
        _c = c; _d = new Dice(c.Sim.Seed ^ 0xEFFEC7UL); (_originX, _originZ) = (c.OriginX, c.OriginZ); _ground = (x, z) => c.Sim.Ground(x + c.OriginX, z + c.OriginZ);
        _pass = new VolumePass(c.Gpu, c.Renderer.Lighting, c.Renderer.Scene, LiveVolumes.Load(c.Quality.SmallVolumes), c.Quality.VolumeDivisor, c.Working);
        try
        {
            _volumes = new LiveVolumes(_pass) { Wind = Wind }; _pass.Feed = _volumes;
            _particles = new FxParticles(c.Gpu, c.Renderer.Lighting, c.Renderer.Scene, _pass) { Wind = Wind };
            try { _bolts = new FxBolts(c.Gpu, c.Renderer.Lighting, c.Renderer.Scene); } catch { _particles.Dispose(); throw; }
            try { _fog = new FogGrid(c.Gpu, c.Renderer.Lighting, c.Renderer.Scene, _pass) { Wind = Wind }; _volumes.Fog = _fog; } catch { _bolts.Dispose(); _particles.Dispose(); throw; }
        }
        catch { _pass.Dispose(); throw; }
        Current = this; c.Renderer.Volumes = _pass; c.Renderer.Fog = _fog; c.Renderer.Lights.Add(this); ParticleChain.Add(c.Renderer, _particles); ParticleChain.Add(c.Renderer, _bolts); c.Renderer.Post.Bolts = _bolts; Array.Fill(_heatId, -1);
    }

    public void OnTick(LiveContext c)
    {
        Follow(c); _mapped = false; _volumes.Now = c.TickTime; var all = c.Sim.Happenings; var bodies = c.Sim.Bodies; var hitsLeft = 120 * Math.Clamp(c.Span, 1, 64); /* v0.3.3 (v033-perf 4a): a tick's worth each tick of a 2x/4x batch */ var war = c.Sim as IWar;
        for (var n = 0; n < all.Length; n++)
        {
            ref readonly var h = ref all[n]; if (war is not null && war.Hides(h)) continue; /* Build 5 (item 14): nothing of a bug nobody of ours watches */ var at = c.TickTime + h.At / ISimView.TicksPerSecond;
            if (h.Kind == HappeningKind.Bolt) { Bolt(c, h, at, bodies); continue; } // v0.1.2 (lasers W2)
            if (h.Kind == HappeningKind.Death && h.What == BattleSim.ByBolt) Smoulder(c, h, at, bodies);
            switch (h.Kind)
            {
                case HappeningKind.Blast when h.What == DartWhat: DartSplash(c, h, at); break; // v0.3.10 (v0310-bugs-seen): wet salt and steam, no fire
                case HappeningKind.Blast: Blast(c, h, at, bodies); break;
                case HappeningKind.Shot when h.What is RocketShot or SalvoShot: Rocket(c, h, at); break;
                case HappeningKind.Shot when h.What is SkyShotWhat or CannonWhat /* v0.3.10 (v0310-picture): an aircraft's 30 mm: its shell is drawn flying too */: SkyShot(c, h, at); break; // v0.3.4 (v034-sky): a Sky gun's 30 mm round leaving (its tracer is the round's own, RoundsPart)
                case HappeningKind.Shot when h.What == DartWhat: DartShot(c, h, at, bodies); break; // v0.3.10 (v0310-bugs-seen): a Rocket bug's dart leaves (EffectsPart.Darts.cs)
                case HappeningKind.Cannon: Cannon(c, h, at); break;
                case HappeningKind.Shot when n + 1 < all.Length && all[n + 1].Kind == HappeningKind.Cannon && all[n + 1].Body == h.Body: break; // the Ox's round: its Cannon draws the one muzzle flash (join, wave 3)
                case HappeningKind.Shot when Laser(h): LaserShot(c, h, at); break; // v0.1.2 (lasers W2): the emitter's bloom only
                case HappeningKind.Shot: Shot(c, h, at, n + 1 < all.Length && all[n + 1].Kind == HappeningKind.Hit && all[n + 1].Body == h.Other, bodies); break;
                case HappeningKind.Hit when hitsLeft-- > 0: Hit(c, h, at, bodies); break;
                case HappeningKind.Fire when h.Other == Happening.PutOut: { var place = c.Place(h.X, h.Z); _volumes.PutOut(place, h.What, at); _particles.PutOut(place, h.What, at); break; } // v0.3.10: a missile came down on it
                case HappeningKind.Fire:
                {
                    var size = h.Size > 0 ? h.Size : 2.6f; var seconds = h.What > 0 ? h.What : 25; var place = c.Place(h.X, h.Z, h.Lift);
                    _particles.Fire(place, size * 0.5f, seconds, !_volumes.Fire(place, size, seconds, at, h.Body, ref _d), at, h.Body, ref _d); break;
                }
                case HappeningKind.Smoke or HappeningKind.Gas when h.Other == Happening.BlownAway: _volumes.BlownAway(c.Place(h.X, h.Z), h.What, h.Kind == HappeningKind.Gas, at); break; // v0.3.10 (v0310-cover): an aircraft's wind: the cloud that stands there ends sooner, never a new one
                case HappeningKind.Smoke:
                {
                    var black = h.Lift < 0; _volumes.Smoke(c.Place(h.X, h.Z, MathF.Abs(h.Lift)), h.Size > 0 ? h.Size : 6, h.What > 0 ? h.What : 20, black, at, h.Body, ref _d, haze: black || h.Body >= 0); break; // v0.1.6 (item 7): white screen smoke (smoke grenades and shells: no body, Other = the thrower) leaves no lingering puff; a furnace's work smoke (Body = the worker) still does
                }
                case HappeningKind.Gas: // Size = radius: a low pale haze, no neon (DOCTRINE 3d)
                    _volumes.Gas(c.Place(h.X, h.Z, h.Lift), h.Size > 0 ? h.Size * 2 : 9, h.What > 0 ? h.What : 30, at, h.Body, ref _d); break;
                case HappeningKind.Heave: Heave(c, h, at); break; // Build 4 (tunnels): the ground heaves over a tunnel, then breaks open
                case HappeningKind.Plough: Plough(c, h, at); break; // Build 5 (item 35): a Plough's scoop bites or dumps
                case HappeningKind.Ground when h.What == (ushort)GroundShape.Fill && h.From.Y > 0: Blade(c, h, at); break; // v0.3.3 (v033-hill): a Hill bug's blade or trail lays the ground back (no sound)
                case HappeningKind.Marker: _volumes.Marker(c.Place(h.X, h.Z, 0.2f), h.Size > 0 ? h.Size : 6, h.What > 0 ? h.What : 30, MarkerTint(c), at, ref _d); break; // v0.3.2 (v032-orbit): a call is coming here
                case HappeningKind.Dropped: Dropped(c, h, at); break; // v0.3.2 (v032-orbit): a drop from orbit lands
            }
        }
        Digging(c); Crumbs(c, bodies); Wedge(c, bodies); VehicleSmoke(c, bodies, war); CraftWind(c, war); /* v0.3.10 (v0310-picture) */ _bolts.Night = war?.Night ?? 0;
        VehicleKicks.Emit(c, _particles, ref _d); // v0.1.2 (vehiclelook): dust, mud, splash, spray and exhaust from our vehicles
        SectionFall.Emit(c, _particles, ref _d); // v0.3.3 (v033-ages): a section falling from orbit: its engines' fire and smoke, the dust it throws up, its light
    }

    // ---- v0.1.2 (lasers W2, plan B16 3): the bolts

    /// <summary>A Shot of a laser: the rifle, machine gun, marksman's, short gun or pistol (BattleSim.WeaponWhat), small arms by calibre.</summary>
    public static bool Laser(in Happening h) => h.Size < 60 && (h.What is 0 or 1 or 12 or 13 or 14);

    private static Sim.Battle.BattleData.BoltsLook BoltLook => Sim.Battle.BattleData.GameLook.Bolts ?? new Sim.Battle.BattleData.BoltsLook();

    /// <summary>The flight numbers of a weapon's bolt (weapons.json bolt; the pistol is a rifle's).</summary>
    private static Sim.Battle.BattleData.BoltData BoltData(LiveContext c, int weapon) => (c.Sim is IChanging { Data: var d } ? weapon switch { FxBolts.Gun => d.Gun.Bolt, FxBolts.Marksman => d.Marksman.Bolt, FxBolts.Shortgun => d.Shortgun.Bolt, _ => d.Rifle.Bolt } : null) ?? Rifle;
    private static readonly Sim.Battle.BattleData.BoltData Rifle = new();

    /// <summary>His sleeve's heat: each shot adds a share (look.bolts.sleeveHeat seconds of a machine gun's fire make it glow), it cools over as long again. Returns it now.</summary>
    private float Heat(int id, double at, float add)
    {
        var slot = (int)((uint)id * 2654435761u >> 22) & (_heat.Length - 1); if (_heatId[slot] != id) { _heatId[slot] = id; _heat[slot] = 0; _heatAt[slot] = at; }
        var cool = MathF.Max(0.5f, BoltLook.SleeveHeat); _heat[slot] = Math.Clamp(_heat[slot] - (float)(at - _heatAt[slot]) / cool + add, 0, 1.2f); _heatAt[slot] = at; return _heat[slot];
    }

    /// <summary>A laser's Shot: the emitter's coloured bloom and a flash of its light; a sleeve hot from a long burst glows dull orange and now and then steams.</summary>
    private void LaserShot(LiveContext c, in Happening h, double at)
    {
        _shots++; if (h.From.LengthSquared() < 1e-4f) return; var look = BoltLook; var weapon = FxBolts.WeaponOf(h.What); var way = Vector3.Normalize(h.From); var muzzle = c.Place(h.X, h.Z, h.Lift) + way * 0.25f;
        var gun = c.Sim is IChanging { Data: var d } ? weapon == FxBolts.Gun ? d.Gun : d.Rifle : null; var perShot = gun is null ? 0.02f : 1f / MathF.Max(1, gun.Shots * MathF.Max(0.5f, look.SleeveHeat));
        var heat = Heat(h.Body, at, perShot); var colour = FxBolts.ColourOf(weapon, look);
        _particles.Small(7, muzzle, way * (1 + MathF.Max(0, heat - 0.5f) * 2), weapon == FxBolts.Gun ? 0.8f : 0.5f, look.Muzzle + 0.02f, 0, colour, at, ref _d, look.Marks);
        _bolts.Glow(muzzle + way * 0.2f, weapon, at, MathF.Max(0.01f, look.Muzzle), 1.2f);
        if (heat > 0.85f && _d.Chance(0.15f)) _particles.Small(7, muzzle, Vector3.UnitY, 0.6f, 1.2f, 5, colour, at, ref _d); // the hot sleeve steams
    }

    /// <summary>A Bolt happening: in flight, it goes onto the bolt card and its end is struck when it gets there (ground or wall); landed on a body, the strike on flesh or iron.</summary>
    private void Bolt(LiveContext c, in Happening h, double at, ReadOnlySpan<BodyView> bodies)
    {
        var look = BoltLook; var weapon = FxBolts.WeaponOf(h.What); var colour = FxBolts.ColourOf(weapon, look); if (h.From.LengthSquared() < 1e-6f) return; var way = Vector3.Normalize(h.From);
        if ((h.What & BattleSim.BoltLanded) != 0)
        {
            var i = Find(h.Body, bodies); var metal = false; var size = 0.6f;
            if (i >= 0) { ref readonly var b = ref bodies[i]; var kind = c.Sim.Kinds[b.Kind]; var shell = b.Look < kind.Looks.Count ? kind.Looks[b.Look] : ""; metal = b.Side == Side.Bugs && shell is "iron" or "copper" or "heavy" || kind.Radius >= 1.5f && b.Side == Side.Humans; size = Math.Clamp(kind.Radius, 0.4f, 1.2f); }
            var p = c.Place(h.X, h.Z, MathF.Max(0.1f, h.Lift)) - way * 0.05f;
            _particles.Small(7, p, way, size, metal ? 1.1f : 0.9f, metal ? 2 : 1, colour, at, ref _d, look.Marks); _bolts.Glow(p, weapon, at, look.Flash, metal ? 1.8f : 1.3f); _hits++; return;
        }
        var bolt = BoltData(c, weapon); var from = c.Place(h.X, h.Z, h.Lift); var ground = h.From.Length(); var end = MathF.Max(0.5f, h.Size);
        if (Crowd.HeldView.Current is { Holding: true } held && Crowd.HeldView.Hands.On && Crowd.HeldView.Hands.Body == h.Body && Vector3.DistanceSquared(from, held.Sight) < 9) { var near = held.Sight + way * 0.08f; end = MathF.Max(0.5f, end + Vector3.Dot(from - near, way)); from = near; } // v0.1.2 (humans W5): the driven man's bolt leaves his held laser
        _bolts.Fly(from, way, end, weapon, bolt.Speed, bolt.Length, bolt.Width, at);
        if (h.Other >= 0) return; // it ends in a body: that body's landed Bolt strikes it
        var arrive = at + end / MathF.Max(1, bolt.Speed); var q = from + way * end; var wall = end < ground - 0.75f; if (!wall) q.Y = MathF.Max(q.Y, _ground(q.X, q.Z) + 0.02f);
        if (Vector3.DistanceSquared(q, _c.Camera.Focus) > 400 * 400) return;
        _particles.Small(7, q, way, 0.5f, wall ? 1.1f : 1.0f, wall ? 2 : 3, colour, arrive, ref _d, look.Marks); _bolts.Glow(q + new Vector3(0, 0.15f, 0), weapon, arrive, look.Flash, 1.2f);
    }

    /// <summary>A body killed by a bolt smoulders: a thin smoke for look.bolts.smoulder seconds (its burns go black: the crowd draws them).</summary>
    private void Smoulder(LiveContext c, in Happening h, double at, ReadOnlySpan<BodyView> bodies)
    {
        var look = BoltLook; if (look.Smoulder <= 0) return; var p = c.Place(h.X, h.Z, 0.3f); if (Vector3.DistanceSquared(p, _c.Camera.Focus) > 300 * 300) return; var i = Find(h.Body, bodies);
        var size = i >= 0 ? Math.Clamp(c.Sim.Kinds[bodies[i].Kind].Radius * 1.5f, 0.6f, 3f) : 1; _particles.Small(7, p, Vector3.UnitY, size, look.Smoulder, 4, Vector3.Zero, at, ref _d);
    }

    /// <summary>Build 5 (item 35): how near the camera a Plough's earth is thrown (m); further off it would not be seen.</summary>
    private const float PloughSeen = 250;
    private int _ploughKind = -2;

    /// <summary>The ground's own dust (planet.json look.dust: ash), never a fixed clay colour (item 32).</summary>
    private static Vector3 Dust(LiveContext c) => Earth; // the earth thrown up from open ground (planet.json look.dust, one slot with bursts and hits)

    /// <summary>Build 5 (item 35, AD 6): a Plough's scoop. The bite (What 1): a burst of dust at the cut's end and three to five clods kicked up along the arm (on the surface, a
    /// building or a bank line: dust only). The dump (What 2): a column of clods and earth falling from the scoop onto the heap over 0.4 s, and dust that drifts downwind; the heap
    /// itself rises in the ground (its Ground happening). All in the ground's dust colour.</summary>
    /// <summary>v0.3.2 (v032-orbit): the marker's orange smoke (planet.json look markerSmoke).</summary>
    private static Vector3 MarkerTint(LiveContext c) => (c.Sim as IChanging)?.Data.Look.MarkerSmoke is { Length: 3 } m ? new Vector3(m[0], m[1], m[2]) : new Vector3(1.0f, 0.45f, 0.12f);

    /// <summary>v0.3.2 (v032-orbit): a drop from orbit lands (Size: its width): a ring of earth and dust thrown out from under it, no fire, no flash.</summary>
    private void Dropped(LiveContext c, in Happening h, double at)
    {
        var ground = c.Place(h.X, h.Z, 0.1f); var r = MathF.Max(0.8f, h.Size * 0.5f); var dust = Dust(c);
        for (var i = 0; i < 12; i++) { var a = i * MathF.Tau / 12 + _d.Range(-0.2f, 0.2f); var out_ = new Vector3(MathF.Sin(a), 0, MathF.Cos(a)); _particles.Small(2, ground + out_ * r, Vector3.Normalize(out_ + new Vector3(0, 0.45f, 0)), 0.6f + 0.2f * r, 1.2f, 0, Earth * _d.Range(0.8f, 1.2f), at + i * 0.01, ref _d); }
        var drift = Vector3.Normalize(Wind + Vector3.UnitY * 0.4f); for (var i = 0; i < 5; i++) { var a = i * MathF.Tau / 5; _particles.Small(2, ground + new Vector3(MathF.Sin(a) * r, 0.2f, MathF.Cos(a) * r), drift, 2.4f + r, 3.5f, 0, dust * _d.Range(0.9f, 1.1f), at + 0.1 + i * 0.05, ref _d); }
    }

    /// <summary>Clods thrown up from a bite, back against the way it goes (the Plough's scoop; v0.3.3 (v033-hill): shared with the Hill bug's blade).</summary>
    private void Clods(Vector3 ground, Vector3 way, int n, Vector3 clod, double at)
    {
        for (var i = 0; i < n; i++) _particles.Small(2, ground, Vector3.Normalize(new Vector3(_d.Range(-0.5f, 0.5f), 1.4f, _d.Range(-0.5f, 0.5f)) - way * 0.6f), 0.5f, 0.9f, 0, clod * _d.Range(0.8f, 1.2f), at + i * 0.04, ref _d);
    }

    /// <summary>v0.3.3 (v033-hill): a Hill bug's blade (or its trail) lays ground back (a Fill with From.Y above 0; From.X, From.Z its way): the two boards turn the earth out to both
    /// sides in clods and a low dust; near the camera only, as the Plough's. No sound (the owner: no new sounds).</summary>
    private void Blade(LiveContext c, in Happening h, double at)
    {
        var ground = c.Place(h.X, h.Z, 0.1f); if (Vector3.DistanceSquared(ground, _c.Camera.Focus) > PloughSeen * PloughSeen) return;
        var dust = Dust(c); var clod = dust * 0.55f; var r = Math.Clamp(h.Size, 1, 12); var way = new Vector3(h.From.X, 0, h.From.Z); way = way.LengthSquared() > 0.01f ? Vector3.Normalize(way) : Vector3.UnitZ; var aside = new Vector3(way.Z, 0, -way.X);
        for (var s = -1; s <= 1; s += 2) { var edge = ground + aside * (s * r * 0.8f); Clods(edge, -aside * s + way * 0.3f, 3 + (int)(_d.Unit() * 3), clod, at); }
        var drift = Vector3.Normalize(Wind + Vector3.UnitY * 0.5f); for (var i = 0; i < 3; i++) _particles.Small(2, ground + aside * _d.Range(-r, r) + new Vector3(0, 0.2f, 0), drift, 1.6f + 0.3f * r, 2.6f, 0, dust * _d.Range(0.9f, 1.1f), at + 0.1 + i * 0.08, ref _d);
    }

    private void Plough(LiveContext c, in Happening h, double at)
    {
        if (h.What == 0) return; var ground = c.Place(h.X, h.Z, 0.1f); if (Vector3.DistanceSquared(ground, _c.Camera.Focus) > PloughSeen * PloughSeen) return;
        var dust = Dust(c); var clod = dust * 0.55f; var earth = h.Other == 0; var r = MathF.Max(0.4f, h.Size);
        if (h.What == 1)
        {
            var way = h.From.LengthSquared() > 0.01f ? Vector3.Normalize(h.From) : Vector3.UnitX;
            for (var i = 0; i < 4; i++) _particles.Small(2, ground + new Vector3(_d.Range(-r, r), 0, _d.Range(-r, r)) * 0.5f, Vector3.Normalize(new Vector3(_d.Range(-0.4f, 0.4f), 1, _d.Range(-0.4f, 0.4f)) - way * 0.4f),
                1.2f + 0.5f * r, 1.6f, 0, dust * _d.Range(0.85f, 1.15f), at + i * 0.03, ref _d);
            if (earth) Clods(ground, way, 3 + (int)(_d.Unit() * 3), clod, at);
            return;
        }
        var from = c.Place(h.X, h.Z, MathF.Max(0.5f, h.Lift));
        if (earth) { var n = 8 + (int)(_d.Unit() * 5); for (var i = 0; i < n; i++) _particles.Small(2, from + new Vector3(_d.Range(-0.5f, 0.5f), _d.Range(-0.2f, 0.2f), _d.Range(-0.5f, 0.5f)), Vector3.Normalize(new Vector3(_d.Range(-0.15f, 0.15f), -1, _d.Range(-0.15f, 0.15f))), 0.45f, 0.7f, 0, clod * _d.Range(0.8f, 1.2f), at + 0.4 * i / n, ref _d); }
        var drift = Vector3.Normalize(Wind + Vector3.UnitY * 0.6f);
        for (var i = 0; i < 3; i++) _particles.Small(2, ground + new Vector3(_d.Range(-r, r), 0.2f, _d.Range(-r, r)), drift, 2.0f + r, 3.0f, 0, dust * _d.Range(0.9f, 1.1f), at + 0.15 + i * 0.1, ref _d);
    }

    /// <summary>Build 5 (item 35): while a Plough's scoop lifts full and swings to the spoil (the rules' phase 0.45 to 0.75, a trench's earth), a crumb falls from its lip every
    /// 0.15 s, near the camera only. Where the lip is comes from the arm's own keys (CrowdPart.ArmOf), so the crumbs fall from the drawn scoop.</summary>
    private void Crumbs(LiveContext c, ReadOnlySpan<BodyView> bodies)
    {
        var times = c.Times(c.Sim.Tick, 3); if (Crowd.CrowdPart.Current is not { } crowd || times == 0) return; var kinds = c.Sim.Kinds; // v0.3.3 (v033-perf 4a): every third tick, over a 2x/4x batch too
        if (_ploughKind == -2) { _ploughKind = -1; for (var k = 0; k < kinds.Count; k++) if (kinds[k].Name == "plough") _ploughKind = k; } if (_ploughKind < 0) return;
        if (crowd.ArmOf(_ploughKind) is not { } arm) return; var dust = Dust(c) * 0.6f;
        foreach (ref readonly var b in bodies)
        {
            if (b.Kind != _ploughKind || b.Act == Act.Dead || !float.IsFinite(b.AimPitch)) continue; var (phase, reach, surface) = Crowd.CrowdPart.ArmReading(b.AimPitch); if (surface || phase < 0.45f || phase >= 0.75f) continue;
            var (tip, _) = arm.At(phase, reach, false); var lip = c.Place(b.X + MathF.Sin(b.AimYaw) * tip.X, b.Z + MathF.Cos(b.AimYaw) * tip.X, MathF.Max(0.3f, tip.Y));
            if (Vector3.DistanceSquared(lip, _c.Camera.Focus) > PloughSeen * PloughSeen) continue;
            for (var t = 0; t < times; t++) _particles.Small(2, lip, -Vector3.UnitY, 0.3f, 0.6f, 0, dust * _d.Range(0.8f, 1.2f), c.TickTime, ref _d);
        }
    }

    /// <summary>Build 5 (W 7.8): the wrecks of this tick, and each truck, Sower or Plough wreck's number and when it was first seen (two lists, swapped each pass).</summary>
    private readonly WreckView[] _smokeWrecks = new WreckView[256];
    private int[] _wreckNum = new int[256], _wreckNumWas = new int[256]; private double[] _wreckSince = new double[256], _wreckSinceWas = new double[256]; private int _wreckSeen = -1;

    /// <summary>Build 5 (W 7.8, the gaps track; picture only): every half second, thin grey smoke rises from the smoke point of a living truck, Sower or Plough that looks damaged
    /// (below war.json vehicleLooks.damagedBelow), thicker and darker below thickBelow; a new wreck of one smokes black for its first wreckSmoke seconds. Wrecks already there when the
    /// picture starts (a loaded war) are old: they don't smoke. Only within smokeSeen m of the camera. No allocation.</summary>
    private void VehicleSmoke(LiveContext c, ReadOnlySpan<BodyView> bodies, IWar? war)
    {
        var times = c.Times(c.Sim.Tick, 10); if (times == 0 || Crowd.CrowdPart.Current is not { } crowd || c.Sim is not IChanging { Data.VehicleLooks: { } looks }) return; // v0.3.3 (v033-perf 4a)
        var seen = looks.SmokeSeen * looks.SmokeSeen; var focus = _c.Camera.Focus; var grey = new Vector3(0.42f, 0.41f, 0.40f);
        foreach (ref readonly var b in bodies)
        {
            if (b.Act == Act.Dead || !(b.Health < looks.DamagedBelow) || !crowd.SmokePoint(b.Kind, out var local)) continue;
            var off = Vector3.Transform(local, Crowd.CrowdPart.Turned(b.Yaw)); var place = c.Place(b.X + off.X, b.Z + off.Z, b.Lift + off.Y); if (Vector3.DistanceSquared(place, focus) > seen) continue;
            var thick = b.Health < looks.ThickBelow; var n = (thick ? 4 : 2) * times; var tint = thick ? grey * 0.45f : grey;
            for (var i = 0; i < n; i++) _particles.Small(2, place + new Vector3(_d.Range(-0.2f, 0.2f), 0, _d.Range(-0.2f, 0.2f)), Vector3.Normalize(new Vector3(_d.Range(-0.15f, 0.15f), 1, _d.Range(-0.15f, 0.15f))),
                (thick ? 1.6f : 0.9f) * _d.Range(0.8f, 1.2f), thick ? 4.5f : 3f, 0, tint * _d.Range(0.85f, 1.15f), c.TickTime + i * 0.12, ref _d);
        }
        var count = war is null ? 0 : war.CopyWrecks(_smokeWrecks); var first = _wreckSeen < 0; var now = c.TickTime; var kept = 0;
        (_wreckNum, _wreckNumWas) = (_wreckNumWas, _wreckNum); (_wreckSince, _wreckSinceWas) = (_wreckSinceWas, _wreckSince); var was = Math.Max(0, _wreckSeen);
        for (var i = 0; i < count; i++)
        {
            ref readonly var w = ref _smokeWrecks[i]; if (!crowd.WreckSmokePoint(w.Kind, out var local) && !Flight.AirPart.WreckSmokePoint(w.Kind, out local) /* v0.3.10 (v0310-picture) */ || kept >= _wreckNum.Length) continue;
            var since = first ? double.NegativeInfinity : now - w.Age(c.Sim.Tick) /* v0.3.10: one the bugs find late smokes for what is left of its time */; var found = true; for (var j = 0; j < was; j++) if (_wreckNumWas[j] == w.Number) { since = _wreckSinceWas[j]; found = false; break; }
            _wreckNum[kept] = w.Number; _wreckSince[kept++] = since; var age = now - since; if (!(age < looks.WreckSmoke)) continue;
            var off = Vector3.Transform(local, Crowd.CrowdPart.Turned(w.Yaw)); var place = c.Place(w.X + off.X, w.Z + off.Z, MathF.Max(0.5f, off.Y)); if (Vector3.DistanceSquared(place, focus) > seen) continue;
            if (found) _volumes.Smoke(place, 5, (float)(looks.WreckSmoke - age), true, now, -1, ref _d); // the black column, one slot for its whole minute (it goes on at the same spot)
            for (var k = 0; k < 3; k++) _particles.Small(2, place + new Vector3(_d.Range(-0.4f, 0.4f), 0, _d.Range(-0.4f, 0.4f)), Vector3.Normalize(new Vector3(_d.Range(-0.2f, 0.2f), 1, _d.Range(-0.2f, 0.2f))),
                2.0f * _d.Range(0.8f, 1.2f), 5f, 0, new Vector3(0.06f, 0.055f, 0.05f) * _d.Range(0.8f, 1.2f), now + k * 0.15, ref _d);
        }
        _wreckSeen = kept;
    }

    /// <summary>Build 4 (item 5): a rocket left the tube. Its record goes to the card, which draws the missile, trail, launch smoke and back-blast; the mouth and the back of
    /// the tube flash. The motor is the rules' own numbers (weapons.json launcher.rocket), so the drawn missile flies as the rules' does.</summary>
    private void Rocket(LiveContext c, in Happening h, double at)
    {
        _shots++; _rockets++; if (h.From.LengthSquared() < 1e-4f) return; var way = Vector3.Normalize(h.From); var from = c.Place(h.X, h.Z, h.Lift);
        var motor = h.What == SalvoShot ? c.Sim is IChanging { Data.Salvo.Rocket: { } s } ? new RocketMotor(s.Boost, s.Coast, s.Sustain, s.Burn, s.MaxSeconds) : RocketMotor.Pg7 // Build 5: the Sower's rocket
            : c.Sim is IChanging { Data.Launcher.Rocket: { } r } ? RocketMotor.Of(r) : RocketMotor.Pg7;
        _particles.Rocket(from, way, motor, h.Body, c.TickTime, ref _d); // the rules fly it from the start of the tick it was fired in
        AddFlash(from + way * 0.4f, 3f, 0.07f, at); AddFlash(from - way * 1.8f, 2.5f, 0.1f, at);
    }

    /// <summary>Build 4: a tank round left the gun (the Ox's or the howitzer tank's Cannon happening): a big muzzle flash, its smoke, the dust the blast lifts under the
    /// muzzle, a flash of light.</summary>
    private void Cannon(LiveContext c, in Happening h, double at)
    {
        _shots++; if (h.From.LengthSquared() < 1e-4f) return; var way = Vector3.Normalize(h.From); var size = Math.Clamp(h.Size / 20f, 2f, 6f); var muzzle = c.Place(h.X, h.Z, h.Lift);
        _particles.Small(0, muzzle, way, size, 1.1f + 0.35f * size, 0, Vector3.One, at, ref _d);
        for (var i = 0; i < 4; i++) _particles.Small(2, c.Place(h.X + way.X * (1 + i), h.Z + way.Z * (1 + i), 0.05f), Vector3.Normalize(new Vector3(_d.Range(-1, 1), 0.6f, _d.Range(-1, 1))), 1.2f + 0.2f * size, 1.6f, 0, Earth * _d.Range(0.9f, 1.2f), at + i * 0.01, ref _d);
        AddFlash(muzzle + way * 0.6f, size, 0.08f, at);
    }

    /// <summary>Build 4 (item 5, N 4.1): while the player drives a launcher with his tube up and one of ours stands in the cone behind it (launcher.rocket backHurt, backCone),
    /// red strokes mark the cone on the ground (as wide as backCone: it rides in the small event's far), renewed each tick. The rules hurt that man if he fires (BattleSim.Rockets.cs BackBlast).</summary>
    private void Wedge(LiveContext c, ReadOnlySpan<BodyView> bodies)
    {
        if (c.Sim is not ICommanded cmd) return; var now = cmd.Steering(); if (now.Body < 0 || !now.Tube) return; // v0.1.8 (ui, item 18): the tube is SteerNow.Tube, no longer a stance word
        var i = Find(now.Body, bodies); if (i < 0) return; ref readonly var me = ref bodies[i];
        var r = c.Sim is IChanging { Data.Launcher.Rocket: { } rd } ? rd : null; var reach = r?.BackHurt ?? 3; var coneDeg = r?.BackCone ?? 60; var cone = MathF.Cos(coneDeg * 0.5f * MathF.PI / 180); if (reach <= 0) return;
        float bx = -MathF.Sin(me.AimYaw), bz = -MathF.Cos(me.AimYaw); var near = false;
        for (var n = 0; n < bodies.Length && !near; n++)
        {
            ref readonly var b = ref bodies[n]; if (n == i || b.Side != Side.Humans || b.Act == Act.Dead || b.Within >= 0 || b.Carrier >= 0) continue;
            float dx = (float)(b.X - me.X), dz = (float)(b.Z - me.Z), d = MathF.Sqrt(dx * dx + dz * dz); near = d <= reach && d > 0.05f && (dx * bx + dz * bz) / d >= cone;
        }
        if (near) _particles.Small(5, c.Place(me.X, me.Z, 0.15f), new Vector3(bx, 0, bz), reach, 0.1f, coneDeg, new Vector3(1, 0.1f, 0.05f), c.TickTime, ref _d);
    }

    private void AddFlash(Vector3 place, float size, float life, double at) { _flashes[_nextFlash] = new Flash { At = at, Place = place, Size = size, Life = life }; _nextFlash = (_nextFlash + 1) % MaxFlashes; }

    /// <summary>Build 4 (item 5): what a burst struck, from the body in the Blast's Other (its side, size and look), a building standing at the point (ours or the bugs'), or
    /// the height it burst at. Public for the checks.</summary>
    public static Struck Judge(bool body, Side side, float radius, string look, int building, float lift)
    {
        if (body) return side == Side.Bugs ? look is "iron" or "copper" or "heavy" ? Struck.Metal : Struck.Shell : radius >= 1 ? Struck.Metal : Struck.Man;
        if (building == 1) return Struck.Hard; if (building == 2) return Struck.Shell;
        return lift > 1.5f ? Struck.Air : Struck.Ground;
    }

    /// <summary>A finished building of some height whose box (grown by 0.75 m) holds the point: 1 ours, 2 the bugs', 0 none.</summary>
    private static int BuildingAt(LiveContext c, double x, double z)
    {
        var kinds = c.Sim.Kinds;
        foreach (ref readonly var p in c.Sim.Places)
        {
            if (p.Built < 0.5f || p.Kind >= kinds.Count) continue; var k = kinds[p.Kind]; if (k.Height < 1) continue; float dx = (float)(x - p.X), dz = (float)(z - p.Z);
            if (MathF.Abs(dx) > k.Radius + 12 || MathF.Abs(dz) > k.Radius + 12) continue;
            var hw = k.HalfWide > 0 ? k.HalfWide : k.Radius; var hd = k.HalfDeep > 0 ? k.HalfDeep : k.Radius; float s = MathF.Sin(p.Yaw), co = MathF.Cos(p.Yaw);
            if (MathF.Abs(dx * co - dz * s) <= hw + 0.75f && MathF.Abs(dx * s + dz * co) <= hd + 0.75f) return p.Side == Side.Bugs ? 2 : 1;
        }
        return 0;
    }

    /// <summary>Build 4 (workers-dig, item 12): earth flies off a shovel. The crowd tells each stroke whose clip passed the throw or the drive this tick (CrowdPart.Strokes, near the camera
    /// only); a few puffs of pale clay go off the blade, to the digger's left and up at the throw, a small one at the drive (assets/anim/work.json).</summary>
    private void Digging(LiveContext c)
    {
        if (Crowd.CrowdPart.Current is not { } crowd) return; var w = crowd.Work;
        foreach (ref readonly var k in crowd.Strokes)
        {
            var place = c.Place(k.X, k.Z, MathF.Max(0.05f, k.Lift)); var n = k.Throw ? w.Puffs : w.DrivePuffs;
            for (var i = 0; i < n; i++) _particles.Small(2, place + new Vector3(_d.Range(-0.12f, 0.12f), 0, _d.Range(-0.12f, 0.12f)), Vector3.Normalize(k.Dir + new Vector3(_d.Range(-0.25f, 0.25f), _d.Range(0, 0.3f), _d.Range(-0.25f, 0.25f))),
                w.PuffSize * (k.Throw ? _d.Range(0.8f, 1.2f) : 0.6f), w.PuffLife, 0, Clay * _d.Range(0.85f, 1.15f), c.TickTime + i * 0.02, ref _d);
        }
    }

    private void Blast(LiveContext c, in Happening h, double at, ReadOnlySpan<BodyView> bodies)
    {
        _blasts++; var k = LiveVolumes.SizeOf(h.Size); var place = c.Place(h.X, h.Z, h.Lift); var way = h.From.LengthSquared() > 0.01f ? Vector3.Normalize(h.From) : Vector3.UnitY;
        if (h.What is RocketBurst or SalvoBurst or CraftRocketBurst) _particles.RocketBurst(h.Body, place, at); // the missile ends here
        if (h.What == StoneBurst) { StoneStrike(place, at); return; } // v0.3.3 (v033-bomber): a Mourner's stone: earth and shards, no fire, no flash
        if (h.What == SkyShotWhat) { SkyBurst(place, at); return; } // v0.3.4 (v034-sky): an air burst: no earth, no splinters off the ground
        // Build 4 (item 5): what it struck says what it throws.
        var hit = h.Other >= 0 ? Find(h.Other, bodies) : -1; var struck = Struck.Ground;
        if (hit >= 0) { ref readonly var b = ref bodies[hit]; var info = c.Sim.Kinds[b.Kind]; struck = Judge(true, b.Side, info.Radius, b.Look < info.Looks.Count ? info.Looks[b.Look] : "", 0, h.Lift); }
        else struck = Judge(false, Side.Nobody, 0, "", BuildingAt(c, h.X, h.Z), h.Lift);
        var surface = struck switch { Struck.Hard => FxParticles.OnHard, Struck.Air => FxParticles.InAir, _ => FxParticles.OnGround }; var earth = struck == Struck.Hard ? Grit : Earth;
        Jolts(h, place, at); var puffs = !Clouded(h, at) /* v0.3.10 (v0310-picture) */ || !_volumes.Blast(place, h.Size, h.From, h.Lift, at, ref _d, earth); var lean = new Vector3(way.X, 0, way.Z) * 0.8f + new Vector3(_d.Range(-0.25f, 0.25f), 0, _d.Range(-0.25f, 0.25f));
        _particles.Blast(place, k * 1.12f, lean, earth * _d.Range(0.8f, 1.2f), at, ref _d, puffs, _ground, surface);
        Splinters(struck, place, k, at);
        AddFlash(place + new Vector3(0, 0.6f + k, 0), 2.5f + 4f * k, 0.08f, at);
    }

    /// <summary>v0.3.4 (v034-sky): the Shot's and the Blast's What of a Sky gun's round (the rules' SkyShot).</summary>
    private const ushort SkyShotWhat = 19;
    private static readonly Vector3 SkySmoke = new(0.09f, 0.085f, 0.08f), SkyFlame = new(1.0f, 0.55f, 0.2f);
    /// <summary>v0.3.4 (v034-sky): a 30 mm round leaves a Sky gun: a hard short flash and a puff of pale smoke at the muzzle (the barrels twin, so they alternate). No tracer here: the round
    /// itself is drawn flying to its burst (RoundsPart).</summary>
    private void SkyShot(LiveContext c, in Happening h, double at)
    {
        _shots++; if (h.From.LengthSquared() < 1e-4f) return; var way = Vector3.Normalize(h.From); var muzzle = c.Place(h.X, h.Z, h.Lift) + way * 0.15f;
        _particles.Small(0, muzzle, way, 2.2f, 1.6f, 0, Vector3.One, at, ref _d); AddFlash(muzzle + way * 0.5f, 2.4f, 0.06f, at);
        _particles.Small(2, muzzle + way * 0.6f, Vector3.Normalize(way * 0.6f + Vector3.UnitY * 0.4f + Wind * 0.3f), 0.9f, 1.4f, 0, new Vector3(0.62f, 0.6f, 0.56f) * _d.Range(0.9f, 1.1f), at, ref _d);
    }
    /// <summary>v0.3.4 (v034-sky): a sky round bursts in the air: a short orange flash and a few hot sparks thrown out, then a small black puff that hangs and drifts on the wind.
    /// Nothing reaches the ground: no earth, no splinter marks, no scorch.</summary>
    private void SkyBurst(Vector3 place, double at)
    {
        AddFlash(place, 3.2f, 0.05f, at);
        for (var i = 0; i < 6; i++) { var dir = Vector3.Normalize(new Vector3(_d.Range(-1, 1), _d.Range(-0.6f, 1), _d.Range(-1, 1))); _particles.Small(4, place, dir, 0.6f + 0.3f * _d.Unit(), 0.5f, 0, SkyFlame, at + _d.Range(0, 0.02f), ref _d); }
        var drift = Vector3.Normalize(Wind + Vector3.UnitY * 0.15f); for (var i = 0; i < 4; i++) _particles.Small(2, place + new Vector3(_d.Range(-0.4f, 0.4f), _d.Range(-0.3f, 0.3f), _d.Range(-0.4f, 0.4f)), drift, 1.6f + 0.5f * _d.Unit(), 3.2f, 0, SkySmoke * _d.Range(0.85f, 1.15f), at + i * 0.03, ref _d);
    }

    /// <summary>v0.3.3 (v033-bomber): a Blast's What for a Mourner's stone (the rules' Stone, BattleSim.V033.cs).</summary>
    private const ushort StoneBurst = 18;
    /// <summary>v0.3.3 (v033-bomber): a stone smashes into the ground: spurts of earth and grit thrown up round it, and shards of the stone; nothing burns and nothing flashes
    /// (it is dug spoil, not a charge). The dent is the rules' crater (a Ground happening).</summary>
    private void StoneStrike(Vector3 place, double at)
    {
        for (var i = 0; i < 10; i++) { var dir = Vector3.Normalize(new Vector3(_d.Range(-.6f, .6f), 1, _d.Range(-.6f, .6f))); _particles.Small(2, place + new Vector3(_d.Range(-.5f, .5f), 0, _d.Range(-.5f, .5f)), dir, 1.5f + _d.Unit(), 1.3f, 0, Earth * _d.Range(.8f, 1.2f), at + _d.Range(0, .05f), ref _d); }
        for (var i = 0; i < 7; i++) { var dir = Vector3.Normalize(new Vector3(_d.Range(-1, 1), _d.Range(.1f, .9f), _d.Range(-1, 1))); _particles.Small(4, place + new Vector3(0, .2f, 0), dir, 1.0f + .5f * _d.Unit(), 1.1f, 0, Grit, at + _d.Range(0, .03f), ref _d); }
    }

    /// <summary>Build 4 (item 5): what flies off what was struck, beside the blast's own fire and earth: shell splinters off a bug (or a bug building), sparks off iron
    /// (an armoured bug, a truck, a tank), a wall's sparks and grit. A man struck: the gore part shows it.</summary>
    private void Splinters(Struck struck, Vector3 place, float k, double at)
    {
        var (kind, n, tint) = struck switch { Struck.Shell => (4, 6, Chitin), Struck.Metal => (3, 6, Iron), Struck.Hard => (3, 4, Grit), _ => (0, 0, default(Vector3)) };
        for (var i = 0; i < n; i++)
        {
            var dir = Vector3.Normalize(new Vector3(_d.Range(-1, 1), _d.Range(-1, 0.2f), _d.Range(-1, 1)) + new Vector3(0, -0.2f, 0));
            _particles.Small(kind, place + new Vector3(_d.Range(-0.3f, 0.3f), _d.Range(0, 0.6f), _d.Range(-0.3f, 0.3f)), dir, (0.9f + 0.6f * _d.Unit()) * MathF.Max(1, k * 2), 0.9f, 0, tint, at + _d.Range(0, 0.03f), ref _d);
        }
        if (struck == Struck.Hard) for (var i = 0; i < 3; i++) _particles.Small(2, place + new Vector3(_d.Range(-0.5f, 0.5f), _d.Range(0, 0.8f), _d.Range(-0.5f, 0.5f)), Vector3.Normalize(new Vector3(_d.Range(-1, 1), -0.6f, _d.Range(-1, 1))), 1.4f * MathF.Max(1, k * 2), 1.6f, 0, Grit, at, ref _d);
    }

    /// <summary>Build 4 (tunnels track): once a second while the ground heaves over a bug hole, dust and clods jump from the rising ground (Size = the hole's radius); when it
    /// breaks open (From up) earth bursts out of it and a cloud of dust hangs over it. Only where somebody of ours watches.</summary>
    private void Heave(LiveContext c, in Happening h, double at)
    {
        if (c.Sim is IWar war && !war.WatchedAt((float)h.X, (float)h.Z)) return; var r = MathF.Max(0.5f, h.Size); var opening = h.From.Y > 0.5f;
        if (h.What == ushort.MaxValue) { ClimbsOut(c, h, at); return; } if (h.From.Y == 0 && h.From.X * h.From.X + h.From.Z * h.From.Z > 0.25f) { Travels(c, h, at); return; } // Build 5 (item 36)
        if (opening) { _particles.Blast(c.Place(h.X, h.Z), MathF.Min(1, r / 7), Vector3.UnitY * 0.3f, Earth * _d.Range(0.9f, 1.15f), at, ref _d, true, _ground); _volumes.Smoke(c.Place(h.X, h.Z, 0.5f), r * 2.2f, 12, false, at, -1, ref _d); return; }
        for (var i = 0; i < 6; i++) { var a = _d.Range(0, MathF.Tau); var o = r * MathF.Sqrt(_d.Unit()) * 1.3f; _particles.Small(2, c.Place(h.X + MathF.Sin(a) * o, h.Z + MathF.Cos(a) * o), Vector3.UnitY, 0.8f + 0.25f * r, 1.2f, 0, Earth * _d.Range(0.85f, 1.2f), at + _d.Range(0, 0.9f), ref _d); }
    }

    /// <summary>Build 5 (item 36): once a second over a tunnel on the move (From: the way it goes, Size: how big the heave is): clods jump off the bulge's front, where the ground breaks,
    /// over the second it takes to come there, and a low dust drifts behind. Plain earth: it never glows. The bulge itself is HoleDraw's.</summary>
    private void Travels(LiveContext c, in Happening h, double at)
    {
        var r = MathF.Max(1, h.Size); float fx = h.From.X, fz = h.From.Z; var l = MathF.Sqrt(fx * fx + fz * fz); fx /= l; fz /= l;
        for (var i = 0; i < 9; i++)
        {
            var when = _d.Unit(); var ahead = r * (0.1f + 0.35f * when) + _d.Range(-0.3f, 0.3f) * r * 0.3f; var aside = _d.Range(-0.45f, 0.45f) * r; double x = h.X + fx * ahead + fz * aside, z = h.Z + fz * ahead - fx * aside;
            _particles.Small(2, c.Place(x, z), Vector3.Normalize(new Vector3(_d.Range(-0.3f, 0.3f), 1, _d.Range(-0.3f, 0.3f))), 0.6f + 0.12f * r, 1.1f, 0, Earth * _d.Range(0.8f, 1.2f), at + when, ref _d);
        }
        _volumes.Smoke(c.Place(h.X - fx * r * 0.3f, h.Z - fz * r * 0.3f, 0.3f), r * 0.7f, 5, false, at, -1, ref _d);
    }

    /// <summary>Build 5 (item 36): a bug comes up out of the hole (What = the largest number): a little earth thrown up at the mouth.</summary>
    private void ClimbsOut(LiveContext c, in Happening h, double at)
    {
        var r = MathF.Max(0.4f, h.Size); for (var i = 0; i < 4; i++) { var a = _d.Range(0, MathF.Tau); var o = r * _d.Unit(); _particles.Small(2, c.Place(h.X + MathF.Sin(a) * o, h.Z + MathF.Cos(a) * o), Vector3.Normalize(new Vector3(MathF.Sin(a) * 0.5f, 1, MathF.Cos(a) * 0.5f)), 0.5f + 0.2f * r, 0.8f, 0, Earth * _d.Range(0.85f, 1.2f), at + _d.Range(0, 0.1f), ref _d); }
    }


    private void Shot(LiveContext c, in Happening h, double at, bool struck, ReadOnlySpan<BodyView> bodies)
    {
        _shots++; if (h.From.LengthSquared() < 1e-4f) return;
        var way = Vector3.Normalize(h.From); var size = Math.Clamp(h.Size / 12f, 0.35f, 5f); var muzzle = c.Place(h.X, h.Z, h.Lift) + way * (0.6f + 0.25f * size); var far = 90f; var target = h.Other >= 0 ? Find(h.Other, bodies) : -1;
        if (target >= 0)
        {
            ref readonly var b = ref bodies[target]; var to = c.Place(b.X, b.Z, b.Lift + c.Sim.Kinds[b.Kind].Height * 0.5f) - muzzle; far = to.Length();
            if (far > 1) way = Vector3.Normalize(to / far + new Vector3(_d.Range(-1, 1), _d.Range(-0.6f, 0.6f), _d.Range(-1, 1)) * (struck ? 0.002f : 0.012f));
        }
        var tracer = h.Size >= 10 ? _d.Chance(0.4f) : _d.Chance(0.16f);
        if (!struck)
        {
            // It flies on until the ground is in the way.
            var p = muzzle + way * far; var gone = far; while (gone < 220 && p.Y > _ground(p.X, p.Z)) { gone += 2.5f; p += way * 2.5f; }
            if (gone < 220) { p.Y = _ground(p.X, p.Z); _particles.Small(2, p, way, 0.5f + 0.5f * size, 1.3f, 0, Earth, at + gone / 620.0, ref _d); }
            far = gone;
        }
        _particles.Small(tracer ? 1 : 0, muzzle, way, size, 1.1f + 0.35f * size, far, Vector3.One, at, ref _d);
        AddFlash(muzzle + way * 0.4f, size, 0.07f, at);
    }

    private void Hit(LiveContext c, in Happening h, double at, ReadOnlySpan<BodyView> bodies)
    {
        var i = Find(h.Body, bodies); if (i < 0 || bodies[i].Side == Side.Humans) return;
        _hits++; ref readonly var b = ref bodies[i]; var kind = c.Sim.Kinds[b.Kind]; var look = b.Look < kind.Looks.Count ? kind.Looks[b.Look] : "";
        var metal = look is "iron" or "copper" or "heavy"; var way = h.From.LengthSquared() > 1e-4f ? Vector3.Normalize(h.From) : -Vector3.UnitY;
        _particles.Small(metal ? 3 : 4, c.Place(h.X, h.Z, h.Lift) - way * kind.Radius * 0.7f, way, 0.7f + 0.5f * h.Size, 0.75f, 0, metal ? new Vector3(0.2f, 0.19f, 0.18f) : new Vector3(0.25f, 0.21f, 0.16f), at, ref _d);
    }

    /// <summary>Where body <paramref name="id"/> is in the list (a table made once a tick, only if anything asks).</summary>
    private int Find(int id, ReadOnlySpan<BodyView> bodies)
    {
        if (!_mapped)
        {
            _mapped = true; if (_where.Length < bodies.Length * 2) _where = new int[(int)BitOperations.RoundUpToPowerOf2((uint)bodies.Length * 2)];
            Array.Clear(_where); for (var i = 0; i < bodies.Length; i++) { var s = Place(bodies[i].Id); while (_where[s] != 0) s = (s + 1) & (_where.Length - 1); _where[s] = i + 1; }
        }
        for (var s = Place(id); _where[s] != 0; s = (s + 1) & (_where.Length - 1)) if (bodies[_where[s] - 1].Id == id) return _where[s] - 1;
        return -1;
    }
    private int Place(int id) => (int)((uint)id * 2654435761u >> 8) & (_where.Length - 1);

    private void Follow(LiveContext c)
    {
        if (c.OriginX == _originX && c.OriginZ == _originZ) return;
        var by = new Vector3((float)(_originX - c.OriginX), 0, (float)(_originZ - c.OriginZ)); (_originX, _originZ) = (c.OriginX, c.OriginZ); _volumes.Shift(by); _particles.Shift(by); _bolts.Shift(by); _fog.Shift(by);
        for (var i = 0; i < MaxFlashes; i++) _flashes[i].Place += by;
    }

    public void Frame(LiveContext c) { Follow(c); Sways(c); /* v0.3.10 (v0310-picture) */ _volumes.Now = _particles.Now = c.Time; _bolts.Now = c.Time; _fog.Now = c.Time; _volumes.Wind = _particles.Wind = _fog.Wind = Wind; _volumes.Frames = c.Renderer.Look.Frames ?? LiveVolumes.DefaultFrames; } // v0.1.7 (item 6): the wind turns; v0.3.3 (v033-perf 3a): smoke light grids a frame

    /// <summary>Muzzle light for the few best-seen guns (Build 4: rockets' motors first, two at most, and the flashes of bursts and launches among the guns); explosions and
    /// fires come after and take the rest.</summary>
    public void AddLights(float time, ref FrameConstants constants)
    {
        var now = _c.Time; Span<int> best = stackalloc int[FlashLights]; Span<float> worth = stackalloc float[FlashLights]; worth.Clear();
        // Build 4 (item 5): the sustainer's flame lights what it passes.
        var lit = 0; var rockets = _particles.Rockets; Span<int> flare = stackalloc int[2]; Span<float> flareWorth = stackalloc float[2]; flareWorth.Clear(); Span<Vector3> flareAt = stackalloc Vector3[2];
        for (var r = 0; r < FxRockets.Max; r++)
        {
            if (!rockets.Burning(r, now, out var p)) continue; var w = 1 / MathF.Max(Vector3.DistanceSquared(p, _c.Camera.Focus), 25f);
            for (var s = 0; s < 2; s++) if (w > flareWorth[s]) { if (s == 0) { flareWorth[1] = flareWorth[0]; flare[1] = flare[0]; flareAt[1] = flareAt[0]; } (flareWorth[s], flare[s], flareAt[s]) = (w, r, p); break; }
        }
        if (SectionFall.LightStrength > 0) // v0.3.3 (v033-ages): one warm light under a section falling on its engines
        {
            var slot = (int)constants.Jitter.W; if (slot >= FrameLighting.MaxPointLights) return;
            constants.PointLights[slot * 2] = new Vector4(SectionFall.LightAt, SectionFall.LightReach); constants.PointLights[slot * 2 + 1] = new Vector4(SectionFall.LightColour * SectionFall.LightStrength, 0); constants.Jitter.W = slot + 1; lit++;
        }
        for (var s = 0; s < 2 && flareWorth[s] > 0; s++)
        {
            var slot = (int)constants.Jitter.W; if (slot >= FrameLighting.MaxPointLights) return;
            constants.PointLights[slot * 2] = new Vector4(flareAt[s], 9f); constants.PointLights[slot * 2 + 1] = new Vector4(new Vector3(1f, 0.66f, 0.36f) * 90f, 0); constants.Jitter.W = slot + 1; lit++;
        }
        for (var i = 0; i < MaxFlashes; i++)
        {
            ref var f = ref _flashes[i]; var t = now - f.At; if (f.Size <= 0 || t < 0 || t > f.Life) continue;
            var w = f.Size * (float)(1 - t / f.Life) / MathF.Max(Vector3.DistanceSquared(f.Place, _c.Camera.Focus), 25f);
            for (var s = 0; s < FlashLights; s++) if (w > worth[s]) { for (var m = FlashLights - 1; m > s; m--) (worth[m], best[m]) = (worth[m - 1], best[m - 1]); (worth[s], best[s]) = (w, i); break; }
        }
        for (var s = 0; s < FlashLights - lit && worth[s] > 0; s++)
        {
            var slot = (int)constants.Jitter.W; if (slot >= FrameLighting.MaxPointLights) return;
            ref var f = ref _flashes[best[s]]; var power = 30f * f.Size * (float)(1 - (now - f.At) / f.Life);
            constants.PointLights[slot * 2] = new Vector4(f.Place, 5f + 3.5f * f.Size); constants.PointLights[slot * 2 + 1] = new Vector4(new Vector3(1f, 0.62f, 0.32f) * power, 0); constants.Jitter.W = slot + 1;
        }
    }

    public string? Summary => $"{_blasts} blasts, {_shots} shots ({_rockets} rockets, {_particles.MostRocketBlocks} rocket blocks at most{(_particles.Rockets.Lost > 0 ? $", {_particles.Rockets.Lost} gave way" : "")}), {_hits} hits; {_volumes.Used} volumes now, {_volumes.Most} at most, {_volumes.Dropped} gave way; {_bolts.DrawnLast} bolts drawn{(_bolts.Lost > 0 ? $" ({_bolts.Lost} cut short)" : "")}; {_particles.LastBlocks * 64} particles now, {_particles.MostBlocks * 64} at most"
        + $"{(_particles.Skipped > 0 ? $" ({_particles.Skipped} frames full)" : "")}; march 1/{_pass.Divisor}; {_pass.Bytes >> 20} MB of volumes; fog puffs {_fog.Alive} now, {_fog.Most} at most";

    public void Dispose() { if (ReferenceEquals(_c.Renderer.Post.Bolts, _bolts)) _c.Renderer.Post.Bolts = null; if (ReferenceEquals(_c.Renderer.Fog, _fog)) _c.Renderer.Fog = null; _fog?.Dispose(); _bolts.Dispose(); _particles.Dispose(); _pass.Dispose(); }
}
