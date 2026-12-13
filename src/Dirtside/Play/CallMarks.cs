using System.Numerics;
using System.Runtime.CompilerServices;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>v0.3.2 (v032-orbit, G01): what the call bar, the hands (CommandsCalls.cs) and the small map (WarMap.Calls.cs) share in one battle. Made once per battle.</summary>
public sealed partial class CallAim // v0.3.10 (v0310-hand): what is in hand, its place on the bar and its orders are in CallAim.Air.cs
{
    private static readonly ConditionalWeakTable<PlayContext, CallAim> Each = new();
    public static CallAim Of(PlayContext c) => Each.GetOrCreateValue(c);

    /// <summary>The bar is lit (the calls key): 1 to 9 pick a call. v0.3.3 (v033-panel, P2): for one pick; LitFor: seconds left before it goes out by itself (counted by CallMarks).</summary>
    public bool Bar; public float LitFor;
    /// <summary>A tile clicked this frame, its place on the bar: the hands pick it up (-1 none).</summary>
    public int Want = -1;
    /// <summary>The calls as the ship's player sees them now, in the bar's order (Read).</summary>
    public readonly CallInfo[] Infos = new CallInfo[12]; public int InfoN;
    /// <summary>The small map's frame on the window (WarMap.Calls.cs, each frame it is drawn), and the frame number it was last seen.</summary>
    public Vector2 MapAt, MapSize; public int MapFrame = -1;
    public CallKind Kind(int n) => (uint)n < (uint)InfoN ? Infos[n].Kind : CallKind.Shelling;
}

/// <summary>v0.3.2 (v032-orbit, G01): calls from orbit on the window. The bar of call tiles against the small map's right edge (the person playing the ship, in a war): icon, cooldown, key
/// number, tip with price and reason. v0.3.3 (v033-panel, P2, P3): each call a cell (its tile, its name and its price under it), in columns down the small map's right edge; a "Calls (Y)"
/// label over them; lit (the calls key, one pick): an orange frame on every tile, the numbers orange and larger, the label orange. The aim of a call in hand. Each call on its way on the ground, for both sides: the mark, the man pointing it out (ours only), the ring filling while
/// the orange smoke stands and the seconds; "Called off". The bug player reads it in the bugs' words. Draws only; the hands are in CommandsCalls.cs.</summary>
public sealed partial class CallMarks : IPlayPart
{
    public string Name => "Calls from orbit";
    /// <summary>Before the hands (Commands, 60), so a click on a tile is never a box on the ground. v0.3.3 (v033-panel): 48, before the build bar (50) too, so a click on a tile with a
    /// building in hand never also puts the building down under it (it reads only last frame's map frame and c.ResearchOpen, so nothing else moves).</summary>
    public int Order => 48;

    private static readonly Vector4 Orange = new(1f, 0.45f, 0.12f, 0.95f), Dark = new(0.012f, 0.012f, 0.014f, 0.78f), Shade = new(0, 0, 0, 0.62f), Grey = new(0.45f, 0.45f, 0.45f, 0.75f),
        Bone = new(0.86f, 0.82f, 0.72f, 1), White = new(0.85f, 0.83f, 0.76f, 0.9f);
    private static Vector4 Red => Palette.Bad with { W = 0.95f };
    private const string CalledOff = "Called off", SkyKey = "sky.ring", SkyWords = "Fire falls here";
    private static readonly string[] KeyNumbers = ["1", "2", "3", "4", "5", "6", "7", "8", "9"];

    private readonly CallNow[] _now = new CallNow[16]; private int _nowN, _markerAt; private int _frame; private float _clock; private int _over = -1;
    private readonly string[] _tips = new string[8]; private readonly int[] _tipKey = new int[8];
    // v0.3.3 (v033-panel, P3): the names fitted to their cells, kept once made; the label "Calls (Y)" made again only when the key changes; the stores for the red price numbers.
    private readonly string[] _names = new string[8], _namesOf = new string[8]; private readonly float[] _nameSize = new float[8]; private string _label = "", _labelKey = ""; private readonly CostCard.Stock _have = new();

    public CallMarks(PlayContext c) { }
    public void Dispose() { }

