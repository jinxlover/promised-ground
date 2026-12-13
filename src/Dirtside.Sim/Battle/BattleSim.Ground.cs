namespace Dirtside.Sim.Battle;

// v0.3 (online war; E:/Dirtside-data/mp-prep/00-plan.md 2.4; docs/ONLINE.md section 11): the ground record. Every change the rules make to the shared ground while the war runs comes
// through one of these: it does exactly what the rules did before (through the Footing, or straight on the Earth), and in an online war it also writes the change into the GroundBook,
// so the far player's PC can make the same change to its own ground. Recorded here, at the rules' callers, never inside Earth: the window paints soil onto the same Earth.
// A change the far side may not see yet (made where it doesn't watch, and not by its own bodies or works) is held back and let out once that side watches the place (ReleaseGround,
// twice a second after the eyes), as Pend does for the bugs' feet. Outside an online war nothing is recorded and nothing else changes. One thread (the step's own); nothing is made.
public sealed partial class BattleSim
{
    /// <summary>One change for the far side: let out now (its own, or where it watches), or held back.</summary>
    private void Record(in GroundOp op, Side whose)
    {
        if (_groundBook is not { } book || _online is not { } seat) return;
        if ((whose == seat.Far || FarWatches(op.X, op.Z)) && !(op.Kind == GroundOpKind.Settle && book.Held > 0 && book.WaitsForCrater(op))) book.Add(op); else book.Hold(op); // a slump waits for its held crater
    }

    /// <summary>The far side watches x, z now (its own eyes: ours, or the bugs').</summary>
    private bool FarWatches(float x, float z) => _w is { } w && _online is { } seat && (seat.Far == Side.Bugs ? w.BugSight : w.Sight).Watched(x, z);
    [Save.Made("a method, made once")] private Func<float, float, bool>? _farWatches;
    [Save.Made("a method, made once")] private Action<float, float, float>? _settledNote;

    /// <summary>Twice a second, after both sides' eyes: held changes the far side watches now are let out.</summary>
    private void ReleaseGround() { if (_groundBook is { Held: > 0 } book) book.Release(_farWatches ??= FarWatches); }

    /// <summary>A slump that waited, done now (Footing.Settle tells it): the far ground does it at the same point of its record.</summary>
    private void SettledNote(float x, float z, float reach) => Record(new GroundOp(GroundOpKind.Settle, x, z, reach), Side.Nobody);

    /// <summary>The ground record is listened for (the war went online) or not.</summary>
    private void ListenToGround(bool on) => _g.Settled = on ? _settledNote ??= SettledNote : null;

    /// <summary>A shell hole (Footing.Crater). whose: the side whose bodies or works made it; Nobody: a shell's or a blast's, seen only where watched.</summary>
    private void GroundCrater(float x, float z, float r, Side whose)
    {
        if (_w is not null) StripCratered(x, z, r); /* v0.3.10 (contract; v0310-strip): every hole, the bugs' too */
        if (_w is not null && whose != Side.Bugs) CraterNoted(x, z, r); // v0.3.5 (contract; v035-bugs, C16): the war's fresh craters (BattleSim.V035.cs); never the bugs' own holes, pits and mouths (v035-bugs)
        if (_groundBook is null) { _g.Crater(x, z, r); return; }
        var waiting = _field.Land?.SlumpsWaiting ?? 0; _g.Crater(x, z, r); var waited = (_field.Land?.SlumpsWaiting ?? 0) > waiting;
        Record(new GroundOp(GroundOpKind.Crater, x, z, r, 0, Flags: waited ? (byte)1 : (byte)0), whose);
    }
    private void GroundTrench(float x0, float z0, float x1, float z1, Side whose, bool bare = false) { _g.Trench(x0, z0, x1, z1, bare); Record(new GroundOp(GroundOpKind.Trench, x0, z0, x1, z1, Flags: bare ? (byte)1 : (byte)0), whose); } // v0.3.4 (v034-walls): Flags bit 0 bare (a wall's ditch: no timber; docs/ONLINE.md 12)
    private void GroundScoop(float x0, float z0, float x1, float z1, float by, bool cover, Side whose) { _g.Scoop(x0, z0, x1, z1, by, cover); if (by != 0) Record(new GroundOp(GroundOpKind.Scoop, x0, z0, x1, z1, by), whose); }
    private void GroundMound(float x, float z, float r, float height, Side whose) { BugsOnStrip(x, z, r, whose); _g.Mound(x, z, r, height); Record(new GroundOp(GroundOpKind.Mound, x, z, r, height), whose); }
    private void GroundSpiral(float x, float z, float yaw, float r, float depth, float turns, int steps, float under, Side whose)
    {
        BugsOnStrip(x, z, r, whose); _g.Spiral(x, z, yaw, r, depth, turns, steps, under); Record(new GroundOp(GroundOpKind.Spiral, x, z, yaw, r, depth, turns, steps, under), whose);
    }
    private void GroundFill(float x, float z, float r, Side whose, bool turf = false) { BugsOnStrip(x, z, r, whose); _g.Fill(x, z, r, turf); Record(new GroundOp(GroundOpKind.Fill, x, z, r, Flags: turf ? (byte)1 : (byte)0), whose); } // v0.3.3 (v033-hill): Flags bit 0 turf (docs/ONLINE.md 11)

    /// <summary>v0.3.10 (contract; v0310-strip): a piece of an airstrip, x0, z0 to x1, z1 and half metres to each side, levelled to a plane from height h0 to h1 (above sea level), its sides sloped over side metres (docs/ONLINE.md 16).</summary>
    private void GroundLevel(float x0, float z0, float x1, float z1, float half, float h0, float h1, float side, Side whose) { _g.Level(x0, z0, x1, z1, half, h0, h1, side); Record(new GroundOp(GroundOpKind.Level, x0, z0, x1, z1, half, h0, h1, side), whose); }

    /// <summary>v0310-strip: what bugs heap, fill or cut on an airstrip breaks it as a hole does.</summary>
    private void BugsOnStrip(float x, float z, float r, Side whose) { if (_w is not null && whose == Side.Bugs) StripCratered(x, z, r); }

    // Straight on the Earth, as the rules did before (no Footing heights to take again).
    private void GroundRut(Earth e, float x0, float z0, float x1, float z1, float half, Side whose) { e.Rut(x0, z0, x1, z1, half, fades: true); Record(new GroundOp(GroundOpKind.Rut, x0, z0, x1, z1, half, Flags: 1), whose); }
    private void GroundWear(Earth e, float x, float z, float r, float amount, bool fades, Side whose)
    {
        if (fades) e.Wear(x, z, r, amount, fades: true); else e.Wear(x, z, r, amount); Record(new GroundOp(GroundOpKind.Wear, x, z, r, amount, Flags: fades ? (byte)1 : (byte)0), whose);
    }
    private void GroundScorch(Earth e, float x, float z, float r, Side whose) { e.Scorch(x, z, r); Record(new GroundOp(GroundOpKind.Scorch, x, z, r), whose); }
    /// <summary>Feet (only the record: Treads presses the host's own ground, or waits with Pend).</summary>
    private void NoteTrample(float x, float z, float r, float amount, Side whose) { if (_groundBook is not null) Record(new GroundOp(GroundOpKind.Trample, x, z, r, amount), whose); }
}
