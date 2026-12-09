using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (sergeant W5; B18 3.4, the owner: "each soldier has an inventory ... in the bottom-right panel"): one man's kit, bottom right, beside the command panel. Opened with the kit key
/// (deed "inventory", N) or a click on one man's card; for a squad, its sergeant's. Left: his things (item pictures from the icon sheet, a count on each). Right: the other side: the
/// ground at his feet, or what a right click chose with the panel open (a dead man of ours, a pile, a supply depot, an ammo crate, the ship, a mate). A click on a stack moves it all,
/// Shift+click one, Ctrl+click half: one Give order (the man walks there and hands it over). Driving a man by hand: the kit key shows his kit and the nearest thing within 3 m;
/// the key again takes what he can use from it. Words: item names and counts only. Nothing is made each frame: the kits are asked five times a second into fixed arrays.
/// </summary>
public sealed class KitPanel : IPlayPart
{
    private static readonly Vector4 Bone = Ui.Bone, Dim = new(0.62f, 0.60f, 0.55f, 1), Cell = new(0.09f, 0.09f, 0.085f, 0.92f), CellHot = new(0.20f, 0.18f, 0.14f, 0.95f), Dark = new(0.03f, 0.03f, 0.03f, 0.7f);
    private const float Side = 46, Gap = 4, Pad = 8; private const int Across = 4, Rows = 3, Most = Across * Rows;
    public string Name => "Kit";
    /// <summary>Before the hands (60), so a right click that opens a dead man or a crate isn't taken as a move.</summary>
    public int Order => 58;

    /// <summary>Open: a man's card was clicked (CommandPanel.cs) or the kit key pressed.</summary>
    public static bool Opened { get; set; }
    private int _man = -1, _other = KitPlace.Drop; private readonly KitSlot[] _mine = new KitSlot[32], _theirs = new KitSlot[48]; private int _mineN, _theirsN; private float _now, _askedAt = -9;
    private bool _shift, _ctrl, _direct; private Vector2 _at, _size; private string _manWords = "", _otherWords = ""; private int _manWordsOf = -2, _otherWordsOf = int.MinValue + 2;
    private int _sentItem = -1; private float _sentAt = -9; private int _sentSum;
    private string[] _shown = [], _icons = []; private readonly Dictionary<int, string> _counts = [];

    public KitPanel(PlayContext c) { }
    public void Dispose() { }

    /// <summary>The man whose kit is shown: the one driven by hand, else the man in hand, else the sergeant of the first squad in hand; -1 none.</summary>
    private static int ManOf(PlayContext c)
    {
        if (c.Direct != DirectView.None) return c.DirectBody; if (c.ChosenMan >= 0) return c.ChosenMan; if (c.Chosen.Count == 0) return -1; var first = int.MaxValue; foreach (var g in c.Chosen) first = Math.Min(first, g);
        var any = -1; foreach (ref readonly var b in c.Battle.Bodies) { if (b.Side != Sim.Side.Humans || b.Act == Act.Dead || c.Battle.GroupOf(b.Id) != first) continue; if (b.Role == 1) return b.Id; if (any < 0) any = b.Id; } return any; // Role 1: the sergeant
    }