    private static bool BarShown(PlayContext c, CallAim aim) => c.War is not null && c.Me == Side.Humans && !c.MapOpen && !c.ResearchOpen && c.Direct == DirectView.None && aim.InfoN > 0 && aim.MapFrame >= 0;
    private static float TileSize => MathF.Max(24, InterfaceData.Now.Calls.Tile);
    private static float TileGap => MathF.Max(0, InterfaceData.Now.Calls.Gap);
    // v0.3.3 (v033-panel, P3): a call's cell: its column's width (the tile centred in it); its height: the tile, its name, its price, the gap.
    private static float NameSize => MathF.Max(8, InterfaceData.Now.Calls.Name);
    private static float PriceSize => MathF.Max(8, InterfaceData.Now.Calls.Price);
    private static float CellWide => MathF.Max(TileSize, InterfaceData.Now.Calls.Cell);
    private static float CellTall => TileSize + 2 + NameSize * 1.25f + PriceSize + 4 + TileGap;
    /// <summary>The calls shown: as many as the bar has room for numbers and infos (at most 8 infos, 9 numbers).</summary>
    private static int Shown(CallAim aim) => Math.Min(KeyNumbers.Length, Math.Min(aim.InfoN, aim.Infos.Length));
    /// <summary>v0.3.3 (v033-panel, P3): the top left of the k-th call's cell. The cells flow in columns down the small map's right edge, as many to a column as the map is tall,
    /// as few columns as that allows, the rows shared evenly (four calls: two by two). Used by the hit test and the drawing alike.</summary>
    private static Vector2 CellAt(CallAim aim, int k)
    {
        var n = Math.Max(1, Shown(aim)); var fit = Math.Max(1, (int)((aim.MapSize.Y + TileGap) / CellTall)); var cols = (n + fit - 1) / fit; var rows = (n + cols - 1) / cols;
        return new Vector2(aim.MapAt.X + aim.MapSize.X + 8 + k / rows * (CellWide + TileGap), aim.MapAt.Y + k % rows * CellTall);
    }
    /// <summary>The k-th call's tile, centred at the top of its cell.</summary>
    private static Vector2 TileAt(CallAim aim, int k) => CellAt(aim, k) + new Vector2((CellWide - TileSize) / 2, 0);

    public void Update(PlayContext c, PlayInput input)
    {
        _clock += input.Dt; var aim = CallAim.Of(c); aim.Read(c.Me == Side.Humans ? c.War : null); _over = _rowOver = -1;
        if (RadioHit(c, input)) return; // v0.3.10 (v0310-hand, RadioLine.cs): a sergeant's request
        if (!BarShown(c, aim)) { aim.Bar = false; aim.LitFor = 0; return; } // v0.3.3 (v033-panel, P2): lit only while it can be seen
        if (aim.Bar && InterfaceData.Now.Calls.LitSeconds > 0) { aim.LitFor -= input.Dt; if (aim.LitFor <= 0) { aim.Bar = false; aim.LitFor = 0; } } // no pick in time: it goes out by itself
        if (RowHit(input, aim)) return; // v0.3.10 (v0310-hand): the loads, land or ropes
        var size = new Vector2(CellWide, CellTall - TileGap);
        for (var k = 0; k < Shown(aim); k++)
        {
            var at = CellAt(aim, k); if (input.Mouse.X < at.X || input.Mouse.Y < at.Y || input.Mouse.X >= at.X + size.X || input.Mouse.Y >= at.Y + size.Y) continue; _over = k; input.OverPanel = true;
            if (input.LeftPressed) { aim.Want = k; input.LeftPressed = input.LeftReleased = false; } return;
        }
    }

    public void Draw(PlayContext c, IUi ui)
    {
        _frame++; if (c.War is not { } war) return; var aim = CallAim.Of(c); var bugs = c.Me == Side.Bugs;
        _nowN = war.CopyCalls(_now); for (var k = 0; k < _nowN; k++) OnGround(c, ui, _now[k], bugs);
        if (!bugs && c.Direct == DirectView.None && !c.MapOpen) Told(c, ui, war); // v0.3.10 (v0310-hand, CallMarks.Air.cs)
        if (!bugs && aim.InHand >= 0 && c.Direct == DirectView.None) if (aim.Flies) AimAir(c, ui, war, aim); else Aim(c, ui, war, aim);
        if (BarShown(c, aim)) { _have.Refresh(war); Bar(c, ui, aim); Row(c, ui, aim); MapLine(c, ui, war, aim); Radio(c, ui, war, aim); /* v0.3.10 (v0310-hand, RadioLine.cs) */ } aim.OnMap = null; // the map says it anew each frame it is drawn
    }

