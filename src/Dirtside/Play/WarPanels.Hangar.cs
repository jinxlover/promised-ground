using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 4.5 to 4.7): a hangar's own panel. The strip it stands at, as a bar; its two bays, a row each: which aircraft, what is done to it or what it waits for, the
// seconds until it is ready, its load and its health. A click on a Sparrow's row opens the loads under it: one fixes the bay to that load, Crew's choice leaves it to the ground crew; on any other's, and on a Sparrow that is out, it takes that aircraft in hand (WarPanels.Craft.cs). Then the Make tiles (the same as
// any maker's: WarPanels.Muster.cs), its labourers (WarPanelsCrew.cs) and its own store. The strip's panel has the same rows for every hangar beside it; a click there takes that hangar in hand.
// Keep up (two Sparrows circling) joins the strip's panel when the rules take it (issue 84).
// All of it is asked of the rules (IWar.CopyHangars, CopyCraft); the words are kept, none is made in a frame.
public sealed partial class WarPanels
{
    private int _bayOpen = -1; // the Number of the aircraft whose loads are shown (numbers are never used again)
    private static readonly string[] BayIds = ["bay.0", "bay.1"], StripBayIds = [.. Enumerable.Range(0, 64).Select(k => "strip.bay." + k)], LoadIds = [.. Enumerable.Range(0, 8).Select(k => "hangar.load." + k)];
    private static readonly string[] CraftNames = ["Sparrow", "Billygoat", "Lifter Mach 1"], CraftIcons = ["craft.sparrow", "craft.billygoat", "craft.lifter"], BayIcons = ["bay.empty", "bay.building", "bay.ready", "bay.out", "bay.loading", "bay.mending", "bay.waiting"];
    private readonly string?[] _hangWords = new string?[8], _offWords = new string?[8]; private readonly string?[] _hangOf = new string?[8];

    private void Hangar(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        var book = StripBook.Of(c); if (!book.Hangar(_war!, b.Number, out var h)) return; var has = book.Find(_war!, h.Strip, out var s);
        if (has)
        {
            ui.Space(4); if (ui is Ui bar) StripBar(bar, s, StripBook.Pieces(s), StripBook.Numbers(c)); ui.Text(StripBook.State(s), s.State == StripState.Broken ? Red : s.State is StripState.Light or StripState.Full ? Green : Amber, 14);
            ui.Call("hangar.strip"); if (ui.Button("Airstrip", 140)) { Take(c, h.Strip); return; }
        }
        else ui.Text(StripBook.Says(StripSays.NoStrip), Amber, 14);
        ui.Space(4); Bay(c, ui, 0, h.Left, s); Bay(c, ui, 1, h.Right, s); MusterPanel(c, ui, b, k); HangarStore(ui, b);
    }

    /// <summary>One bay of the hangar in hand: its row, and under it the loads when they are open.</summary>
    private void Bay(PlayContext c, IUi ui, int bay, in BayNow y, in StripNow s)
    {
        var picks = y.Craft >= 0 && y.Kind == CraftKind.Sparrow && y.State != BayState.Out; var open = picks && y.Craft == _bayOpen; if (BayRow(c, ui, BayIds[bay], bay, y, y.Craft >= 0, open)) { if (!picks) CraftHand.Of(c).Want = y.Craft; /* it is taken in hand: its own panel (WarPanels.Craft.cs) */ else { _bayOpen = open ? -1 : y.Craft; c.Deeds.Did("hangar bay"); } } if (open) Loads(c, ui, y, s);
    }

