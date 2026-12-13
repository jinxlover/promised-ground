namespace Dirtside.Sim.Battle;

// v0.2.1 (track v021-side; E:/Dirtside-data/v021-prep/00-design.md): who plays which side, and the bugs' own eyes in a war played as the bugs.
// The humans' eyes (WarState.Sight, Structure.Known and Seen..., Sight.Bugs) stay exactly as they were in every war: they are the humans' own knowledge. The bugs' eyes
// (WarState.BugSight, Structure.BugKnown and BugSeen...) are fed only in a war played as the bugs, and the view is told from them whenever the viewer is the bugs.
public sealed partial class BattleSim
{
    partial void PlayerSideIs(ref Side side) { if (_w is { } w) side = w.Setup.Player; }
    partial void ShipSeenByBugs(ref bool seen) { seen = _w is { } w && w.Ship.BugKnown; }

    /// <summary>The view is told from the bugs' eyes: a war played as the bugs, and no computer player of the humans reading it now.</summary>
    private bool BugEyes => _w is not null && Viewer == Side.Bugs;
    /// <summary>The viewer's own eyes: the bugs' in a war seen by the bugs, else ours.</summary>
    private Sight ViewSight => BugEyes ? _w!.BugSight : _w!.Sight;
    /// <summary>The viewer's side has found this building: its own always, the other side's once seen.</summary>
    private bool KnownToViewer(Structure s) => BugEyes ? s.Side == Side.Bugs || s.BugKnown || KindOf(s).Does == Purpose.Cradle /* v0.3.5 (v035-raid, C17): the bugs always see their young */ : s.Known;
    /// <summary>The other side's building, which the viewer's side has never seen (left out of the list of buildings).</summary>
    private bool Unfound(Structure s) => BugEyes ? s.Side == Side.Humans && !s.BugKnown : s.Side == Side.Bugs && !s.Known;

    /// <summary>A building of ours as the bugs see it now (the mirror of Saw).</summary>
    private void BugSaw(Structure b) { b.BugKnown = true; b.BugSeenAt = _tick; b.BugSeenBuilt = b.Built; b.BugSeenHp = b.Hp; b.BugSeenRuin = b.Ruin; }

    /// <summary>Where the bugs guess the ship is until they have seen it: a circle of radius hive.guess that holds it, its middle off the ship by up to half of that (the mirror of HiveGuess).</summary>
    private (float X, float Z, float R) ShipGuess()
    {
        var w = _w!; var r = _d.Hive.Guess; if (r <= 0) return (0, 0, 0); var h = Dice.Mix((ulong)w.Ship.Number * 0x9E3779B97F4A7C15UL ^ BitConverter.SingleToUInt32Bits(w.Ship.X) ^ (ulong)BitConverter.SingleToUInt32Bits(w.Ship.Z) << 32);
        var a = (h & 0xFFFF) / 65536f * MathF.Tau; var off = (h >> 16 & 0xFFFF) / 65536f * 0.5f * r; return (w.Ship.X + MathF.Sin(a) * off, w.Ship.Z + MathF.Cos(a) * off, r);
    }

    /// <summary>Twice a second, in a war played as the bugs only, right after our own eyes (StepSight). Every nest of the Hive that has not gone wild sees round its middle: the land
    /// sight.far, men hive.eyes past the spread of its bugs. Every standing bug building sees sight.building; the Hive and standing psy towers know the land of their circles.
    /// Men it watches become BugSight.Bugs (by squad); buildings of ours it watches are remembered as last seen (BugSaw). One thread; nothing is made.</summary>
    private void StepBugSight()
    {
        var w = _w!; var s = w.BugSight; var d = _d.Sight; var eyes = _d.Hive.Eyes; s.Begin(); var m = _hive; var spread = _eyeR.Length == _houses.Length;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || h.I < m.Wild.Length && m.Wild[h.I] || h.I < m.PlaceOf.Length && m.PlaceOf[h.I] < 0) continue;
            s.Eye(h.X, h.Z, MathF.Max(d.Far, eyes), eyes + (spread ? _eyeR[h.I] : 0));
        }
        foreach (var b in w.Buildings)
        {
            if (b.Side != Side.Bugs || !b.Stands) continue; var k = KindOf(b); s.Eye(b.X, b.Z, d.Building, d.Building);
            if (b == w.Hive) s.See(b.X, b.Z, _d.Hive.Link); else if (k.Does == Purpose.Tower) s.See(b.X, b.Z, k.Reach);
        }
        foreach (var b in w.Buildings) if (b.Side == Side.Humans && s.Watched(b.X, b.Z) && KindOf(b).Does is not (Purpose.Mines or Purpose.Airstrip /* v0310-strip: piece by piece, StripSeenNow */)) BugSaw(b); // v0.3.2 (v032-field, G10): a mine belt is never seen (only its found mines, CopyPieces)
        if (w.WreckCount > 0) for (var r = 0; r < w.Wrecks.Length; r++) { ref var wr = ref w.Wrecks[r]; if (wr.Used && !wr.BugSaw && s.Watched(wr.X, wr.Z)) wr.BugSaw = true; } // v0.3.10: a wreck they have looked at stays known until it is cleared (CopyWrecks)
        for (var k = 0; k < Infantry && k < s.Bugs.Length; k++)
        {
            var q = _squads[k]; ref var kb = ref s.Bugs[k]; var seen = 0; float sx = 0, sz = 0;
            if (q.Used > 0) for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (b.Act == Act.Dead || b.Gone || b.Where == WhereIs.Aircraft /* v0.3.10: who is in an aircraft is never told (docs/ONLINE.md 16.3): the sign stays where they were last seen on the ground, until that is looked at again */ || !s.Watched(b.X, b.Z)) continue; seen++; sx += b.X; sz += b.Z; }
            if (seen > 0) kb = new KnownBugs(k, seen, sx / seen, sz / seen, _tick, true); else if (kb.Able > 0) { kb = kb with { Now = false }; if (s.Watched(kb.X, kb.Z) || q.Used == 0 || Empty(q.First, q.Count)) kb = default; } // gone or seen gone: forgotten
        }
    }

    /// <summary>For fast time in a war played as the bugs (Quiet): men near an awake nest or a standing bug building. Worked out twice a second with the survey.</summary>
    [Save.Made("worked out twice a second with the survey")] private bool _bugClash;
    private bool BugClashNow()
    {
        foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && h.Awake && !CalmAt(h.X, h.Z, Side.Bugs)) return true;
        foreach (var b in _w!.Buildings) if (b.Side == Side.Bugs && b.Stands && !CalmAt(b.X, b.Z, Side.Bugs)) return true; return false;
    }

    /// <summary>A body of the humans', by its id (the mirror of BugBody).</summary>
    private bool ManBody(int id) { var i = SlotOf(id); return i >= 0 && _b[i].Side == Side.Humans; }
}