    // ---- On the ground

    private void OnGround(PlayContext c, IUi ui, in CallNow n, bool bugs)
    {
        var mid = n.Mark.Mid; var r = MathF.Max(3.5f, c.Camera.ViewWidthMetres / 40); var up = MathF.Max(1, c.Camera.ViewWidthMetres / 75);
        switch (n.Stage)
        {
            case CallStage.Off: Commands.CallMark(ui, n.Mark, Grey, 2, true); if (!bugs && c.War is { } w && AirBook.Of(c).Noted(n.Serial, w.Tick)) return; /* v0.3.10: the reason stands there already */ ui.Word(mid, 3 * up, CalledOff, Grey, 16); return;
            case CallStage.Marking:
            {
                Commands.CallMark(ui, n.Mark, Orange with { W = 0.6f }, 2, true); var pulse = 0.5f + 0.5f * MathF.Sin(_clock * 6);
                if (n.Marker >= 0 && PlaceOf(c.Battle.Bodies, n.Marker) is >= 0 and var man) { ref readonly var b = ref c.Battle.Bodies[man]; if (b.Act != Act.Dead) ui.Ring(new Vector2((float)b.X, (float)b.Z), 0.9f + 0.4f * pulse, Orange with { W = 0.5f + 0.5f * pulse }, 2.5f); } // v0.3.11 (frame): looked for where he was last
                if (Line(n.Kind)) Arrow(ui, n, Orange with { W = 0.5f }); return;
            }
        }
        if (n.Stage == CallStage.Landing && n.Until <= 0) return; // all landed (a run's craft still climbing out)
        Commands.CallMark(ui, n.Mark, Orange, 2.5f, false); if (Line(n.Kind)) Arrow(ui, n, Orange);
        var part = n.Stage == CallStage.Falling ? 0 : Math.Clamp(1 - n.Lands / MathF.Max(0.1f, n.Of), 0, 1); ui.Ring(mid, r, Orange with { W = 0.35f }, 3); ui.Ring(mid, r, Orange, 5, part);
        if (n.Stage != CallStage.Landing) ui.Word(mid, 1, Commands.AimWords(MathF.Ceiling(n.Lands), true, false), Orange, 22);
        if (bugs) ui.Word(mid, 5 * up, BugNames.Shown(SkyKey, SkyWords), Orange, 16);
    }

    /// <summary>Where this body is in the list, -1: gone. Each keeps its place for many ticks.</summary>
    private int PlaceOf(ReadOnlySpan<BodyView> all, int id) { if ((uint)_markerAt < (uint)all.Length && all[_markerAt].Id == id) return _markerAt; for (var i = 0; i < all.Length; i++) if (all[i].Id == id) return _markerAt = i; return -1; }

    /// <summary>A call that is flown along a line.</summary>
    internal static bool Line(CallKind kind) => kind is CallKind.Bombing or CallKind.Strike;
    /// <summary>Its way: a line from its start to its end and a head at the end.</summary>
    private static void Arrow(IUi ui, in CallNow n, Vector4 colour)
    {
        Vector2 a = new(n.X, n.Z), b = new(n.ToX, n.ToZ); var d = b - a; var len = d.Length(); if (len < 1) return; d /= len; var side = new Vector2(-d.Y, d.X); var head = MathF.Min(8, len * 0.2f);
        ui.Line(a, b, colour, 2.5f); ui.Line(b, b - d * head + side * head * 0.6f, colour, 2.5f); ui.Line(b, b - d * head - side * head * 0.6f, colour, 2.5f);
    }

    // ---- The call in hand

