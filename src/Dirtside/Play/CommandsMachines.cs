using System.Numerics;
using System.Text.Json;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.1.2 (rtsui; B13 gap 34): with vehicles or guns in hand, one card per machine above the panel, before its crew: its picture and name, its health, its crew ("Crew 3 of 4"),
// its shells, the modules that are out (armour's VehicleNow, by data/battle/armour.json), and a red word when it is stuck or has nothing left to fire. A click takes that one only.
public sealed partial class Commands
{
    private const int MostMachines = 4; private const float MachineHigh = 46;
    private readonly int[] _machG = new int[MostMachines]; private int _machN, _machAll, _machOver = -1; private Vector2 _machAt;
    private readonly VehicleNow[] _vehNow = new VehicleNow[128]; private int _vehNowN; private float _vehNowAt = -9;
    private readonly float[] _machHp = new float[MostMachines]; private readonly int[] _machBody = new int[MostMachines];
    private readonly (int Group, int Able, int Full, int Ammo, uint Modules, string Text)[] _crewWords = new (int, int, int, int, uint, string)[MostMachines];

    private static bool Machine(in GroupInfo g) => g.Side == Side.Humans && g.Able > 0 && g.Kind is GroupKind.Vehicle or GroupKind.Plough or GroupKind.Howitzers or GroupKind.Mortars;

    /// <summary>Which machines get a card now, and the height of their box (0: none).</summary>
    private float MachinesLayout(PlayContext c, float room)
    {
        _machN = _machAll = 0; if (_truckN > 0 || _workers) return 0;
        for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && Machine(_g[i])) { if (_machN < MostMachines) _machG[_machN++] = _g[i].Number; _machAll++; }
        if (_machN == 0) return 0; var fit = (int)((room - 8) / (MachineHigh + 4)); if (fit < 1) { _machN = 0; return 0; } if (_machN > fit) _machN = fit;
        return _machN * (MachineHigh + 4) + 4 + (_machAll > _machN ? 16 : 0);
    }

    /// <summary>Each machine's health from the vehicle its crew ride (guns: how many of the crew stand), and armour's module states, twice a second.</summary>
    private void MachinesNow(PlayContext c)
    {
        for (var k = 0; k < _machN; k++) { _machHp[k] = -1; _machBody[k] = -1; }
        foreach (ref readonly var b in c.Battle.Bodies) if (b.Side == Side.Humans && b.Where == 4 && b.Within >= 0 && b.Act != Act.Dead && Array.IndexOf(_machG, c.Battle.GroupOf(b.Id), 0, _machN) is >= 0 and var k && _machBody[k] < 0) _machBody[k] = b.Within;
        foreach (ref readonly var v in c.Battle.Bodies) if (Array.IndexOf(_machBody, v.Id, 0, _machN) is >= 0 and var k) _machHp[k] = Math.Clamp(v.Health, 0, 1);
        if (_now - _vehNowAt > 0.5f && c.War is { } w) { _vehNowAt = _now; _vehNowN = w.CopyVehicles(_vehNow); }
    }

    private void DrawMachines(PlayContext c, IUi ui, Vector2 at)
    {
        _machAt = at; MachinesNow(c); var h = _machN * (MachineHigh + 4) + 4 + (_machAll > _machN ? 16 : 0); ui.Box(at, new Vector2(PanelWide, h), Dark, 4); ui.Call("machine.cards", at, new Vector2(PanelWide, h)); var real = ui as Ui;
        for (var k = 0; k < _machN; k++)
        {
            if (Find(_machG[k]) is not (>= 0 and var i)) continue; ref var g = ref _g[i]; var p = MachineAt(k); var size = new Vector2(PanelWide - 8, MachineHigh);
            ui.Box(p, size, k == _machOver ? new Vector4(0.07f, 0.07f, 0.07f, 0.95f) : new Vector4(0.03f, 0.028f, 0.025f, 0.95f), 3); var pic = KindPicture(c, g);
            if (real is not null && pic != "" && real.HasIcon(pic)) real.Icon(pic, p + new Vector2(4, 5), 36); var x = 46f;
            var name = g.Kind == GroupKind.Vehicle ? VehicleName(c, g) : NameOf(g); ui.TextAt(p + new Vector2(x, 2), name, White, 14);
            var hp = _machHp[k] >= 0 ? _machHp[k] : g.Able / (float)Math.Max(1, g.Full); var barW = (size.X - x - 8) * 0.5f;
            ui.Box(p + new Vector2(x, 21), new Vector2(barW, 4), new Vector4(0.1f, 0.1f, 0.1f, 0.9f)); ui.Box(p + new Vector2(x, 21), new Vector2(barW * Math.Clamp(hp, 0.02f, 1), 4), Palette.Share(hp));
            ui.Box(p + new Vector2(x, 28), new Vector2(barW, 3), new Vector4(0.1f, 0.1f, 0.1f, 0.9f)); ui.Box(p + new Vector2(x, 28), new Vector2(barW * Math.Clamp(g.Ammo, 0.02f, 1), 3), g.Ammo < 0.25f ? Red : White with { W = 0.6f });
            var veh = VehicleNowOf(_machBody[k]); var (crewText, bad) = MachineWords(c, k, g, veh); ui.TextAt(p + new Vector2(x + barW + 8, 17), crewText, bad ? Red : Quiet, 12);
            if (k == _machOver) ui.Hint(p, size, crewText);
        }
        if (_machAll > _machN) { var more = _machAll - _machN; if (more != _moreWas) { _moreWas = more; _moreText = $"+{more}"; } ui.TextAt(at + new Vector2(PanelWide / 2, h - 16), _moreText, White, 13, true); } // made again only when it changes: no garbage a frame
    }
    private int _moreWas = -1; private string _moreText = "";
    private Vector2 MachineAt(int k) => _machAt + new Vector2(4, 4 + k * (MachineHigh + 4));

    private VehicleNow? VehicleNowOf(int body) { if (body < 0) return null; for (var i = 0; i < _vehNowN; i++) if (_vehNow[i].Body == body) return _vehNow[i]; return null; }

    /// <summary>"Crew 3 of 4. Shells 60%. Tracks out", made again only when something in it changes; bad: a red word belongs in it (stuck, empty, a module out).</summary>
    private (string Text, bool Bad) MachineWords(PlayContext c, int k, in GroupInfo g, VehicleNow? v)
    {
        int able = v?.CrewAble ?? g.Able, full = v?.CrewFull ?? g.Full, ammo = (int)(g.Ammo * 100); var modules = v?.Modules ?? uint.MaxValue; ref var w = ref _crewWords[k];
        var stuck = g.Doing.Contains("Stuck", StringComparison.Ordinal); var empty = g.Ammo <= 0 && g.Kind is not GroupKind.Plough; var bad = stuck || empty || modules != uint.MaxValue && AnyOut(c, _machBody[k], modules);
        if (w.Text is not null && w.Group == g.Number && w.Able == able && w.Full == full && w.Ammo == ammo && w.Modules == modules) return (w.Text, bad);
        var outs = v is null ? "" : Broken(c, _machBody[k], modules); var text = $"Crew {able} of {full}" + (g.Kind is GroupKind.Plough ? "" : $"  Shells {ammo}%") + (outs != "" ? $"  {outs}" : "") + (stuck ? "  Stuck" : empty ? "  Empty" : "");
        w = (g.Number, able, full, ammo, modules, text); return (text, bad);
    }

    /// <summary>The modules out of a vehicle, by name ("Engine out, Tracks out"), from the module bits and the kind's list in armour.json. "" when all work.</summary>
    private static string Broken(PlayContext c, int body, uint modules)
    {
        if (body < 0) return ""; var kind = ""; foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == body) { kind = c.Battle.Kinds[b.Kind].Name; break; }
        var names = MachineModules.Of(kind); var s = ""; for (var i = 0; i < names.Length && i < 32; i++) if ((modules & 1u << i) == 0) s += (s == "" ? "" : ", ") + names[i] + " out"; return s;
    }

    private static bool AnyOut(PlayContext c, int body, uint modules)
    {
        if (body < 0) return false; foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == body) { var n = MachineModules.Of(c.Battle.Kinds[b.Kind].Name).Length; for (var i = 0; i < n && i < 32; i++) if ((modules & 1u << i) == 0) return true; return false; } return false;
    }

    /// <summary>The mouse on a machine card: a click takes that machine only. True when it was used up there.</summary>
    private bool MachineClick(PlayContext c, PlayInput input)
    {
        _machOver = -1; if (!_panelShown || _machN == 0 || input.OverPanel) return false; var m = input.Mouse;
        for (var k = 0; k < _machN; k++) { var p = MachineAt(k); if (m.X >= p.X && m.Y >= p.Y && m.X < p.X + PanelWide - 8 && m.Y < p.Y + MachineHigh) { _machOver = k; break; } }
        if (_machOver < 0) return false; if (input.LeftPressed) { var g = _machG[_machOver]; if (input.Shift) _chosen.Remove(g); else { ClearAll(); Whole(g); } c.Deeds.Did("select card"); } _at = null; Take(input); return true;
    }
}

