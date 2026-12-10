using System.Numerics;
using System.Runtime.CompilerServices;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>v0.3.2 (v032-orbit, G01): what the call bar, the hands (CommandsCalls.cs) and the small map (WarMap.Calls.cs) share in one battle. Made once per battle.</summary>
public sealed class CallAim
{
    private static readonly ConditionalWeakTable<PlayContext, CallAim> Each = new();
    public static CallAim Of(PlayContext c) => Each.GetOrCreateValue(c);

    /// <summary>The bar is lit (the calls key): 1 to 4 pick a call.</summary>
    public bool Bar;
    /// <summary>The call in hand (its number), -1 none; where its stroke began (a bombing run's drag), null none.</summary>
    public int InHand = -1; public Vector2? From;
    /// <summary>A tile clicked this frame: the hands pick it up (-1 none).</summary>
    public int Want = -1;
    /// <summary>The calls as the ship's player sees them now.</summary>
    public readonly CallInfo[] Infos = new CallInfo[8]; public int InfoN;
    /// <summary>The small map's frame on the window (WarMap.Calls.cs, each frame it is drawn), and the frame number it was last seen.</summary>
    public Vector2 MapAt, MapSize; public int MapFrame = -1;
    public CallKind Kind(int n) => (uint)n < (uint)InfoN ? Infos[n].Kind : CallKind.Shelling;
}

/// <summary>v0.3.2 (v032-orbit, G01): calls from orbit on the window. The bar of call tiles against the small map's right edge (the person playing the ship, in a war): icon, cooldown, key
/// number, tip with price and reason. The aim of a call in hand. Each call on its way on the ground, for both sides: the mark, the man pointing it out (ours only), the ring filling while
/// the orange smoke stands and the seconds; "Called off". The bug player reads it in the bugs' words. Draws only; the hands are in CommandsCalls.cs.</summary>
public sealed class CallMarks : IPlayPart
{
    public string Name => "Calls from orbit";
    /// <summary>Before the hands (Commands, 60), so a click on a tile is never a box on the ground.</summary>
    public int Order => 58;

    private static readonly Vector4 Orange = new(1f, 0.45f, 0.12f, 0.95f), Dark = new(0.012f, 0.012f, 0.014f, 0.78f), Shade = new(0, 0, 0, 0.62f), Grey = new(0.45f, 0.45f, 0.45f, 0.75f),
        Bone = new(0.86f, 0.82f, 0.72f, 1), White = new(0.85f, 0.83f, 0.76f, 0.9f);
    private static Vector4 Red => Palette.Bad with { W = 0.95f };
    private const string CalledOff = "Called off", SkyKey = "sky.ring", SkyWords = "Fire falls here";
    private static readonly string[] KeyNumbers = ["1", "2", "3", "4"];

    private readonly CallNow[] _now = new CallNow[16]; private int _nowN; private int _frame; private float _clock; private Vector2? _at; private int _over = -1;
    private readonly string[] _tips = new string[8]; private readonly int[] _tipKey = new int[8];

    public CallMarks(PlayContext c) { }
    public void Dispose() { }

    private static bool BarShown(PlayContext c, CallAim aim) => c.War is not null && c.Me == Side.Humans && !c.MapOpen && !c.ResearchOpen && c.Direct == DirectView.None && aim.InfoN > 0 && aim.MapFrame >= 0;
    private static float TileSize => MathF.Max(24, InterfaceData.Now.Calls.Tile);
    private static float TileGap => MathF.Max(0, InterfaceData.Now.Calls.Gap);
    private static Vector2 TileAt(CallAim aim, int k) => new(aim.MapAt.X + aim.MapSize.X + 8, aim.MapAt.Y + k * (TileSize + TileGap));

    public void Update(PlayContext c, PlayInput input)
    {
        _clock += input.Dt; var aim = CallAim.Of(c); aim.InfoN = c.War is { } war && c.Me == Side.Humans ? war.CopyCallInfos(aim.Infos) : 0; _at = input.OverPanel ? null : c.Ground(input.Mouse); _over = -1;
        if (!BarShown(c, aim)) return; var size = new Vector2(TileSize);
        for (var k = 0; k < Math.Min(4, aim.InfoN); k++)
        {
            var at = TileAt(aim, k); if (input.Mouse.X < at.X || input.Mouse.Y < at.Y || input.Mouse.X >= at.X + size.X || input.Mouse.Y >= at.Y + size.Y) continue; _over = k; input.OverPanel = true;
            if (input.LeftPressed) { aim.Want = k; input.LeftPressed = input.LeftReleased = false; } return;
        }
    }

    public void Draw(PlayContext c, IUi ui)
    {
        _frame++; if (c.War is not { } war) return; var aim = CallAim.Of(c); var bugs = c.Me == Side.Bugs;
        _nowN = war.CopyCalls(_now); for (var k = 0; k < _nowN; k++) OnGround(c, ui, _now[k], bugs);
        if (!bugs && aim.InHand >= 0 && c.Direct == DirectView.None) Aim(c, ui, war, aim);
        if (BarShown(c, aim)) Bar(ui, aim);
    }

    // ---- On the ground

