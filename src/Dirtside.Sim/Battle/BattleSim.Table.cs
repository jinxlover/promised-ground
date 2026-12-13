using System.Numerics;

namespace Dirtside.Sim.Battle;

// Who is near whom, and what a round meets.
public sealed partial class BattleSim
{
    /// <summary>
    /// Squares along one side of the table, a power of two. The table wraps round: squares this many apart share a place in it, and everybody who asks looks at distances anyway.
    /// So it is as large as a battle needs, however large the planet.
    /// </summary>
    private readonly int HashSide; private const float HashCell = 3; private readonly int[] _hashStart, _hashCell, _big; private readonly Near[] _hashAt; private readonly bool[] _rowUsed; private int HashRow => HashSide + 2; private int _bigN; private readonly Rect[] _box;
    /// <summary>The smallest rectangle round everybody of a household who lives.</summary>
    private struct Rect { public float X0, X1, Z0, Z1; public readonly bool Far(float x, float z, float r) => x < X0 - r || x > X1 + r || z < Z0 - r || z > Z1 + r; }

    /// <summary>Households some of whose living are left out of the table this tick: a nest deep asleep, or one woken since the table was made. A burst looks them up by hand (BlastSleepers).</summary>
    [Save.Made("worked out with the table every tick")] private readonly bool[] _asleep;

    private static int HashAxis(float v, float half) => (int)MathF.Floor((v + half) / HashCell);
    /// <summary>Squares cx to at most x1 of a row that lie one after another in the table: from where to where. Moves cx on; go on until it is past x1.</summary>
    private int Along(int cz, ref int cx, int x1, out int to) { var m = HashSide - 1; var a = cx & m; var n = Math.Min(x1 - cx, m - a); var at = (cz & m) * HashRow + a; cx += n + 1; to = _hashStart[at + n + 1]; return _hashStart[at]; }

    private const int SnapPiece = 1024;
    /// <summary>Copies a thousand for the others to read, and finds each one's 3 m square.</summary>
    private void SnapBodies(int piece, int worker)
    {
        var half = _g.Half; var m = HashSide - 1; var end = Math.Min(_b.Length, (piece + 1) * SnapPiece); for (var i = piece * SnapPiece; i < end; i++)
        {
            if (_w is not null && Skipped(ref i, end)) continue; /* v0.3.7 (pace, S1): an empty nest, or a sleeping one as a block */ ref var b = ref _b[i]; ref var s = ref _s[i]; if (_w is not null && !b.Gone && DeepAsleep(i, b)) { _hashCell[i] = -1; continue; } /* hive: nests deep asleep far from us */ var same = _w is not null && s.Alive && s.X == b.X && s.Z == b.Z && s.InTrench == b.InTrench && s.Riding == b.Riding && (b.InTrench ? s.Act == b.Act : true); s.X = b.X; s.Z = b.Z; s.VX = b.VX; s.VZ = b.VZ; s.Yaw = b.Yaw; s.Hp = b.Hp; s.Group = b.Group; s.Node = b.Node; s.Kind = b.Kind; s.Side = b.Side; s.Alive = b.Act != Act.Dead && !b.Gone; s.Down = b.Down; s.Weak = b.Down && !b.Stable && b.Side == Side.Humans && b.Bleed < _d.Medics.Weak; /* v0.3.9 (v039-motions) */
            s.InTrench = b.InTrench; s.Gone = b.Gone; s.Riding = b.Riding; s.Act = b.Act; s.State = b.State; s.Move = b.Move; s.Aloft = b.Air > 0 || b.VY != 0; s.Phase = (uint)i < (uint)_killState.Length ? _killState[i].Phase : (byte)0; StrideSnap(i, ref b, ref s); if (s.Phase != 0) ChargeSnap(i, ref b, ref s); /* v0.3.1 (contract): plans 06, 03 and 07 */ s.Inside = b.Within >= 0 && (InBuilding(b) || b.Where is 4 or WhereIs.Aircraft /* v0.3.10 (v0310-craft) */ && b.Riding); _hashCell[i] = -1; if (!s.Alive) continue;
            if (b.Where == WhereIs.Aircraft) s.Foot = FootAboard(b); /* v0.3.10 (v0310-craft): never Walk, which makes ground pages all along its way */ else if (!same || b.InTrench) s.Foot = _g.Walk(b.X, b.Z) - (b.InTrench ? _field.TrenchDepth : 0); /* v0.1.4 (note 8): in a trench his feet are on its floor, up to fire or not; standing (Up) his head is over the lip, crouched below it */ if (b.Role == Role.Chrism && ChrismFoot(i, b, out var lift)) s.Foot = _g.Walk(b.X, b.Z) + lift; /* v0.3.1 (v031-medbug, plan 06 A.10): a Medbug on a back (at its back point) or in a leap off one */ if (b.Role == Role.Mourner) FlyerFoot(i, b, ref s); /* v0.3.3 (contract; v033-bomber): a flyer's feet at its height, every tick */ s.Head = s.Foot + Tall(b); if (b.Riding || s.Inside) continue; /* inside a bunker, a hospital or a truck: not met in the open (blasts find them by their building: BattleSim.War.Garrison.cs) */ // one who hasn't moved stands on the same ground (hive: thousands wait)
            _hashCell[i] = (HashAxis(b.Z, half) & m) * HashRow + (HashAxis(b.X, half) & m);
        }
    }