    /// <summary>The strip's panel: every hangar beside it, its two bays, or one line while it is being built. The mouse on a row rings that hangar on the land (RingHangar).</summary>
    private void StripHangars(PlayContext c, IUi ui, int strip)
    {
        var book = StripBook.Of(c); var ready = book.Ready(_war!, strip, out var any); if (any) { ui.Space(6); ui.Text(StripBook.ReadyWords(ready), ready > 0 ? Green : Ui.Dim, 15); } var row = 0;
        foreach (ref readonly var h in book.Hangars(_war!))
        {
            if (h.Strip != strip || row + 2 > StripBayIds.Length || !_war!.Building(h.Number, out var b)) continue; if (row == 0 && !any) ui.Space(6);
            if (b.Built < 1) { var hit = RisingRow(ui, StripBayIds[row], b.Built); row += 2; if (_bayHover) _ringHangar = h.Number; if (hit) { Take(c, h.Number); return; } ui.Space(2); continue; }
            for (var bay = 0; bay < 2; bay++) { var y = bay == 0 ? h.Left : h.Right; var hit = BayRow(c, ui, StripBayIds[row++], bay, y, true, false); if (_bayHover) _ringHangar = h.Number; if (!hit) continue; _bayOpen = y.Craft; Take(c, h.Number); return; }
            ui.Space(2);
        }
    }
    private int _ringHangar = -1; // the Number of the hangar whose row the mouse was on in the last frame
    /// <summary>Draw, before any panel is open: a panel cuts off what is drawn while it is open, so the ring of a row comes one frame after it, and lies under the panels.</summary>
    private void RingHangar(IUi ui, int number) { if (number >= 0 && _war!.Building(number, out var b) && !b.Ruin) ui.DashedRing(new Vector2(b.X, b.Z), 20, Ui.Orange, 2, 32); }

    private static readonly string?[] RisingWords = new string?[101];
    /// <summary>A hangar that doesn't stand yet, in one line. True when clicked.</summary>
    private bool RisingRow(IUi ui, string id, float built)
    {
        _bayHover = false; var done = WarBar.Done(built); var words = RisingWords[done] ??= $"Hangar, being built {done}%"; if (ui is not Ui u) { ui.Call(id); return ui.Button(words, 200); }
        var spot = u.Reserve(MathF.Max(120, u.Room), UiStyle.Row); var (at, size) = (spot.At, spot.Size); u.Call(id, at, size); var (hover, held, clicked) = u.Area(id, at, size); _bayHover = hover;
        u.Box(at, size, held && hover ? Ui.Orange with { W = 0.55f } : new Vector4(1, 1, 1, hover ? UiStyle.HoverTo : UiStyle.HoverFrom), UiStyle.Round); u.TextAt(at + new Vector2(8, (size.Y - 14 * 1.2f) / 2), words, Amber, 14); return clicked;
    }
    private static void Take(PlayContext c, int building) { if (c.TakeBuilding is { } take) take(building); else c.ChosenBuilding = building; }

