using System.Numerics;
using Dirtside.Assets;
using Dirtside.Effects;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Flight;

/// <summary>
/// v0.3.10 (v0310-picture, issue 89): our aircraft as the player sees them, from IWar.CopyCraft alone: flying, taxiing, parked, and lying as wrecks (IWar.CopyWrecks). Each stands between the places the last two
/// ticks gave it, leans and raises its nose as the rules say, and moves its own pieces by what it is doing (AirPart.Pieces.cs): arms, fans, flaps, legs, doors, ropes, its gun, what hangs under it. Its smoke is
/// <see cref="AirTrail"/>. A bug player gets only the aircraft his bugs see, from the same list. Numbers: planet.json look.craft. Nothing is made per tick or frame.
/// The models come with the aircraft's art. Without them nothing is drawn, and the log says so once: never a stand-in.
/// </summary>
public sealed partial class AirPart : ILivePart
{
    public string Name => "aircraft";
    /// <summary>After the crowd (20: the crews are asked of it) and before the places (60: what hangs on an aircraft or lies in it, its lamp's pool).</summary>
    public int Order => 30;
    private const int Most = 64, MostWrecks = 256;

    /// <summary>One aircraft as the picture keeps it. Number 0: a free slot. A, B: the tick before and the last one. Let: how many of its load have left it in this pass.</summary>
    private struct Flown
    {
        public int Number; public bool Here, Drawn, Low; public CraftView V; public double AX, AZ, BX, BZ, WasX, WasZ; public float AY, BY, WasY, YawA, YawB, NoseA, NoseB, RollA, RollB, SpeedWas; public Vector3 UpA, UpB; public Quaternion TurnWas;
        public float Arm, Flap, Brake, Bay, Side, Ramp, Rope, Rolled, Clinker; public int Let, Boxes, Baskets; public bool Spent; /* Let: of the pass it flies now; Baskets: empty ones on each hook; Spent: the last of a pass left this tick */ /* what is being hung under it in its bay (Works 1) or taken off it (-1), and how far that is (HangarNow) */ public CraftLoad Hanging; public float Part; public sbyte BaySide, Works;
        /// <summary>For an online guest, whose hangars and aircraft don't come together (AirPart.Crew.cs, Works): the passes it had at the last tick; the work that is done, of which the hangar may still tell; ticks waited for Passes to follow.</summary>
        public byte Had, Waits; public sbyte OldWorks; public CraftLoad OldLoad; public float OldPart;
        /// <summary>How far its door guns are swung out (the Lifter Mach 1); where its one door gunner is (the Billygoat: 0 the left gun, 1 the right); seconds its left and its right gun still show fire; how far down its hook is (m).</summary>
        public float GunOut, GunSide, FireLeft, FireRight, Hook; /* it goes up now: empty */ public bool HookUp; public float DeckA, DeckB;
    }
    /// <summary>A wreck: since when (a moment of battle; negative infinity: it lay there when the picture began), and the ground under it.</summary>
    private struct Lying { public int Number; public WreckView V; public double Since; public Vector3 Up; public float Y; public bool Here; }

    private readonly LiveContext _c; private readonly AirPass? _pass; private readonly AirTrail? _trail; private readonly AirModel[] _models = []; private readonly Load[] _loads = []; private readonly int _basketEmpty = -1, _tip = -1;
    private readonly CraftView[] _view = new CraftView[Most]; private readonly Flown[] _flown = new Flown[Most]; private readonly WreckView[] _all = new WreckView[MostWrecks]; private readonly Lying[] _wrecks = new Lying[MostWrecks]; private int _wreckN;
    private readonly float[] _angle = new float[Most * AirModel.MostJoints], _angleWas = new float[Most * AirModel.MostJoints], _spin = new float[Most * 4], _rate = new float[Most * 4];
    private readonly Vector3[] _at = new Vector3[AirModel.MostJoints], _was = new Vector3[AirModel.MostJoints]; private readonly Quaternion[] _turn = new Quaternion[AirModel.MostJoints], _turnWas = new Quaternion[AirModel.MostJoints];
    private readonly RoundView[] _rounds = []; private int _lastRound; private long _lastTick = -1; private bool _begun;

