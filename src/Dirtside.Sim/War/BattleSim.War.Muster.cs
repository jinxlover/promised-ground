using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v034-garrison (B10, B23, B27; plan E:/Dirtside-data/v034-prep/plan-v034-garrison.md sections 2 to 5). Made by the v0.3.4 contract with the answers that changed nothing; filled here.
// - B10 the Muster hall: a second place that makes soldiers and Engineers. Each building has the ship's line already (Structure.Queue, For, Paid, Part, Repeats, Rally*); a building of a kind
//   some make names in its "also" (war.json makes squad, engineers, clearing, officer: "muster_hall", "section_quarters") steps its line here, every tick, as the ship steps its own.
//   Its men come out in front of its doors (muster.out past its front), its first meeting point stands muster.rally in front of them, and every squad made there wears the yard bare
//   (muster.yard, muster.wear: ground that never grows back). Labourers, vehicles, the Construction Vehicle and research stay at the ship. Its windows are lit while it makes.
// - B23 the ship's sections get jobs: the Quarters keeps its beds and has the hall's line; the Foundry stack is an advanced furnace of rate 2 (war.json; Supply.cs smelts by purpose);
//   the Mast is a listening post (war.json) that also hears flyers within its row's "sky" metres, day or night: our anti-air may fire at them (MastSpots, asked by v034-sky and v034-thatch).
// - B27 Plating: research "plating" raises every building of ours that is not a line by buildings.health (Plated, read by FullHp); when it changes each keeps its share of health.
//   The Plated bunker is an Improve over a bunker; the squad inside stays in through the change (MoveGarrison, from Improved).
// - The ship's computer player: makes at the line with the fewest waiting (HumanLine), plates one bunker a thought while steel is spare (HumanGarrison). Halls and towers come from its
//   humanAi lists (works, defences).
// One thread (the step, the orders). Nothing allocated per tick: the caches below are made once.
public sealed partial class BattleSim
{
    [Save.Made("found again from the makes")] private HashSet<string>? _lineNames;
    [Save.Made("Plating's share, worked out again from what is known")] private float _plated;
    [Save.Made("the count of known research that share was worked out for")] private int _platedKnown = -1;
    [Save.Made("found again from the buildings once a second")] private readonly float[] _mastX = new float[MostMasts], _mastZ = new float[MostMasts], _mastR = new float[MostMasts];
    [Save.Made("found again from the buildings once a second")] private int _mastN;
    [Save.Made("found again from war.json")] private int _platedKind = -2, _bunkerKind = -2;
    private const int MostMasts = 8;
    /// <summary>The ship's computer player's key for plating a bunker (garrison's own range). v0.3.4 review: past KeySwitch + the last building place (11000 + 2368), clear of KeySkyGun.</summary>
    private const int KeyPlate = 13500;

    // ---- B10 the lines

    /// <summary>A building of this kind has a line of its own: the ship, a Muster hall, and any kind a make names in its "also" (the Quarters).</summary>
    private bool HasLine(BattleData.BuildingData d) => d.Does is Purpose.Headquarters or Purpose.Muster || LineNames().Contains(d.Name);
    /// <summary>The make may be made at a building of this kind: its "at", or one of its "also".</summary>
    private static bool MakesAt(BattleData.MakeData m, BattleData.BuildingData d) => m.At == d.Name || m.Also is { } also && Array.IndexOf(also, d.Name) >= 0;

