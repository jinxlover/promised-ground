using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 4.7, 5.6, 5.7): the panel of the aircraft in hand. What it is and does, and why it doesn't; its health; its load, rounds, rockets and boxes of clinker; who is
// aboard; Come home, Hangar, and Medics out while a team is aboard; a Sparrow's loads, as in its hangar's panel. All of it is asked of the rules (CraftView, HangarNow, GroupInfo); every button is an order (CraftDo). The words
// are kept: none is made in a frame.
public sealed partial class WarPanels
{
    private static readonly string[] Counted = [.. Enumerable.Range(0, 1000).Select(n => n.ToString(CultureInfo.InvariantCulture))], PassWords = [.. Enumerable.Range(0, 17).Select(n => n == 1 ? "1 pass" : n + " passes")], EngineWords = ["", "1 engine out", "2 engines out", "3 engines out", "4 engines out"];
    private static string Count3(int n) => (uint)n < (uint)Counted.Length ? Counted[n] : n.ToString(CultureInfo.InvariantCulture);
    private readonly GroupInfo[] _riders = new GroupInfo[512]; private int _ridersN; private long _ridersAt = long.MinValue;

    /// <summary>What an aircraft does now, in a few words, for its panel and its label: what it was told, or in its bay what is done to it or keeps it there.</summary>
    internal static (string Words, Vector4 Ink) CraftSays(PlayContext c, IWar war, in CraftView a)
    {
        if (a.Doing is CraftDoing.Falling or CraftDoing.Burning) return ("Shot down", Red); var why = BattleSim.CraftWord(a.Why);
        if (a.Doing is CraftDoing.Parked or CraftDoing.Readying && CraftHand.Bay(c, war, a.Number, out _, out var y) && y.State != BayState.Out)
            return y.State switch { BayState.Ready when a.Task == CraftTask.None && StaysFor(a) => (why, Amber) /* v0310-medics-lifter */, BayState.Mending => ("Mending", Ui.Bone), BayState.Loading => (Job(y), Ui.Bone), _ => y.Why is { Length: > 0 } held ? (held, Amber) : a.Task != CraftTask.None && why != "" ? (why, Amber) : y.State == BayState.Ready ? ("Ready", Green) : ("Waiting", Amber) }; // the reason of its last flight stays with it until the next: the panel says that by itself
        if (why != "" && a.Doing is not (CraftDoing.Taxiing or CraftDoing.Rolling)) return (why, Amber); return (a.Doing == CraftDoing.Ropes ? "Ropes out" : a.Task == CraftTask.None && a.Doing is CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Landed ? "On the ground" : OutWords(a), Ui.Bone);
    }
    private static string Job(in BayNow y) => y.Job switch { BayJob.Mend => "Mending", BayJob.Coal => "Coaling", BayJob.Box => "Filling clinker boxes", BayJob.Belts => "Loading the cannon", BayJob.Rounds => "Loading its gun", BayJob.Hang => "Hanging its load", BayJob.TakeOff => "Taking its load off", _ => "Loading" };

    /// <summary>What it was told to do, whatever keeps it from that now; "" nothing.</summary>
    private static string Told(in CraftView a) => a.Task switch { CraftTask.Strike => "Strike", CraftTask.CircleAt or CraftTask.CircleOver => "Cover", CraftTask.Lift => "Lift", CraftTask.Route => "Supply route", CraftTask.Wounded => MedicWords(a) /* v0310-medics-lifter */, CraftTask.KeptUp => "Kept up", _ => a.Call != 0 ? "Strike" : "" };