    public AirPart(LiveContext c)
    {
        _c = c; if (c.Sim is not IWar { AtWar: true }) return; /* a battle without a base has no aircraft */ var folder = Path.Combine(AssetFolder.Find(), "models"); if (!AirModel.Names.All(n => File.Exists(Path.Combine(folder, n + ".vehicle.json")))) { GameLog.Say(Area.Graphics, "The aircraft's models are missing: no aircraft is drawn"); return; }
        _pass = new AirPass(c.Gpu, c.Renderer.Lighting, c.Meshes, folder);
        try
        {
            // v0.3.11 (load): the sidecars are read once only for the names of what they draw, so all of it can be read and unpacked side by side.
            var names = new List<string>(); foreach (var n in AirModel.Names) AirModel.Read(folder, n, m => { if (!names.Contains(m)) names.Add(m); return 0; }); _pass.Ahead(names);
            _models = new AirModel[AirModel.Names.Length]; for (var i = 0; i < _models.Length; i++) { _models[i] = AirModel.Read(folder, AirModel.Names[i], _pass.Load); c.Working?.Invoke(); }
            _loads = LoadsOf(folder, _pass); _basketEmpty = _pass.Load("round_air_basket_empty"); _tip = _pass.Load("round_air_rocket_tip"); _ship = ShipOf(folder, _pass); /* v0.3.10 (v0310-art-ship) */ _pass.Ready(); _trail = new AirTrail(c.Gpu, c.Renderer.Lighting);
        }
        catch { _pass.Dispose(); _trail?.Dispose(); throw; }
        _rounds = new RoundView[Math.Clamp(((c.Sim as IChanging)?.Data.Look.Rounds ?? BattleData.GameLook.Rounds ?? new BattleData.RoundsLook()).Most, 16, 8192)]; _smoke = [.. _models.Select(m => m.Smoke)];
        c.Renderer.Opaque.Add(_pass); c.Renderer.Casters.Add(_pass); c.Renderer.Moving.Add(_pass); ParticleChain.Add(c.Renderer, _trail.Ribbons); Current = this;
    }

    private static BattleData.CraftLook Look(LiveContext c) => ((c.Sim as IChanging)?.Data.Look ?? BattleData.GameLook).Craft;

    private static Vector3[] _smoke = [];
    /// <summary>Where a wreck of one of our aircraft smokes, in its own frame (EffectsPart, beside the crowd's vehicles). False: it isn't one.</summary>
    public static bool WreckSmokePoint(WreckKind kind, out Vector3 at) { var k = kind - WreckKind.Sparrow; var there = (uint)k < (uint)_smoke.Length; at = there ? _smoke[k] : default; return there; }

    public void OnTick(LiveContext c)
    {
        if (_pass is null || c.Sim is not IWar war) return;
        if (c.Sim.Tick < _lastTick) { Array.Clear(_flown); Array.Clear(_wrecks); _wreckN = 0; _trail!.Clear(); _lastRound = 0; _begun = false; } // the battle went back (a save loaded into the same picture): start again
        _lastTick = c.Sim.Tick; var n = war.CopyCraft(_view); for (var k = 0; k < Most; k++) _flown[k].Here = false;
        for (var i = 0; i < n; i++)
        {
            ref readonly var v = ref _view[i]; var k = -1; for (var s = 0; s < Most; s++) { if (_flown[s].Number == v.Number) { k = s; break; } if (k < 0 && _flown[s].Number == 0) k = s; } if (k < 0) continue;
            if (_flown[k].Number != v.Number) New(k, v); ref var f = ref _flown[k];
            f.Here = true; f.SpeedWas = f.V.Speed; f.Spent = Hung(v) < Hung(f.V) && f.V.Load > CraftLoad.Cannon; if (f.Spent && f.V.Load == CraftLoad.SmallBombs) f.Baskets++; if (f.Spent || f.V.Load != v.Load || v.Doing is CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Landed) f.Let = 0; if (v.Doing is CraftDoing.Parked or CraftDoing.Readying) f.Baskets = 0; if (v.Boxes < f.Boxes) f.Clinker = 1; f.Boxes = v.Boxes; if (v.Hook != f.V.Hook) f.HookUp = v.Hook < f.V.Hook; f.V = v;
            f.AX = f.BX; f.AY = f.BY; f.AZ = f.BZ; f.YawA = f.YawB; f.NoseA = f.NoseB; f.RollA = f.RollB; f.UpA = f.UpB; f.DeckA = f.DeckB; f.BX = v.ToX; f.BY = v.ToY - TallOf(c, v.Kind) / 2; f.BZ = v.ToZ; f.YawB = v.Yaw; f.NoseB = v.Nose; f.RollB = v.Roll;
            f.Low = Wheeled(v.Doing) && f.BY - c.Sim.Ground(f.BX, f.BZ) < 0.3f; f.UpB = f.Low ? UpAt(c, f.BX, f.BZ) : Vector3.UnitY;
            var high = f.BY - c.Sim.Ground(f.BX, f.BZ); f.DeckB = high < 3 ? Dirtside.Ground.StripGround.Over(f.BX, f.BZ) * Math.Clamp(1 - high / 3, 0, 1) : 0; f.BY += f.DeckB; // its wheels stand on the planks, not on the earth under them: eased in over its last 3 m down
        }
        for (var k = 0; k < Most; k++) if (_flown[k].Number != 0 && !_flown[k].Here) _flown[k] = default; // it is a wreck now, or out of sight: its smoke hangs on by itself (AirTrail)
        Bays(war); LetGo(c); _trail!.Tick(c, Look(c), Most, this); Wrecks(c, war); Seen(c); _begun = true;
    }

