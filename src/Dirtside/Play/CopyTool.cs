using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (ui-build W4; plan B5 item 1, board q20): Copy and paste a group of our buildings. Ctrl+C (or the build menu's Copy) and a drag over our buildings copies them: every one of
/// ours standing or ordered in the box (never the ship, a pile or an ammo crate), lines with their length. The copy is then in hand as ghosts of the real buildings, each green, amber
/// or red as the rules answer for it; R and Shift+R turn the whole group a quarter; a click orders every green piece (red ones are left out), Shift+click keeps the copy in hand.
/// Ctrl+V takes the last copy again; a saved layout (<see cref="LayoutStore"/>) is taken the same way. The rules are asked only when the spot or the turn changes, a few pieces a frame.
/// No allocation per frame: fixed arrays, reused. It only asks the rules and gives orders.
/// </summary>
public sealed class CopyTool
{
    /// <summary>One piece of a copy: a kind (<see cref="BuildingInfo.Number"/>), its middle's offset from the copy's middle, its facing, and for a line its length (0: a building).</summary>
    public readonly record struct Piece(int Kind, float X, float Z, float Yaw, float Long);

    private static readonly Vector4 Can = new(0.30f, 0.85f, 0.30f, 1), Cannot = new(0.95f, 0.10f, 0.05f, 1), Waits = new(0.95f, 0.70f, 0.20f, 1), Box = new(0.55f, 0.85f, 1f, 1);
    private const int AskedAFrame = 24;
    private readonly Piece[] _hand = new Piece[Places.GhostHand.Most], _last = new Piece[Places.GhostHand.Most]; private int _handN, _lastN;
    private readonly BuildGuess[] _guess = new BuildGuess[Places.GhostHand.Most]; private readonly bool[] _asked = new bool[Places.GhostHand.Most]; private int _askNext;
    private readonly BuildingNow[] _all = new BuildingNow[IWar.MostBuildings + 64]; private readonly UndoRing.Spot[] _spots = new UndoRing.Spot[Places.GhostHand.Most];
    private Vector2? _from, _here, _at; private int _turns; private Vector4 _key = new(float.NaN);
    /// <summary>A drag over our buildings is awaited or on (the copy box).</summary>
    public bool Boxing { get; private set; }
    /// <summary>A copy is in hand.</summary>
    public bool Holding => _handN > 0;
    public bool Active => Boxing || Holding;
    /// <summary>What is in hand now (for saving it as a layout, and the tests).</summary>
    public ReadOnlySpan<Piece> InHand => _hand.AsSpan(0, _handN);
    /// <summary>For the tests: the rules' answer for each piece, as last asked.</summary>
    public ReadOnlySpan<BuildGuess> Guesses => _guess.AsSpan(0, _handN);

    /// <summary>Ctrl+C or the Copy button: the next drag copies.</summary>
    public void StartBox() { Boxing = true; _from = null; Drop(); }
    /// <summary>Ctrl+V: the last copy in hand again. False: nothing was copied yet.</summary>
    public bool TakeLast() { if (_lastN == 0) return false; Boxing = false; Take(_last.AsSpan(0, _lastN)); return true; }
    /// <summary>A copy in hand (a saved layout): as many pieces as fit.</summary>
    public void Take(ReadOnlySpan<Piece> pieces) { Boxing = false; _handN = Math.Min(pieces.Length, _hand.Length); pieces[.._handN].CopyTo(_hand); _turns = 0; Forget(); }
    /// <summary>Puts the copy down, or ends the box.</summary>
    public void Drop() { _handN = 0; _at = null; Forget(); }
    public void End() { Boxing = false; _from = null; Drop(); }
    private void Forget() { _key = new(float.NaN); _askNext = 0; Array.Clear(_asked); }

    /// <summary>One frame. team: the Engineers (or Construction Vehicle) in hand, or -1. False: the tool ends (right click or Esc with nothing begun).</summary>
    public bool Update(PlayContext c, PlayInput input, IReadOnlyList<BuildingInfo> kinds, int team, float grid, UndoRing undo, Action<string> say)
    {
        if (c.War is not { } war || c.BugsPlayed) { End(); return false; } // v0.2.1: the humans' tool
        if (input.Take("Escape") || input.RightPressed && !input.OverPanel) { input.RightPressed = false; if (_from is not null) { _from = null; return true; } End(); return false; }
        var ground = input.OverPanel ? null : c.Ground(input.Mouse);
        if (Boxing)
        {
            _here = ground ?? _here; if (input.LeftPressed && ground is { } a) { input.LeftPressed = false; _from = a; }
            if (input.LeftGone) _from = null; /* v0.3.10: taken away, not let go */ if (_from is { } f && input.LeftReleased) { input.LeftReleased = false; _from = null; var n = Copy(war, kinds, f, _here ?? f, Most(c)); Boxing = false; say(n == 0 ? "Nothing of ours there" : $"Copied: {n}"); if (n > 0) c.Deeds.Did("copy"); }
            if (input.LeftDown) input.LeftDown = false; return true;
        }
        if (_handN == 0) return false;
        if (!input.Ctrl && input.Take("R")) { _turns = (_turns + (input.Shift ? 3 : 1)) & 3; } // a quarter on, Shift+R back
        if (ground is { } g) _at = grid > 0 ? new Vector2(MathF.Round(g.X / grid) * grid, MathF.Round(g.Y / grid) * grid) : g;
        if (_at is { } here) Ask(war, kinds, here);
        if (input.LeftPressed && !input.OverPanel && _at is { } at)
        {
            input.LeftPressed = false; var n = Paste(c, war, kinds, at, team, undo); say(n == 0 ? "Nothing fits here" : n < _handN ? $"Placed {n} of {_handN}" : $"Placed {n}"); if (n > 0) c.Deeds.Did("paste");
            if (!input.Shift) Drop();
        }
        if (input.LeftReleased) input.LeftReleased = false; if (input.LeftDown) input.LeftDown = false;
        return true;
    }

    private static int Most(PlayContext c) => Math.Clamp(c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Builders.CopyMost : 200, 1, Places.GhostHand.Most);

    /// <summary>Copies our buildings in the box a to b (standing or ordered; never the ship, piles or ammo crates). The copy's middle is the box's. Returns how many were copied.</summary>
    public int Copy(IWar war, IReadOnlyList<BuildingInfo> kinds, Vector2 a, Vector2 b, int most)
    {
        float lx = MathF.Min(a.X, b.X), hx = MathF.Max(a.X, b.X), lz = MathF.Min(a.Y, b.Y), hz = MathF.Max(a.Y, b.Y); var mid = new Vector2((lx + hx) / 2, (lz + hz) / 2);
        var n = war.CopyBuildings(_all); var k = 0; most = Math.Min(most, _hand.Length);
        for (var i = 0; i < n && k < most; i++)
        {
            ref var s = ref _all[i]; if (s.Side != Side.Humans || s.Ruin || s.Doomed || (uint)s.Kind >= (uint)kinds.Count || s.X < lx || s.X > hx || s.Z < lz || s.Z > hz) continue;
            var kind = kinds[s.Kind]; if (!kind.CanBuild || kind.Side != Side.Humans || kind.Does is Purpose.Headquarters or Purpose.Crate or Purpose.Pile or Purpose.Airstrip /* v0.3.10 (v0310-hand): drawn by StripDraw only, never Build */ or Purpose.Hangar /* stands only beside its strip */) continue;
            _hand[k++] = new Piece(s.Kind, s.X - mid.X, s.Z - mid.Y, s.Yaw, s.Long);
        }
        _handN = k; _turns = 0; Forget(); if (k > 0) { _hand.AsSpan(0, k).CopyTo(_last); _lastN = k; } return k;
    }

    /// <summary>Where piece i stands with the copy's middle at <paramref name="at"/> and its quarter turns: its middle, its facing, and the order that builds it.</summary>
    public Order OrderOf(int i, Vector2 at) => OrderOf(_hand[i], at, _turns);
    private static Order OrderOf(in Piece p, Vector2 at, int turns)
    {
        var t = turns * MathF.PI / 2; var (sin, cos) = MathF.SinCos(t); var mid = at + new Vector2(p.X * cos + p.Z * sin, -p.X * sin + p.Z * cos); var yaw = p.Yaw + t; var f = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
        if (p.Long > 0) { var e = f * (p.Long / 2); return new Order(OrderKind.Build, -1, mid.X - e.X, mid.Y - e.Y, mid.X + e.X, mid.Y + e.Y, p.Kind); }
        return new Order(OrderKind.Build, -1, mid.X, mid.Y, mid.X + f.X * 10, mid.Y + f.Y * 10, p.Kind);
    }

    /// <summary>The rules' answer for each piece, asked again only when the spot or the turn changed, a few pieces a frame (those not yet asked are drawn amber).</summary>
    private void Ask(IWar war, IReadOnlyList<BuildingInfo> kinds, Vector2 at)
    {
        var key = new Vector4(at, _turns, _handN); if (key != _key) { _key = key; _askNext = 0; Array.Clear(_asked, 0, _handN); }
        for (var m = 0; m < AskedAFrame && _askNext < _handN; m++, _askNext++) { _guess[_askNext] = war.CanBuild(OrderOf(_askNext, at)); _asked[_askNext] = true; }
    }

    /// <summary>Orders every green piece at <paramref name="at"/> (red ones are left out), each queued after the one before for the team in hand; one undo step for all. Returns how many.</summary>
    public int Paste(PlayContext c, IWar war, IReadOnlyList<BuildingInfo> kinds, Vector2 at, int team, UndoRing undo)
    {
        if (new Vector4(at, _turns, _handN) != _key) { _key = new Vector4(at, _turns, _handN); _askNext = 0; Array.Clear(_asked, 0, _handN); }
        var n = 0;
        for (var i = 0; i < _handN; i++)
        {
            if (!_asked[i]) { _guess[i] = war.CanBuild(OrderOf(i, at)); _asked[i] = true; } if (!_guess[i].Can) continue;
            var o = OrderOf(i, at); c.Battle.Give(o with { Group = team, Then = n > 0 }); _spots[n++] = new UndoRing.Spot(o.What, (o.X + o.ToX) / 2, (o.Z + o.ToZ) / 2, _hand[i].Long > 0);
        }
        _askNext = _handN; if (n > 0) undo.Placed(_spots.AsSpan(0, n)); _key = new(float.NaN); return n; // asked again next frame: what was just ordered stands there now
    }

    /// <summary>The copy box, or the copy in hand as ghosts of the real buildings (green, amber, red) with their footprints on the ground.</summary>
    public void Draw(PlayContext c, IUi ui, IReadOnlyList<BuildingInfo> kinds)
    {
        if (Boxing)
        {
            if (_from is not { } f || _here is not { } h) return; Span<Vector2> q = [f, new(h.X, f.Y), h, new(f.X, h.Y)]; for (var j = 0; j < 4; j++) ui.Line(q[j], q[(j + 1) & 3], Box, 2.5f); return;
        }
        if (_handN == 0 || _at is not { } at) return;
        for (var i = 0; i < _handN; i++)
        {
            var o = OrderOf(i, at); var look = !_asked[i] ? Places.GhostHand.Look.Waiting : !_guess[i].Can ? Places.GhostHand.Look.Refused : !_guess[i].CanPay ? Places.GhostHand.Look.Waiting : Places.GhostHand.Look.Good;
            var ink = look == Places.GhostHand.Look.Refused ? Cannot : look == Places.GhostHand.Look.Waiting ? Waits : Can;
            if (_hand[i].Long > 0) { Places.GhostHand.Add(o.What, o.X, o.Z, o.ToX, o.ToZ, 0, look); ui.Line(new Vector2(o.X, o.Z), new Vector2(o.ToX, o.ToZ), ink, 3); continue; }
            var yaw = MathF.Atan2(o.ToX - o.X, o.ToZ - o.Z); Places.GhostHand.Add(o.What, o.X, o.Z, o.X, o.Z, yaw, look);
            if ((uint)o.What >= (uint)kinds.Count) continue; var k = kinds[o.What]; var fw = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)); var r = new Vector2(fw.Y, -fw.X); var p = new Vector2(o.X, o.Z);
            float w = MathF.Max(1, k.HalfWide), d = MathF.Max(1, k.HalfDeep); Span<Vector2> q = [p - r * w - fw * d, p + r * w - fw * d, p + r * w + fw * d, p - r * w + fw * d]; for (var j = 0; j < 4; j++) ui.Line(q[j], q[(j + 1) & 3], ink, 2);
        }
    }

    /// <summary>A copy's small plan seen from above, fitted in a square: each building its footprint, each line a stroke (the saved layouts' pictures).</summary>
    public static void Plan(IUi ui, Vector2 at, float size, ReadOnlySpan<Piece> pieces, IReadOnlyList<BuildingInfo> kinds)
    {
        ui.Box(at, new Vector2(size), new Vector4(0, 0, 0, 0.45f), 3); if (pieces.Length == 0) return; var reach = 1f;
        foreach (var p in pieces) { var k = (uint)p.Kind < (uint)kinds.Count ? kinds[p.Kind] : default; var r = p.Long > 0 ? p.Long / 2 : MathF.Max(k.HalfWide, k.HalfDeep); reach = MathF.Max(reach, MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Z)) + r); }
        var by = (size / 2 - 3) / reach; var mid = at + new Vector2(size / 2);
        foreach (var p in pieces)
        {
            var c = mid + new Vector2(p.X, -p.Z) * by; // north up
            if (p.Long > 0) { var f = new Vector2(MathF.Sin(p.Yaw), -MathF.Cos(p.Yaw)) * (p.Long / 2 * by); ui.Line2(c - f, c + f, Ui.Bone, 1.5f); continue; }
            var k = (uint)p.Kind < (uint)kinds.Count ? kinds[p.Kind] : default; var e = new Vector2(MathF.Max(1, k.HalfWide), MathF.Max(1, k.HalfDeep)) * by; e = new Vector2(MathF.Max(1.5f, e.X), MathF.Max(1.5f, e.Y));
            ui.Box(c - e, e * 2, Ui.Orange with { W = 0.85f }, 1);
        }
    }
}