    private void Aim(PlayContext c, IUi ui, IWar war, CallAim aim)
    {
        if (aim.At is null) return; var g = aim.Ask(war, out _); // v0.3.10 (v0310-hand): the one place it is asked (CallAim.Air.cs)
        if (CallAim.Unanswered(g)) return; // an online guest: no answer from the host yet for this stroke (it comes in a frame or two)
        var colour = g.Can ? Orange : Grey; Commands.CallMark(ui, g.Mark, colour, 2.5f, false);
        if (aim.Kind(aim.InHand) == CallKind.Bombing && g.Mark.Deep > 0) { var a = g.Mark.Mid - g.Mark.Along * (g.Mark.Deep / 2); var b = g.Mark.Mid + g.Mark.Along * (g.Mark.Deep / 2); Arrow(ui, new CallNow { X = a.X, Z = a.Y, ToX = b.X, ToZ = b.Y }, colour); }
        var up = MathF.Max(1, c.Camera.ViewWidthMetres / 75); var mid = g.Mark.Mid;
        if (!g.Can) { ui.Word(mid, 3 * up, g.Why, Red, 16); return; }
        var ours = g.Ours > 0; ui.Word(mid, 5 * up, Commands.AimWords(g.Seconds, true, ours), ours ? Red : White, 16);
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans || b.Act == Act.Dead) continue; var p = new Vector2((float)b.X, (float)b.Z);
            if (b.Id == g.Marker) ui.Ring(p, 1.1f + 0.3f * MathF.Sin(_clock * 6), White, 2.5f); else if (ours && g.Mark.Holds(p, g.Danger)) ui.Ring(p, 0.7f, Red, 2);
        }
    }

    // ---- The bar

    private void Bar(PlayContext c, IUi ui, CallAim aim)
    {
        var size = new Vector2(TileSize); var pad = MathF.Max(3, TileSize * 0.08f); var lit = aim.Bar; var measure = ui is Ui u ? u.Measurer : null; var has = ui is Ui hu ? hu.Holds : null;
        // the label over the first column: "Calls (Y)", the key as the player set it ("Calls (Caps Lock)" in W A S D)
        var key = c.Map["calls"]; if (!ReferenceEquals(key, _labelKey)) { _labelKey = key; _label = "Calls (" + KeyMap.Shown(key) + ")"; }
        var labelSize = MathF.Max(8, InterfaceData.Now.Calls.Label); var first = CellAt(aim, 0); ui.TextAt(new Vector2(first.X + 2, first.Y - labelSize * 1.3f - 2), _label, lit ? Orange : Bone, labelSize); if (Shown(aim) > 0) c.Labels.Keep(new Vector2(first.X, first.Y - labelSize * 1.3f - 2), new Vector2(CellWide, labelSize * 1.3f + 2)); // v0.3.9: no label over the bar
        for (var k = 0; k < Shown(aim); k++)
        {
            ref readonly var info = ref aim.Infos[k]; var cell = CellAt(aim, k); var at = TileAt(aim, k); var strike = info.Kind == CallKind.Strike; var can = info.Why == "" || strike && aim.HasShip && aim.Ship.Why == "" /* v0.3.10 (v0310-hand): the ship's run is load 8 */; var held = aim.InHand == k;
            var frame = held ? lit ? Bone : Orange : lit ? Orange : new Vector4(0, 0, 0, 0.9f); var edge = held || lit ? 2f : 1.5f; c.Labels.Keep(cell, new Vector2(CellWide, CellTall - TileGap));
            ui.Box(at - new Vector2(edge), size + new Vector2(2 * edge), frame, 3); ui.Box(at, size, Dark, 3);
            ui.Icon(IconOf(k, info.Name), at + new Vector2(pad), TileSize - 2 * pad, can ? null : Grey);
            if (info.Left > 0 && info.Cooldown > 0 && !strike /* no wait shades the Sparrows out */) { var share = Math.Clamp(info.Left / info.Cooldown, 0, 1); ui.Box(at + new Vector2(0, size.Y * (1 - share)), new Vector2(size.X, size.Y * share), Shade, 0); ui.TextAt(at + new Vector2(size.X / 2, size.Y / 2 - 8), Clock(info.Left), Bone, 14, middle: true); }
            ui.TextAt(at + new Vector2(3, 1), KeyNumbers[k], lit ? Orange : Bone with { W = 0.8f }, lit ? 15 : 12);
            // v0.3.3 (v033-panel, P3): its name under the tile (shrunk a little, then cut, to fit its column), then its price (red where the stores are short)
            var name = NameOf(k, info.Shown, measure, out var nameSize); var y = at.Y + size.Y + 2;
            var nameWide = measure?.Invoke(name, nameSize) ?? name.Length * nameSize * 0.55f; ui.TextAt(new Vector2(cell.X + (CellWide - nameWide) / 2, y), name, can ? Bone : Ui.Dim, nameSize); y += NameSize * 1.25f;
            if (strike) { var says = StrikeWords(aim, info); ui.TextAt(new Vector2(cell.X + (CellWide - (measure?.Invoke(says, PriceSize) ?? says.Length * PriceSize * 0.55f)) / 2, y), says, info.Why == "" ? Bone : Ui.Dim, PriceSize); } // v0.3.10 (v0310-hand): its loads were paid for when they were hung
            else if (!CostCard.Free(info.Cost))
            {
                var price = PriceSize; var wide = CostCard.RowWide(info.Cost, price, 0, 0, measure, has); if (wide > CellWide && wide > 0) { price *= CellWide / wide; wide = CellWide; }
                CostCard.Row(ui, new Vector2(cell.X + (CellWide - wide) / 2, y), info.Cost, price, _have.Have, 0, 0, measure, has, can ? null : Ui.Dim);
            }
            ui.Hint(cell, new Vector2(CellWide, CellTall - TileGap), Tip(k, info));
        }
    }

    /// <summary>v0.3.3 (v033-panel, P3): a call's name as it fits its column: shrunk to at most a fifth smaller, then cut with "…". Made again only when the name changes.</summary>
    private string NameOf(int k, string shown, Func<string, float, float>? measure, out float size)
    {
        if (ReferenceEquals(_namesOf[k], shown) && _names[k] is { } had) { size = _nameSize[k]; return had; }
        _namesOf[k] = shown; size = NameSize; var room = CellWide - 4; var full = measure?.Invoke(shown, size) ?? shown.Length * size * 0.55f;
        if (full > room) size = MathF.Max(NameSize * 0.8f, size * room / MathF.Max(1, full)); _nameSize[k] = size; return _names[k] = measure is null ? shown : CostCard.Fit(shown, room, size, measure);
    }

    /// <summary>The tile's tip: its name, its price, and Ready, Ready in 3:20 or why not. Made again only when one of them changes.</summary>
    private string Tip(int k, in CallInfo info)
    {
        var strike = info.Kind == CallKind.Strike; var left = strike ? 0 : (int)MathF.Ceiling(info.Left); var key = HashCode.Combine(left, info.Why, info.Cost, info.Number, info.ReadyWith(CraftLoad.Crew)); if (_tips[k] is { } had && _tipKey[k] == key) return had; _tipKey[k] = key;
        var state = info.Why != "" && info.Why != "Not ready" ? info.Why : left > 0 ? "Ready in " + Clock(info.Left) : "Ready";
        if (strike) return _tips[k] = info.Why != "" ? $"{info.Shown}\n{info.Why}" : $"{info.Shown}\n{Pick(ReadyWords, info.ReadyWith(CraftLoad.Crew))}"; if (CostCard.Free(info.Cost)) return _tips[k] = $"{info.Shown}\n{state}"; // v0.3.10 (v0310-hand)
        return _tips[k] = $"{info.Shown}\n{Fallback.Price(info.Cost)}\n{state}";
    }

    private readonly string[] _icons = new string[8], _iconsOf = new string[8];
    /// <summary>"call.orbital": the tile's picture name, made once per call.</summary>
    private string IconOf(int k, string name) { if (_iconsOf[k] != name || _icons[k] is null) { _iconsOf[k] = name; _icons[k] = "call." + name; } return _icons[k]; }

    private static readonly Dictionary<int, string> Clocks = [];
    /// <summary>"45 s" under two minutes, else "12:40". Each made once.</summary>
    private static string Clock(float seconds)
    {
        var s = Math.Max(0, (int)MathF.Ceiling(seconds)); if (Clocks.TryGetValue(s, out var w)) return w; return Clocks[s] = s < 120 ? $"{s} s" : $"{s / 60}:{s % 60:00}";
    }
}