    /// <summary>A slot taken by an aircraft not seen before: everything of the last one goes, its pieces' arrays too. It starts where it was at the tick's beginning, its pieces as they should stand.</summary>
    private void New(int k, in CraftView v)
    {
        _flown[k] = new Flown { Number = v.Number, V = v, BX = v.X, BY = v.Y - TallOf(_c, v.Kind) / 2, BZ = v.Z, YawB = v.Yaw, NoseB = v.Nose, RollB = v.Roll, UpB = Vector3.UnitY, Boxes = v.Boxes, Had = v.Passes };
        Array.Clear(_angle, k * AirModel.MostJoints, AirModel.MostJoints); Array.Clear(_angleWas, k * AirModel.MostJoints, AirModel.MostJoints); Array.Clear(_spin, k * 4, 4); Array.Clear(_rate, k * 4, 4);
        _flown[k].SpeedWas = v.Speed; Pieces(ref _flown[k], k, 1000); // at once, not over seconds
    }

    private static float TallOf(LiveContext c, CraftKind kind) => Row(c, kind) is { } a ? a.Tall : 3.8f;
    private static BattleData.AircraftData? Row(LiveContext c, CraftKind kind) => (c.Sim as IChanging)?.Data.Aircraft is { } all && (int)kind < all.Length ? all[(int)kind] : null;
    private static bool Wheeled(CraftDoing d) => d is CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Taxiing or CraftDoing.Rolling or CraftDoing.Landing or CraftDoing.Landed;

    /// <summary>The winch draws it backwards into its bay, its engine out (BattleSim.War.HangarBays.cs, WinchStep): it moves against its nose, though its Speed is above 0 then too.</summary>
    public static bool Backs(in CraftView v) => v.Doing == CraftDoing.Taxiing && (v.ToX - v.X) * MathF.Sin(v.Yaw) + (v.ToZ - v.Z) * MathF.Cos(v.Yaw) < -0.001f;
    /// <summary>Whether its engine runs. The one place that says so, for its fans, its dust, the grass under it, its fire and its sound (Play/PlayAirSound.cs). In its bay it is out, also while the labourers coal, load or mend it
    /// (Readying) and while the winch draws it in.</summary>
    public static bool EngineRuns(in CraftView v) => v.Doing is not (CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Burning) && !Backs(v);

    /// <summary>Which way the ground faces under an aircraft's wheels.</summary>
    private static Vector3 UpAt(LiveContext c, double x, double z) { const float r = 3; return Vector3.Normalize(new Vector3((c.Sim.Ground(x - r, z) - c.Sim.Ground(x + r, z)) / (2 * r), 1, (c.Sim.Ground(x, z - r) - c.Sim.Ground(x, z + r)) / (2 * r))); }

