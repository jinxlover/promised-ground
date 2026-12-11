using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.1.2 (armour W4; B13 gaps 4, 8-10, 12, 13, 34; board q42; the owner: "part damage as detailed as War Thunder", "a crewless vehicle is a wreck"). Every vehicle of ours (the transport,
// the Sower, the Construction Vehicle, the howitzer tank and the Ox) has parts laid out in its own frame (data/battle/armour.json): engine, transmission, each track or wheel set, the
// turret ring, breech, barrel, sight, the shell rack, and a seat for each of its crew. A hit first meets the hull's plate on the side it comes from (bodies.json front, bySide, rear, top,
// at a slant thicker); what goes through is traced on through the hull, and each part on its way takes its share, less for each part it passed. A part is whole, damaged (below
// armour.damagedAt of its health) or destroyed, and that is what the vehicle can do: a damaged engine, gearbox or track slows it, a destroyed one stops it; a turret ring jams; a broken
// breech or barrel silences the gun; sights shorten its reach; a hit shell rack may burn and blow up. What reaches a seat wounds or kills the man in it; an empty seat is taken by
// another of the crew after armour.moveOver seconds (no driver: it stands still; no gunner: the gun is silent; no loader: slower reloads). Its crew mend the worst part first when
// no bug is near and it stands; a repair depot mends parts faster. Crews throw smoke by themselves (backing up after a hit, or on fire). All of it is in the save.
// One thread: hits come from Carry (Fight.cs), the drive's one-thread pass and the war's step; the body threads only read (ArmourPace and the others).
public sealed partial class BattleSim
{
    /// <summary>The most parts one vehicle may have, and the seats (driver, gunner, loader, commander).</summary>
    internal const int PartsMost = 16, SeatsMost = 4;
    private const int SeatDriver = 0, SeatGunner = 1, SeatLoader = 2, SeatCommander = 3;
    /// <summary>What a part does: the rows of armour.json "does", then the four seats.</summary>
    private const byte DoesEngine = 0, DoesTransmission = 1, DoesTracks = 2, DoesWheels = 3, DoesTurret = 4, DoesBreech = 5, DoesBarrel = 6, DoesOptics = 7, DoesRack = 8, DoesArm = 9,
        DoesDriver = 10, DoesGunner = 11, DoesLoader = 12, DoesCommander = 13, DoesNone = 255;
    private static readonly string[] DoesNames = ["engine", "transmission", "tracks", "wheels", "turret", "breech", "barrel", "optics", "rack", "arm", "driver", "gunner", "loader", "commander"];
    /// <summary>How a hit came: a bug's blow, spit, a blast's fragments, a ram, a bolt, flame.</summary>
    private const byte HitBlow = 0, HitSpit = 1, HitFrag = 2, HitRam = 3, HitBolt = 4, HitFlame = 5;
    /// <summary>The transport's driver is no body of its own: this stands in his seat while he lives.</summary>
    private const int DriverAboard = -2;
    private const string WordFire = "On fire", WordTracks = "Tracks broken", WordWheels = "Wheels broken", WordEngine = "Engine out", WordGearbox = "Gearbox out", WordNoDriver = "No driver",
        WordGunOut = "Gun out", WordTurret = "Turret jammed", WordArm = "Arm broken", WordDamaged = "Damaged";

    /// <summary>One vehicle's parts that aren't parts' health (saved, by truck slot).</summary>
    internal struct ArmourState
    {
        /// <summary>The body this is for (a new vehicle in the slot starts afresh), and its layout (armour.json kinds), -1: none.</summary>
        public int Id; public int Layout;
        /// <summary>Smoke uses left; seconds until it may throw again.</summary>
        public int Smoke; public float SmokeCool;
        /// <summary>Seconds a fire still burns (0: none) and the part on fire.</summary>
        public float Burn; public int BurnAt;
        /// <summary>The tick of the last hit (0 never) and the bearing it came from.</summary>
        public int HitAt; public float HitFrom;
        /// <summary>The tick its shell rack blows (0: not coming).</summary>
        public int CookAt;
        /// <summary>Seconds an empty seat has waited for another crewman; Seated: its crew took their seats once.</summary>
        public float MoveOver; public bool Seated;
        /// <summary>The transport's driver (no body): his health, 0 when he is dead.</summary>
        public float DriverHp;
        /// <summary>The part being mended (-1 none) and seconds of work on it.</summary>
        public int Mend; public float Mending;
    }

    /// <summary>A layout made from armour.json for quick reading (not saved: made from the data).</summary>
    private sealed class PartsLayout
    {
        public string Name = ""; public int N; public float HalfLong, HalfWide, High; public int Smoke; public float RackKg; public bool HasLoader, HasCommander, HasGunner;
        public readonly string[] Names = new string[PartsMost]; public readonly byte[] Does = new byte[PartsMost]; public readonly float[] Health = new float[PartsMost], Fix = new float[PartsMost], Slow = new float[PartsMost];
        /// <summary>Each part's box: forward, right, up, least and most.</summary>
        public readonly float[] F0 = new float[PartsMost], F1 = new float[PartsMost], R0 = new float[PartsMost], R1 = new float[PartsMost], Y0 = new float[PartsMost], Y1 = new float[PartsMost];
        /// <summary>The part that is each seat, -1: none.</summary>
        public readonly int[] SeatPart = [-1, -1, -1, -1];
    }

    private readonly ArmourState[] _armour = new ArmourState[TruckSlots];
    /// <summary>Each vehicle's parts' health, PartsMost to a truck slot.</summary>
    private readonly float[] _parts = new float[TruckSlots * PartsMost];
    /// <summary>Who sits in each seat (a body place), SeatsMost to a truck slot; -1 empty; DriverAboard: the transport's own driver.</summary>
    private readonly int[] _seats = new int[TruckSlots * SeatsMost];
    [Save.Made("from the data")] private PartsLayout[] _layouts = []; [Save.Made("from the data")] private int[] _layoutOfKind = []; [Save.Made("from the data")] private int _sowerLayout = -1;
    [Save.Made("from the data")] private BattleData.ArmourData? _layoutsFrom;

    private BattleData.ArmourData AD => _d.Armour;

    /// <summary>The layouts, made from the data the first time and whenever the data changed.</summary>
    private void Layouts()
    {
        if (ReferenceEquals(_layoutsFrom, _d.Armour) && _layoutOfKind.Length == _d.Kinds.Length) return; _layoutsFrom = _d.Armour; var a = _d.Armour; var kinds = a.Kinds ?? [];
        var list = new List<PartsLayout>(); _sowerLayout = -1; var of = new int[_d.Kinds.Length]; Array.Fill(of, -1);
        foreach (var k in kinds)
        {
            var l = new PartsLayout { Name = k.Name, Smoke = Math.Max(0, k.Smoke), RackKg = MathF.Max(0, k.RackKg) }; var box = k.Box ?? [7, 2.5f, 3]; l.HalfLong = box.Length > 0 ? box[0] * 0.5f : 3.5f; l.HalfWide = box.Length > 1 ? box[1] * 0.5f : 1.25f; l.High = box.Length > 2 ? box[2] : 3;
            foreach (var m in k.Modules ?? [])
            {
                if (l.N >= PartsMost) break; var does = (byte)Array.IndexOf(DoesNames, m.Does); if (does == DoesNone) continue; var p = l.N++;
                l.Names[p] = m.Name; l.Does[p] = does; var row = does < DoesDriver ? Array.Find(a.Does ?? [], d => d.Name == m.Does) : null;
                l.Health[p] = MathF.Max(1, row?.Health ?? 100); l.Fix[p] = MathF.Max(0.5f, row?.Fix ?? 30); l.Slow[p] = Math.Clamp(row?.Slow ?? 1, 0, 1);
                var at = m.At ?? [0, 0, 1]; var size = m.Size ?? [0.5f, 0.5f, 0.5f]; float f = at.Length > 0 ? at[0] : 0, r = at.Length > 1 ? at[1] : 0, y = at.Length > 2 ? at[2] : 1;
                float sf = (size.Length > 0 ? size[0] : 0.5f) * 0.5f, sr = (size.Length > 1 ? size[1] : 0.5f) * 0.5f, sy = (size.Length > 2 ? size[2] : 0.5f) * 0.5f;
                l.F0[p] = f - sf; l.F1[p] = f + sf; l.R0[p] = r - sr; l.R1[p] = r + sr; l.Y0[p] = y - sy; l.Y1[p] = y + sy;
                if (does >= DoesDriver && l.SeatPart[does - DoesDriver] < 0) l.SeatPart[does - DoesDriver] = p;
            }
            l.HasGunner = l.SeatPart[SeatGunner] >= 0; l.HasLoader = l.SeatPart[SeatLoader] >= 0; l.HasCommander = l.SeatPart[SeatCommander] >= 0;
            var at2 = list.Count; list.Add(l); if (k.Sower) { _sowerLayout = at2; continue; }
            for (var b = 0; b < of.Length; b++) if (_d.Kinds[b].Name == k.Body && of[b] < 0) of[b] = at2;
        }
        _layouts = list.ToArray(); _layoutOfKind = of;
    }

    /// <summary>The layout of a vehicle body, or -1.</summary>
    private int LayoutOf(in Body b) { Layouts(); if (b.Shell == SowerShell && _sowerLayout >= 0 && _d.Kinds[b.Kind].Name == "truck") return _sowerLayout; return (uint)b.Kind < (uint)_layoutOfKind.Length ? _layoutOfKind[b.Kind] : -1; }

    /// <summary>Its parts as they are now (one thread): a new vehicle in the slot starts with every part whole, its smoke full and nobody seated yet.</summary>
    private ref ArmourState ArmourNow(int t)
    {
        ref var a = ref _armour[t]; ref var b = ref _b[FirstTruck + t]; if (a.Id == b.Id && a.Id != 0) return ref a; var l = LayoutOf(b);
        a = new ArmourState { Id = b.Id, Layout = l, Smoke = l >= 0 ? _layouts[l].Smoke : 0, BurnAt = -1, Mend = -1, DriverHp = 100 };
        for (var p = 0; p < PartsMost; p++) _parts[t * PartsMost + p] = l >= 0 && p < _layouts[l].N ? _layouts[l].Health[p] : 0;
        for (var s = 0; s < SeatsMost; s++) _seats[t * SeatsMost + s] = -1;
        if (l >= 0 && _layouts[l].SeatPart[SeatDriver] >= 0 && IsTransport(t)) { _seats[t * SeatsMost + SeatDriver] = DriverAboard; a.Seated = true; } // a transport comes with its driver
        return ref a;
    }

    /// <summary>Its layout when its state is this body's (any thread, reads only), else null: a vehicle not seen yet by the one-thread pass counts as whole.</summary>
    private PartsLayout? Known(int t)
    {
        if ((uint)t >= TruckSlots) return null; ref readonly var a = ref _armour[t]; return a.Id != 0 && a.Id == _b[FirstTruck + t].Id && (uint)a.Layout < (uint)_layouts.Length ? _layouts[a.Layout] : null;
    }
    /// <summary>A part's state: 0 whole, 1 damaged, 2 destroyed.</summary>
    private byte PartState(int t, PartsLayout l, int p) { var h = _parts[t * PartsMost + p]; return h <= 0 ? (byte)2 : h < l.Health[p] * AD.DamagedAt ? (byte)1 : (byte)0; }
    /// <summary>Someone sits in this seat (the transport's own driver counts while he lives).</summary>
    private bool SeatTaken(int t, int seat) => _seats[t * SeatsMost + seat] is >= 0 or DriverAboard;
    /// <summary>A seat its crew have left empty (a vehicle whose crew never sat counts as fully manned: the rules' own test vehicles).</summary>
    private bool SeatEmpty(int t, int seat) => _armour[t].Seated && !SeatTaken(t, seat);

    // ---- What its parts let it do (any thread: reads only)

    /// <summary>Share of its speed its parts and crew allow: 0 it can't move (a destroyed engine, gearbox, track or wheels, or nobody at the wheel).</summary>
    private float ArmourPace(int t)
    {
        if (Known(t) is not { } l) return 1; if (l.SeatPart[SeatDriver] >= 0 && SeatEmpty(t, SeatDriver)) return 0; var pace = 1f;
        for (var p = 0; p < l.N; p++) { if (l.Does[p] is not (DoesEngine or DoesTransmission or DoesTracks or DoesWheels)) continue; var s = PartState(t, l, p); if (s == 2) return 0; if (s == 1) pace = MathF.Min(pace, l.Slow[p]); }
        return pace;
    }
    /// <summary>Share of its turret's (or rack's) turning its parts and crew allow: 0 jammed, or nobody to lay it.</summary>
    private float ArmourTurn(int t)
    {
        if (Known(t) is not { } l) return 1; if (l.HasGunner && SeatEmpty(t, SeatGunner)) return 0; var turn = 1f;
        for (var p = 0; p < l.N; p++) { if (l.Does[p] != DoesTurret) continue; var s = PartState(t, l, p); if (s == 2) return 0; if (s == 1) turn = MathF.Min(turn, l.Slow[p]); }
        return turn;
    }
    /// <summary>Whether its gun (or rack, or digging arm) can work: breech, barrel and arm not destroyed, and a gunner in his seat.</summary>
    private bool ArmourGun(int t)
    {
        if (Known(t) is not { } l) return true; if (l.HasGunner && SeatEmpty(t, SeatGunner)) return false;
        for (var p = 0; p < l.N; p++) if (l.Does[p] is DoesBreech or DoesBarrel or DoesArm && PartState(t, l, p) == 2) return false;
        return true;
    }
    /// <summary>Its reload time times this: a damaged breech, no loader.</summary>
    private float ArmourReload(int t)
    {
        if (Known(t) is not { } l) return 1; var r = l.HasLoader && SeatEmpty(t, SeatLoader) ? MathF.Max(1, AD.NoLoader) : 1;
        for (var p = 0; p < l.N; p++) if (l.Does[p] == DoesBreech && PartState(t, l, p) == 1) r *= MathF.Max(1, AD.BreechSlow);
        return r;
    }
    /// <summary>Its gun's spread times this: a damaged barrel.</summary>
    private float ArmourLoose(int t) { if (Known(t) is not { } l) return 1; for (var p = 0; p < l.N; p++) if (l.Does[p] == DoesBarrel && PartState(t, l, p) == 1) return MathF.Max(1, AD.BarrelLoose); return 1; }
    /// <summary>Its gun's reach times this: damaged or destroyed sights, no commander.</summary>
    private float ArmourReach(int t)
    {
        if (Known(t) is not { } l) return 1; var r = l.HasCommander && SeatEmpty(t, SeatCommander) ? Math.Clamp(AD.NoCommander, 0, 1) : 1;
        for (var p = 0; p < l.N; p++) if (l.Does[p] == DoesOptics) { var s = PartState(t, l, p); if (s == 2) r *= Math.Clamp(AD.OpticsGone, 0, 1); else if (s == 1) r *= Math.Clamp(AD.OpticsDamaged, 0, 1); }
        return r;
    }
    /// <summary>Man i sits in one of the seats inside (driver, gunner or loader): he can't work a deck gun.</summary>
    private bool SeatedInside(int i)
    {
        ref readonly var m = ref _b[i]; if (!m.Riding || !IsVehicle(m.Carrier)) return false; var t = m.Carrier - FirstTruck;
        for (var s = SeatDriver; s <= SeatLoader; s++) if (_seats[t * SeatsMost + s] == i) return true; return false;
    }

    // ---- Hits (one thread)

    /// <summary>Which plate a hit travelling along <paramref name="dir"/> meets on vehicle i: 0 front, 1 side, 2 rear, 3 top; and how thick it is there (bodies.json, thicker at a slant).</summary>
    internal int ArmourFace(int i, Vector3 dir, out float plate)
    {
        ref var b = ref _b[i]; var k = _d.Kinds[b.Kind]; var flat = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
        if (dir.Y < -0.5f && -dir.Y > flat) { plate = k.Top; return 3; }
        var turned = MathF.Abs(Angle(b.Yaw, MathF.Atan2(-dir.X, -dir.Z))); var face = turned < 0.9f ? 0 : turned < 2.2f ? 1 : 2;
        var off = face == 0 ? turned : face == 1 ? MathF.Abs(turned - MathF.PI / 2) : MathF.PI - turned; plate = (face == 0 ? k.Front : face == 1 ? k.BySide : k.Rear) * (1 + 0.45f * off); return face; // met at a slant, thicker
    }

    /// <summary>A hit on vehicle i from the world point <paramref name="from"/> going along <paramref name="dir"/>: <paramref name="damage"/> before the plate, its strength
    /// <paramref name="pen"/> (NaN: even with the plate), reaching <paramref name="depth"/> metres past it. The hull loses what goes through (a scratch of it when nothing does), and what
    /// goes through is traced on through the parts in its way. One thread.</summary>
    private void ArmourHit(int i, Vector3 from, Vector3 dir, float damage, float pen, float depth, byte how, float at, int by = -1)
    {
        if (!IsVehicle(i) || damage <= 0 || !float.IsFinite(damage + dir.X + dir.Y + dir.Z + from.X + from.Y + from.Z)) return; ref var b = ref _b[i]; if (!b.Able) return; Layouts();
        var t = i - FirstTruck; ref var a = ref ArmourNow(t); var d = AD; var len = dir.Length(); if (len < 1e-4f) return; dir /= len;
        ArmourFace(i, dir, out var plate); var through = float.IsNaN(pen) ? Math.Clamp(d.Through, 0, 1) : Math.Clamp(d.Through + (pen - plate) * d.Slope, 0, 1);
        var hull = how == HitRam ? damage : damage * MathF.Max(through, Math.Clamp(d.Scratch, 0, 1)); // a ram crushes whatever the plate
        a.HitAt = _tick; a.HitFrom = MathF.Atan2(-dir.X, -dir.Z);
        _h.Add(new Happening(HappeningKind.Hit, at, b.Id, by >= 0 ? _b[by].Id : -1, 255, b.X, b.Z, MathF.Max(0.3f, from.Y - _g.Walk(b.X, b.Z)), dir * 2, MathF.Min(1, hull / MathF.Max(1, b.Full))));
        b.Hp -= hull; if (b.Hp <= 0) { Kill(i, dir * 2, 0, at); return; }
        if (through <= 0 || a.Layout < 0 || a.Layout >= _layouts.Length) return; var l = _layouts[a.Layout];
        // Into its frame: forward (sin, cos of its yaw), right (-cos, sin), up from the ground under its middle.
        float hx = MathF.Sin(b.Yaw), hz = MathF.Cos(b.Yaw), ground = _g.Walk(b.X, b.Z); float ox = from.X - b.X, oz = from.Z - b.Z;
        float of = ox * hx + oz * hz, or = -ox * hz + oz * hx, oy = from.Y - ground, df = dir.X * hx + dir.Z * hz, dr = -dir.X * hz + dir.Z * hx, dy = dir.Y;
        if (!Slab(of, df, -l.HalfLong, l.HalfLong, out var e0, out var e1) || !Slab(or, dr, -l.HalfWide, l.HalfWide, out var r0, out var r1) || !Slab(oy, dy, 0, l.High, out var y0, out var y1)) return;
        var enter = MathF.Max(0, MathF.Max(e0, MathF.Max(r0, y0))); var leave = MathF.Min(e1, MathF.Min(r1, y1)); if (leave < enter) return; // it glanced off
        var energy = damage * through; var reach = MathF.Min(leave - enter, MathF.Max(0.1f, depth) * (0.5f + through)); var met = 0u; const float Step = 0.2f;
        for (var s = 0f; s <= reach && energy >= 1; s += Step)
        {
            float pf = of + df * (enter + s), pr = or + dr * (enter + s), py = oy + dy * (enter + s);
            for (var p = 0; p < l.N && energy >= 1; p++)
            {
                if ((met & 1u << p) != 0 || pf < l.F0[p] || pf > l.F1[p] || pr < l.R0[p] || pr > l.R1[p] || py < l.Y0[p] || py > l.Y1[p]) continue;
                met |= 1u << p; PartHurt(t, ref a, l, p, energy, dir, how, at); if (!_b[i].Able) return; energy *= Math.Clamp(d.Pass, 0, 1);
            }
        }
    }

    /// <summary>Where a line x0 + d s lies between lo and hi: s from s0 to s1 (any s when it runs along them inside). False: never.</summary>
    private static bool Slab(float x0, float d, float lo, float hi, out float s0, out float s1)
    {
        if (MathF.Abs(d) < 1e-6f) { s0 = float.NegativeInfinity; s1 = float.PositiveInfinity; return x0 >= lo && x0 <= hi; }
        float a = (lo - x0) / d, c = (hi - x0) / d; s0 = MathF.Min(a, c); s1 = MathF.Max(a, c); return true;
    }

    /// <summary>Part p of slot t takes <paramref name="much"/>: a seat wounds or kills its man; anything else loses health, and a hit engine or shell rack may burn or blow.</summary>
    private void PartHurt(int t, ref ArmourState a, PartsLayout l, int p, float much, Vector3 dir, byte how, float at)
    {
        var d = AD; var does = l.Does[p]; ref var b = ref _b[FirstTruck + t];
        if (does >= DoesDriver)
        {
            var man = _seats[t * SeatsMost + (does - DoesDriver)]; var hurt = much * MathF.Max(0, d.SeatHurt);
            if (man == DriverAboard) { a.DriverHp -= hurt; if (a.DriverHp <= 0) { a.DriverHp = 0; _seats[t * SeatsMost + SeatDriver] = -1; a.MoveOver = 0; } return; } // the transport's driver
            if (man >= 0 && _b[man].Able) { _h.Add(new Happening(HappeningKind.Hit, at, _b[man].Id, -1, 255, _b[man].X, _b[man].Z, 1.2f, dir * 3, MathF.Min(1, hurt / _b[man].Full))); HurtPerson(man, hurt, dir * 3, 0.2f, at, _d.People.Down, 0, LossCause.Vehicles); }
            return;
        }
        var was = PartState(t, l, p); ref var h = ref _parts[t * PartsMost + p]; h = MathF.Max(0, h - much); var now = PartState(t, l, p); if (now == was) return;
        if (does == DoesRack)
        {
            if (now == 2 && l.RackKg > 0 && b.Dice.Chance(d.CookOff)) { if (a.CookAt == 0) a.CookAt = _tick + Math.Max(1, (int)(d.CookDelay * ISimView.TicksPerSecond)); return; }
            if (b.Dice.Chance(now == 2 ? 1 : d.RackFire)) StartBurn(t, ref a, p); return;
        }
        if (does == DoesEngine && now == 2 && b.Dice.Chance(d.EngineFire)) StartBurn(t, ref a, p);
        if (how == HitFlame && b.Dice.Chance(d.FireCatch)) StartBurn(t, ref a, p);
    }

    private void StartBurn(int t, ref ArmourState a, int part)
    {
        var d = AD; if (d.BurnSeconds <= 0) return; ref var b = ref _b[FirstTruck + t]; var fresh = a.Burn <= 0; a.Burn = MathF.Max(a.Burn, d.BurnSeconds); if (fresh || a.BurnAt < 0) a.BurnAt = part;
        if (fresh) _h.Add(new Happening(HappeningKind.Fire, 0, -1, b.Id, (ushort)Math.Clamp(d.BurnSeconds, 1, 600), b.X, b.Z, 1, default, MathF.Max(2, _d.Kinds[b.Kind].Radius)));
    }

    /// <summary>A bug's blow on vehicle i (Struck): from the bug's side, at the height its size reaches, as strong as its weight.</summary>
    private void ArmourBlow(int bug, int i, float damage, float at)
    {
        ref var a = ref _b[bug]; ref var v = ref _b[i]; var bk = _d.Kinds[a.Kind]; var d = AD; var ground = _g.Walk(v.X, v.Z);
        var up = Math.Clamp(bk.Height * 0.6f, 0.3f, _d.Kinds[v.Kind].Height * 0.95f); var dir = new Vector3(v.X - a.X, 0, v.Z - a.Z); if (dir.LengthSquared() < 1e-4f) dir = new Vector3(MathF.Sin(v.Yaw), 0, MathF.Cos(v.Yaw));
        dir = Vector3.Normalize(dir); var from = new Vector3(a.X, ground + up, a.Z) - dir * 2; var pen = d.BlowPen + d.BlowPenMass * MathF.Sqrt(MathF.Max(0, bk.Mass));
        ArmourHit(i, from, dir, damage, pen, d.BlowDepth, HitBlow, at, bug);
    }

    /// <summary>Spit lands on vehicle i at x, z: from above.</summary>
    private void ArmourSpit(int i, float x, float z, float damage, float at, int by)
    {
        ref var v = ref _b[i]; var top = _g.Walk(v.X, v.Z) + _d.Kinds[v.Kind].Height + 3; var dir = Vector3.Normalize(new Vector3(v.X - x, -6, v.Z - z));
        ArmourHit(i, new Vector3(x, top, z) - dir * 0.5f, dir, damage, AD.SpitPen, AD.SpitDepth, HitSpit, at, by);
    }

    /// <summary>A burst reaches vehicle i (BlastBody): the blast as one heavy hit from the burst, the fragments as a few traced to points across its hull.</summary>
    private void ArmourBlast(int i, in BurstAt u, float blast, float splinters, float d)
    {
        ref var v = ref _b[i]; var ad = AD; var from = new Vector3(u.X, u.Eye, u.Z); var ground = _g.Walk(v.X, v.Z); var k = _d.Kinds[v.Kind]; var mid = new Vector3(v.X, ground + k.Height * 0.5f, v.Z);
        if (blast > 0) ArmourHit(i, from, mid - from, blast, u.Pen * 1.5f, ad.FragDepth * 2, HitFrag, u.At, u.By);
        if (splinters <= 0 || !_b[i].Able) return; var n = Math.Clamp((int)MathF.Ceiling(splinters / MathF.Max(1, ad.FragEach)), 1, 4); var pen = u.Pen * (1 - 0.5f * d / MathF.Max(1, u.Far));
        float hx = MathF.Sin(v.Yaw), hz = MathF.Cos(v.Yaw), hl = k.Radius, hw = k.Radius * 0.6f;
        for (var f = 0; f < n && _b[i].Able; f++)
        {
            float a = v.Dice.Range(-0.8f, 0.8f) * hl, r = v.Dice.Range(-0.8f, 0.8f) * hw; var to = new Vector3(v.X + hx * a - hz * r, ground + v.Dice.Range(0.3f, k.Height), v.Z + hz * a + hx * r);
            ArmourHit(i, from, to - from, splinters / n, pen, ad.FragDepth, HitFrag, u.At, u.By);
        }
    }

    /// <summary>A ram or a knock (Drive.cs HurtVehicle): the blow comes in along <paramref name="push"/>, low.</summary>
    private void ArmourKnock(int i, float harm, Vector3 push)
    {
        ref var v = ref _b[i]; var dir = new Vector3(push.X, 0, push.Z); if (dir.LengthSquared() < 1e-4f) dir = new Vector3(-MathF.Sin(v.Yaw), 0, -MathF.Cos(v.Yaw)); dir = Vector3.Normalize(dir);
        var from = new Vector3(v.X, _g.Walk(v.X, v.Z) + 0.8f, v.Z) - dir * (_d.Kinds[v.Kind].Radius * 2 + 1); ArmourHit(i, from, dir, harm, float.NaN, AD.RamDepth, HitRam, 0);
    }

    /// <summary>A bolt strikes vehicle i (Round): along its flight, at the height it struck.</summary>
    private void ArmourBolt(int i, int by, Vector3 dir, float y, float damage, float pen, float at)
    {
        ref var v = ref _b[i]; var flat = new Vector3(dir.X, 0, dir.Z); if (flat.LengthSquared() < 1e-6f) flat = Vector3.UnitZ; var from = new Vector3(v.X, MathF.Max(_g.Walk(v.X, v.Z) + 0.3f, y), v.Z) - Vector3.Normalize(flat) * (_d.Kinds[v.Kind].Radius * 2 + 1);
        ArmourHit(i, from, dir, damage, pen, AD.BoltDepth, HitBolt, at, by);
    }

    /// <summary>Flame on vehicle i (Burn): the hull is scorched and it may catch.</summary>
    private void ArmourFlame(int i, float damage, float at, int by)
    {
        ref var v = ref _b[i]; var from = new Vector3(v.X, _g.Walk(v.X, v.Z) + _d.Kinds[v.Kind].Height + 2, v.Z); ArmourHit(i, from, new Vector3(0.1f, -1, 0), damage, 0, AD.SpitDepth, HitFlame, at, by);
    }

    // ---- The crew and the step (one thread)

    /// <summary>The squad crewing truck slot t (the Ox, howitzer tank, Sower, Construction Vehicle), or null: a transport, or nobody.</summary>
    private Squad? CrewOf(int t) { ref readonly var r = ref _w!.Rides[t]; return r.Lift != Lift.None && (r.BattleTank || r.GunTank || r.Armed || r.Plough || r.Thatch /* v0.3.4 (v034-thatch) */) && (uint)r.Squad < (uint)Infantry && _squads[r.Squad].Truck == FirstTruck + t ? _squads[r.Squad] : null; }

    /// <summary>Every tick, one thread (from StepRides): racks that blow now, and twice a second the seats; once a second fires, smoke and mending.</summary>
    private void StepArmour()
    {
        if (_w is null) return; Layouts(); FlapSeats(); var first = FirstTruck; var half = _tick % 10 == 4; var second = _tick % 20 == 11;
        for (var t = 0; t < TruckSlots; t++)
        {
            ref var b = ref _b[first + t]; if (!b.Able || b.Role != Role.Driver) continue; ref var a = ref ArmourNow(t); if (a.Layout < 0) continue; var l = _layouts[a.Layout];
            if (a.CookAt != 0 && _tick >= a.CookAt) { CookOff(t, l); continue; }
            if (half || !a.Seated) SeatCrew(t, ref a, l);
            if (!second) continue; a.SmokeCool = MathF.Max(0, a.SmokeCool - 1);
            if (a.Burn > 0) { Burning(t, ref a, l); if (!_b[first + t].Able) continue; }
            if (a.Seated && !AnyCrew(t, l)) { Out(t); Kill(first + t, Vector3.Zero, 0, 0); continue; } // v0.1.1 (item 3): nobody left in it: a wreck
            ThrowSmoke(t, ref a, l); FieldMend(t, ref a, l);
        }
    }

    /// <summary>A vehicle that has a crew squad of its own (the Ox, howitzer tank, Sower, Construction Vehicle), by its ride, even before they are aboard.</summary>
    private bool IsCrewed(int t) { ref readonly var r = ref _w!.Rides[t]; return r.BattleTank || r.GunTank || r.Armed || r.Plough || r.Thatch /* v0.3.4 (v034-thatch) */; }
    /// <summary>A troop transport: its own driver drives it (no crew squad).</summary>
    private bool IsTransport(int t) { ref readonly var b = ref _b[FirstTruck + t]; return b.Shell != SowerShell && _d.Kinds[b.Kind].Name == "truck" && !IsCrewed(t); }

    /// <summary>Anyone of its crew left able in a seat or waiting to take one (the transport: its driver, or riders who can take the wheel).</summary>
    private bool AnyCrew(int t, PartsLayout l)
    {
        for (var s = 0; s < SeatsMost; s++) if (l.SeatPart[s] >= 0 && SeatTaken(t, s)) return true;
        var truck = FirstTruck + t; if (CrewOf(t) is { } q) { for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Riding && _b[i].Carrier == truck) return true; return false; }
        return Riders(truck) > 0;
    }
    /// <summary>How many of ours ride truck body <paramref name="truck"/>, able.</summary>
    private int Riders(int truck) { var n = 0; for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Truck != truck) continue; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Riding && _b[i].Carrier == truck) n++; } return n; }

    /// <summary>Twice a second: the crew in their seats. The dead, the downed and those who got out leave theirs; a crew new aboard sit at once; an empty seat is taken after
    /// armour.moveOver seconds by a crewman with none, else by one from a lesser seat (the driver first, then the gunner, the loader, the commander). The transport: its own driver,
    /// or once he is dead one of the riders takes the wheel.</summary>
    private void SeatCrew(int t, ref ArmourState a, PartsLayout l)
    {
        var truck = FirstTruck + t; var at = t * SeatsMost; var q = CrewOf(t);
        if (q is null)
        {
            if (l.SeatPart[SeatDriver] < 0 || !IsTransport(t)) return; if (!a.Seated) { a.Seated = true; if (a.DriverHp > 0) _seats[at + SeatDriver] = DriverAboard; }
            if (_seats[at + SeatDriver] == DriverAboard) return; if (Riders(truck) == 0) { a.MoveOver = 0; return; }
            a.MoveOver += 0.5f; if (a.MoveOver >= AD.MoveOver) { _seats[at + SeatDriver] = DriverAboard; a.DriverHp = 100; a.MoveOver = 0; } return; // a rider moves over to the wheel
        }
        var empty = false; for (var s = 0; s < SeatsMost; s++)
        {
            if (l.SeatPart[s] < 0) continue; var m = _seats[at + s]; if (m >= 0 && !(_b[m].Able && _b[m].Riding && _b[m].Carrier == truck && _b[m].Group == q.I)) _seats[at + s] = m = -1; if (m < 0) empty = true;
        }
        if (!empty) { a.MoveOver = 0; return; }
        if (a.Seated) { a.MoveOver += 0.5f; if (a.MoveOver < AD.MoveOver) return; } a.MoveOver = 0;
        var any = false; for (var s = 0; s < SeatsMost; s++)
        {
            if (l.SeatPart[s] < 0 || _seats[at + s] >= 0) continue; var man = Unseated(t, q, truck, s == SeatCommander);
            if (man < 0) for (var lesser = SeatsMost - 1; lesser > s && man < 0; lesser--) if (l.SeatPart[lesser] >= 0 && _seats[at + lesser] >= 0) { man = _seats[at + lesser]; _seats[at + lesser] = -1; }
            if (man >= 0) { _seats[at + s] = man; any = true; }
        }
        if (any) a.Seated = true;
    }
    /// <summary>An able crewman aboard with no seat: the deck gunner last, unless it is for the commander's hatch (where he works his gun). -1: none.</summary>
    private int Unseated(int t, Squad q, int truck, bool hatch)
    {
        var at = t * SeatsMost; var gunner = -1;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref readonly var m = ref _b[i]; if (!m.Able || !m.Riding || m.Carrier != truck) continue; var sat = false; for (var s = 0; s < SeatsMost && !sat; s++) sat = _seats[at + s] == i; if (sat) continue;
            if (m.Role == Role.Gunner && !hatch) { gunner = i; continue; } return i;
        }
        return gunner;
    }

    /// <summary>Once a second while it burns: the hull suffers, a burning rack may blow, the crew may put it out.</summary>
    private void Burning(int t, ref ArmourState a, PartsLayout l)
    {
        var d = AD; var i = FirstTruck + t; ref var b = ref _b[i]; a.Burn -= 1; b.Hp -= MathF.Max(0, d.BurnHurt);
        _h.Add(new Happening(HappeningKind.Hit, 0, b.Id, -1, 255, b.X, b.Z, 1.5f, Vector3.UnitY, MathF.Min(1, d.BurnHurt / MathF.Max(1, b.Full))));
        if (b.Hp <= 0) { Kill(i, Vector3.UnitY, 0, 0); return; }
        if ((uint)a.BurnAt < (uint)l.N && l.Does[a.BurnAt] == DoesRack && l.RackKg > 0 && a.CookAt == 0 && b.Dice.Chance(d.BurnCook)) a.CookAt = _tick + Math.Max(1, (int)(d.CookDelay * ISimView.TicksPerSecond));
        var crew = 0; for (var s = 0; s < SeatsMost; s++) if (l.SeatPart[s] >= 0 && SeatTaken(t, s)) crew++;
        if (a.Burn <= 0 || crew > 0 && b.Dice.Chance(1 - MathF.Pow(1 - Math.Clamp(d.PutOut, 0, 1), crew))) { a.Burn = 0; a.BurnAt = -1; }
    }

    /// <summary>Its shell rack blows: everyone aboard dies, it bursts, and it is a wreck.</summary>
    private void CookOff(int t, PartsLayout l)
    {
        var i = FirstTruck + t; ref var b = ref _b[i]; ref var a = ref _armour[t]; a.CookAt = 0; a.Burn = 0; float x = b.X, z = b.Z;
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Truck != i) continue; for (var m = q.First; m < q.First + q.Count; m++) if (_b[m].Alive && _b[m].Riding && _b[m].Carrier == i) HarmIs(m, LossCause.Vehicles); for (var m = q.First; m < q.First + q.Count; m++) if (_b[m].Alive && _b[m].Riding && _b[m].Carrier == i) Kill(m, new Vector3(_b[m].Dice.Range(-3, 3), 6, _b[m].Dice.Range(-3, 3)), 0.6f, 0); }
        Kill(i, Vector3.UnitY * 3, 0, 0); Launch(CrudeBurst, x, z, Dt, i, MathF.Max(1, l.RackKg));
    }

    /// <summary>Once a second: the crew throw smoke by themselves (no button) when it burns, or when it backs up within armour.underAttack seconds of a hit; a few uses a load.</summary>
    private void ThrowSmoke(int t, ref ArmourState a, PartsLayout l)
    {
        var d = AD; if (l.Smoke <= 0 || a.Smoke <= 0 || a.SmokeCool > 0) return; var i = FirstTruck + t; ref var b = ref _b[i];
        var attacked = a.HitAt > 0 && (_tick - a.HitAt) * Dt < d.UnderAttack; var backing = _drive[t].V < -0.2f || _drive[t].Gear < 0 && _drive[t].HasGoal; if (!(a.Burn > 0 || attacked && backing)) return;
        var crew = false; for (var s = 0; s < SeatsMost && !crew; s++) crew = l.SeatPart[s] >= 0 && SeatTaken(t, s); if (!crew) return;
        var toward = attacked ? a.HitFrom : b.Yaw; float hx = MathF.Sin(toward), hz = MathF.Cos(toward), w = MathF.Max(1, d.SmokeWide), ahead = MathF.Max(2, d.SmokeAhead), edge = _g.Half - 3;
        for (var n = -1; n <= 1; n++)
        {
            float x = Math.Clamp(b.X + hx * ahead - hz * n * w * 0.8f, -edge, edge), z = Math.Clamp(b.Z + hz * ahead + hx * n * w * 0.8f, -edge, edge);
            Launch(SmokeShell, x, z, 0.6f + 0.15f * (n + 1), i, w);
        }
        a.Smoke--; a.SmokeCool = MathF.Max(1, d.SmokeCool); Log(b.Id, false, Side.Humans, Choice.Withdraw, Why.UnderFire, b.X + hx * ahead, b.Z + hz * ahead, a.Smoke);
    }

    /// <summary>A vehicle takes shells or rockets aboard: its smoke is full again.</summary>
    private void RefillSmoke(int t) { if ((uint)t >= TruckSlots || _w is null) return; ref var a = ref ArmourNow(t); if ((uint)a.Layout < (uint)_layouts.Length) a.Smoke = _layouts[a.Layout].Smoke; }

    /// <summary>The worst part: a destroyed one first, then the least health; -1: all whole.</summary>
    private int WorstPart(int t, PartsLayout l)
    {
        var best = -1; var bs = 2f; for (var p = 0; p < l.N; p++) { if (l.Does[p] >= DoesDriver) continue; var share = _parts[t * PartsMost + p] / l.Health[p]; if (share >= 1) continue; var score = share <= 0 ? -1 : share; if (score < bs) { bs = score; best = p; } }
        return best;
    }
    /// <summary>Any part short of whole.</summary>
    private bool PartsHurt(int t) => Known(t) is { } l && WorstPart(t, l) >= 0;

    /// <summary>Mends the worst part of slot t by <paramref name="seconds"/> of full-crew work: a destroyed part takes armour.does fix seconds, a damaged one half. True when one was finished.</summary>
    private bool MendWorst(int t, ref ArmourState a, PartsLayout l, float seconds)
    {
        var p = WorstPart(t, l); if (p < 0) { a.Mend = -1; a.Mending = 0; return false; } if (a.Mend != p) { a.Mend = p; a.Mending = 0; }
        var need = l.Fix[p] * (_parts[t * PartsMost + p] <= 0 ? 1 : 0.5f); a.Mending += seconds; if (a.Mending < need) return false;
        _parts[t * PartsMost + p] = l.Health[p]; a.Mend = -1; a.Mending = 0; return true;
    }

    /// <summary>Once a second: standing, not burning and with no bug within armour.calm, its crew mend the worst part, as fast as there are of them.</summary>
    private void FieldMend(int t, ref ArmourState a, PartsLayout l)
    {
        var i = FirstTruck + t; ref var b = ref _b[i]; if (a.Burn > 0 || b.VX * b.VX + b.VZ * b.VZ > 0.09f || WorstPart(t, l) < 0) return;
        int crew = 0, seats = 0; for (var s = 0; s < SeatsMost; s++) { if (l.SeatPart[s] < 0) continue; seats++; if (SeatTaken(t, s)) crew++; } if (crew == 0) return;
        if (Closest(b.X, b.Z, MathF.Max(0, AD.Calm), Side.Bugs, true) >= 0) return; MendWorst(t, ref a, l, MathF.Max(0, AD.FieldMend) * crew / MathF.Max(1, seats));
    }

    /// <summary>A repair depot works on vehicle slot t for a second (RepairDepot.cs): its worst part, armour.depotMend times a full crew. Iron owed for a part finished, 0: none.</summary>
    internal int DepotMend(int t)
    {
        if (_w is null || (uint)t >= TruckSlots) return 0; ref var a = ref ArmourNow(t); if ((uint)a.Layout >= (uint)_layouts.Length) return 0;
        return MendWorst(t, ref a, _layouts[a.Layout], MathF.Max(0, AD.DepotMend)) ? (int)MathF.Max(0, AD.DepotIron) : 0;
    }

    /// <summary>A word for the vehicle's label when its parts or crew hold it back, else null (the strip of squads, Doing).</summary>
    private string? ArmourSays(int truck)
    {
        var t = truck - FirstTruck; if (Known(t) is not { } l) return null; if (_armour[t].Burn > 0) return WordFire; var hurt = false;
        for (var p = 0; p < l.N; p++)
        {
            if (l.Does[p] >= DoesDriver) continue; var s = PartState(t, l, p); if (s == 1) hurt = true; if (s != 2) continue;
            switch (l.Does[p]) { case DoesTracks: return WordTracks; case DoesWheels: return WordWheels; case DoesEngine: return WordEngine; case DoesTransmission: return WordGearbox; case DoesTurret: return WordTurret; case DoesBreech or DoesBarrel: return WordGunOut; case DoesArm: return WordArm; }
        }
        if (l.SeatPart[SeatDriver] >= 0 && SeatEmpty(t, SeatDriver)) return WordNoDriver; if (l.HasGunner && SeatEmpty(t, SeatGunner)) return WordGunOut;
        return hurt ? WordDamaged : null;
    }

    /// <summary>The Ox under an attack order on a bug: the bug nearest the order's point within armour.pickBug that its crew see becomes its own target while seen (B13 gap 7). -1: none.</summary>
    private int ChosenBug(Squad q, float x, float z)
    {
        var best = -1; var bd = AD.PickBug * AD.PickBug; for (var n = 0; n < q.SeenN; n++) { var s = q.Seen[n]; if (!_s[s].Alive) continue; float dx = _s[s].X - x, dz = _s[s].Z - z, d = dx * dx + dz * dz; if (d <= bd) { bd = d; best = s; } }
        return best;
    }

    // ---- For the window

    /// <summary>Our vehicles: their parts, crew and shells, for the machine cards (rtsui draws them). One bit a part in Modules (works: not destroyed) and Damaged.</summary>
    public int CopyVehicles(Span<VehicleNow> into)
    {
        if (_w is null) return 0; Layouts(); var n = 0; var first = FirstTruck;
        for (var t = 0; t < TruckSlots && n < into.Length; t++)
        {
            ref readonly var b = ref _b[first + t]; if (!b.Able || b.Role != Role.Driver || Known(t) is not { } l) continue; ref readonly var a = ref _armour[t]; ref readonly var r = ref _w.Rides[t];
            uint works = 0, damaged = 0, burning = 0; for (var p = 0; p < l.N; p++)
            {
                if (l.Does[p] >= DoesDriver) { var m = _seats[t * SeatsMost + (l.Does[p] - DoesDriver)]; if (m == DriverAboard) { works |= 1u << p; if (a.DriverHp < 100) damaged |= 1u << p; } else if (m >= 0) { works |= 1u << p; if (_b[m].Hp < _b[m].Full) damaged |= 1u << p; } continue; }
                var s = PartState(t, l, p); if (s != 2) works |= 1u << p; if (s == 1) damaged |= 1u << p; if (a.Burn > 0 && a.BurnAt == p) burning |= 1u << p;
            }
            int able = 0, full = 0; for (var s = 0; s < SeatsMost; s++) { if (l.SeatPart[s] < 0) continue; full++; if (SeatTaken(t, s)) able++; }
            int shells = -1, most = 0; if (r.Lift != Lift.None) { if (r.BattleTank) { shells = r.Shells; most = _d.BattleTank.Shells; } else if (r.GunTank) { shells = r.Shells; most = _d.GunTank.Shells; } else if (r.Thatch) { shells = r.Shells; most = _d.Thatch.Rounds; } /* v0.3.4 (v034-thatch): its rounds */ else if (r.Armed) { shells = r.RocketsLeft; most = _d.RocketTruck.Rockets; } }
            into[n++] = new VehicleNow(b.Id, works, able, full, _drive[t].V < -0.2f, damaged, burning, a.Layout, b.Hp, b.Full, shells, most, a.Smoke, l.Smoke, ArmourSays(first + t) ?? "",
                _w.Rides[t].BattleTank ? _w.Rides[t].ShellWant : (byte)0, _w.Rides[t].BattleTank && !(_w.Rides[t].Swapping && _w.Rides[t].Cool > 0 && _w.Rides[t].Shells > 0) ? OxLoadedKind(_w.Rides[t]) : (byte)0); // v0.3.2 (v032-guns, G21): the Ox's shell kinds (Loaded 0 while the round is changed: as the sight's word, Tank.cs)
        }
        return n;
    }

    /// <summary>A layout's parts by name and what they are (for the machine card's pictures: icons module.&lt;does&gt;).</summary>
    public int CopyModules(int layout, Span<ModuleInfo> into)
    {
        Layouts(); if ((uint)layout >= (uint)_layouts.Length) return 0; var l = _layouts[layout]; var n = Math.Min(l.N, into.Length);
        for (var p = 0; p < n; p++) into[p] = new ModuleInfo(l.Names[p], DoesNames[l.Does[p]]); return n;
    }
}