    /// <summary>The panel, where a building's stands. False: no aircraft in hand.</summary>
    private bool CraftPanel(PlayContext c, IUi ui, Vector2 at)
    {
        var number = CraftHand.Of(c).Chosen; if (number == 0 || !CraftHand.Find(c, _war!, number, out var a)) return false; if (!ui.Panel("craft", CraftHand.Name(a.Kind), at, new Vector2(Wide, Tall(ui, at)), false)) { ui.EndPanel(); return true; }
        var home = CraftHand.Bay(c, _war!, number, out var h, out var y); var inBay = home && y.State != BayState.Out; var told = Told(a); var (says, ink) = CraftSays(c, _war!, a); CraftHead(ui, a, says, ink, inBay && y.Seconds > 0.5f && float.IsFinite(y.Seconds) && y.State is BayState.Loading or BayState.Mending ? CostCard.Seconds(MathF.Min(y.Seconds, 5999)) : "");
        Riders(c); var last = inBay && told == "" && a.Why != CraftWhy.NoCoal /* never a flight's: Keep up waits for coal (the strip's panel says so), or a line was given up in the bay */ ? BattleSim.CraftWord(a.Why) : ""; if (a.Task == CraftTask.CircleOver && NameOfRider(a.TaskGroup) is { } over) Line(ui, "Cover", over, Ui.Bone, null); else if (told != "" && (inBay || says != OutWords(a))) Line(ui, "Order", told, Ui.Bone, null); else if (last != "" && last != says) Line(ui, "Last flight", last, Ui.Dim, null); ui.Space(4);
        // what it has
        if (a.Kind == CraftKind.Sparrow) { if (a.Load != CraftLoad.Crew) Line(ui, CallAim.LoadName(c, a.Load), PassWords[Math.Min((int)a.Passes, PassWords.Length - 1)], Ui.Bone, CallAim.LoadIcon(a.Load)); else Line(ui, "Load", "None", Ui.Dim, "load.crew"); Line(ui, CallAim.LoadName(c, CraftLoad.Cannon), PassWords[Math.Min((int)a.Belts, PassWords.Length - 1)], a.Belts == 0 ? Red : Ui.Bone, "load.cannon"); }
        else if (a.Kind == CraftKind.Billygoat) { Line(ui, "Rounds", Count3(a.Rounds), a.Rounds == 0 ? Red : Ui.Bone, "load.cannon"); Line(ui, "Rockets", Count3(a.Rockets), a.Rockets == 0 ? Ui.Dim : Ui.Bone, "load.rockets"); }
        Line(ui, "Clinker boxes", Count3(a.Boxes), a.Boxes == 0 ? Amber : Ui.Bone, null); if (a.Kind == CraftKind.LifterMach1) Aboard(ui, a);
        // what can be told
        ui.Space(6); var busy = a.Task != CraftTask.None || a.Call != 0; ui.Call("craft.home"); if (Press(ui, "craft.home", "Come home", busy ? null : a.Doing is CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Landed ? "Not flying" : "Coming home")) { c.Battle.Give(new Order(OrderKind.CraftDo, number, What: (int)CraftJob.ComeHome)); AirBook.Of(c).Stale(); c.Deeds.Did("come home"); }
        if (a.Medics >= 0) { ui.SameLine(); ui.Call("craft.medics"); if (Press(ui, "craft.medics", "Medics out", null)) { c.Battle.Give(new Order(OrderKind.CraftDo, number, What: (int)CraftJob.MedicsOut)); AirBook.Of(c).Stale(); c.Deeds.Did("medics out"); } }
        if (home) { ui.SameLine(); ui.Call("craft.hangar"); if (ui.Button("Hangar", 116)) { Take(c, h.Number); ui.EndPanel(); return true; } if (a.Kind == CraftKind.Sparrow) { StripBook.Of(c).Find(_war!, h.Strip, out var s); ui.Space(6); Loads(c, ui, y, s); } }
        ui.EndPanel(); return true;
    }

    private static bool Press(IUi ui, string icon, string words, string? off) => ui is Ui u ? u.IconButton(icon, words, 116, off) : ui.Button(words, 116, off);