/// <summary>v0.1.2 (rtsui): the module names of each vehicle kind, in the order of VehicleNow.Modules' bits, from data/battle/armour.json ("armour": {"kinds": [{"kind": body kind name,
/// "modules": [{"name": ..., "shown": ...}]}]}). Read once; a missing or broken file gives none. The armour track writes the list.</summary>
public static class MachineModules
{
    private static readonly Lazy<Dictionary<string, string[]>> All = new(Load);
    public static string[] Of(string kind) => All.Value.TryGetValue(kind, out var n) ? n : [];

    /// <summary>From the text of an armour.json. Pure, for the checks.</summary>
    public static Dictionary<string, string[]> Read(string text)
    {
        var d = new Dictionary<string, string[]>(); using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        if (!doc.RootElement.TryGetProperty("armour", out var a) || !a.TryGetProperty("kinds", out var kinds) || kinds.ValueKind != JsonValueKind.Array) return d;
        foreach (var k in kinds.EnumerateArray())
        {
            if (k.ValueKind != JsonValueKind.Object) continue; var name = Str(k, "kind") ?? Str(k, "body") ?? Str(k, "name"); if (name is null || !k.TryGetProperty("modules", out var ms) || ms.ValueKind != JsonValueKind.Array) continue;
            var l = new List<string>(); foreach (var m in ms.EnumerateArray()) l.Add(m.ValueKind == JsonValueKind.String ? Plain(m.GetString()!) : Str(m, "shown") ?? Plain(Str(m, "name") ?? "Part")); d[name] = [.. l];
        }
        return d;
    }
    private static string? Str(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static string Plain(string id) { var s = id.Replace('_', ' '); return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..]; }

    private static Dictionary<string, string[]> Load()
    {
        try
        {
            var path = ""; for (var d = new DirectoryInfo(Assets.AssetFolder.Find()); d is not null && !File.Exists(path); d = d.Parent) path = Path.Combine(d.FullName, "data", "battle", "armour.json");
            return File.Exists(path) ? Read(File.ReadAllText(path)) : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or Assets.AssetException) { return []; }
    }
}
