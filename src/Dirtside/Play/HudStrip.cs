using System.Globalization;
using System.Numerics;
using Dirtside.Places;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// The slim top bar (plan H, items 19 and 20): full width, see-through. At the left the resource strip, one cell per good: its icon (v0.1.1, the owner: icons only, the name in the tip),
/// what can be spent now (<see cref="StockNow.Ready"/>; v0.1.2: no "/room"), the rate, and a fill line that turns orange when the stores are nearly full; the mouse resting on a cell names the good, a click opens Supply.
/// At the right the clock and the people, then Pause, the speeds and Menu. Words are made again every 10 ticks or when a number changes, not every frame.
/// When the window is narrow the rates go first, then the counts' words get shorter; the icons and numbers stay. v0.1.2 (economy W1): the population "used / cap" among the counts.
/// Without the icon sheet each good shows as a square of its colour.
/// </summary>
public sealed class HudStrip
{
    /// <summary>What the player asked for with a click.</summary>
    public enum Ask { None, Pause, Speed, Menu, Supply } // v0.3.2 (playtest, G28): Count went with the idle count (it left the bar in v0.1.4)
    /// <summary>One count at the right: its word, its number, and whether it is the bugs' (orange).</summary>
    /// <summary>One count at the right. Text (v0.1.2, economy W1): drawn in place of the number ("41 / 66", the population and its cap); Icon: a picture before the word;
    /// Tip: lines shown when the mouse rests on it.</summary>
    public readonly record struct Count(string Label, string Short, int Number, bool Glow = false, string? Text = null, string Icon = "", string Tip = "", bool Warn = false);

    private sealed class Cell { public Good Good; public string Name = "", Amount = "", Rate = "", Tip = "", Call = "", Icon = ""; public Vector4 Square, RateInk; public float Fill; public int Ready = -1, Most = -1; public float In = float.NaN, Out = float.NaN; public bool Low, Full; }
    private static Vector4 Green => Palette.Good; private static Vector4 Amber => Palette.Warn; // v0.1.2 (app): good, careful and bad from the colour set the player chose (AppLook.cs)
    private const float Gap = 7, CountGap = 12, PauseWide = 52, SpeedWide = 34, MenuWide = 48; // Gap: what the interface leaves between things on one line
    private readonly Cell[] _cells = new Cell[10]; private int _cellsN; private readonly StockNow[] _stock = new StockNow[16]; private long _asked = -1000;
    private readonly string[] _numbers = new string[10000]; private string _clock = ""; private int _clockAt = -1; private string _fps = ""; private int _fpsAt = -1;
    private readonly Func<string, float, float>? _measure;

    /// <summary>Where everything stood in the last frame, for the tests: the bar's two parts, left, top, right, bottom.</summary>
    public Vector4 Left { get; private set; }
    public Vector4 Right { get; private set; }
    /// <summary>How much was left out to fit the window: 0 everything, 1 no rates, 2 short counts too, 3 no room ("/200") too, 4 some cells or counts left out.</summary>
    public int Narrow { get; private set; }

    /// <param name="measure">The width of words in points at a size (the real letters); null: a guess from the number of letters.</param>
    public HudStrip(Func<string, float, float>? measure = null) { _measure = measure; for (var i = 0; i < _cells.Length; i++) _cells[i] = new Cell(); }

    private float M(string s, float size) => _measure?.Invoke(s, size) ?? s.Length * size * 0.58f;
    private string Num(int n) => n is >= 0 and < 10000 ? _numbers[n] ??= n.ToString(CultureInfo.InvariantCulture) : n.ToString(CultureInfo.InvariantCulture);

