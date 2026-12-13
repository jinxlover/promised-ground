using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 3.1, 3.2, 3.5, 5.4, 5.5): what the calls that fly our own aircraft show. The slim row beside the tiles: with Strike in hand the eight loads, each with how many
// Sparrows have it hung or the seconds until one does; with Lift in hand, Land and Ropes. The aim on the ground before the click: the rules' own line, danger and answer. What Billygoats and Lifters Mach 1 were told, on the
// ground. Why a strike came to nothing, over its line. Draws only: the hands are in CommandsCalls.cs, the orders and questions in CallAim.Air.cs. No garbage in a frame: words are made when what they say changes.
public sealed partial class CallMarks
{
    private static Vector4 Amber => Palette.Warn with { W = 0.95f };
    private static readonly string[] Counts = [.. Enumerable.Range(0, 65).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture))], ReadyWords = [.. Enumerable.Range(0, 65).Select(n => n == 0 ? "None ready" : n + " ready")], Hangs = [.. Enumerable.Range(0, 256).Select(n => "Hanging, " + n + " s")];
    private static string Pick(string[] words, int n) => words[Math.Clamp(n, 0, words.Length - 1)];
    private int _rowOver = -1;

    // ---- The row beside the tiles

    private static float RowTall => MathF.Max(18, InterfaceData.Now.Calls.Row);
    private static float RowWide => MathF.Max(60, InterfaceData.Now.Calls.RowWide);
    /// <summary>The k-th of the row: in a column beside the last tile, from the small map's top; a second column where the map is too small for all.</summary>
    private static Vector2 RowAt(CallAim aim, int k)
    {
        var fit = Math.Max(1, (int)((aim.MapSize.Y + 2) / (RowTall + 2))); return new Vector2(CellAt(aim, Shown(aim) - 1).X + CellWide + 8 + k / fit * (RowWide + 4), aim.MapAt.Y + k % fit * (RowTall + 2));
    }

    /// <summary>The mouse on the row. True: it is, and nothing behind it answers.</summary>
    private bool RowHit(PlayInput input, CallAim aim)
    {
        _rowOver = -1; var size = new Vector2(RowWide, RowTall);
        for (var k = 0; k < aim.Choices; k++)
        {
            var at = RowAt(aim, k); if (input.Mouse.X < at.X || input.Mouse.Y < at.Y || input.Mouse.X >= at.X + size.X || input.Mouse.Y >= at.Y + size.Y + 2) continue; _rowOver = k; input.OverPanel = true; if (input.LeftPressed) { aim.Pick(k + 1); input.LeftPressed = input.LeftReleased = false; } return true;
        }
        return false;
    }

    private void Row(PlayContext c, IUi ui, CallAim aim)
    {
        var n = aim.Choices; if (n == 0 || aim.InHand is not (>= 0 and var place)) return; ref readonly var info = ref aim.Infos[place]; var strike = info.Kind == CallKind.Strike; var size = new Vector2(RowWide, RowTall); var measure = ui is Ui u ? u.Measurer : null;
        for (var k = 0; k < n; k++)
        {
            var at = RowAt(aim, k); var load = (CraftLoad)(k + 1); var on = strike ? aim.Load == load : aim.Ropes == (k == 1); c.Labels.Keep(at, size); if (on) ui.Box(at - new Vector2(2), size + new Vector2(4), Orange, 3); ui.Box(at, size, k == _rowOver ? Dark with { W = 0.95f } : Dark, 3);
            var can = true; var state = ""; var ink = Bone; var lack = strike && c.War is { } war ? StripBook.Of(c).Needs(c, war, load) : null; // not known yet: the research it needs stands in the place of its name
            if (strike && load == CraftLoad.Ship)
            {
                if (aim.HasShip) { can = aim.Ship.Why == ""; state = aim.Ship.Left > 0 ? Clock(aim.Ship.Left) : can ? "Ready" : ""; if (aim.Ship is { Left: > 0, Cooldown: > 0 } s) ui.Box(at, new Vector2(size.X * Math.Clamp(s.Left / s.Cooldown, 0, 1), size.Y), Shade, 0); }
            }
            else if (lack is not null) can = false;
            else if (strike) { var ready = info.ReadyWith(load); var hangs = info.HangsIn(load); can = ready > 0; state = ready > 0 ? Pick(Counts, ready) : hangs is > 0 and < 255 ? Clock(hangs) : "0"; if (!can) ink = hangs is > 0 and < 255 ? Amber : Ui.Dim; }
            ui.TextAt(at + new Vector2(5, size.Y / 2 - 8), KeyNumbers[k], Orange, 13); ui.Icon(strike ? CallAim.LoadIcon(load) : k == 0 ? "lift.land" : "lift.ropes", at + new Vector2(17, 2), size.Y - 4, can ? null : Grey);
            var name = lack ?? (strike ? CallAim.LoadName(c, load) : k == 0 ? "Land" : "Ropes"); var letters = lack is null ? 13 : Math.Clamp(13 * (size.X - 23 - size.Y) / MathF.Max(1, measure?.Invoke(lack, 13) ?? lack.Length * 7), 9, 13);
            ui.TextAt(at + new Vector2(17 + size.Y, size.Y / 2 - letters * 0.62f), name, can ? Bone : Ui.Dim, letters);
            if (state != "") ui.TextAt(at + new Vector2(size.X - 6 - (measure?.Invoke(state, 13) ?? state.Length * 7), size.Y / 2 - 8), state, can ? ink : ink == Bone ? Ui.Dim : ink, 13); if (strike) ui.Hint(at, size, LoadTip(c, info, aim, load, lack));
        }
    }

    private readonly string[] _loadTips = new string[9]; private readonly int[] _loadKeys = new int[9];
    /// <summary>A load's tip: its name, the ship's price for the ship's run, and how it stands. Made again only when that changes.</summary>
    private string LoadTip(PlayContext c, in CallInfo info, CallAim aim, CraftLoad load, string? lack)
    {
        var ship = load == CraftLoad.Ship; var ready = info.ReadyWith(load); var hangs = info.HangsIn(load); var left = ship && aim.HasShip ? (int)MathF.Ceiling(aim.Ship.Left) : 0; var why = ship && aim.HasShip ? aim.Ship.Why : ""; var k = (int)load;
        var key = HashCode.Combine(ready, hangs, left, why, aim.HasShip, lack); if (_loadTips[k] is { } had && _loadKeys[k] == key) return had; _loadKeys[k] = key; var name = CallAim.LoadName(c, load);
        if (lack is not null) return _loadTips[k] = name + "\n" + lack; if (!ship) return _loadTips[k] = name + "\n" + (ready > 0 ? Pick(ReadyWords, ready) : hangs is > 0 and < 255 ? Pick(Hangs, hangs) : Pick(ReadyWords, 0));
        return _loadTips[k] = !aim.HasShip ? name : $"{name}\n{Fallback.Price(aim.Ship.Cost)}\n{(why != "" && left <= 0 ? why : left > 0 ? "Ready in " + Clock(left) : "Ready")}";
    }

    /// <summary>Under the Strike tile, where the others have their price: how many are ready with what is picked, or how long until one is. The loads were paid for when they were hung.</summary>
    private static string StrikeWords(CallAim aim, in CallInfo info)
    {
        var load = aim.Holds(CallKind.Strike) ? aim.Load : CraftLoad.Crew; if (load == CraftLoad.Ship) return !aim.HasShip ? "" : aim.Ship.Left > 0 ? Clock(aim.Ship.Left) : aim.Ship.Why == "" ? "Ready" : aim.Ship.Why;
        return info.ReadyWith(load) is > 0 and var n ? Pick(ReadyWords, n) : info.HangsIn(load) is > 0 and < 255 and var s ? Pick(Hangs, s) : Pick(ReadyWords, 0);
    }

    // ---- The aim on the ground

    private readonly RocketMarkNow[] _rockets = new RocketMarkNow[16];
    private (int, CraftLoad) _comingFor = (-1, default); private string _coming = ""; private (CraftLoad, int) _hangsFor = (default, -1); private string _hangs = ""; private int _bugsFor = -1, _tripsFor = -1; private string _bugs = "", _trips = "";

    /// <summary>A Strike, Cover or Lift in hand over the ground: what the rules say would happen, drawn where it would. Ours in danger have red rings; a known Rocket bug that reaches there has its own ring, and the edge turns amber.</summary>
    private void AimAir(PlayContext c, IUi ui, IWar war, CallAim aim)
    {
        if (aim.At is not { } from) return; var g = aim.Ask(war, out var refused); var place = aim.InHand; if (place < 0) return; var kind = aim.Infos[place].Kind;
        if (CallAim.Unanswered(g)) { if (aim.Drawn) ui.Line(from, aim.To, White with { W = 0.5f }, 2); else ui.DashedRing(from, MathF.Max(2, c.Camera.ViewWidthMetres / 120), White with { W = 0.5f }, 2, 12); return; } // online: the answer is on its way
        AirPicture(c, ui, war, new Flight(kind, aim.Load, aim.Ropes, kind == CallKind.Lift && aim.SquadN == 0 && !aim.Others, kind == CallKind.Lift ? aim.SquadN : 0, "call.aim", ""), g, refused, from);
    }

    /// <summary>What is about to be flown: the call in hand, or what a sergeant asks for (RadioLine.cs). Load: the one picked (Crew: the rules' answer says which). Route: a supply route; Fetch: of so many squads in hand. Key: its
    /// label's; Head: a line over the others ("": none).</summary>
    private readonly record struct Flight(CallKind Kind, CraftLoad Load, bool Ropes, bool Route, int Fetch, string Key, string Head);

    /// <summary>The rules' answer, drawn where it would happen. from: the place asked for, while the answer has none.</summary>
    private void AirPicture(PlayContext c, IUi ui, IWar war, in Flight f, in CallGuess g, string refused, Vector2 from)
    {
        var aim = CallAim.Of(c); var kind = f.Kind; var lift = kind == CallKind.Lift; var mark = g.Mark; if (lift) mark = LiftPlace(c, mark.Wide > 0 ? mark.Mid : from, f.Ropes); var mid = mark.Wide > 0 ? mark.Mid : from; var half = mark.Along * (mark.Shape == MarkShape.Walk ? mark.Deep / 2 : 0); Vector2 a = mid - half, b = mid + half;
        var rocket = Rockets(ui, war, a, b); for (var k = 0; k < f.Fetch; k++) rocket |= Rockets(ui, war, aim.SquadsAt[k], aim.SquadsAt[k]); /* v0310-lift: it fetches them there */ var ink = !g.Can ? Grey : rocket ? Amber : Orange; Commands.CallMark(ui, mark, ink, 2.5f, false); if (lift) LiftSign(c, ui, mid, f.Ropes, ink);
        if (kind == CallKind.Strike)
        {
            if (g.Danger > 0) Commands.CallMark(ui, mark with { Grow = mark.Grow + g.Danger }, Red with { W = g.Ours > 0 ? 0.8f : 0.35f }, 1.5f, true); // how far it is dangerous to ours
            if (mark.Shape == MarkShape.Walk && mark.Deep > 0) { Arrow(ui, new CallNow { X = a.X, Z = a.Y, ToX = b.X, ToZ = b.Y }, ink); Coming(c, ui, a, mark.Along, g.Sparrows, ink); }
        }
        for (var k = 0; k < f.Fetch; k++) ui.Line(aim.SquadsAt[k], mid, White with { W = 0.3f }, 1.5f);
        Circles(c, ui, g, kind == CallKind.Strike);
        // the words, in one label over the middle
        string say1, say2 = "", say3 = "", say4 = refused != "" && g.Can ? refused : ""; var ink1 = White; if (g.Can) say1 = Commands.AimWords(g.Seconds, true, false); else { say1 = g.Why; ink1 = Red; }
        if (kind == CallKind.Strike)
        {
            aim.Info(kind, out var info); var load = f.Load != CraftLoad.Crew ? f.Load : g.Load; var waits = load is not (CraftLoad.Crew or CraftLoad.Ship) && info.ReadyWith(load) == 0 && info.HangsIn(load) is > 0 and < 255 ? info.HangsIn(load) : 0;
            say2 = waits > 0 ? HangsWords(c, load, waits) : ComingWords(c, load == CraftLoad.Ship ? 0 : g.Sparrows, load);
            if (g.Enemies > 0) { if (_bugsFor != g.Enemies) { _bugsFor = g.Enemies; _bugs = g.Enemies == 1 ? "1 bug" : $"{g.Enemies} bugs"; } say3 = _bugs; }
        }
        else if (lift) { if (f.Route) { say2 = "Supply route"; if (f.Ropes) say3 = "Crates only"; } else if (g.Trips > 1) { if (_tripsFor != g.Trips) { _tripsFor = g.Trips; _trips = $"{g.Trips} trips"; } say2 = _trips; } }
        var ours = kind == CallKind.Strike && g.Ours > 0 && (g.Can || g.Why != CallAim.OursThere /* a request says so itself */) ? Commands.AimWords(0, true, true) : ""; if (ui is not Ui { Project: { } project } w || !project(mid, 3, out var spot) || spot.X < -50 || spot.Y < -20 || spot.X > w.Size.X + 50 || spot.Y > w.Size.Y + 50) return;
        Span<LabelLine> lines = [new LabelLine(f.Head, White, 14), new LabelLine(say1, ink1, 16), new LabelLine(ours, Red, 15), new LabelLine(say2, White, 14), new LabelLine(say3, White, 14), new LabelLine(say4, Amber, 14), new LabelLine(rocket ? "Rocket bug" : "", Amber, 14)]; c.Labels.Say(f.Key, spot, Labels.Chosen, lines);
    }

    /// <summary>The man who would point it out, and ours in danger: the rules' own count, so the two never disagree.</summary>
    private void Circles(PlayContext c, IUi ui, in CallGuess g, bool strike)
    {
        if (g.Marker < 0 && g.Ours <= 0) return; foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans || b.Act == Act.Dead) continue; var p = new Vector2((float)b.X, (float)b.Z); var points = b.Id == g.Marker; if (!points && !(strike && g.Ours > 0 && g.Mark.Holds(p, g.Danger))) continue; var r = points ? 1.1f + 0.3f * MathF.Sin(_clock * 6) : 0.7f; ui.DashedRing(p, r, points ? White : Red, 2.5f, 12);
            if (ui is Ui { Project: { } project } && project(p, 0.1f, out var q)) { var wide = new Vector2(r * ui.Size.X / MathF.Max(1, c.Camera.ViewWidthMetres) + 3); c.Labels.Hush(q - wide, 2 * wide); } // no man's words over a ring
        }
    }

    /// <summary>A small arrowhead for each Sparrow that comes, one behind the other before the line's start.</summary>
    private static void Coming(PlayContext c, IUi ui, Vector2 start, Vector2 along, int many, Vector4 ink)
    {
        var d = MathF.Max(4, c.Camera.ViewWidthMetres / 90); var side = new Vector2(-along.Y, along.X) * d * 0.6f; for (var k = 0; k < Math.Min(many, 8); k++) { var tip = start - along * (d * (1 + 1.3f * k)); ui.Line(tip, tip - along * d + side, ink, 2.5f); ui.Line(tip, tip - along * d - side, ink, 2.5f); }
    }
    private string ComingWords(PlayContext c, int many, CraftLoad load)
    {
        if (_comingFor == (many, load)) return _coming; _comingFor = (many, load); var name = load == CraftLoad.Crew ? "" : CallAim.LoadName(c, load); var who = many <= 0 ? "" : many == 1 ? "1 Sparrow" : $"{many} Sparrows"; return _coming = who == "" ? name : name == "" ? who : who + ": " + name;
    }
    /// <summary>"Hanging fire bombs, 25 s".</summary>
    private string HangsWords(PlayContext c, CraftLoad load, int seconds) { if (_hangsFor == (load, seconds)) return _hangs; _hangsFor = (load, seconds); return _hangs = $"Hanging {CallAim.LoadName(c, load).ToLowerInvariant()}, {seconds} s"; }

    /// <summary>Known Rocket bugs whose missiles reach this line: each with its dashed ring. True: there is one.</summary>
    private bool Rockets(IUi ui, IWar war, Vector2 a, Vector2 b)
    {
        var n = war.CopyRocketMarks(_rockets); var near = false; for (var k = 0; k < n; k++) { ref readonly var m = ref _rockets[k]; var at = new Vector2(m.X, m.Z); var d = b - a; var t = d.LengthSquared() > 1e-6f ? Math.Clamp(Vector2.Dot(at - a, d) / d.LengthSquared(), 0, 1) : 0; if (Vector2.Distance(at, a + d * t) > m.Ring) continue; near = true; ui.DashedRing(at, m.Ring, Red with { W = 0.7f }, 2, 96); } return near;
    }

    // ---- Where a Lifter Mach 1 comes down, or hangs

    /// <summary>Land: the square it needs. Ropes: the hole it needs.</summary>
    public static LandMark LiftPlace(PlayContext c, Vector2 at, bool ropes) { var d = CallAim.Lifting(c); return ropes ? new LandMark(at, new Vector2(0, 1), d.Hole, d.Hole, 0, MarkShape.Disc) : new LandMark(at, new Vector2(0, 1), d.Square, d.Square, 0, MarkShape.Block); }
    /// <summary>In it: a cross where it stands; four dots where the ropes hang. From far off, when it is too small to see, a ring round it.</summary>
    private static void LiftSign(PlayContext c, IUi ui, Vector2 at, bool ropes, Vector4 ink)
    {
        var d = CallAim.Lifting(c); if (ropes) { var r = d.Hole / 4; for (var k = 0; k < 4; k++) ui.DashedRing(at + new Vector2(k is 0 or 3 ? r : -r, k < 2 ? r : -r), 0.35f, ink, 3, 6); } else { var r = d.Square / 4; ui.Line(at - new Vector2(r, 0), at + new Vector2(r, 0), ink, 2); ui.Line(at - new Vector2(0, r), at + new Vector2(0, r), ink, 2); }
        var least = c.Camera.ViewWidthMetres / 100; if (d.Square / 2 < least) ui.DashedRing(at, least, ink, 2, ropes ? 8 : 16);
    }

    // ---- What our aircraft were told, on the ground

    private static readonly string[] NoteKeys = ["call.note0", "call.note1", "call.note2", "call.note3", "call.note4", "call.note5", "call.note6", "call.note7"];

    /// <summary>The circle a Billygoat covers, where a Lifter Mach 1 goes, both ends of a route: faint, so they can be found again. Over a line flown for nothing: why.</summary>
    private void Told(PlayContext c, IUi ui, IWar war)
    {
        var book = AirBook.Of(c); var faint = Orange with { W = Math.Clamp(InterfaceData.Now.Calls.Standing, 0.1f, 1) };
        foreach (ref readonly var a in book.Craft(war))
        {
            var at = new Vector2(a.TaskX, a.TaskZ); switch (a.Task)
            {
                case CraftTask.CircleAt or CraftTask.CircleOver: ui.DashedRing(at, MathF.Max(5, a.TaskReach), faint, 2, 64); break;
                case CraftTask.Lift or CraftTask.Wounded: { var end = AirBook.End(a); Commands.CallMark(ui, LiftPlace(c, end, a.Ropes), faint, 2, false); LiftSign(c, ui, end, a.Ropes, faint); break; }
                case CraftTask.Route: { var end = AirBook.End(a); Commands.CallMark(ui, LiftPlace(c, end, a.Ropes), faint, 2, false); LiftSign(c, ui, end, a.Ropes, faint); if (end != at) ui.Line(at, end, faint with { W = faint.W * 0.6f }, 1.5f); break; }
            }
        }
        var notes = book.Notes; for (var k = 0; k < notes.Length; k++) if (notes[k].Until > war.Tick && notes[k].Call != 0) c.Labels.Say(ui, NoteKeys[k], notes[k].At, 3, Labels.Trouble, BattleSim.CraftWord(notes[k].Why), Amber, 15);
    }

    // ---- The aim on a map, in words: over the row (the small map), or in the big map's corner (WarMap.Calls.cs)

    private static (bool Can, string Why, int Seconds, bool Ours) _mapFor; private static string _mapSaid = "";
    public static string MapWords(in CallGuess g, bool strike)
    {
        var now = (g.Can, g.Why ?? "", (int)MathF.Round(Math.Clamp(float.IsFinite(g.Seconds) ? g.Seconds : 0, 0, 9999)), strike && g.Ours > 0); if (now == _mapFor && _mapSaid != "") return _mapSaid; _mapFor = now; return _mapSaid = CallAim.Unanswered(g) ? "" : !g.Can ? now.Item2 : now.Item4 ? CallAim.OursThere : now.Item3 + " s";
    }
    private void MapLine(PlayContext c, IUi ui, IWar war, CallAim aim)
    {
        if (aim.OnMap is not { } at || aim.InHand is not (>= 0 and var place)) return; var strike = aim.Infos[place].Kind == CallKind.Strike; var g = aim.Ask(war, at, at, -1, out _); var words = MapWords(g, strike); if (words == "") return;
        var spot = new Vector2(CellAt(aim, Shown(aim) - 1).X + CellWide + 8, aim.MapAt.Y - 22); c.Labels.KeepWords(ui, spot, words, 15); ui.TextAt(spot, words, g.Can && !(strike && g.Ours > 0) ? White : Red, 15);
    }
}