/// <summary>
/// v0.1.2 (ui-build W4; plan B5 item 1): Ctrl+Z takes back the last placing (one click, one line piece, one whole paste) or the last Deconstruct box, as far back as war.json builders.undoMost.
/// The window never learns a building's Number from Give, so a step keeps each piece's kind and middle and finds it among our buildings when undone: only ours not yet begun (Built 0),
/// within half a metre (those already begun are left). A Deconstruct box is taken back with Unmark (marks on what has not begun to come down).
/// </summary>
public sealed class UndoRing
{
    /// <summary>A placed piece: its kind and its middle (a line's middle), and whether it is a line.</summary>
    public readonly record struct Spot(int Kind, float X, float Z, bool Line = false);
    private readonly List<(Spot[] Spots, Vector4 Box, bool Marks)> _steps = []; private readonly BuildingNow[] _all = new BuildingNow[IWar.MostBuildings + 64]; private readonly bool[] _used = new bool[IWar.MostBuildings + 64];
    /// <summary>How many steps may be taken back (war.json builders.undoMost).</summary>
    public int Most { get; set; } = 20;
    public int Count => _steps.Count;

    /// <summary>One placing (a click, a line piece, a paste): one step.</summary>
    public void Placed(ReadOnlySpan<Spot> spots) { if (spots.Length == 0) return; Push((spots.ToArray(), default, false)); }
    /// <summary>A Deconstruct box: one step.</summary>
    public void Marked(Vector2 a, Vector2 b) => Push(([], new Vector4(a, b.X, b.Y), true));
    private void Push((Spot[], Vector4, bool) step) { _steps.Add(step); while (_steps.Count > Math.Max(1, Most)) _steps.RemoveAt(0); }