    private bool _bayHover;
    /// <summary>A bay in two lines: the bars of its roof, the aircraft, its name and its load; its sign, what is going on and the seconds; a line for its health. True when clicked (acts: a click does something).</summary>
    private bool BayRow(PlayContext c, IUi ui, string id, int bay, in BayNow y, bool acts, bool open)
    {
        _bayHover = false; var kind = Math.Min((int)y.Kind, CraftNames.Length - 1); var made = y.State == BayState.Building; var there = y.Craft >= 0; CraftView air = default; if (there) foreach (ref readonly var a in AirBook.Of(c).Craft(_war!)) if (a.Number == y.Craft) { air = a; break; }
        var name = there || made ? CraftNames[kind] : "Empty bay"; var (words, ink) = BayWords(c, y, air); var seconds = y.Seconds > 0.5f && y.State is BayState.Building or BayState.Loading or BayState.Mending && float.IsFinite(y.Seconds) ? CostCard.Seconds(MathF.Min(y.Seconds, 5999)) : "";
        if (ui is not Ui u) { ui.Call(id); var hit = ui.Button(name, 200); ui.Text(words, ink, 13); return hit && acts; }
        var look = InterfaceData.Now.Hangar; var spot = u.Reserve(MathF.Max(120, u.Room), MathF.Max(40, look.Row)); var (at, size) = (spot.At, spot.Size); u.Call(id, at, size); var (hover, held, clicked) = u.Area(id, at, size); _bayHover = hover; hover &= acts;
        u.Box(at, size, held && hover ? Ui.Orange with { W = 0.55f } : new Vector4(1, 1, 1, hover ? UiStyle.HoverTo : UiStyle.HoverFrom), UiStyle.Round); if (open) u.Box(at + new Vector2(0, size.Y - UiStyle.Underline), new Vector2(size.X, UiStyle.Underline), Ui.Orange, 0);
        for (var i = 0; i <= bay; i++) u.Box(at + new Vector2(5 + i * 6, 8), new Vector2(3, size.Y - 18), Ui.Bone with { W = 0.55f }, 0); // one bar or two, as painted on its roof
        var x = at.X + 22; var pic = MathF.Min(size.Y - 6, MathF.Max(16, look.Craft)); if ((there || made) && u.HasIcon(CraftIcons[kind])) u.Icon(CraftIcons[kind], new Vector2(x, at.Y + (size.Y - pic) / 2 - 1), pic, made || y.State == BayState.Out ? new Vector4(0.7f, 0.7f, 0.7f, 0.6f) : null); x += pic + 8;
        var right = at.X + size.X - 8; u.TextAt(new Vector2(x, at.Y + 4), name, there || made ? Ui.Bone : Ui.Dim, 15);
        if (there && y.Kind == CraftKind.Sparrow)
        {
            var load = y.Fixed != CraftLoad.Crew ? y.Fixed : y.Load; if (load != CraftLoad.Crew) { var said = CallAim.LoadName(c, load); var wide = u.Measure(said, 13); u.TextAt(new Vector2(right - wide, at.Y + 6), said, y.Fixed != CraftLoad.Crew ? Ui.Glow : Ui.Dim, 13); if (u.HasIcon(CallAim.LoadIcon(load))) u.Icon(CallAim.LoadIcon(load), new Vector2(right - wide - 22, at.Y + 4), 18, load == y.Load ? null : new Vector4(0.6f, 0.6f, 0.6f, 0.7f)); } // fixed by the player: orange; not hung yet: grey
        }
        var mark = MathF.Max(8, look.Mark); var low = at.Y + size.Y - 8 - mark; if (u.HasIcon(BayIcons[(int)y.State % BayIcons.Length])) { u.Icon(BayIcons[(int)y.State % BayIcons.Length], new Vector2(x, low), mark); x += mark + 5; }
        u.TextAt(new Vector2(x, low + (mark - 13 * 1.2f) / 2), words, ink, 13); if (seconds != "") u.TextAt(new Vector2(right - u.Measure(seconds, 13), low + (mark - 13 * 1.2f) / 2), seconds, Ui.Bone, 13);
        if (there && air.Number == y.Craft) { var bar = MathF.Max(1, look.Health); var part = Math.Clamp(air.Health, 0, 1); var foot = new Vector2(at.X + 22, at.Y + size.Y - 3 - bar); var full = size.X - 30; u.Box(foot, new Vector2(full, bar), new Vector4(0.12f, 0.11f, 0.10f, 1), 0); u.Box(foot, new Vector2(full * part, bar), Palette.Share(part), 0); }
        return clicked && acts;
    }

    /// <summary>What a bay says: the rules' own reason where there is one.</summary>
    private (string Words, Vector4 Ink) BayWords(PlayContext c, in BayNow y, in CraftView a) => y.State switch
    {
        BayState.Empty => ("", Ui.Dim), BayState.Building => ("Being made", Ui.Bone), BayState.Ready => (y.Why is { Length: > 0 } ? y.Why : "Ready", Green), BayState.Mending => ("Mending", Ui.Bone),
        BayState.Waiting => (y.Why is { Length: > 0 } ? y.Why : "Waiting", Amber), BayState.Out => (OutWords(a), a.Doing is CraftDoing.Falling or CraftDoing.Burning ? Red : Ui.Dim),
        _ => (y.Job switch { BayJob.Mend => "Mending", BayJob.Coal => "Coaling", BayJob.Box => "Filling clinker boxes", BayJob.Belts => "Loading the cannon", BayJob.Rounds => "Loading its gun", BayJob.Hang => LoadWork(c, _hangWords, "Hanging ", y.Hangs), BayJob.TakeOff => LoadWork(c, _offWords, "Taking off ", y.Hangs), _ => "Loading" }, Ui.Bone),
    };
    internal static string OutWords(in CraftView a) => a.Doing switch
    {
        CraftDoing.Falling or CraftDoing.Burning => "Shot down", CraftDoing.Taxiing => "Rolling", CraftDoing.Rolling => "Taking off", CraftDoing.Landing => "Landing",
        _ => a.Task switch { CraftTask.Strike => "On a strike", CraftTask.CircleAt or CraftTask.CircleOver => "Covering", CraftTask.Lift => "Carrying a squad", CraftTask.Route => "On its route", CraftTask.Wounded => MedicWords(a) /* v0310-medics-lifter */, CraftTask.KeptUp => "Circling", _ => BattleSim.CraftWord(a.Why) is { Length: > 0 } why ? why : "Coming home" },
    };
    /// <summary>"Hanging fire bombs", kept once made (made again when a load's name changes).</summary>
    private string LoadWork(PlayContext c, string?[] kept, string work, CraftLoad load)
    {
        var k = (int)load & 7; var name = k == 0 ? "a load" : CallAim.LoadName(c, load); if (_hangOf[k] != name) { _hangOf[k] = name; _hangWords[k] = _offWords[k] = null; } return kept[k] ??= work + name.ToLowerInvariant();
    }

