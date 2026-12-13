using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 4.7): an airstrip's own panel. The strip as a bar, home end left, a cell for each piece: pale when laid, filling while it is worked on, dark with a red edge where
// there is a hole (amber fills it while it is mended), a red spot over a piece whose crossing lamp is red. Under it what it can carry, how long it is, what stops it, and three buttons: Longer takes the Airstrip in hand,
// Deconstruct (grey while a hangar stands beside it), Cancel before any ground was levelled. Under them Keep up: 0, 1 or 2 Sparrows that circle over the ship (the rules: BattleSim.War.CraftKeep.cs). Then the bays of every hangar beside it (WarPanels.Hangar.cs).
// Everything is asked of the rules; the words are made only when what they say changes.
public sealed partial class WarPanels
{
    private static readonly Vector4 StripBack = new(0.02f, 0.02f, 0.022f, 0.95f), StripEarth = new(0.30f, 0.20f, 0.11f, 1), StripStone = new(0.34f, 0.33f, 0.31f, 1), StripPlate = new(0.70f, 0.67f, 0.58f, 1);
    private (int Number, StripState State, int Done, int Long, int Whole, int Holes, int Teams) _stripKey = (-1, 0, 0, 0, 0, 0, 0); private string _stripState = "", _stripLong = "", _stripHoles = "", _stripTeams = "", _stripLeft = "", _stripLeftOf = "";

    private void Airstrip(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        var book = StripBook.Of(c); if (!book.Find(_war!, b.Number, out var s)) return; var a = StripBook.Numbers(c); var n = StripBook.Pieces(s); var holes = BitOperations.PopCount(s.Broken | s.RightHoles | s.LeftHoles); var done = WarBar.Done(b.Built);
        var key = (s.Number, s.State, done, (int)MathF.Round(StripBook.Long(s)), (int)MathF.Round(s.Longest), holes, b.Teams);
        if (key != _stripKey)
        {
            _stripKey = key; _stripState = done < 100 && s.State != StripState.Broken ? $"{StripBook.State(s)}, {done}%" : StripBook.State(s); _stripLong = key.Item5 > 0 && key.Item5 != key.Item4 ? $"{key.Item4} m, {key.Item5} m whole" : $"{key.Item4} m";
            _stripHoles = holes == 0 ? "" : holes == 1 ? "1 piece to mend" : $"{holes} pieces to mend"; _stripTeams = b.Teams <= 0 ? "" : b.Teams == 1 ? "Engineers: 1 squad" : $"Engineers: {b.Teams} squads";
        }
        if (ui is Ui u) StripBar(u, s, n, a); ui.Text(_stripState, s.State == StripState.Broken ? Red : done < 100 ? Amber : Green, 15); var left = WarLabels.Left(b.Built, b.Gain); if (!ReferenceEquals(left, _stripLeftOf)) { _stripLeftOf = left; _stripLeft = left.Length > 2 ? char.ToUpperInvariant(left[2]) + left[3..] : ""; } if (_stripLeft != "") ui.Text(_stripLeft, Ui.Dim, 13); // "About 3 min"
        ui.Text(_stripLong, Ui.Bone, 14); if (_stripHoles != "") ui.Text(_stripHoles, Amber, 14); if (b.Why != "") ui.Text(b.Why, Amber, 14); if (StripBook.Says(s.Says) is { Length: > 0 } says && says != _stripState) ui.Text(says, Red, 14); if (_stripTeams != "") ui.Text(_stripTeams, Ui.Bone, 14);
        ui.Space(4); ui.Call("strip.longer"); if (ui.Button("Longer", 140, k.Locked != "" ? NeedsResearch : b.Doomed ? "That is coming down" : null)) { c.Planning = k.Number; c.Deeds.Did("strip longer button"); } // the Airstrip in hand: its ends are ringed, a press on one draws on from there (StripTool.cs)
        ui.SameLine(); ui.Call("building.remove"); var keep = b.Doomed; var outline = true; var free = false; // several in hand: Cancel only where none has any ground levelled; grey only where a hangar stands beside every one
        foreach (var one in Chosen(c)) { if (!_war!.Building(one, out var it) || it.Ruin) continue; if (!book.Find(_war, one, out var o) || (o.Levelled | o.Laid | o.Broken) != 0) outline = false; if (!book.Held(_war, one)) free = true; }
        if (ui.Button(keep ? "Keep it" : outline ? "Cancel" : "Deconstruct", 140, !keep && !free ? book.WhyHeld(_war!, Chosen(c)) : null)) { foreach (var one in Chosen(c)) if ((keep || !book.Held(_war!, one)) && _war!.Building(one, out var at) && !at.Ruin) c.Battle.Give(new Order(OrderKind.Deconstruct, one, at.X, at.Z, at.X, at.Z, Then: keep)); c.Deeds.Did(keep ? "keep" : "deconstruct"); book.Stale(); if (outline && !keep) c.ChosenBuilding = -1; }
        if (b.Doomed) ui.Text("Marked for Deconstruct", Ui.Dim, 13);
        KeepUp(c, ui, s); StripHangars(c, ui, b.Number);
    }

