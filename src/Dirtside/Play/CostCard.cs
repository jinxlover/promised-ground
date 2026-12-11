using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.1.1 (A4, the owner's note 26: "icons instead of words", costs on a card with a clean picture): how a price row, a tile and a cost card are laid out and drawn,
/// through <see cref="IUi"/>'s own pieces (icons, words, boxes), so the real window and the tests' stand-ins draw them the same way. <see cref="Ui"/> places them in a panel.
/// A price walks every <see cref="Good"/> through <see cref="Cost"/>'s indexer, so iron ore, rockets and steel show by themselves. Number words are made once and kept:
/// nothing is made anew each frame. Where the sheet or a name is missing, the good's word stands in for its icon.
/// </summary>
public static class CostCard
{
    /// <summary>Every good there is but None, in the enum's order: a new good shows in prices by itself.</summary>
    public static readonly Good[] Goods = [.. Enum.GetValues<Good>().Where(g => g != Good.None)];
    private static readonly string[] Names = Enum.GetValues<Good>().Select(g => "good." + Snake(g.ToString())).ToArray(), Smalls = Names.Select(n => "small." + n).ToArray(), Words = Enum.GetValues<Good>().Select(Fallback.GoodWord).ToArray();
    /// <summary>The marks a price uses besides goods.</summary>
    public const string Clock = "mark.clock", Crew = "population", FreeMark = "mark.free"; // v0.1.2 (economy W1): the crew is the population it takes, under the population's own picture
    /// <summary>What a price of nothing says.</summary>
    public const string FreeWord = "Free";

    /// <summary>"good.iron", "good.iron_ore": a good's icon on the sheet.</summary>
    public static string IconOf(Good g) => (int)g >= 0 && (int)g < Names.Length ? Names[(int)g] : "good.none";
    /// <summary>The same good drawn straight at 32 px, for the top bar ("small.good.iron").</summary>
    public static string SmallIconOf(Good g) => (int)g >= 0 && (int)g < Smalls.Length ? Smalls[(int)g] : "small.good.none";
    private static string WordOf(Good g) => (int)g >= 0 && (int)g < Words.Length ? Words[(int)g] : "";
    private static string Snake(string s) { var b = new System.Text.StringBuilder(); for (var i = 0; i < s.Length; i++) { if (i > 0 && char.IsUpper(s[i])) b.Append('_'); b.Append(char.ToLowerInvariant(s[i])); } return b.ToString(); }

    private static readonly string[] _times = new string[10000], _nums = new string[10000]; private static readonly Dictionary<int, string> _seconds = [];
    /// <summary>"x20", kept once made.</summary>
    public static string Times(int n) => n is >= 0 and < 10000 ? _times[n] ??= "x" + n.ToString(CultureInfo.InvariantCulture) : "x" + n.ToString(CultureInfo.InvariantCulture);
    /// <summary>"20", kept once made.</summary>
    public static string Num(int n) => n is >= 0 and < 10000 ? _nums[n] ??= n.ToString(CultureInfo.InvariantCulture) : n.ToString(CultureInfo.InvariantCulture);
    /// <summary>"40 s" below two minutes, "12 min" from there, kept once made.</summary>
    public static string Seconds(float seconds)
    {
        var s = (int)MathF.Round(MathF.Max(0, seconds)); if (s >= 120) s = (int)MathF.Round(s / 60f) * 60; lock (_seconds) { if (_seconds.TryGetValue(s, out var w)) return w; return _seconds[s] = s >= 120 ? $"{s / 60} min" : $"{s} s"; }
    }

    /// <summary>Nothing in it is above 0.</summary>
    public static bool Free(in Cost cost) { foreach (var g in Goods) if (cost[g] > 0) return false; return true; }
    /// <summary>The goods of a price, each above 0, in order.</summary>
    public static int Count(in Cost cost) { var n = 0; foreach (var g in Goods) if (cost[g] > 0) n++; return n; }

    /// <summary>The width of words, in points, when there are no real letters (the stand-ins').</summary>
    public static float Guess(string text, float size) => text.Length * size * 0.58f;
    private static readonly Func<string, float, float> GuessFn = Guess;

    // ---- The price row: [icon] x20 [icon] x5 ... [clock] 40 s [population] x11. Short numbers red.

    /// <summary>A price row's width in points. seconds and crew: 0 leaves them out.</summary>
    public static float RowWide(in Cost cost, float size, float seconds = 0, int crew = 0, Func<string, float, float>? measure = null, Func<string, bool>? has = null) => Walk(null, Vector2.Zero, cost, size, null, seconds, crew, measure, has, null, true);
    /// <summary>v0.1.1 (cards): the time and the crew alone, no goods: [clock] 40 s [population] x11. Returns its width.</summary>
    public static float Marks(IUi? ui, Vector2 at, float size, float seconds, int crew, Func<string, float, float>? measure = null, Func<string, bool>? has = null) => Walk(ui, at, default, size, null, seconds, crew, measure, has, null, false);

    /// <summary>Draws a price row with its top left at <paramref name="at"/>, one line <paramref name="size"/> points high; returns its width.
    /// have: what is in store (a number turns <see cref="UiStyle.Short"/> while there is less), null: not asked. has: whether the sheet holds a name; null: no sheet, words.</summary>
    public static float Row(IUi ui, Vector2 at, in Cost cost, float size, Func<Good, int>? have = null, float seconds = 0, int crew = 0, Func<string, float, float>? measure = null, Func<string, bool>? has = null, Vector4? ink = null) =>
        Walk(ui, at, cost, size, have, seconds, crew, measure, has, ink, true);

    private static float Walk(IUi? ui, Vector2 at, in Cost cost, float size, Func<Good, int>? have, float seconds, int crew, Func<string, float, float>? measure, Func<string, bool>? has, Vector4? ink, bool goods)
    {
        measure ??= GuessFn; var text = size * 0.86f; var x = at.X; var y = at.Y + (size - text * 1.2f) / 2; var colour = ink ?? Ui.Bone; var first = true;
        void Gap() { if (!first) x += size * 0.45f; first = false; }
        void Item(string icon, string word, string number, Vector4 numberInk)
        {
            Gap(); if (has?.Invoke(icon) == true) { ui?.Icon(icon, new Vector2(x, at.Y), size); x += size + 2; }
            else if (word != "") { ui?.TextAt(new Vector2(x, y), word, Ui.Dim, text); x += measure(word, text) + text * 0.3f; }
            ui?.TextAt(new Vector2(x, y), number, numberInk, text); x += measure(number, text);
        }
        var any = !goods;
        if (goods) foreach (var g in Goods)
        {
            var n = cost[g]; if (n <= 0) continue; any = true; var short_ = have is not null && have(g) < n; Item(IconOf(g), WordOf(g), Times(n), short_ ? UiStyle.Short : colour);
        }
        if (!any) { Gap(); ui?.TextAt(new Vector2(x, y), FreeWord, colour, text); x += measure(FreeWord, text); }
        if (seconds > 0) Item(Clock, "", Seconds(seconds), Ui.Dim);
        if (crew > 0) Item(Crew, "population", Times(crew), colour);
        return x - at.X;
    }

    // ---- The tile: the card's picture small, the name under it, and its price; grey with a short red reason when it can't be had now.

    /// <summary>Letter sizes on a tile of this width.</summary>
    private static float LabelSize(float width) => MathF.Max(9, 11 * width / UiStyle.Tile);
    private static float RowSize(float width) => MathF.Max(8, UiStyle.RowIcon * 0.8f * width / UiStyle.Tile);
    /// <summary>How tall a tile is: the square, a row for the price, a line for the reason.</summary>
    public static float TileTall(float width, bool price, bool reason) => TileTall(width, price, reason ? 1 : 0);
    /// <summary>v0.1.1 (cards): the same with the reason in this many lines.</summary>
    public static float TileTall(float width, bool price, int reasonLines) => TileTall(width, price ? 1 : 0, reasonLines);
    /// <summary>v0.1.3 (playtest #28, #31, #38): the same with the price in this many lines.</summary>
    public static float TileTall(float width, int priceLines, int reasonLines) => NameTop(width) + NameLines * LabelSize(width) * 1.2f + 2 + Math.Max(0, priceLines) * (RowSize(width) + 4) + (reasonLines > 0 ? reasonLines * ReasonSize(width) * 1.2f + 2 : 0);
    /// <summary>v0.1.3 (playtest #28, #31, #38): the lines a tile's price takes: goods go on one line while they fit inside the tile, then on the next, so no price ever runs
    /// past its tile into the next (the Construction Vehicle's four goods ran over the Clearing squad's two). A free price is one line.</summary>
    public static int PriceLines(in Cost cost, float width, Func<string, float, float>? measure = null, Func<string, bool>? has = null)
    {
        width = MathF.Max(16, width); var rs = RowSize(width); var room = width - 6; var gap = rs * 0.45f; var lines = 1; var x = 0f;
        foreach (var g in Goods) { var n = cost[g]; if (n <= 0) continue; var w = ItemWide(g, n, rs, measure, has); if (x > 0 && x + gap + w > room) { lines++; x = w; } else x += (x > 0 ? gap : 0) + w; }
        return lines;
    }
    /// <summary>One good of a price: its icon (or word) and "x20", in points.</summary>
    private static float ItemWide(Good g, int n, float size, Func<string, float, float>? measure, Func<string, bool>? has)
    {
        measure ??= GuessFn; var text = size * 0.86f; var icon = has?.Invoke(IconOf(g)) == true ? size + 2 : WordOf(g) != "" ? measure(WordOf(g), text) + text * 0.3f : 0; return icon + measure(Times(n), text);
    }
    /// <summary>v0.1.8 (round 2, item 4): a price in two, for two lines: the first half of its goods (rounded up), and the rest.</summary>
    public static (Cost First, Cost Second) Halves(in Cost cost)
    {
        var half = (Count(cost) + 1) / 2; var i = 0; Cost a = default, b = default;
        foreach (var g in Goods) { var n = cost[g]; if (n <= 0) continue; var one = OneOf(g, n); if (i++ < half) a = Plus(a, one); else b = Plus(b, one); }
        return (a, b);
    }
    private static Cost Plus(in Cost a, in Cost b) => new(a.Iron + b.Iron, a.Copper + b.Copper, a.Coal + b.Coal, a.Food + b.Food, a.Howitzer + b.Howitzer, a.Mortar + b.Mortar, a.IronOre + b.IronOre, a.Rockets + b.Rockets, a.Steel + b.Steel, a.Cartridges + b.Cartridges, a.Shells + b.Shells, a.Stone + b.Stone /* v0.3.4 (v034-stores) */); // v0.3.2 (v032-orbit): ammunition in a price (a drop)
    /// <summary>One good alone as a price, to draw one item of a tile's row.</summary>
    private static Cost OneOf(Good g, int n) => g switch
    {
        Good.Iron => new(n, 0, 0, 0), Good.Copper => new(0, n, 0, 0), Good.Coal => new(0, 0, n, 0), Good.Food => new(0, 0, 0, n), Good.Howitzer => new(0, 0, 0, 0, Howitzer: n), Good.Mortar => new(0, 0, 0, 0, Mortar: n),
        Good.IronOre => new(0, 0, 0, 0, IronOre: n), Good.Rockets => new(0, 0, 0, 0, Rockets: n), Good.Steel => new(0, 0, 0, 0, Steel: n), Good.Cartridges => new(0, 0, 0, 0, Cartridges: n), Good.Shells => new(0, 0, 0, 0, Shells: n), Good.Stone => new(0, 0, 0, 0, Stone: n) /* v0.3.4 (v034-stores) */, _ => default, // v0.3.2 (v032-orbit): a drop's price
    };
    /// <summary>v0.1.3 (playtest #28, #31, #38): a tile's price in as many lines as it needs (<see cref="PriceLines"/>), each line in the middle of the tile. Returns the height used.</summary>
    private static float TilePrice(IUi ui, Vector2 at, float width, in Cost cost, Func<Good, int>? have, Func<string, float, float>? measure, Func<string, bool>? has)
    {
        var rs = RowSize(width); var room = width - 6; var gap = rs * 0.45f; var y = at.Y;
        if (Free(cost)) { var w = RowWide(cost, rs, 0, 0, measure, has); Row(ui, new Vector2(at.X + MathF.Max(3, (width - w) / 2), y), cost, rs, have, 0, 0, measure, has); return rs + 4; }
        var from = 0; while (from < Goods.Length)
        {
            // This line: the goods from "from" while they fit (always at least one), and its width.
            var to = from; var lineW = 0f; for (; to < Goods.Length; to++) { var n = cost[Goods[to]]; if (n <= 0) continue; var w = ItemWide(Goods[to], n, rs, measure, has); if (lineW > 0 && lineW + gap + w > room) break; lineW += (lineW > 0 ? gap : 0) + w; }
            if (lineW <= 0) break; var x = at.X + MathF.Max(3, (width - lineW) / 2);
            for (var i = from; i < to; i++) { var n = cost[Goods[i]]; if (n <= 0) continue; x += Row(ui, new Vector2(x, y), OneOf(Goods[i], n), rs, have, 0, 0, measure, has) + gap; }
            y += rs + 4; from = to;
        }
        return y - at.Y;
    }
    /// <summary>v0.1.1b (tutorial-run notes 11 and 17): a tile's picture, and where its name starts under it. The name has two lines of its own, so no name is cut ("Ammunition works", "Construction Vehicle").</summary>
    private static float TilePic(float width) => MathF.Min(width - 6, UiStyle.TilePicture * width / UiStyle.Tile);
    private static float NameTop(float width) => 3 + TilePic(width) + 2;
    /// <summary>Lines a tile's name may take.</summary>
    public const int NameLines = 2;
    private static readonly Dictionary<(string, float, float), (string[] Lines, float Size)> _names = [];
    /// <summary>v0.1.1b (notes 11, 17): a name in at most two lines no wider than the room; a single word too wide for it makes the letters smaller (down to 8 points) rather than
    /// cut it. Only a name longer than two lines even then ends in "…". Kept once made.</summary>
    public static (string[] Lines, float Size) TileName(string label, float room, float size, Func<string, float, float>? measure = null)
    {
        measure ??= GuessFn; if (label == "") return ([], size); var key = (label, MathF.Round(room), size);
        lock (_names)
        {
            if (_names.TryGetValue(key, out var kept)) return kept; if (_names.Count > 1000) _names.Clear();
            var s = size; string[] lines = [];
            for (var tries = 0; tries < 6; tries++)
            {
                lines = Wrap(label, room, s, measure); var widest = 0f; foreach (var l in lines) widest = MathF.Max(widest, measure(l, s));
                if (lines.Length <= NameLines && widest <= room || s <= 8) break; s = MathF.Max(8, s * MathF.Min(0.92f, room / MathF.Max(1, widest)));
            }
            if (lines.Length > NameLines) lines = [lines[0], Fit(string.Join(' ', lines[1..]), room, s, measure)];
            for (var i = 0; i < lines.Length; i++) if (measure(lines[i], s) > room) lines[i] = Fit(lines[i], room, s, measure);
            return _names[key] = (lines, s);
        }
    }
    private static float ReasonSize(float width) => MathF.Max(8, LabelSize(width) * 0.9f);
    /// <summary>v0.1.1 (cards): a tile's reason in lines that fit its width, at most three (the last cut with "…"). Kept once made.</summary>
    public static string[] TileReason(string? off, float width, Func<string, float, float>? measure = null)
    {
        if (string.IsNullOrEmpty(off)) return []; measure ??= GuessFn; width = MathF.Max(16, width); var size = ReasonSize(width); var lines = Wrap(Short(off), width - 4, size, measure); if (lines.Length <= 3) return lines;
        var key = (off, MathF.Round(width), -size); lock (_wrap) { if (_wrap.TryGetValue(key, out var w)) return w; return _wrap[key] = [lines[0], lines[1], Fit(lines[2] + " " + lines[3], width - 4, size, measure)]; }
    }
    private static readonly Dictionary<string, string> _short = [];
    /// <summary>v0.1.1 (cards): a reason short enough for a tile: "Enough howitzers (29 waiting)" is "Enough howitzers", "Needs homes" stays. The card keeps the whole.</summary>
    public static string Short(string why)
    {
        lock (_short)
        {
            if (_short.TryGetValue(why, out var s)) return s; if (_short.Count > 500) _short.Clear(); s = why; var cut = s.IndexOf(" (", StringComparison.Ordinal); if (cut > 0) s = s[..cut];
            cut = s.IndexOf(": ", StringComparison.Ordinal); if (cut > 0) s = s[..cut]; return _short[why] = s.TrimEnd('.');
        }
    }

    // ---- The pictures' names on the sheet, kept once made.
    private static readonly Dictionary<(string, string), string> _pictures = [];
    private static string Named(string head, string name) { lock (_pictures) { if (_pictures.TryGetValue((head, name), out var n)) return n; if (_pictures.Count > 1000) _pictures.Clear(); return _pictures[(head, name)] = head + name; } }
    /// <summary>"card.make.squad": a make's picture (things made at the ship).</summary>
    public static string MakePicture(string make) => Named("card.make.", make);
    /// <summary>"card.building.mine": a building's picture.</summary>
    public static string BuildingPicture(string building) => Named("card.building.", building);
    /// <summary>"kit.kit_gun": a kit's drawn icon (a kit is gear, not a model).</summary>
    public static string KitPicture(string kit) => Named("kit.", kit);
    /// <summary>A recipe's picture: the good it makes ("good.cartridges"), or its vehicle's ("card.recipe.ox").</summary>
    public static string RecipePicture(string recipe, Good makes) => makes != Good.None ? IconOf(makes) : Named("card.recipe.", recipe);

    /// <summary>Draws a tile with its top left at <paramref name="at"/>. hover and held: the mouse on it, and pressing it. off: why it can't be had (null: it can; "" grey with no words).</summary>
    public static void TileFace(IUi ui, Vector2 at, float width, string picture, string label, string? off, bool hover, bool held, Cost? cost = null, Func<Good, int>? have = null, Func<string, float, float>? measure = null, Func<string, bool>? has = null)
    {
        measure ??= GuessFn; width = MathF.Max(16, width); var why = TileReason(off, width, measure); var tall = TileTall(width, cost is { } priced ? PriceLines(priced, width, measure, has) : 0, why.Length); var grey = off is not null;
        ui.Box(at, new Vector2(width, tall), grey ? new Vector4(1, 1, 1, 0.03f) : held && hover ? Ui.Orange with { W = 0.55f } : new Vector4(1, 1, 1, hover ? UiStyle.HoverTo : UiStyle.HoverFrom), UiStyle.Round);
        var pic = TilePic(width); var p = new Vector2(at.X + (width - pic) / 2, at.Y + 3);
        if (has?.Invoke(picture) == true) ui.Icon(picture, p, pic, grey ? new Vector4(0.85f, 0.85f, 0.85f, 0.8f) : null); // v0.1.1b (note 17): not yet had is a little faded, never a dark empty slot
        var (names, label_) = TileName(label, width - 6, LabelSize(width), measure); var ly = at.Y + NameTop(width); var lift = (NameLines - names.Length) * label_ * 0.6f; // one line: in the middle of the two
        foreach (var name in names) { ui.TextAt(new Vector2(at.X + (width - measure(name, label_)) / 2, ly + lift), name, grey ? Ui.Dim : Ui.Bone, label_); ly += label_ * 1.2f; }
        var y = at.Y + NameTop(width) + NameLines * LabelSize(width) * 1.2f + 2;
        if (cost is { } c) y += TilePrice(ui, new Vector2(at.X, y), width, c, have, measure, has); // v0.1.3 (playtest #28, #31, #38): in lines that fit the tile
        var rsz = ReasonSize(width); foreach (var line in why) { ui.TextAt(new Vector2(at.X + MathF.Max(2, (width - measure(line, rsz)) / 2), y), line, UiStyle.Short, rsz); y += rsz * 1.2f; }
    }

    // ---- The card: the big picture, the name, the price, the time and the crew, one line of what it is, and in red why it can't be had now.

    /// <summary>The card's size in points (its width is <see cref="UiStyle.CardWide"/>).</summary>
    public static Vector2 CardSize(string picture, string title, string means, in Cost cost, float seconds, int crew, string? reason, Func<string, float, float>? measure = null, Func<string, bool>? has = null, float pictureSize = 0) =>
        Card(null, Vector2.Zero, picture, title, means, cost, seconds, null, crew, reason, measure, has, pictureSize);

    /// <summary>Draws a card with its top left at <paramref name="at"/>; returns its size.</summary>
    /// <param name="pictureSize">v0.1.2 (ui-build W4): the picture's size; 0: cards.cardPicture (the card that follows the pointer is smaller).</param>
    /// <param name="pricePer">v0.1.4 (note 6, the owner: the price and time are shown by icons, the words needn't say it again): small, beside the price, what it is for ("/10 m"); "": nothing.</param>
    /// <param name="timePer">The same beside the time ("/m").</param>
    public static Vector2 CardFace(IUi ui, Vector2 at, string picture, string title, string means, in Cost cost, float seconds, Func<Good, int>? have = null, int crew = 0, string? reason = null, Func<string, float, float>? measure = null, Func<string, bool>? has = null, float pictureSize = 0, string pricePer = "", string timePer = "") =>
        Card(ui, at, picture, title, means, cost, seconds, have, crew, reason, measure, has, pictureSize, pricePer, timePer);

    /// <summary>v0.1.4 (note 6): what a line's price and time are for, beside their icons: the price is for each lineStep metres, the time for each metre. Kept once made.</summary>
    public static string PerStep(float step) { var m = (int)MathF.Round(MathF.Max(1, step)); lock (_per) { if (_per.TryGetValue(m, out var w)) return w; return _per[m] = m == 1 ? PerMetre : $"/{m} m"; } }
    public const string PerMetre = "/m";
    private static readonly Dictionary<int, string> _per = [];

    private static Vector2 Card(IUi? ui, Vector2 at, string picture, string title, string means, in Cost cost, float seconds, Func<Good, int>? have, int crew, string? reason, Func<string, float, float>? measure, Func<string, bool>? has, float pictureSize = 0, string pricePer = "", string timePer = "")
    {
        measure ??= GuessFn; const float pad = 10; var wide = UiStyle.CardWide; var room = wide - 2 * pad; var big = pictureSize > 0 ? pictureSize : UiStyle.CardPicture; var tall = CardTall(picture, title, means, cost, seconds, crew, reason, measure, has, room, big);
        if (ui is null) return new Vector2(wide, tall);
        ui.Box(at, new Vector2(wide, tall), UiStyle.Glass with { W = MathF.Max(0.92f, UiStyle.Glass.W) }, UiStyle.Round); ui.Box(at, new Vector2(2, tall), Ui.Orange);
        var y = at.Y + pad;
        if (has?.Invoke(picture) == true) { var pic = MathF.Min(big, room); ui.Icon(picture, new Vector2(at.X + (wide - pic) / 2, y), pic); y += pic + 6; }
        foreach (var line in Wrap(title, room, 16, measure)) { ui.TextAt(new Vector2(at.X + pad, y), line, Ui.Bone, 16); y += 16 * 1.3f; }
        y += 2; var rs = UiStyle.RowIcon; var per = rs * 0.62f; var perY = (rs - per * 1.2f) / 2; var pw = Row(ui, new Vector2(at.X + pad, y), cost, rs, have, 0, 0, measure, has); if (pricePer != "" && !Free(cost)) ui.TextAt(new Vector2(at.X + pad + pw + 3, y + perY), pricePer, Ui.Dim, per); y += rs + 4;
        if (seconds > 0 || crew > 0) { var w = Marks(ui, new Vector2(at.X + pad, y), rs, seconds, crew, measure, has); if (timePer != "" && seconds > 0 && crew <= 0) ui.TextAt(new Vector2(at.X + pad + w + 3, y + perY), timePer, Ui.Dim, per); y += rs + 4; }
        y += 2;
        if (means != "") foreach (var line in Wrap(means, room, 13, measure)) { ui.TextAt(new Vector2(at.X + pad, y), line, Ui.Dim, 13); y += 13 * 1.3f; }
        if (!string.IsNullOrEmpty(reason)) foreach (var line in Wrap(reason, room, 13, measure)) { ui.TextAt(new Vector2(at.X + pad, y), line, UiStyle.Short, 13); y += 13 * 1.3f; }
        return new Vector2(wide, tall);
    }

    private static float CardTall(string picture, string title, string means, in Cost cost, float seconds, int crew, string? reason, Func<string, float, float> measure, Func<string, bool>? has, float room, float big)
    {
        var y = 10f; if (has?.Invoke(picture) == true) y += MathF.Min(big, room) + 6; y += Wrap(title, room, 16, measure).Length * 16 * 1.3f + 2 + UiStyle.RowIcon + 4 + (seconds > 0 || crew > 0 ? UiStyle.RowIcon + 4 : 0) + 2;
        if (means != "") y += Wrap(means, room, 13, measure).Length * 13 * 1.3f; if (!string.IsNullOrEmpty(reason)) y += Wrap(reason, room, 13, measure).Length * 13 * 1.3f; return y + 8;
    }

    // ---- Words that fit, kept once made (no new strings each frame).

    private static readonly Dictionary<(string, float, float), string> _fit = []; private static readonly Dictionary<(string, float, float), string[]> _wrap = [];
    /// <summary>The words, cut with "…" if they are wider than the room.</summary>
    public static string Fit(string text, float width, float size, Func<string, float, float> measure)
    {
        if (measure(text, size) <= width) return text; var key = (text, MathF.Round(width), size);
        lock (_fit) { if (_fit.TryGetValue(key, out var f)) return f; if (_fit.Count > 1000) _fit.Clear(); var t = text; while (t.Length > 1 && measure(t + "…", size) > width) t = t[..^1]; return _fit[key] = t.Length <= 1 && measure(t + "…", size) > width ? "" : t + "…"; }
    }
    /// <summary>The words in lines no wider than the room.</summary>
    public static string[] Wrap(string text, float width, float size, Func<string, float, float> measure)
    {
        if (text == "") return []; var key = (text, MathF.Round(width), size);
        lock (_wrap)
        {
            if (_wrap.TryGetValue(key, out var w)) return w; if (_wrap.Count > 1000) _wrap.Clear(); var lines = new List<string>(); var now = "";
            foreach (var word in text.Split(' ')) { var longer = now == "" ? word : now + " " + word; if (now != "" && measure(longer, size) > width) { lines.Add(now); now = word; } else now = longer; }
            if (now != "") lines.Add(now); return _wrap[key] = [.. lines];
        }
    }

    // ---- What is in store, asked of the war now and then (for the red numbers).

    /// <summary>The side's stores, asked of the war every 10 ticks; <see cref="Have"/> answers from them without asking again. One per panel that shows prices.</summary>
    public sealed class Stock
    {
        private readonly StockNow[] _s = new StockNow[32]; private readonly int[] _ready = new int[Enum.GetValues<Good>().Length + 1]; private long _at = long.MinValue;
        /// <summary>What can be spent now of a good (the ship's and supply depots' ready stock).</summary>
        public Func<Good, int> Have { get; }
        public Stock() => Have = g => (int)g >= 0 && (int)g < _ready.Length ? _ready[(int)g] : 0;
        /// <summary>Asks the war again if 10 ticks have gone by. No war: everything is 0.</summary>
        public void Refresh(IWar? war, Side side = Side.Humans)
        {
            if (war is null) { Array.Clear(_ready); _at = long.MinValue; return; } if (_at != long.MinValue && war.Tick >= _at && war.Tick - _at < 10) return; // never asked yet: ask now (Tick - MinValue wraps below 10)
            _at = war.Tick; Array.Clear(_ready); var n = war.CopyStocks(side, _s); for (var i = 0; i < n; i++) if ((int)_s[i].Good < _ready.Length) _ready[(int)_s[i].Good] = Math.Max(0, _s[i].Ready);
        }
    }
}