    /// <summary>Takes back the newest step: Remove for each of its pieces not yet begun, or Unmark for a box. Returns how many orders were given (-1: nothing to undo).
    /// v0.3.4 (v034-hand, B22): side: whose pieces (the bug player's growings too; a burrow's den may sit up to 3 m from where it was asked, DigDen).</summary>
    public int Undo(IWar war, ICommanded battle, Side side = Side.Humans)
    {
        var near = side == Side.Bugs ? 9f : 0.25f;
        if (_steps.Count == 0) return -1; var (spots, box, marks) = _steps[^1]; _steps.RemoveAt(_steps.Count - 1);
        if (marks) { battle.Give(new Order(OrderKind.Unmark, -1, box.X, box.Y, box.Z, box.W)); return 1; }
        var n = war.CopyBuildings(_all); Array.Clear(_used, 0, n); var given = 0;
        foreach (var s in spots)
            for (var i = 0; i < n; i++)
            {
                ref var b = ref _all[i]; if (_used[i] || b.Kind != s.Kind || b.Side != side || b.Ruin || b.Built > 0 || (b.X - s.X) * (b.X - s.X) + (b.Z - s.Z) * (b.Z - s.Z) > near) continue;
                _used[i] = true; battle.Give(new Order(OrderKind.Remove, b.Number)); given++; break;
            }
        return given;
    }
}
