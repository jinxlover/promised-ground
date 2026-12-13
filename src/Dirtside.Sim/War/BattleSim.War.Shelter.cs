using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.9 (v039-temper, issue 42, N8, the owner's G17): wrecks, rubble and carcasses as cover.
// A vehicle's wreck now stands as a low block (Block.Open): it stops rounds and sight like any low cover, but men, bugs and wheels pass as before (the owner's older ruling: a wreck blocks
// nobody). Our ruins and the big dead already stand as blocks (Husks.cs, Carcass.cs). Round each of the three lie ShelterPlaces fixed places, worked out when it appears, moves or goes, never
// per man: at its corners, so a man behind one that is taller than his eyes can lean out to shoot (LeansOut, BattleSim.Signs.cs); over a vehicle's he shoots. Once a second each squad notes the ShelterNear nearest; its men only weigh those places (the one cover score) when they look for cover anyway.
// Written on the one thread (SelfCareTick), read by the squads' and men's. Nothing is made per tick.
public sealed partial class BattleSim
{
    private const int ShelterPlaces = 8, ShelterNear = 4;
    /// <summary>The first Footing key of a vehicle wreck's block (its place in the wreck list is added): above every carcass's.</summary>
    private const int WreckKeys = CarcassKeys + WarState.MostWrecks;

    /// <summary>By place in the wreck list: the number of the vehicle wreck whose block stands (0 none), and that block. Saved, as the ground's own list of what stands is.</summary>
    private readonly int[] _wreckUp = new int[WarState.MostWrecks]; private readonly Block[] _wreckBlock = new Block[WarState.MostWrecks];
    /// <summary>By place in the wreck list: whose places these are (its number, 0 none), where it lay then, how far its sides are from its middle, and the places.</summary>
    [Save.Made("worked out again within a second")] private readonly int[] _shelterOf = new int[WarState.MostWrecks];
    [Save.Made("worked out again within a second")] private readonly Vector2[] _shelterMid = new Vector2[WarState.MostWrecks], _shelterAt = new Vector2[WarState.MostWrecks * ShelterPlaces];
    [Save.Made("worked out again within a second")] private readonly float[] _shelterHalf = new float[WarState.MostWrecks];
    /// <summary>By squad: the nearest, their places in the wreck list + 1, nearest first (0 no more).</summary>
    [Save.Made("worked out again within a second")] private int[] _shelterBy = [];

    private static string HulkName(WreckKind kind) => kind switch { WreckKind.Plough => "plough", WreckKind.Ox => "battle_tank", WreckKind.HowitzerTank => "howitzer_tank", WreckKind.Thatch => "thatch", _ => "truck" };

    /// <summary>Once a second: what is new, moved or gone in the wreck list, then each squad's nearest.</summary>
    private void StepShelter()
    {
        if (_w is not { } w) return; var list = w.Wrecks; var any = false;
        for (var r = 0; r < list.Length; r++)
        {
            ref readonly var k = ref list[r]; var number = k.Used ? k.Number : 0; if (number == 0 && _shelterOf[r] == 0 && _wreckUp[r] == 0) continue;
            if (_wreckUp[r] != 0 && (_wreckUp[r] != number || _wreckBlock[r].X != k.X || _wreckBlock[r].Z != k.Z)) { _g.Stand(_wreckBlock[r], false, WreckKeys + r, -1); _wreckUp[r] = 0; w.CoverVersion++; }
            if (number == 0) { _shelterOf[r] = 0; continue; } var mid = new Vector2(k.X, k.Z);
            if (_shelterOf[r] != number || _shelterMid[r] != mid) any |= Shelters(r, k, mid); else any = true;
        }
        var want = Infantry * ShelterNear; if (_shelterBy.Length != want) _shelterBy = new int[want]; else Array.Clear(_shelterBy); if (!any) return;
        Span<float> near = stackalloc float[ShelterNear]; var reach = MathF.Max(0, _d.Shelter.Squad); reach *= reach;
        for (var q = 0; q < Infantry; q++)
        {
            var s = _squads[q]; if (s.Able == 0) continue; near.Fill(reach); var by = _shelterBy.AsSpan(q * ShelterNear, ShelterNear);
            for (var r = 0; r < list.Length; r++)
            {
                if (_shelterOf[r] == 0) continue; float dx = _shelterMid[r].X - s.X, dz = _shelterMid[r].Y - s.Z, d = dx * dx + dz * dz; if (d >= near[ShelterNear - 1]) continue;
                var at = ShelterNear - 1; while (at > 0 && near[at - 1] > d) { near[at] = near[at - 1]; by[at] = by[at - 1]; at--; } near[at] = d; by[at] = r + 1;
            }
        }
    }

    /// <summary>The wreck at place r is new or has moved: a vehicle's block stands there, and its places are worked out. False: it has none (a ruin or carcass without a block).</summary>
    private bool Shelters(int r, in Wreck k, Vector2 mid)
    {
        var w = _w!; var d = _d.Shelter; float wide, deep; var yaw = k.Yaw; _shelterOf[r] = 0;
        if (k.Kind == WreckKind.Carcass) { wide = deep = _carcassHalf[r]; if (_carcassHigh[r] <= 0) return false; }
        else if (k.Kind == WreckKind.Ruin) { if (k.Of <= 0 || Find(k.Of - 1) is not { Lies: true } s || !Solid(KindOf(s))) return false; wide = KindOf(s).HalfWide; deep = KindOf(s).HalfDeep; }
        else
        {
            var name = HulkName(k.Kind); var size = 2f; foreach (var kind in _d.Kinds) if (kind.Name == name) { size = kind.Radius; break; } if (k.Kind is WreckKind.Sparrow or WreckKind.Billygoat or WreckKind.LifterMach1) size = _d.Aircraft[(int)k.Kind - (int)WreckKind.Sparrow].Long * 0.35f; /* v0.3.10 (v0310-down) */ wide = size * d.Wide; deep = size * d.Long;
            if (d.High > 0 && wide > 0 && deep > 0 && _wreckUp[r] == 0) { _wreckBlock[r] = new Block("wreck", k.X, k.Z, yaw, wide, deep, d.High) { Open = true }; _g.Stand(_wreckBlock[r], true, WreckKeys + r, -1); _wreckUp[r] = k.Number; w.CoverVersion++; }
            if (_wreckUp[r] == 0) return false;
        }
        _shelterOf[r] = k.Number; _shelterMid[r] = mid; _shelterHalf[r] = MathF.Max(wide, deep); var ahead = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)); var right = new Vector2(ahead.Y, -ahead.X); var at = r * ShelterPlaces; var off = MathF.Max(0.6f, d.Off);
        for (var side = -1; side <= 1; side += 2) for (var half = -1; half <= 1; half += 2)
        {
            _shelterAt[at++] = mid + right * (side * (wide + off)) + ahead * (half * deep); _shelterAt[at++] = mid + ahead * (side * (deep + off)) + right * (half * wide);
        }
        return true;
    }

    /// <summary>One place after another by the wrecks, ruins and carcasses near this squad (n: how many were asked for, 0 at first); false: no more. Any thread: reads only.</summary>
    private bool NextShelter(Squad q, ref int n, out Vector2 p)
    {
        p = default; var first = q.I * ShelterNear; if (n >= ShelterNear * ShelterPlaces || (uint)(first + ShelterNear - 1) >= (uint)_shelterBy.Length) return false;
        var r = _shelterBy[first + n / ShelterPlaces] - 1; if (r < 0) return false; p = _shelterAt[r * ShelterPlaces + n % ShelterPlaces]; n++; return true;
    }
}