    private void OnGround(PlayContext c, IUi ui, in CallNow n, bool bugs)
    {
        var mid = n.Mark.Mid; var r = MathF.Max(3.5f, c.Camera.ViewWidthMetres / 40); var up = MathF.Max(1, c.Camera.ViewWidthMetres / 75);
        switch (n.Stage)
        {
            case CallStage.Off: Commands.CallMark(ui, n.Mark, Grey, 2, true); ui.Word(mid, 3 * up, CalledOff, Grey, 16); return;
            case CallStage.Marking:
            {
                Commands.CallMark(ui, n.Mark, Orange with { W = 0.6f }, 2, true); var pulse = 0.5f + 0.5f * MathF.Sin(_clock * 6);
                if (n.Marker >= 0) foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == n.Marker && b.Act != Act.Dead) { ui.Ring(new Vector2((float)b.X, (float)b.Z), 0.9f + 0.4f * pulse, Orange with { W = 0.5f + 0.5f * pulse }, 2.5f); break; }
                if (n.Kind == CallKind.Bombing) Arrow(ui, n, Orange with { W = 0.5f }); return;
            }
        }
        if (n.Stage == CallStage.Landing && n.Until <= 0) return; // all landed (a run's craft still climbing out)
        Commands.CallMark(ui, n.Mark, Orange, 2.5f, false); if (n.Kind == CallKind.Bombing) Arrow(ui, n, Orange);
        var part = n.Stage == CallStage.Falling ? 0 : Math.Clamp(1 - n.Lands / MathF.Max(0.1f, n.Of), 0, 1); ui.Ring(mid, r, Orange with { W = 0.35f }, 3); ui.Ring(mid, r, Orange, 5, part);
        if (n.Stage != CallStage.Landing) ui.Word(mid, 1, Commands.AimWords(MathF.Ceiling(n.Lands), true, false), Orange, 22);
        if (bugs) ui.Word(mid, 5 * up, BugNames.Shown(SkyKey, SkyWords), Orange, 16);
    }

    /// <summary>A bombing run's way: a line from its start to its end and a head at the end.</summary>
    private static void Arrow(IUi ui, in CallNow n, Vector4 colour)
    {
        Vector2 a = new(n.X, n.Z), b = new(n.ToX, n.ToZ); var d = b - a; var len = d.Length(); if (len < 1) return; d /= len; var side = new Vector2(-d.Y, d.X); var head = MathF.Min(8, len * 0.2f);
        ui.Line(a, b, colour, 2.5f); ui.Line(b, b - d * head + side * head * 0.6f, colour, 2.5f); ui.Line(b, b - d * head - side * head * 0.6f, colour, 2.5f);
    }

    // ---- The call in hand

    private void Aim(PlayContext c, IUi ui, IWar war, CallAim aim)
    {
        if (_at is not { } at && aim.From is null) return; var from = aim.From ?? _at!.Value; var to = aim.Kind(aim.InHand) == CallKind.Bombing && _at is { } end ? end : from;
        var g = war.GuessCall(new Sim.Order(OrderKind.Call, -1, from.X, from.Y, to.X, to.Y, What: aim.InHand));
        if (!g.Can && string.IsNullOrEmpty(g.Why)) return; // an online guest: no answer from the host yet for this stroke (it comes in a frame or two)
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

    private void Bar(IUi ui, CallAim aim)
    {
        var size = new Vector2(TileSize); var pad = MathF.Max(3, TileSize * 0.08f);
        for (var k = 0; k < Math.Min(4, aim.InfoN); k++)
        {
            ref readonly var info = ref aim.Infos[k]; var at = TileAt(aim, k); var can = info.Why == ""; var held = aim.InHand == k;
            ui.Box(at - new Vector2(1.5f), size + new Vector2(3), held ? Orange : aim.Bar ? Bone with { W = 0.85f } : new Vector4(0, 0, 0, 0.9f), 3); ui.Box(at, size, Dark, 3);
            ui.Icon(IconOf(k, info.Name), at + new Vector2(pad), TileSize - 2 * pad, can ? null : Grey);
            if (info.Left > 0 && info.Cooldown > 0) { var share = Math.Clamp(info.Left / info.Cooldown, 0, 1); ui.Box(at + new Vector2(0, size.Y * (1 - share)), new Vector2(size.X, size.Y * share), Shade, 0); ui.TextAt(at + new Vector2(size.X / 2, size.Y / 2 - 8), Clock(info.Left), Bone, 14, middle: true); }
            ui.TextAt(at + new Vector2(3, 1), KeyNumbers[k], aim.Bar ? Orange : Bone with { W = 0.7f }, 12);
            ui.Hint(at, size, Tip(k, info));
        }
    }

    /// <summary>The tile's tip: its name, its price, and Ready, Ready in 3:20 or why not. Made again only when one of them changes.</summary>
    private string Tip(int k, in CallInfo info)
    {
        var left = (int)MathF.Ceiling(info.Left); var key = HashCode.Combine(left, info.Why, info.Cost); if (_tips[k] is { } had && _tipKey[k] == key) return had; _tipKey[k] = key;
        var state = info.Why != "" && info.Why != "Not ready" ? info.Why : left > 0 ? "Ready in " + Clock(info.Left) : "Ready";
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