    /// <summary>In a war: a place in a nest where nobody has ever been. Goes on to the nest's last one.</summary>
    private bool NobodyYet(ref int i, int end) { var n = i - FirstBug; if (n < 0) return false; var h = _houses[n / _houses[0].Count]; if (h.Used > 0) return false; i = Math.Min(end, h.First + h.Count) - 1; return true; }
    /// <summary>v0.3.7 (pace, S1): as <see cref="NobodyYet"/>, and a nest asleep as a whole (<see cref="Slept"/>) is passed over the same way. Not for Show: a sleeping nest in sight is drawn.</summary>
    private bool Skipped(ref int i, int end) { var n = i - FirstBug; if (n < 0) return false; var h = _houses[n / _houses[0].Count]; if (h.Used > 0 && !Slept(h.I)) return false; i = Math.Min(end, h.First + h.Count) - 1; return true; }

    /// <summary>Sorts the living by 3 m square.</summary>
    private void BuildTable()
    {
        // Only the rows with somebody in them are touched; in the others every square begins and ends at 0.
        for (var r = 0; r < HashSide; r++) if (_rowUsed[r]) { _rowUsed[r] = false; Array.Clear(_hashStart, r * HashRow, HashRow); } _bigN = 0; for (var i = 0; i < _b.Length; i++) { if (_w is not null && Skipped(ref i, _b.Length)) continue; /* v0.3.7 (pace, S1) */ var c = _hashCell[i]; if (c < 0) continue; _hashStart[c + 2]++; _rowUsed[c / HashRow] = true; if (_d.Kinds[_s[i].Kind].Radius > 2) _big[_bigN++] = i; }
        var sum = 0; for (var r = 0; r < HashSide; r++) if (_rowUsed[r]) { var row = _hashStart.AsSpan(r * HashRow, HashRow); row[0] = row[1] = sum; for (var c = 2; c < row.Length; c++) row[c] = sum += row[c]; }
        for (var i = 0; i < _b.Length; i++)
        {
            if (_w is not null && Skipped(ref i, _b.Length)) continue; /* v0.3.7 (pace, S1) */ var c = _hashCell[i]; if (c < 0) continue; ref var b = ref _b[i]; var k = _d.Kinds[b.Kind]; ref var e = ref _hashAt[_hashStart[c + 1]++];
            e.X = b.X; e.Z = b.Z; e.VX = b.VX; e.VZ = b.VZ; e.R = k.Radius; e.Mass = k.Mass; e.I = i; e.Side = b.Side; e.InTrench = b.InTrench; e.Down = b.Down; e.Inside = _s[i].Inside; e.OnBack = b.Role == Role.Chrism && OnBack(i, b); /* v0.3.1 (v031-medbug): above the ground on a back */ e.Up = b.Role == Role.Mourner && Flies(i); /* v0.3.3 (contract; v033-bomber): in the air */
        }
        VehicleBoxes(); // v0.1.2 (drive W3): each vehicle's box (War/BattleSim.War.Drive.cs)
        var skipped = 0; for (var h = 0; h < _houses.Length; h++)
        {
            var o = _houses[h]; ref var x = ref _box[h]; if (Slept(o.I)) { _asleep[h] = true; skipped += o.Count; continue; } /* v0.3.7 (pace, S1): a nest asleep as a whole keeps its last box; its living are outside the table */
            _asleep[h] = false; x = new Rect { X0 = 1e9f, X1 = -1e9f, Z0 = 1e9f, Z1 = -1e9f }; if (o.Spare && o.Used == 0) continue; for (var i = o.First; i < o.First + o.Used; i++) { /* v0.3.7 (pace, S1): the slots taken (as BugSeenNow) */ ref var s = ref _s[i]; if (!s.Alive) continue; if (_hashCell[i] < 0 && !s.Riding) _asleep[h] = true; x.X0 = MathF.Min(x.X0, s.X); x.X1 = MathF.Max(x.X1, s.X); x.Z0 = MathF.Min(x.Z0, s.Z); x.Z1 = MathF.Max(x.Z1, s.Z); }
        }
        SkippedSlots = skipped; // v0.3.7 (pace, S1; F19)
    }