    private static readonly string[] CirclingWords = [.. Enumerable.Range(0, 17).Select(n => n == 0 ? "None circling" : n + " circling")]; private float _keepCoalOf = -1; private string _keepCoal = "";
    /// <summary>How many Sparrows of this strip circle over the ship until a line is drawn: 0 to craft.keepMost, the one asked for lit. Beside its name how many do now, or that the coal is short; at 0 what it costs. With a finished hangar
    /// beside the strip, and as long as any is asked for. Several strips in hand: each is told.</summary>
    private void KeepUp(PlayContext c, IUi ui, in StripNow s)
    {
        var book = StripBook.Of(c); book.Ready(_war!, s.Number, out var any); if (!any && s.KeepUp == 0) return; var look = StripBook.CraftNumbers(c); var up = 0; var noCoal = false; var planes = AirBook.Of(c).Craft(_war!);
        foreach (ref readonly var h in book.Hangars(_war!)) if (h.Strip == s.Number) for (var bay = 0; bay < 2; bay++)
        {
            var y = bay == 0 ? h.Left : h.Right; if (y.Craft < 0 || y.Kind != CraftKind.Sparrow) continue; foreach (ref readonly var a in planes) if (a.Number == y.Craft) { if (a.Task == CraftTask.KeptUp && a.Doing > CraftDoing.Rolling) up++; else if (y.State != BayState.Out && a.Why == CraftWhy.NoCoal) noCoal = true; break; }
        }
        if (_keepCoalOf != look.KeepCoal) { _keepCoalOf = look.KeepCoal; _keepCoal = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{look.KeepCoal:0.#} coal a minute each"); }
        ui.Space(6); var none = s.KeepUp == 0 && up == 0; Line(ui, "Keep up", none ? _keepCoal : noCoal && up < s.KeepUp ? Dirtside.Sim.Battle.BattleSim.CraftWord(CraftWhy.NoCoal) : CirclingWords[Math.Min(up, CirclingWords.Length - 1)], none ? Ui.Dim : noCoal && up < s.KeepUp ? Amber : Ui.Bone, "craft.keep_up");
        for (var n = 0; n <= Math.Clamp(look.KeepMost, 1, 8); n++)
        {
            if (n > 0) ui.SameLine(); ui.Call(KeepIds[n]); if (!(ui is Ui u ? u.Button(Count3(n), 36, s.KeepUp == n) : ui.Button(Count3(n), 36))) continue;
            foreach (var one in Chosen(c)) if (book.Find(_war!, one, out _)) c.Battle.Give(new Order(OrderKind.CraftDo, one, What: (int)CraftJob.KeepUp, Dir: (byte)n)); c.Deeds.Did("keep up"); book.Stale(); AirBook.Of(c).Stale();
        }
    }
    private static readonly string[] KeepIds = [.. Enumerable.Range(0, 9).Select(n => "strip.keep." + n)];

    /// <summary>The strip as a bar in the open panel, one cell a piece, the home end left.</summary>
    private static void StripBar(Ui u, in StripNow s, int n, Dirtside.Sim.Battle.BattleData.AirstripData a)
    {
        var tall = MathF.Max(10, InterfaceData.Now.Airstrip.Bar); var spot = u.Reserve(MathF.Max(60, u.Room), tall + 14); var each = spot.Size.X / n; var gap = MathF.Min(1.5f, each * 0.15f); var top = spot.At + new Vector2(0, 6);
        for (var p = 0; p < n; p++)
        {
            var at = top + new Vector2(p * each, 0); var size = new Vector2(MathF.Max(1, each - gap), tall); var bit = 1u << p; var (stage, part) = s.Piece(p); u.Box(at, size, StripBack, 0);
            if ((s.Broken & bit) != 0) { u.Box(at + new Vector2(0, tall * (1 - part)), new Vector2(size.X, tall * part), Amber with { W = 0.6f }, 0); u.Box(at, new Vector2(size.X, 2), Red, 0); u.Box(at + new Vector2(0, tall - 2), new Vector2(size.X, 2), Red, 0); }
            else if ((s.Laid & bit) != 0) u.Box(at, size, StripPlate, 0);
            else { var under = stage switch { 2 => StripStone, 1 => StripEarth, _ => default }; if (under.W > 0) u.Box(at, size, under, 0); if (part > 0) u.Box(at + new Vector2(0, tall * (1 - part)), new Vector2(size.X, tall * part), stage switch { 2 => StripPlate, 1 => StripStone, _ => StripEarth }, 0); }
            if ((s.RedPieces & bit) != 0) u.Box(at + new Vector2(size.X / 2 - 2, -6), new Vector2(4), Red, 2);
        }
        var piece = MathF.Max(1, s.PieceLong); Mark(a.Light, Ui.Dim); Mark(a.Full, Ui.Bone); u.Box(top + new Vector2(-2, -2), new Vector2(2, tall + 4), Ui.Orange, 0); // a tick under the bar where light loads and full loads begin; the home end's edge
        void Mark(float metres, Vector4 ink) { var x = metres / piece * each; if (x <= spot.Size.X + 1) u.Box(top + new Vector2(x - 1, tall + 1), new Vector2(2, 5), ink, 0); }
    }
}
