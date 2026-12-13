using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90): F12 Thoughts for an aircraft, in Spectate too: point at it and read what it was told, what it does about it, why it goes home or waits, what is done to it in its bay, and what it has left. What
// lies under the mouse is looked for here, as an aircraft is no body (PlayContext.Pick).
public sealed partial class DevPart
{
    private readonly CraftView[] _planes = new CraftView[64]; private bool _pointing; private int _planeWas; private CraftThought _planeMind;

    /// <summary>The aircraft whose hull is under the mouse, before anybody else there: those aboard are bodies too. True: its readout stands in the place of a body's.</summary>
    private bool ThinkCraft(PlayContext c, Ui ui, Ui.Projection project)
    {
        if (!_pointing || c.War is null) return false; var n = _sim!.CopyCraft(_planes); var metre = ui.Size.X / MathF.Max(1, c.Camera.ViewWidthMetres); var best = MathF.Max(8, 1.6f * metre); var at = -1; var spot = Vector2.Zero;
        for (var i = 0; i < n; i++)
        {
            ref readonly var a = ref _planes[i]; var mid = CraftHand.Drawn(a, c.Live.Blend); var half = new Vector2(MathF.Sin(a.Yaw), MathF.Cos(a.Yaw)) * CraftHand.Long(c, a.Kind) * 0.45f; var lift = mid.Y - c.Battle.Ground(mid.X, mid.Z); var on = new Vector2(mid.X, mid.Z);
            if (!project(on, lift, out var p) || !project(on + half, lift, out var nose) || !project(on - half, lift, out var tail)) continue; var way = nose - tail; var l = way.LengthSquared(); var d = Vector2.Distance(_cursor, l < 1e-4f ? p : tail + way * Math.Clamp(Vector2.Dot(_cursor - tail, way) / l, 0, 1)); if (d >= best) continue; best = d; at = i; spot = p;
        }
        if (at < 0) { _planeWas = 0; return false; } var number = _planes[at].Number;
        if (number != _planeWas || Environment.TickCount64 - _mindAt > 250) // its words are made by the rules: asked four times a second, not every frame
        {
            if (!_sim.CopyCraftThought(number, out _planeMind)) { _planeWas = 0; return false; } _planeWas = number; _mindWas = -1; _mindAt = Environment.TickCount64; CraftWords(_planeMind, number);
        }
        Reading = true; var r = MathF.Max(15, 0.6f * CraftHand.Long(c, _planes[at].Kind) * metre); var last = spot + new Vector2(r, 0); for (var k = 1; k <= 24; k++) { var a = k * MathF.Tau / 24; var q = spot + r * new Vector2(MathF.Cos(a), MathF.Sin(a)); ui.Line2(last, q, Orange, 2); last = q; }
        c.Labels.Keep(spot - new Vector2(r), new Vector2(2 * r)); c.Labels.Say("thoughts", new Vector2(Math.Clamp(spot.X, 8, MathF.Max(8, ui.Size.X - 8)), Math.Clamp(spot.Y - r - 2, UiStyle.PanelsY, MathF.Max(UiStyle.PanelsY, ui.Size.Y - 8))), Labels.Reading, CollectionsMarshal.AsSpan(_mindLines)); return true;
    }

    private void CraftWords(in CraftThought t, int number)
    {
        var said = CultureInfo.InvariantCulture; _mindLines.Clear(); void Add(string words, Vector4? ink = null) => _mindLines.Add(new LabelLine(words, ink ?? Bone)); static string Plain(Enum e) => BattleSim.Spaced(e.ToString());
        Add(string.Create(said, $"{CraftHand.Name(t.Kind)} {number - 999_999}"), Orange); Add($"Now: {Plain(t.Doing)}{(t.Dodges ? ". Breaks away from a missile" : "")}");
        Add("Told: " + t.Task switch { CraftTask.None => "nothing", CraftTask.Strike => "a strike", CraftTask.CircleAt => "to cover a place", CraftTask.CircleOver => "to cover " + (t.Group >= 0 ? _feed!.Name(t.Group) : "a squad"), CraftTask.Lift => "a lift", CraftTask.Route => "a supply route", CraftTask.Wounded => "to fetch wounded", _ => "to keep circling" });
        if (t.Work != "") Add(t.Work); if (t.Goes != "") Add("On the ground: " + t.Goes); if (t.Doing is not (CraftDoing.Parked or CraftDoing.Readying)) Add(string.Create(said, $"Its way: {t.Flies}{(t.Far > 1 ? $", {t.Far:0} m to go" : "")}{(t.High > 0 ? $", {t.High:0} m up" : "")}"));
        if (t.Home) Add("Goes home" + (t.Why != CraftWhy.None ? " because: " + BattleSim.CraftWord(t.Why) : "")); else if (t.Why != CraftWhy.None) Add("Last reason: " + BattleSim.CraftWord(t.Why), Dim); if (t.Wait != CraftWhy.None) Add("Waits: " + BattleSim.CraftWord(t.Wait), Orange); if (t.Strip != StripSays.Fine) Add("The strip says: " + Plain(t.Strip), Orange);
        if (t.Bay != "") Add(t.Bay); if (t.After >= 0) Add("After: " + _sim!.CallOf(t.After)); if (t.Ring) Add("In a known Rocket bug's reach", Orange);
        Add(string.Create(said, $"Health {t.Health * 100:0}%{(t.EnginesOut > 0 ? $", {t.EnginesOut} engines out" : "")}. Coal: {(t.Coal ? "yes" : "no")}. Clinker {t.Boxes}"));
        Add(t.Kind switch { CraftKind.Sparrow => $"Load: {(t.Load == CraftLoad.Crew ? "none" : Plain(t.Load) + ", " + t.Passes.ToString(said))}. Cannon passes {t.Belts.ToString(said)}", CraftKind.Billygoat => string.Create(said, $"Rounds {t.Rounds}, rockets {t.Rockets}"), _ => string.Create(said, $"Aboard: {t.Aboard}") });
    }
}