    private HashSet<string> LineNames()
    {
        if (_lineNames is { } had) return had; var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var m in _d.Makes) if (m.Also is { } also) foreach (var a in also) if (!string.IsNullOrEmpty(a)) set.Add(a);
        return _lineNames = set;
    }

    /// <summary>StepMaking, every tick, before the ship's lines: Plating's share, the Masts, and every other standing building of ours with a line steps its people's line.</summary>
    partial void StepLines()
    {
        var w = _w!; PlatingStep(w); if (_tick % ISimView.TicksPerSecond == 7) FindMasts(w);
        for (var k = 0; k < w.Buildings.Count; k++)
        {
            var s = w.Buildings[k]; if (s == w.Ship || s.Side != Side.Humans || !s.Stands) continue; var d = KindOf(s); if (!HasLine(d)) continue;
            if (s.RallyOn < 0 && s.RallyX == s.X && s.RallyZ == s.Z) Front(s, d, _d.Muster.Rally, out s.RallyX, out s.RallyZ); // a new line's meeting point: out in front, never inside its walls
            if (s.Queue.Count > 0) StepLine(s, false);
            if (d.Does == Purpose.Muster) s.Busy = s.Paid && s.Queue.Count > 0 ? 1 : 0; // its windows lit while it makes (the Quarters' are its beds', Supply.cs)
        }
    }

    /// <summary>A point beyond the building's front (+Z of its own frame), this many metres past its wall.</summary>
    private static void Front(Structure s, BattleData.BuildingData d, float past, out float x, out float z) { var r = d.HalfDeep + MathF.Max(0, past); x = s.X + MathF.Sin(s.Yaw) * r; z = s.Z + MathF.Cos(s.Yaw) * r; }

    /// <summary>StepLine: the made come out in front of the doors of a building that is not the ship.</summary>
    partial void MadeAt(Structure s, ref float x, ref float z) => Front(s, KindOf(s), _d.Muster.Out, out x, out z);

    /// <summary>StepLine: a squad was raised at s: the yard in front of its doors is worn a little more (never at the ship).</summary>
    partial void SquadMade(Structure s, Squad q)
    {
        if (s == _w!.Ship || _field.Land is not { } e || _d.Muster.Yard <= 0 || _d.Muster.Wear <= 0) return; Front(s, KindOf(s), _d.Muster.Out, out var x, out var z);
        e.Now = _tick; GroundWear(e, x, z, _d.Muster.Yard, Math.Clamp(_d.Muster.Wear, 0, 4), false, Side.Humans);
    }

    // ---- B23 the Mast

    /// <summary>Once a second: where our standing Masts (rows with "sky") stand and how far each hears what flies.</summary>
    private void FindMasts(WarState w)
    {
        var n = 0; foreach (var s in w.Buildings) { if (n >= MostMasts) break; if (s.Side != Side.Humans || !s.Stands) continue; var sky = KindOf(s).Sky; if (sky <= 0) continue; _mastX[n] = s.X; _mastZ[n] = s.Z; _mastR[n] = sky; n++; }
        _mastN = n;
    }

    /// <summary>A flyer at X, Z within a standing Mast's hearing counts as seen by our anti-air.</summary>
    partial void MastSpots(float x, float z, ref bool spotted)
    {
        if (spotted || _w is null) return; var n = Math.Min(_mastN, MostMasts);
        for (var k = 0; k < n; k++) { float dx = x - _mastX[k], dz = z - _mastZ[k], r = _mastR[k]; if (dx * dx + dz * dz <= r * r) { spotted = true; return; } }
    }

    // ---- B27 Plating

    /// <summary>Plating's share of health for every building of ours that is not a line (1, plus every known research raising buildings.health).</summary>
    private float Plated() { var w = _w; if (w is null) return 1; return _platedKnown == w.Known.Count && _plated > 0 ? _plated : Raised(RaisesHealth); }

    /// <summary>Every tick, one thread: when what is known changes, Plating's share is worked out again; if it moved, every building of ours keeps its share of health.</summary>
    private void PlatingStep(WarState w)
    {
        var known = w.Known.Count; if (known == _platedKnown && _plated > 0) return; var now = Raised(RaisesHealth); var was = _plated > 0 ? _plated : now; _plated = now; _platedKnown = known;
        if (MathF.Abs(now - was) < 1e-5f || was <= 0) return;
        foreach (var s in w.Buildings) if (s.Side == Side.Humans && !s.Ruin && !Lined(KindOf(s))) s.Hp *= now / was;
    }

    /// <summary>Improved, before the old building comes down: the squad inside a bunker built over (a Plated bunker) stays in, every man at the same place in the new one, so nobody is put out.
    /// The two kinds have the same places (war.json gives the plated bunker the bunker's ports).</summary>
    private void MoveGarrison(Structure old, Structure s)
    {
        var w = _w!; if (w.FallFlag == old.Number && Flaggable(KindOf(s))) w.FallFlag = s.Number; // review 3: the fall-back flag stays on it, men inside or not
        if (old.Men is not { } from || s.Men is not { } to) return; var n = Math.Min(from.Length, to.Length);
        for (var k = 0; k < n; k++) { to[k] = from[k]; from[k] = -1; var v = to[k]; if ((uint)v >= (uint)_b.Length) continue; ref var b = ref _b[v]; if (b.Within == old.Number) b.Within = s.Number; }
        for (var k = n; k < from.Length; k++) { var v = from[k]; from[k] = -1; if ((uint)v >= (uint)_b.Length) continue; ref var b = ref _b[v]; if (b.Within == old.Number) { OutAtDoor(ref b, old, k); Do(ref b, Act.Idle); } else if (b.Port == k) b.Port = -1; }
        s.Held = old.Held; old.Held = 0; if ((uint)s.Slot < (uint)_doorNext.Length && (uint)old.Slot < (uint)_doorNext.Length) _doorNext[s.Slot] = _doorNext[old.Slot];
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Enter != old.Number) continue; q.Enter = s.Number; if (q.GoX == old.X && q.GoZ == old.Z) { q.GoX = s.X; q.GoZ = s.Z; } if (q.I < _enterSlot.Length) _enterSlot[q.I] = s.Slot;
        }
        foreach (var t in w.Buildings) if (t.RallyOn == old.Number) t.RallyOn = s.Number; // a line's meeting point on it moves to the new one
        if (_steerBunker >= 0 && (uint)_steerBunker < (uint)w.Buildings.Count && w.Buildings[_steerBunker] == old) _steerBunker = BunkerSlot(s.Number); // review 6: a gun held by hand stays in the player's hands
        w.CoverVersion++;
    }

    // ---- The ship's computer player

    /// <summary>Where the computer player makes this: of the ship and our standing line buildings that may make it, the one with the fewest people waiting.</summary>
    private Structure? HumanLine(int make)
    {
        var w = _w!; if ((uint)make >= (uint)_d.Makes.Length) return null; var m = _d.Makes[make]; Structure? best = null; var least = int.MaxValue;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands) continue; var d = KindOf(s); if (!HasLine(d) || !MakesAt(m, d)) continue; if (m.Made == Made.Research && d.Does != Purpose.Headquarters) continue;
            var waits = 0; foreach (var x in s.Queue) if (_d.Makes[x].Made != Made.Research) waits++; if (waits < least || waits == least && s == w.Ship) { least = waits; best = s; }
        }
        return best;
    }

    /// <summary>The computer player's people waiting at every line of ours (the ship, the Muster halls, the Quarters): what counts against humanAi.makingAtOnce.</summary>
    private int PeopleWaiting()
    {
        var n = 0; foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || s.Ruin || s.Queue.Count == 0 || !HasLine(KindOf(s))) continue; foreach (var x in s.Queue) if (_d.Makes[x].Made is not (Made.Research or Made.Craft /* v0310-minds: an aircraft in a hangar keeps nobody waiting */)) n++; }
        return n;
    }

    /// <summary>Some of this make waits at a line of ours already (the computer player makes one of a kind at a time, wherever it is made).</summary>
    private bool WaitsAnywhere(int make) { foreach (var s in _w!.Buildings) if (s.Side == Side.Humans && !s.Ruin && s.Queue.Count > 0 && HasLine(KindOf(s)) && s.Queue.Contains(make)) return true; return false; }

    /// <summary>WhyNot: squads paid for and being made at our lines now, each holding a free squad place until it comes out (so two lines never both pay for the last place).</summary>
    private int SquadsPaid()
    {
        var n = 0; foreach (var s in _w!.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || !s.Paid || s.Queue.Count == 0) continue; var h = Head(s, false);
            if (h >= 0 && _d.Makes[s.Queue[h]].Made is Made.Squad or Made.Engineers or Made.MedicTeam or Made.ClearingSquad) n++;
        }
        return n;
    }

    /// <summary>One plated bunker a thought: once Plating is known and steel is spare (war.json muster.plateKeep over its price), the bunker of ours nearest the ship not yet built over.</summary>
    partial void HumanGarrison(HumanNameTable n)
    {
        var w = _w!; if (_platedKind == -2) { _platedKind = BuildingKind("plated_bunker"); _bunkerKind = BuildingKind("bunker"); } if (_platedKind < 0 || _bunkerKind < 0) return;
        var d = _d.Buildings[_platedKind]; if (!d.CanBuild || !Unlocked(d.Needs) || !HumanAfford(d.Cost) /* v0.3.5 (v035-shipai, C02) */ || Stored(Side.Humans, Good.Steel) < d.Steel + _d.Muster.PlateKeep) return;
        Structure? best = null; var bd = float.MaxValue;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans) continue; if (s.Kind == _platedKind && !s.Ruin && s.Built < 1) return; // one at a time
            if (s.Kind != _bunkerKind || !s.Stands || s.Doomed) continue; var taken = false; foreach (var t in w.Buildings) if (t.Improves == s.Number && !t.Ruin) { taken = true; break; } if (taken) continue;
            var e = (s.X - w.Ship.X) * (s.X - w.Ship.X) + (s.Z - w.Ship.Z) * (s.Z - w.Ship.Z); if (e < bd) { bd = e; best = s; }
        }
        if (best is null) return; HumanDecide(KeyPlate, new Told(OrderKind.Build, -1, best.X, best.Z, best.X + MathF.Sin(best.Yaw) * 10, best.Z + MathF.Cos(best.Yaw) * 10, _platedKind, Force: true));
    }
}