    public void Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; _shift = input.Shift; _ctrl = input.Ctrl; if (c.War is null || c.BugsPlayed) { Opened = false; return; } /* v0.2.1: kits are the humans' */ Names(c);
        var key = c.Map["inventory"]; var pressed = key is not null && input.Take(key); _direct = c.Direct != DirectView.None;
        var man = ManOf(c); if (man != _man) { _man = man; _other = KitPlace.Drop; _askedAt = -9; if (_direct && Opened) Opened = false; }
        if (man < 0) { Opened = false; return; }
        if (_direct)
        {
            if (!pressed) { if (Opened && _now - _askedAt > 0.2f) Near(c); return; }
            if (!Opened) { Opened = true; Near(c); Ask(c); return; }
            if (_other != KitPlace.Drop) { c.Battle.Give(new Order(OrderKind.Give, _man, -1, What: 0, Man: _other)); c.Deeds.Did("kit take"); } Opened = false; return; // the key again: what he can use from it
        }
        if (pressed) { Opened = !Opened; _other = KitPlace.Drop; c.Deeds.Did("kit"); }
        if (!Opened) return;
        if (_now - _askedAt > 0.2f) Ask(c);
        if (input.RightPressed && !input.OverPanel && c.Ground(input.Mouse) is { } p && Under(c, p) is var found && found != KitPlace.None) { _other = found; _askedAt = -9; input.RightPressed = false; c.Deeds.Did("kit other"); }
        if (input.Take("Escape")) Opened = false;
    }

    /// <summary>What a right click with the panel open points at: a dead man of ours or a mate (within 1.2 m), a pile (within 2 m), a store of ours (its footprint), or none.</summary>
    private int Under(PlayContext c, Vector2 p)
    {
        var best = KitPlace.None; var bd = 1.2f * 1.2f; foreach (ref readonly var b in c.Battle.Bodies) { if (b.Side != Sim.Side.Humans || b.Id == _man) continue; var d = Vector2.DistanceSquared(new((float)b.X, (float)b.Z), p); if (d < bd && Holds(c, b.Id)) { bd = d; best = KitPlace.Body(b.Id); } }
        if (best != KitPlace.None) return best; var g = Ground(c, p, 2); if (g >= 0) return KitPlace.Ground(g);
        if (c.Sight is { } s) foreach (ref readonly var b in s.Buildings) { if (b.Side != Sim.Side.Humans || b.Ruin || b.Built < 1 || b.Kind >= s.Kinds.Count || s.Kinds[b.Kind].Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Crate)) continue; var k = s.Kinds[b.Kind]; float dx = p.X - b.X, dz = p.Y - b.Z; var (sin, cos) = MathF.SinCos(b.Yaw); if (MathF.Abs(dx * cos - dz * sin) < MathF.Max(1.5f, k.HalfWide) + 1 && MathF.Abs(dx * sin + dz * cos) < MathF.Max(1.5f, k.HalfDeep) + 1) return KitPlace.Building(b.Number); }
        return KitPlace.None;
    }
    private readonly KitSlot[] _probe = new KitSlot[2];
    private bool Holds(PlayContext c, int body) => c.War!.CopyKit(body, _probe) > 0 || c.War.CopyKitOf(KitPlace.Body(body), _probe) > 0;
    private readonly GroundView[] _ground = new GroundView[2048];
    private int Ground(PlayContext c, Vector2 p, float reach) { var n = c.War!.CopyGround(_ground); var best = -1; var bd = reach * reach; for (var k = 0; k < n; k++) { var d = Vector2.DistanceSquared(new(_ground[k].X, _ground[k].Z), p); if (d < bd) { bd = d; best = k; } } return best; }

    /// <summary>Driving a man: the nearest thing within 3 m he may open (a dead man, a pile, a store), else the ground.</summary>
    private void Near(PlayContext c)
    {
        _other = KitPlace.Drop; Vector2? at = null; foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == _man) { at = new((float)b.X, (float)b.Z); break; } if (at is not { } p) return;
        var bd = 3f * 3; foreach (ref readonly var b in c.Battle.Bodies) { if (b.Side != Sim.Side.Humans || b.Act != Act.Dead || b.Id == _man) continue; var d = Vector2.DistanceSquared(new((float)b.X, (float)b.Z), p); if (d < bd && Holds(c, b.Id)) { bd = d; _other = KitPlace.Body(b.Id); } }
        if (_other != KitPlace.Drop) return; var g = Ground(c, p, 3); if (g >= 0) { _other = KitPlace.Ground(g); return; } var u = Under(c, p); if (KitPlace.IsBuilding(u)) _other = u;
    }

    private void Ask(PlayContext c)
    {
        _askedAt = _now; var w = c.War!; _mineN = w.CopyKit(_man, _mine); _theirsN = _other == KitPlace.Drop ? 0 : w.CopyKitOf(_other, _theirs);
        if (_other != KitPlace.Drop && _theirsN == 0 && KitPlace.IsGround(_other)) _other = KitPlace.Drop; // the pile was taken
        var sum = 0; for (var k = 0; k < _mineN; k++) sum += _mine[k].Count * 31 + _mine[k].Item; if (sum != _sentSum) { _sentSum = sum; _sentItem = -1; }
    }

    /// <summary>The item names and pictures from the data, once.</summary>
    private void Names(PlayContext c)
    {
        if (_shown.Length > 0 || c.Battle is not Sim.Battle.IChanging { Data: { } d }) return; var l = d.Items.List ?? []; _shown = new string[l.Length + 1]; _icons = new string[l.Length + 1]; _shown[0] = _icons[0] = "";
        for (var k = 0; k < l.Length; k++) { _shown[k + 1] = l[k].Shown; _icons[k + 1] = Icon(l[k].Name); }
    }
    /// <summary>An item's picture on the icon sheet: "item." and its code name without "item_" (tools/icons/v012/sergeant.py).</summary>
    public static string Icon(string name) => "item." + (name.StartsWith("item_", StringComparison.Ordinal) ? name[5..] : name);

    public void Draw(PlayContext c, IUi ui)
    {
        if (!Opened || _man < 0 || c.War is null || c.MapOpen || ui is not Ui u || _mineN == 0 && _askedAt > 0 && !Holds(c, _man)) return; // a driver, a labourer: no kit
        var wide = 2 * (Across * Side + (Across - 1) * Gap) + 3 * Pad + 10; var tall = Pad * 2 + 20 + Rows * Side + (Rows - 1) * Gap + 18;
        var right = _direct ? ui.Size.X - 24 : MathF.Max(wide + 8, ui.Size.X - 164 - (4 * 92 + 22) - 8); _at = new Vector2(right - wide, ui.Size.Y - 8 - tall); _size = new Vector2(wide, tall); ui.Call("kit.panel", _at, _size); c.Labels.Keep(_at, _size);
        if (!ui.Panel("kit", "", _at, _size, false)) { ui.EndPanel(); return; }
        var left = _at + new Vector2(Pad, Pad); var other = left + new Vector2(Across * Side + (Across - 1) * Gap + Pad + 10, 0);
        ui.TextAt(left, ManWords(c), Bone, 14); ui.TextAt(other, OtherWords(c), Bone, 14);
        Grid(c, u, left + new Vector2(0, 20), _mine, _mineN, true); Grid(c, u, other + new Vector2(0, 20), _theirs, _theirsN, false);
        if (_direct) ui.TextAt(_at + new Vector2(Pad, tall - Pad - 14), _other == KitPlace.Drop ? "" : TakeWords(c), Dim, 12);
        else if (_sentItem >= 0 && _now - _sentAt < 8) ui.TextAt(_at + new Vector2(Pad, tall - Pad - 14), "Going", Dim, 12);
        ui.EndPanel();
    }

    private void Grid(PlayContext c, Ui u, Vector2 at, KitSlot[] slots, int n, bool mine)
    {
        for (var k = 0; k < Most; k++)
        {
            var p = at + new Vector2(k % Across * (Side + Gap), k / Across * (Side + Gap)); var has = k < n && slots[k].Item > 0; var item = has ? slots[k].Item : 0;
            var (hover, _, clicked) = has ? u.Area((mine ? "m" : "o") + k, p, new Vector2(Side, Side)) : (false, false, false);
            var going = mine && item == _sentItem && _now - _sentAt < 8; u.Box(p, new Vector2(Side, Side), hover ? CellHot : Cell, 3); if (!has) continue;
            u.Icon(item < _icons.Length ? _icons[item] : "", p + new Vector2(5, 3), Side - 10, going ? new Vector4(1, 1, 1, 0.4f) : null); u.TextAt(p + new Vector2(Side - 4 - CountWords(slots[k].Count).Length * 7, Side - 15), CountWords(slots[k].Count), Bone, 12);
            if (hover) u.Hint(p, new Vector2(Side, Side), item < _shown.Length ? _shown[item] : "");
            if (!clicked || _direct) continue; var many = _shift ? 1 : _ctrl ? Math.Max(1, slots[k].Count / 2) : slots[k].Count;
            c.Battle.Give(new Order(OrderKind.Give, _man, mine ? many : -many, What: item, Man: _other)); _sentItem = item; _sentAt = _now; _askedAt = _now - 0.15f; c.Deeds.Did("kit give");
        }
    }
    private string? _takeKey; private string _takeWords = "";
    private string TakeWords(PlayContext c) { var k = c.Map["inventory"]; if (!ReferenceEquals(k, _takeKey)) { _takeKey = k; _takeWords = $"{KeyMap.Shown(k)} take"; } return _takeWords; }
    private string CountWords(int n) { if (!_counts.TryGetValue(n, out var s)) { if (_counts.Count > 400) _counts.Clear(); _counts[n] = s = n.ToString(System.Globalization.CultureInfo.InvariantCulture); } return s; }

    private static readonly string[] Jobs = ["Rifleman", "Sergeant", "Medic", "Machine gunner", "Gunner's mate", "Launcher", "Crew", "", "", "", "", "", "", "Engineer", "Labourer", "Driver", "", "Flamer", "Short gun", "Marksman"];
    private string ManWords(PlayContext c) { if (_manWordsOf == _man) return _manWords; _manWordsOf = _man; return _manWords = JobOf(c, _man); }
    private string OtherWords(PlayContext c)
    {
        if (_otherWordsOf == _other) return _otherWords; _otherWordsOf = _other;
        if (_other == KitPlace.Drop || KitPlace.IsGround(_other)) return _otherWords = "Ground";
        if (KitPlace.IsBody(_other)) return _otherWords = JobOf(c, _other);
        if (KitPlace.IsBuilding(_other) && c.Sight is { } s) foreach (ref readonly var b in s.Buildings) if (b.Number == KitPlace.BuildingOf(_other) && b.Kind < s.Kinds.Count) return _otherWords = s.Kinds[b.Kind].Shown;
        return _otherWords = "";
    }
    private static string JobOf(PlayContext c, int id) { foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == id) return b.Role < Jobs.Length && Jobs[b.Role] != "" ? Jobs[b.Role] : "Soldier"; return ""; }
}