    /// <summary>The bar, every frame. Chosen: the speed asked for (an index into speeds) when the answer is <see cref="Ask.Speed"/>.</summary>
    /// <param name="fps">Frames a second, shown only while the developer panel is open; below 0: not shown.</param>
    /// <param name="pauseOff">v0.3 (online war): why Pause can't be pressed now ("No pauses left"), or null. An online war passes no speeds: 1x only.</param>
    /// <param name="wanted">v0.3.2 (playtest, item 6): the speed the player chose before the rules slowed it to 1x by themselves (0: not slowed); its button gets a dim amber underline.</param>
    public Ask Draw(IUi ui, IWar? war, double time, float speed, ReadOnlySpan<float> speeds, ReadOnlySpan<Count> counts, float fps, out int chosen, string? pauseOff = null, float wanted = 0)
    {
        chosen = -1; var ask = Ask.None; if (war is { AtWar: true }) Refresh(war); else _cellsN = 0;
        var size = ui.Size; float bar = UiStyle.TopBar, pad = UiStyle.Pad, small = UiStyle.TextSmall, strip = UiStyle.TextStrip;
        var right = 2 * pad + PauseWide + speeds.Length * (SpeedWide + Gap) + Gap + MenuWide; right = MathF.Min(right, size.X);
        var left = MathF.Max(0, size.X - right);

        // How much fits: try each way of leaving things out, the fullest first.
        var sec = (int)Math.Max(0, time); if (sec != _clockAt) { _clockAt = sec; _clock = string.Create(CultureInfo.InvariantCulture, $"{sec / 60:00}:{sec % 60:00}"); }
        var showFps = fps >= 0; if (showFps && (int)fps != _fpsAt) { _fpsAt = (int)fps; _fps = Num(Math.Max(0, _fpsAt)) + " fps"; }
        var roomSlot = M("/9.9k", small); var rateSlot = M("+99.9", small); var numberSlot = M("9999", strip);
        if (_fullFor != _fullWord) { _fullFor = _fullWord; var w = M(_fullWord, small); _fullSize = w > rateSlot ? small * rateSlot / w : small; } // v0.3.3 (v033-playtest): a longer word is drawn smaller to keep to the rate's slot
        // v0.1.2 (night W1, board q18: the dial ON the top bar): a war leaves room for the sun and moon dial just before the clock (DayDial draws it there).
        DayDial.Slot = default; var dialW = war is { AtWar: true } ? MathF.Max(8, bar - 2) + CountGap * 0.5f : 0;
        var clockW = M("00:00", strip) + CountGap + dialW; var fpsW = showFps ? M("999 fps", small) + CountGap : 0; var level = 0; float cellW = 0, countsW = 0; var cellsShown = _cellsN; var countsShown = counts.Length;
        for (; level <= 3; level++)
        {
            cellW = CellWide(level, roomSlot, rateSlot); countsW = CountsWide(counts, counts.Length, level >= 2, numberSlot);
            if (pad + _cellsN * (cellW + Gap) + countsW + clockW + fpsW + pad <= left) break;
        }
        if (level > 3)
        {
            // Still too narrow: as many cells as fit beside the clock, then as many counts as fit after them.
            level = 3; cellW = CellWide(3, roomSlot, rateSlot); cellsShown = Math.Clamp((int)((left - 2 * pad - clockW - fpsW) / (cellW + Gap)), 0, _cellsN); countsShown = counts.Length;
            while (countsShown > 0 && pad + cellsShown * (cellW + Gap) + CountsWide(counts, countsShown, true, numberSlot) + clockW + fpsW + pad > left) countsShown--;
            if (pad + cellsShown * (cellW + Gap) + clockW + fpsW + pad > left) { showFps = false; fpsW = 0; } countsW = CountsWide(counts, countsShown, true, numberSlot); Narrow = 4;
        }
        else Narrow = level;

        Left = new Vector4(0, 0, left, bar); Right = new Vector4(left, 0, left + right, bar);
        if (left > 0 && ui.Panel("top", "", Vector2.Zero, new Vector2(left, bar), movable: false))
        {
            var ink = (bar - strip * 1.2f) / 2; var inkSmall = (bar - small * 1.2f) / 2;
            for (var i = 0; i < cellsShown; i++)
            {
                var c = _cells[i]; var at = new Vector2(pad + i * (cellW + Gap), 0); if (i > 0) ui.SameLine(); ui.Call(c.Call); if (ui.Button("", cellW)) ask = Ask.Supply; ui.Hint(at, new Vector2(cellW, bar), c.Tip);
                var x = at.X + 3; var icon = MathF.Min(UiStyle.TopIcon, bar - 2);
                if (ui is Ui real && !real.HasIcon(c.Icon)) ui.Box(new Vector2(x + (icon - UiStyle.Square) / 2, (bar - UiStyle.Square) / 2), new Vector2(UiStyle.Square), c.Square, 1); // no sheet: the good's colour
                else { ui.Box(new Vector2(x - 1, (bar - icon) / 2 - 1), new Vector2(icon + 2), Ui.Bone with { W = UiStyle.TopPlate }, 3); ui.Icon(c.Icon, new Vector2(x, (bar - icon) / 2), icon, new Vector4(UiStyle.TopBright, UiStyle.TopBright, UiStyle.TopBright, 1)); } // v0.1.1b (note 28): brighter, on a faint light plate
                x += icon + 4;
                ui.TextAt(new Vector2(x + UiStyle.AmountSlot - M(c.Amount, strip), ink), c.Amount, Ui.Bone, strip); x += UiStyle.AmountSlot + 2; // right-aligned in its slot, so it doesn't jiggle
                if (level < 1 && c.Full) ui.TextAt(new Vector2(x, inkSmall), _fullWord, Ui.Bone, _fullSize); // v0.3.3 (v033-playtest, P8): a store at its most says so in the rate's place, plainly (no pulse, no sound)
                else if (level < 1 && c.Rate != "") ui.TextAt(new Vector2(x, inkSmall), c.Rate, c.RateInk, small);
                if (c.Fill > 0) ui.Box(new Vector2(at.X, bar - UiStyle.Edge - UiStyle.FillLine), new Vector2(cellW * MathF.Min(1, c.Fill), UiStyle.FillLine), c.Fill >= UiStyle.FullAt ? Ui.Orange : Ui.Bone with { W = UiStyle.FillAlpha });
                if (c.Low) { var beat = MathF.Max(0.2f, InterfaceData.Now.LowStock.Pulse); var glow = 0.5f + 0.5f * MathF.Cos((float)(time % beat) / beat * MathF.Tau); ui.Box(new Vector2(at.X, 1), new Vector2(cellW, bar - 2), Amber with { W = 0.12f + 0.28f * glow }, 3); } // v0.1.2 (ui-build W4; B13 gap 52): falling, under five minutes left: it pulses (no sound)
            }
            // The counts, right-aligned: the clock, the people, fps.
            var cx = left - pad - clockW - countsW - fpsW + CountGap; if (dialW > 0) { var d = MathF.Max(8, bar - 2); DayDial.Slot = new Vector4(cx, (bar - d) / 2, d, d); }
            ui.TextAt(new Vector2(cx + dialW, ink), _clock, Ui.Bone, strip); cx += clockW;
            for (var i = 0; i < countsShown; i++)
            {
                var n = counts[i]; var word = level >= 2 ? n.Short : n.Label; var from = cx;
                if (n.Icon != "" && ui is Ui hasIcon && hasIcon.HasIcon(n.Icon)) { var icon = MathF.Min(UiStyle.TopIcon, bar - 2) * 0.8f; ui.Icon(n.Icon, new Vector2(cx, (bar - icon) / 2), icon, new Vector4(UiStyle.TopBright, UiStyle.TopBright, UiStyle.TopBright, 1)); cx += icon + 3; } // v0.1.2: the population's picture
                ui.TextAt(new Vector2(cx, inkSmall), word, Ui.Dim, small); cx += M(word, small) + 3; var text = n.Text ?? Num(n.Number); ui.TextAt(new Vector2(cx, ink), text, n.Warn ? Ui.Orange : n.Glow ? Ui.Glow : Ui.Bone, strip); cx += (n.Text is null ? numberSlot : MathF.Max(numberSlot, M(text, strip))) + CountGap;
                if (n.Tip != "") ui.Hint(new Vector2(from, 0), new Vector2(cx - from, bar), n.Tip);
            }
            if (showFps) ui.TextAt(new Vector2(cx, inkSmall), _fps, Ui.Dim, small);
        }
        if (left > 0) ui.EndPanel();
        if (ui.Panel("top time", "", new Vector2(left, 0), new Vector2(right, bar), movable: false))
        {
            if (ui.Button(speed > 0 ? "Pause" : "Go on", PauseWide, speed > 0 ? pauseOff : null)) ask = Ask.Pause; var tipRow = new Vector2(0, bar); ui.Hint(new Vector2(left + pad, 0), tipRow with { X = PauseWide }, "Key: Space"); // v0.3.2 (playtest, item 9): the keys, nothing more
            for (var i = 0; i < speeds.Length; i++) { ui.SameLine(); var name = SpeedName(speeds, i); ui.Call("time." + name); if (ui.Button(name, SpeedWide)) { ask = Ask.Speed; chosen = i; } ui.Hint(new Vector2(left + pad + PauseWide + Gap + i * (SpeedWide + Gap), 0), tipRow with { X = SpeedWide }, "Keys: -  +");
                if (speed == speeds[i]) { var row = MathF.Min(UiStyle.StripRow, bar); var x = left + pad + PauseWide + Gap + i * (SpeedWide + Gap); ui.Box(new Vector2(x, (bar - row) / 2 + row - UiStyle.Underline), new Vector2(SpeedWide, UiStyle.Underline), Ui.Orange); }
                else if (wanted > 0 && wanted == speeds[i]) { var row = MathF.Min(UiStyle.StripRow, bar); var x = left + pad + PauseWide + Gap + i * (SpeedWide + Gap); ui.Box(new Vector2(x, (bar - row) / 2 + row - UiStyle.Underline), new Vector2(SpeedWide, UiStyle.Underline), Amber with { W = 0.5f }); } } // the lit one, underlined; v0.3.2: the one chosen before the rules slowed it, dim amber
            ui.SameLine(); if (ui.Button("Menu", MenuWide)) ask = Ask.Menu; ui.Hint(new Vector2(left + pad + PauseWide + Gap + speeds.Length * (SpeedWide + Gap), 0), tipRow with { X = MenuWide }, "Key: Esc");
        }
        ui.EndPanel(); return ask;
    }

