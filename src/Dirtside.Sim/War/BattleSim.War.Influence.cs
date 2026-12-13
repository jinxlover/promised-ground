namespace Dirtside.Sim.Battle;

// Build 5 (C0, critic C6; item 19). OWNER: the place-rules track (wave 3).
// The base's influence: a circle round each finished, standing building of ours (its war.json "influence" metres, times influence.edgeBonus for one that was finished within
// influence.edgeBand of the edge, plus influence.perBuilding for each such building, up to influence.countMost). Building outside it is refused with the owner's sentence.
// Trenches, banks, spoil, bunkers, gun pits and foxholes may go anywhere and give none (their rows say 0). CanBuild asks in this order: the research lock
// first, then influence, then grid and ground; lines skip it. Ghosts and half-built buildings give nothing; ruins give nothing, and a ruin fading changes nothing more.
// Ghosts already ordered stay when it shrinks: only new placings are asked. The circles are formed again only when InfluenceVersion moved (a building of ours finished or fell),
// into fixed arrays: nothing is made while the war runs. Bugs have none, and nothing of theirs reads it.
public sealed partial class BattleSim
{
    /// <summary>The owner's words when a building is refused for influence (item 19).</summary>
    internal const string OutsideWords = "This area is outside your influence, build more buildings nearby to expand influence";

    /// <summary>Whether this kind of building needs influence where it stands (works go anywhere: trench, bank, spoil, bunker, gun pits).</summary>
    internal static bool NeedsInfluence(BattleData.BuildingData d) => d.Whose == Side.Humans && d.Does is not (Purpose.Trench or Purpose.Bank or Purpose.Bunker or Purpose.Gun or Purpose.Crate or Purpose.SkyGun or Purpose.GunNest or Purpose.Hangar /* v0310-hangar: it needs only its strip */); /* v0.3.4 (contract; v034-sky): posts stand outside it as pits */ // v0.1.1 (A2): an ammo crate may stand outside the border

    /// <summary>Grows whenever a building of ours that gives influence finishes or falls. Saved, so it only ever grows; the circles themselves are formed again after a load.</summary>
    private int _influenceVersion;
    [Save.Made("formed again from the buildings when InfluenceVersion moved, and after a load")] private int _formedInfluence = -1, _infN;
    [Save.Made("formed again from the buildings when InfluenceVersion moved, and after a load")] private readonly float[] _infX = new float[WarState.Most], _infZ = new float[WarState.Most], _infR = new float[WarState.Most];

    /// <summary>Grows whenever the influence changes (the picture keeps its line until it moves).</summary>
    public int InfluenceVersion => _influenceVersion;

    /// <summary>A building of ours that gives influence finished or fell: the circles are formed again when next asked. One thread.</summary>
    private void InfluenceMoved(Structure s) { if (s.Side == Side.Humans && KindOf(s).Influence > 0) { _influenceVersion++; _formedInfluence = -1; } }

    /// <summary>The circles, formed again if the version moved: two loops over the buildings, no allocation.</summary>
    private void FormInfluence()
    {
        if (_formedInfluence >= 0 && _formedInfluence == _influenceVersion || _w is not { } w) return; var f = _d.Influence; var n = 0;
        foreach (var s in w.Buildings) if (Gives(s)) n++;
        var grow = MathF.Max(0, f.PerBuilding) * Math.Min(n, Math.Max(0, f.CountMost)); _infN = 0;
        foreach (var s in w.Buildings)
        {
            if (!Gives(s) || _infN >= _infX.Length) continue;
            _infX[_infN] = s.X; _infZ[_infN] = s.Z; _infR[_infN] = KindOf(s).Influence * (s.Edge ? MathF.Max(1, f.EdgeBonus) : 1) + grow; _infN++;
        }
        _formedInfluence = _influenceVersion;
    }

    /// <summary>A building that widens the influence: ours, finished, standing, with an influence of its own.</summary>
    private bool Gives(Structure s) => s.Side == Side.Humans && s.Stands && KindOf(s).Influence > 0;

    /// <summary>The point x, z lies inside our influence (inside any circle).</summary>
    public bool InInfluence(float x, float z) => EdgeDepth(x, z) >= 0;

    /// <summary>Metres from x, z to the edge: above 0 inside, below 0 outside (how far out). No circles at all: very far outside.</summary>
    public float EdgeDepth(float x, float z)
    {
        if (_w is null || !float.IsFinite(x + z)) return -1e6f; FormInfluence(); var best = -1e6f;
        for (var i = 0; i < _infN; i++) { float dx = x - _infX[i], dz = z - _infZ[i]; var e = _infR[i] - MathF.Sqrt(dx * dx + dz * dz); if (e > best) best = e; }
        return best;
    }

    /// <summary>Metres from the ship to the edge along a bearing (radians, 0 = +Z, growing towards +X), in steps of influence.edgeStep: for the commander's base line.
    /// The ship lost: 0.</summary>
    public float InfluenceEdge(float bearing)
    {
        if (_w is not { } w || w.Ship.Ruin || !float.IsFinite(bearing)) return 0; var step = MathF.Max(0.5f, _d.Influence.EdgeStep); var (sin, cos) = MathF.SinCos(bearing); var most = _g.Half * 2;
        float r = 0; while (r < most && InInfluence(w.Ship.X + sin * (r + step), w.Ship.Z + cos * (r + step))) r += step; return r;
    }

    /// <summary>The circles for the picture (the influence line, ghosts W3): middle and radius each. How many were written.</summary>
    public int CopyInfluence(Span<(float X, float Z, float R)> into)
    {
        if (_w is null) return 0; FormInfluence(); var n = Math.Min(_infN, into.Length); for (var i = 0; i < n; i++) into[i] = (_infX[i], _infZ[i], _infR[i]); return n;
    }

    /// <summary>At the moment s finishes (before it counts): it is an edge building when its middle lies within influence.edgeBand of the edge of the others' influence, or outside it.
    /// Decided once, kept on the building (saved), so it never flips later. The very first building (the ship) is never an edge building.</summary>
    private void DecideEdge(Structure s)
    {
        if (s.Side != Side.Humans || KindOf(s).Influence <= 0) { s.Edge = false; return; } FormInfluence(); s.Edge = _infN > 0 && EdgeDepth(s.X, s.Z) < _d.Influence.EdgeBand;
    }
}