    private float Tall(in Body b)
    {
        if (b.Side == Side.Bugs) return _d.Kinds[b.Kind].Height * (b.Act == Act.TakeCover ? 0.6f : 1);
        if (b.Down || b.Act == Act.Crawl) return 0.4f; if (b.InTrench) return b.Up ? 1.8f : 1.35f;
        return b.Act is Act.Run or Act.Walk or Act.Carry or Act.Strike or Act.Throw ? 1.75f : b.Act == Act.TakeCover ? 0.75f : 1.2f;
    }

    /// <summary>The closest living body of a side within reach (circle to circle), or -1.</summary>
    private int Closest(float x, float z, float reach, Side side, bool standingOnly, int not = -1, int notGroup = -1)
    {
        var half = _g.Half; var best = -1; var bd = reach; int x0 = HashAxis(x - reach - 4, half), x1 = HashAxis(x + reach + 4, half), z0 = HashAxis(z - reach - 4, half), z1 = HashAxis(z + reach + 4, half);
        for (var cz = z0; cz <= z1; cz++)
        {
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to);
            for (var e = from; e < to; e++)
            {
                ref var n = ref _hashAt[e]; if (n.Side != side || n.I == not || standingOnly && n.Down || n.Up /* v0.3.3 (contract; v033-bomber): no threat at hand from the air */ || notGroup >= 0 && _s[n.I].Group == notGroup) continue; float dx = n.X - x, dz = n.Z - z, d = _w is not null && IsVehicle(n.I) && _vbox[n.I - FirstTruck].Live ? BoxGap(n.I, x, z) : MathF.Sqrt(dx * dx + dz * dz) - n.R; /* v0.1.2 (drive W3): to a vehicle's box */ if (d < bd) { bd = d; best = n.I; }
            } }
        }
        return best;
    }

    private int CountNear(float x, float z, float reach, Side side)
    {
        var half = _g.Half; var count = 0; int x0 = HashAxis(x - reach, half), x1 = HashAxis(x + reach, half), z0 = HashAxis(z - reach, half), z1 = HashAxis(z + reach, half);
        for (var cz = z0; cz <= z1; cz++)
        {
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to);
            for (var e = from; e < to; e++) { ref var n = ref _hashAt[e]; if (n.Side != side || n.Down || n.Up /* v0.3.3 (contract; v033-bomber) */) continue; float dx = n.X - x, dz = n.Z - z; if (dx * dx + dz * dz < reach * reach) count++; } }
        }
        return count;
    }

    /// <summary>The first body a round meets on its way, as it was at the start of the tick. The shooter doesn't count, nor do friends shoulder to shoulder with him (within
    /// <paramref name="friendFree"/> metres along the way; a rocket already in flight passes 0, so a friend who steps into its path is struck).
    /// v0.1.2 (lasers W2): only bodies further than <paramref name="after"/> metres along (a bolt going on through what it pierced); with a <paramref name="speed"/> (a bolt's, m/s) each
    /// body is met where it will be when the bolt gets there (from its pace), so a bolt aimed ahead of a mover meets it.</summary>
    private int Meets(int shooter, float x, float y, float z, Vector3 dir, float most, ref float at, int passed, float friendFree = 3.2f, float after = 0, float speed = 0)
    {
        var best = -1; var bt = most; var half = _g.Half; var flat = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z); if (flat < 1e-4f) return -1; var lastX = -9; var lastZ = -9; var mySide = _s[shooter].Side; var mine = _s[shooter].InTrench;
        for (var t = 0f; t < bt + HashCell; t += HashCell)
        {
            int cx = HashAxis(x + dir.X * t, half), cz = HashAxis(z + dir.Z * t, half); if (cx == lastX && cz == lastZ) continue; lastX = cx; lastZ = cz;
            // v0.3.1 (03 A.4 fix 4): where a bolt arrives late a bug may have dashed into its path from further off: the band widens by how far the fastest bug dashes in the flight.
            // The line's own steps cover it lengthwise, so the band widens only across it (in z for a bolt that runs mostly along x, and the other way).
            var wide = speed > 0 ? Math.Min(6, 1 + (int)MathF.Ceiling(Fastest * t / speed / HashCell)) : 1; var acrossZ = MathF.Abs(dir.X) >= MathF.Abs(dir.Z); int wx = acrossZ ? 1 : wide, wz = acrossZ ? wide : 1, x0 = cx - wx, x1 = cx + wx;
            for (var gz = cz - wz; gz <= cz + wz; gz++)
            {
                for (var at0 = x0; at0 <= x1;) { var from = Along(gz, ref at0, x1, out var to); for (var e = from; e < to; e++) if (_hashAt[e].R <= 2) Test(_hashAt[e].I); }
            }
        }
        for (var k = 0; k < _bigN; k++) Test(_big[k]);
        at = bt; return best;

        void Test(int i)
        {
            if (i == shooter || i == passed) return; ref var s = ref _s[i]; float dx = s.X - x, dz = s.Z - z, along = (dx * dir.X + dz * dir.Z) / flat;
            if (speed > 0 && along > 0)
            {
                // v0.1.2: where it will be when the bolt arrives. v0.3.1 (03 A.4): a bug on the stride clock is where its dashes really take it: this dash, the stop, then the next one it promised.
                var when = along / flat / speed; if (s.LegLeft > 0 || s.StopLeft > 0 || s.NextVX != 0 || s.NextVZ != 0) { var leg = MathF.Min(when, s.LegLeft); var after = MathF.Max(0, when - s.LegLeft - s.StopLeft); dx += s.VX * leg + s.NextVX * after; dz += s.VZ * leg + s.NextVZ * after; }
                else { dx += s.VX * when; dz += s.VZ * when; }
                along = (dx * dir.X + dz * dir.Z) / flat;
            }
            if (along < 0.3f) return; var t = along / flat; if (t >= bt || t <= after) return; var r = _d.Kinds[s.Kind].Radius * 0.8f;
            var off = MathF.Abs(dx * dir.Z - dz * dir.X) / flat; if (off > r || s.Side == mySide && along < friendFree) return; if (s.InTrench && !mine && s.Head < _g.Walk(s.X, s.Z) && along > 7) return;
            var y0 = y + dir.Y * t; if (y0 < s.Foot || y0 > s.Head) return; bt = t; best = i;
        }
    }

    /// <summary>v0.1.2 (lasers W2; the owner: "Soldiers never shoot through each other"): whether any man of ours stands on the line from x, y, z along dir within
    /// <paramref name="reach"/> metres (to the target), not only the first body. Those shoulder to shoulder with the shooter (weapons.json boltFriendClear metres along) don't count; a man
    /// down in a trench the line passes over doesn't either. As the table was at the start of the tick. From the men's threads: reads only.</summary>
    private bool FriendOnLine(int shooter, float x, float y, float z, Vector3 dir, float reach)
    {
        var half = _g.Half; var flat = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z); if (flat < 1e-4f) return false; var lastX = -9; var lastZ = -9; var mine = _s[shooter].InTrench; var clear = _d.BoltFriendClear; var found = false; var ride = _b[shooter].Riding ? _b[shooter].Carrier : -1;
        for (var t = 0f; t < reach + HashCell && !found; t += HashCell)
        {
            int cx = HashAxis(x + dir.X * t, half), cz = HashAxis(z + dir.Z * t, half); if (cx == lastX && cz == lastZ) continue; lastX = cx; lastZ = cz;
            int x0 = cx - 1, x1 = cx + 1;
            for (var gz = cz - 1; gz <= cz + 1 && !found; gz++)
                for (var at0 = x0; at0 <= x1;) { var from = Along(gz, ref at0, x1, out var to); for (var e = from; e < to && !found; e++) if (_hashAt[e].Side == Side.Humans) found = Test(_hashAt[e].I); }
        }
        for (var k = 0; k < _bigN && !found; k++) if (_s[_big[k]].Side == Side.Humans) found = Test(_big[k]); // our vehicles, whose middle may be squares off the line (review)
        return found;

        bool Test(int i)
        {
            if (i == shooter || i == ride) return false; /* review: never the vehicle he rides (the Ox's deck gunner sits behind its middle) */ ref var s = ref _s[i]; float dx = s.X - x, dz = s.Z - z, along = (dx * dir.X + dz * dir.Z) / flat; if (along < clear) return false; var t = along / flat; if (t >= reach) return false;
            var off = MathF.Abs(dx * dir.Z - dz * dir.X) / flat; if (off > _d.Kinds[s.Kind].Radius + 0.1f) return false; if (s.InTrench && !mine && s.Head < _g.Walk(s.X, s.Z) && along > 7) return false;
            var y0 = y + dir.Y * t; return y0 >= s.Foot - 0.1f && y0 <= s.Head + 0.1f;
        }
    }
}