    private static readonly string[] Speed4 = ["1/4", "1/2"]; private readonly Dictionary<float, string> _speedNames = [];
    /// <summary>The name of a speed's button, as the tutorial and the smoke script know it: "1/4", "1/2", "1x", "16x".</summary>
    public string SpeedName(ReadOnlySpan<float> speeds, int i) { if (i < 2) return Speed4[i]; var s = speeds[i]; if (!_speedNames.TryGetValue(s, out var n)) _speedNames[s] = n = string.Create(CultureInfo.InvariantCulture, $"{s:0}x"); return n; }

    /// <summary>v0.1.2 (3-hour run issue 19): no "/room" on the bar any more (it was the ship's room, and showed even on howitzers).</summary>
    private static float CellWide(int level, float roomSlot, float rateSlot) => 3 + MathF.Min(UiStyle.TopIcon, UiStyle.TopBar - 2) + 4 + UiStyle.AmountSlot + 2 + (level < 1 ? rateSlot + 4 : 0);
    private float CountsWide(ReadOnlySpan<Count> counts, int n, bool shorter, float numberSlot)
    {
        var w = 0f; for (var i = 0; i < n; i++) { var c = counts[i]; w += M(shorter ? c.Short : c.Label, UiStyle.TextSmall) + 3 + (c.Text is null ? numberSlot : MathF.Max(numberSlot, M(c.Text, UiStyle.TextStrip))) + CountGap + (c.Icon != "" ? MathF.Min(UiStyle.TopIcon, UiStyle.TopBar - 2) * 0.8f + 3 : 0); } return w;
    }