    /// <summary>The turn of a thing that stands on ground facing <paramref name="up"/> and faces <paramref name="yaw"/> (the rules' yaw; models face +X).</summary>
    private static Quaternion Stand(Vector3 up, float yaw)
    {
        var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw - MathF.PI / 2); var axis = new Vector3(up.Z, 0, -up.X); var s = axis.Length(); return s < 1e-4f ? facing : Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis / s, MathF.Asin(Math.Clamp(s, 0, 1))) * facing);
    }

    public void Frame(LiveContext c)
    {
        if (_pass is null) return; var look = Look(c); _pass.NearPixels = look.Near; _pass.MiddlePixels = look.Middle; _pass.FadeNear = look.FadeNear; _pass.Begin(); Riders(); _fire = default; CraftWind.Clear(); var dt = (float)Math.Clamp(c.Time - c.PreviousTime, 0, 0.25); var t = Math.Clamp(c.Between, 0, 1); const int joints = AirModel.MostJoints;
        for (var k = 0; k < Most; k++)
        {
            ref var f = ref _flown[k]; if (f.Number == 0) continue; var m = ModelOf(f.V.Kind); Array.Copy(_angle, k * joints, _angleWas, k * joints, joints); Pieces(ref f, k, dt);
            double x = f.AX + (f.BX - f.AX) * t, z = f.AZ + (f.BZ - f.AZ) * t; var y = f.AY + (f.BY - f.AY) * t; var stand = Stand(Vector3.Normalize(Vector3.Lerp(f.UpA, f.UpB, t)), f.YawA + MathF.IEEERemainder(f.YawB - f.YawA, MathF.Tau) * t);
            // It rolls about its own length first, then raises its nose, then turns: about its middle, so that it doesn't swing round its wheels.
            var turn = Quaternion.Normalize(stand * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, f.NoseA + (f.NoseB - f.NoseA) * t) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, f.RollA + (f.RollB - f.RollA) * t));
            var lift = Vector3.Transform(m.Middle, stand) - Vector3.Transform(m.Middle, turn); x += lift.X; y += lift.Y; z += lift.Z; if (!f.Drawn || dt <= 0) { f.WasX = x; f.WasY = y; f.WasZ = z; f.TurnWas = turn; Array.Copy(_angle, k * joints, _angleWas, k * joints, joints); }
            var at = new Vector3((float)(x - c.OriginX), y, (float)(z - c.OriginZ)); var was = new Vector3((float)(f.WasX - c.OriginX), f.WasY, (float)(f.WasZ - c.OriginZ)); var turnWas = f.TurnWas; (f.WasX, f.WasY, f.WasZ, f.TurnWas, f.Drawn) = (x, y, z, turn, true);
            Carries(f, t, x - lift.X, y - lift.Y, z - lift.Z, at, turn); Draw(f, k, m, at, turn, was, turnWas); Washes(c, f, at); Burns(c, f, at + Vector3.Transform(m.Exhaust, turn)); _trail!.Head(f.Number, at + Vector3.Transform(Hurt(f.V) ? m.Smoke : m.Exhaust, turn));
        }
        DrawWrecks(c); Ships(c); /* v0.3.10 (v0310-art-ship) */ _trail!.Frame(c, look);
    }

    private AirModel ModelOf(CraftKind kind) => _models[Math.Clamp((int)kind, 0, _models.Length - 1)];
    private bool Hurt(in CraftView v) => v.Health < ((_c.Sim as IChanging)?.Data.VehicleLooks is { } l ? l.DamagedBelow : 0.5f);

    /// <summary>For the trail: slot <paramref name="k"/> flies (or runs to fly), and its chimney's place at the tick's end (map metres).</summary>
    internal bool Smoking(int k, out int number, out double x, out float y, out double z, out bool burnt)
    {
        ref readonly var f = ref _flown[k]; number = f.Number; x = z = 0; y = 0; burnt = false; if (number == 0 || f.Low && f.V.Doing != CraftDoing.Rolling) return false; var m = ModelOf(f.V.Kind); burnt = Hurt(f.V); var stand = Stand(f.UpB, f.YawB);
        var turn = stand * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, f.NoseB) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, f.RollB); var off = Vector3.Transform((burnt ? m.Smoke : m.Exhaust) - m.Middle, turn) + Vector3.Transform(m.Middle, stand); x = f.BX + off.X; y = f.BY + off.Y; z = f.BZ + off.Z; return true;
    }

    public string? Summary => _pass is { Lost: > 0 } p ? $"aircraft: {p.Lost} pieces found no room" : null;

    public void Dispose()
    {
        CraftWind.Clear(); if (Current == this) Current = null; if (_pass is null) return; _c.Renderer.Opaque.Remove(_pass); _c.Renderer.Casters.Remove(_pass); _c.Renderer.Moving.Remove(_pass); _pass.Dispose(); _trail?.Dispose(); _smoke = []; // the particle chain goes with the renderer
    }
}