    /// <summary>Its picture, what it does, the seconds until it is ready, its health, and how many engines are out.</summary>
    private static void CraftHead(IUi ui, in CraftView a, string says, Vector4 ink, string seconds)
    {
        var part = Math.Clamp(a.Health, 0, 1); var engines = EngineWords[Math.Min(BitOperations.PopCount(a.EnginesOut), EngineWords.Length - 1)]; if (ui is not Ui u) { ui.Text(says, ink, 15); if (engines != "") ui.Text(engines, Amber, 13); return; }
        var look = InterfaceData.Now.Craft; var pic = Math.Clamp(look.Picture, 16, 96); var bar = MathF.Max(2, look.Bar); var spot = u.Reserve(MathF.Max(120, u.Room), MathF.Max(pic, 24 + bar) + 6); var (at, size) = (spot.At, spot.Size); if (u.HasIcon(CraftHand.Icon(a.Kind))) u.Icon(CraftHand.Icon(a.Kind), at, pic);
        var x = at.X + pic + 10; var right = at.X + size.X - 6; u.TextAt(new Vector2(x, at.Y + 2), says, ink, 15); var end = right; if (seconds != "") { end -= u.Measure(seconds, 14); u.TextAt(new Vector2(end, at.Y + 3), seconds, Ui.Bone, 14); } if (engines != "") u.TextAt(new Vector2(end - u.Measure(engines, 13) - (seconds != "" ? 10 : 0), at.Y + 3), engines, Amber, 13);
        var foot = new Vector2(x, at.Y + pic - bar - 4); u.Box(foot, new Vector2(right - x, bar), new Vector4(0.12f, 0.11f, 0.10f, 1), 0); u.Box(foot, new Vector2((right - x) * part, bar), Palette.Share(part), 0);
    }

    /// <summary>One line: a picture, a name, and at the right how much.</summary>
    private static void Line(IUi ui, string name, string much, Vector4 ink, string? icon)
    {
        if (ui is not Ui u) { ui.Text(name, Ui.Bone, 14); ui.SameLine(); ui.Text(much, ink, 14); return; } var spot = u.Reserve(MathF.Max(120, u.Room), 21); var x = spot.At.X; if (icon is not null && u.HasIcon(icon)) u.Icon(icon, new Vector2(x, spot.At.Y + 1), 18); u.TextAt(new Vector2(x + 26, spot.At.Y + 2), name, Ui.Dim with { W = 1 }, 14); u.TextAt(new Vector2(spot.At.X + spot.Size.X - 6 - u.Measure(much, 14), spot.At.Y + 2), much, ink, 14);
    }

    /// <summary>The groups, once a tick while the panel is open: who is aboard, and whom a circle goes with.</summary>
    private void Riders(PlayContext c) { if (_ridersAt == _war!.Tick) return; _ridersAt = _war.Tick; _ridersN = c.Battle.CopyGroups(_riders); }
    private string? NameOfRider(int group) { if (group >= 0) for (var i = 0; i < _ridersN; i++) if (_riders[i].Number == group) return Commands.NameOf(_riders[i]); return null; }

    /// <summary>Who and what is aboard a Lifter Mach 1: each squad by its name (the Medic team that stays with it has its own sign), the wounded, the crates.</summary>
    private void Aboard(IUi ui, in CraftView a)
    {
        var any = false; for (var i = 0; i < _ridersN; i++) { ref readonly var g = ref _riders[i]; if (g.Side != Side.Humans || g.Craft != a.Number) continue; any = true; Line(ui, "Aboard", Commands.NameOf(g), Ui.Bone, g.Number == a.Medics ? "craft.medics" : null); }
        if (a.Wounded > 0) { any = true; Line(ui, "Wounded", Count3(a.Wounded), Ui.Bone, "status.wounded"); } if (a.Crates > 0) { any = true; Line(ui, "Crates", Count3(a.Crates), Ui.Bone, "crate.takes.ammo"); } if (!any) Line(ui, "Aboard", "Nobody", Ui.Dim, null);
    }
}