    /// <summary>Every 10 ticks: the side's stocks, and new words only where a number changed.</summary>
    private void Refresh(IWar war)
    {
        if (war.Tick - _asked < 10 && war.Tick >= _asked) return; _asked = war.Tick;
        var side = BugUi.Playing(war) ? Side.Bugs : Side.Humans; if (side != _side) { _side = side; foreach (var c in _cells) { c.Name = ""; c.Most = -1; } _fullWord = side == Side.Bugs ? BugUi.Word("strip.full", "full") : "full"; } // v0.2.1 (v021-bugui): the side the person plays; its words anew
        var n = war.CopyStocks(side, _stock); _cellsN = 0;
        if (side == Side.Bugs) { foreach (var g in BugGoods) Put(war, Find(n, g)); return; } // the Hive's stores: iron, copper, coal and sap
        foreach (var g in UiStyle.Goods) Put(war, Find(n, g));
        if (Array.IndexOf(UiStyle.Goods, Good.Rockets) < 0 && Find(n, Good.Rockets) is { } r && (r.Most > 0 || r.Has > 0)) Put(war, r); // Build 5: rockets, once Rocketry gives them room (or some are held)
        if (Array.IndexOf(UiStyle.Goods, Good.Steel) < 0 && Find(n, Good.Steel) is { Has: > 0 } st) Put(war, st); // v0.1.1 (A5): steel, once some is held
        foreach (var g in (ReadOnlySpan<Good>)[Good.Howitzer, Good.Mortar]) if (Array.IndexOf(UiStyle.Goods, g) < 0 && Find(n, g) is { Ready: > 0 } s) Put(war, s); // only while there are some
    }
    /// <summary>v0.2.1 (v021-bugui): what the Hive keeps, in a war played as the bugs.</summary>
    private static readonly Good[] BugGoods = [Good.Iron, Good.Copper, Good.Coal, Good.Food]; private Side _side = Side.Humans;
    /// <summary>v0.3.3 (v033-playtest, P8): the word for a full store ("full"; the bug player's from bug_names.json strip.full), and the size it is drawn at.</summary>
    private string _fullWord = "full"; private string? _fullFor; private float _fullSize = UiStyle.TextSmall;
    private StockNow Find(int n, Good g) { for (var i = 0; i < n; i++) if (_stock[i].Good == g) return _stock[i]; return new StockNow(g, 0, 0, 0); }