    /// <summary>The loads of a Sparrow's bay: one of them fixed, or the crew's choice, who mix them. One not known yet says which research it needs. The price is one pass's, out of this hangar's store.</summary>
    private void Loads(PlayContext c, IUi ui, in BayNow y, in StripNow s)
    {
        var t = Tiles(ui); var book = StripBook.Of(c); var rows = c.Battle is IChanging { Data: { } d } ? d.CraftLoads : null;
        for (var k = 0; k < LoadIds.Length; k++)
        {
            var load = (CraftLoad)k; var off = book.Needs(c, _war!, load); var name = CallAim.LoadName(c, load); Cost? price = rows is not null && k >= 1 && k <= rows.Length && rows[k - 1] is { } r ? new Cost(r.Iron, 0, r.Coal, 0, Rockets: r.Rockets, Shells: r.Shells) : null; ui.Call(LoadIds[k]); if (k % t.Across != 0) ui.SameLine();
            var u = ui as Ui; var hit = u is not null ? u.Tile(CallAim.LoadIcon(load), name, t.Wide, off, price, null) : ui.Tile(CallAim.LoadIcon(load), name, t.Wide, off);
            if (u is not null && y.Fixed == load) u.Box(u.LastTile.At + new Vector2(0, u.LastTile.Size.Y - UiStyle.Underline), new Vector2(u.LastTile.Size.X, UiStyle.Underline), Ui.Orange, 0);
            if (hit && load != y.Fixed) { c.Battle.Give(new Order(OrderKind.CraftDo, y.Craft, What: (int)CraftJob.FixLoad, Dir: (byte)k)); c.Deeds.Did("fix load"); book.Stale(); }
        }
        if (y.Fixed == CraftLoad.BigBomb && s.Number > 0 && s.Longest < StripBook.Numbers(c).Full - 0.5f) ui.Text("Big bomb: full strip only", Amber, 13);
    }

    /// <summary>Its own store: what it loads from. None of a good: red.</summary>
    private void HangarStore(IUi ui, in BuildingNow b)
    {
        var n = _war!.CopyStore(b.Number, _store); var any = false;
        for (var i = 0; i < n; i++) { ref var g = ref _store[i]; if (g.Most <= 0) continue; if (!any) { any = true; ui.Space(4); ui.Text("Store", Ui.Bone, 15); } var ink = g.Has == 0 ? Red : Ui.Bone; if (ui is Ui u) u.Holding(g.Good, g.Has, g.Most, ink, name: _war.NameOf(g.Good)); else ui.Text($"{_war.NameOf(g.Good)} {g.Has} / {g.Most}", ink, 14); }
    }

    // ---- The strip's sign on the land

    /// <summary>With a strip or a hangar beside it in hand, and only then: how many of its aircraft are ready, over its home end, or where the strip is nearest to the middle of the window when that end is out of it.
    /// Called from StripTool.Marks, after the label under the mouse: on the same strip the two are one.</summary>
    public static void StripSign(PlayContext c, IUi ui, IWar war)
    {
        var book = StripBook.Of(c); if (book.StripOf(war, c.ChosenBuilding) is not (>= 0 and var strip) || !book.Find(war, strip, out var s) || ui is not Ui { Project: { } project } u) return; var ready = book.Ready(war, strip, out var any); if (!any) return;
        if (!project(StripBook.Home(s), 3, out var at) || Out(at)) { StripBook.From(s, c.At, out var metre, out _, out var length); if (!project(Vector2.Lerp(StripBook.Home(s), StripBook.Far(s), Math.Clamp(metre / length, 0, 1)), 3, out at) || Out(at)) return; }
        Span<LabelLine> lines = [new LabelLine(StripBook.ReadyWords(ready), ready > 0 ? Green : Ui.Bone, 15, Icon: "strip.airstrip")]; c.Labels.Say(Labels.Building(strip), at, Labels.Chosen, lines);
        bool Out(Vector2 p) => p.X < 40 || p.Y < UiStyle.PanelsY || p.X > u.Size.X - 40 || p.Y > u.Size.Y - 20;
    }
}
