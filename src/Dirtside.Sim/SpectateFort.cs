using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

// v0.3.11 (v0311-spectate): the fortress of the Spectate battle (data/spectate.json "fort"): plated walls with gates, towers, bunkers, gun nests, Sky guns, spotlights, mines, traps, wire and what stands behind them, laid out by hand as a
// good player would in Age 4. The script that lays it and keeps it up: War/BattleSim.War.SpectateFort.cs. A name the game doesn't know, or a place where something doesn't fit, is left out and stops nothing; only numbers out of reason are an error.
public sealed partial record SpectatePlan
{
    public FortPart Fort { get; init; } = new();

    /// <summary>Parts: what it is made of, in the order it is laid and built again. Line: how wide the front is (m): the waves are sent at that much of it. Teams: Engineers, Medic teams and labourers that stand in it from the start, Back metres
    /// behind the wall. Every: seconds between looks at what fell. Wait: seconds a fallen part lies before it is ordered again, and between two tries. Calm: nothing is cleared or ordered with bugs so near (m); Breach: the same for a hole in the wall, which the Engineers are told to close first. Tries, Nudge: a part that doesn't fit at
    /// its place is tried at so many places round it, so many metres further and further off. Fill: a store in it under this share of its room is filled up (the goods come from nowhere, as the ship's do). Step: metres behind the wall its men are put down.</summary>
    public sealed record FortPart
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public float Line { get; init; } = 440; public TeamsPart Teams { get; init; } = new(); public float Every { get; init; } = 3; public float Wait { get; init; } = 45; public float Calm { get; init; } = 45; public float Breach { get; init; } = 20; public int Tries { get; init; } = 24; public float Nudge { get; init; } = 3;
        public float Fill { get; init; } = 0.5f; public float Step { get; init; } = 4; public FortItem[] Parts { get; init; } = [];
    }
    public sealed record TeamsPart { [JsonPropertyName("_")] public string? Note { get; init; } public int Engineers { get; init; } public int Medics { get; init; } public int Labourers { get; init; } public float Back { get; init; } = 55; public float Gap { get; init; } = 40; }
    /// <summary>One kind of building, by its name in war.json, at each place of At: [metres across, metres ahead of the wall's line (below nought: behind it)], facing the bugs and Turn degrees more. A line (wall, wire, mines, traps, bank, trench) is Long
    /// metres wide there. Squads: rifle squads at each place: along a wall on its step, in a trench, inside a tower or bunker (one). Kits: what those squads carry (war.json kits), one each in turn. Keep: built again when it fell.</summary>
    public sealed record FortItem
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public string Build { get; init; } = ""; public float[][] At { get; init; } = []; public float Long { get; init; } public float Turn { get; init; } public int Squads { get; init; } public string[] Kits { get; init; } = []; public bool Keep { get; init; } = true;
    }

    private static string CheckFort(SpectatePlan p)
    {
        var f = p.Fort; if (f.Line < 40 || f.Every < 1 || f.Wait < 0 || f.Calm < 0 || f.Breach < 0 || f.Tries is < 1 or > 200 || f.Nudge < 0 || f.Fill is < 0 or > 1 || f.Teams.Engineers is < 0 or > 12 || f.Teams.Medics is < 0 or > 8 || f.Teams.Labourers is < 0 or > 60) return "fort is out of reason";
        foreach (var i in f.Parts)
        {
            if (i.Build.Length == 0 || i.Long is < 0 or > 300 || i.Squads is < 0 or > 40 || !float.IsFinite(i.Turn)) return $"the fort's {i.Build} is out of reason"; foreach (var a in i.At) if (a is not { Length: 2 } || !float.IsFinite(a[0] + a[1])) return $"the fort's {i.Build}: a place is [across, ahead]";
        }
        foreach (var o in p.Tanks.OxAt) if (o is not { Length: 3 } || !float.IsFinite(o[0] + o[1] + o[2])) return "a place of an Ox is [across, back, across when it is out]"; var s = p.Advance; return s.At < 0 || s.Stay < 5 || s.In < 5 || s.File < 0 || s.Gate < 0 || s.Clear < 0 || s.There < 1 || s.Outs.Length == 0 ? "advance is out of reason" : "";
    }
}