    private void Put(IWar war, in StockNow s)
    {
        if (_cellsN == _cells.Length) return; var c = _cells[_cellsN++]; var ready = Math.Max(0, s.Ready); if (c.Good == s.Good && c.Ready == ready && c.Most == s.Most && c.In == s.In && c.Out == s.Out && c.Name != "") return;
        if (c.Good != s.Good || c.Name == "") { c.Good = s.Good; c.Name = _side == Side.Bugs ? BugUi.Good(war, s.Good) : war.NameOf(s.Good); var look = WarLook.Of(s.Good); c.Square = new Vector4(look, 1); c.Call = "strip." + c.Name.ToLowerInvariant(); c.Icon = CostCard.SmallIconOf(s.Good); }
        c.Ready = ready; c.Most = s.Most; c.In = s.In; c.Out = s.Out; c.Amount = Num(ready); c.Fill = s.Most > 0 ? ready / (float)s.Most : 0; c.Full = s.Most > 0 && ready >= s.Most;
        var net = s.In - s.Out; c.Rate = s.In == 0 && s.Out == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $"{(net >= 0 ? "+" : "")}{net:0.#}");
        c.Low = net < 0 && ready < -net * MathF.Max(0, InterfaceData.Now.LowStock.Minutes); c.RateInk = net >= 0 ? Green : c.Low ? Amber : Ui.Dim; // amber: it falls, and less than five minutes are left (interface.json lowStock.minutes)
        var other = Math.Max(0, s.Has - ready);
        c.Tip = string.Create(CultureInfo.InvariantCulture, $"{c.Name}\n{ready:N0} / {s.Most:N0}{(c.Full ? ", " + _fullWord : "")}{(other > 0 ? $", {other:N0} more at mines, farms and works" : "")}\n{s.In:0.#} in, {s.Out:0.#} out a minute"); // v0.1.1b (note 28): the name alone on its first line
    }

}
