using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>The colours of the war's stand-ins, the same on the ground, on the map and in the signs. Linear.</summary>
public static class WarLook
{
    public static readonly Vector3 Ours = new(0.80f, 0.17f, 0.012f), Theirs = new(0.30f, 0.50f, 0.03f);

    /// <summary>A good's colour. Ore (iron, copper, coal) is the one colour planet.json gives it, on the ground, the map, crates, trucks and labels alike.</summary>
    public static Vector3 Of(Good g) => (uint)g < (uint)OreColours.Length && OreColours[(int)g] is { } ore ? ore : g switch
    {
        Good.Cartridges => new(0.55f, 0.36f, 0.07f), Good.Shells => new(0.17f, 0.24f, 0.10f), Good.Iron => new(0.42f, 0.11f, 0.05f), Good.Copper => new(0.06f, 0.34f, 0.27f), Good.Coal => new(0.02f, 0.02f, 0.02f), Good.Food => new(0.60f, 0.44f, 0.10f), Good.Howitzer or Good.Mortar => new(0.13f, 0.15f, 0.17f), Good.Rockets => new(0.62f, 0.20f, 0.05f), Good.Steel => new(0.36f, 0.40f, 0.46f) /* v0.1.1: cold blue-grey */, Good.Stone => new(0.30f, 0.29f, 0.27f) /* v0.3.4 (v034-stores): cut grey, when planet.json gives none */, _ => new(0.3f, 0.28f, 0.25f),
    };

    /// <summary>Whether planet.json gave this good an ore colour.</summary>
    public static bool IsOre(Good g) => (uint)g < (uint)OreColours.Length && OreColours[(int)g] is not null;

    /// <summary>By good: the colour of its ore in planet.json (the first used ore of that good), linear; null for goods that aren't ore. Read once.</summary>
    private static readonly Vector3?[] OreColours = Ores();
    private static Vector3?[] Ores()
    {
        var into = new Vector3?[Enum.GetValues<Good>().Max(g => (int)g) + 1];
        try { foreach (var o in Dirtside.Sim.Battle.BattleData.Load().Planet.Ores) if (o.Used && o.Good != Good.None && (int)o.Good < into.Length && into[(int)o.Good] is null && Hex(o.Colour) is { } c) into[(int)o.Good] = c; }
        catch (Exception) { } // a type initializer must never throw: without the data, the old colours below stand
        return into;
    }

    /// <summary>"#rrggbb" (sRGB, as written in the data) as a linear colour, or null when it isn't one.</summary>
    public static Vector3? Hex(string? text)
    {
        if (text is not { Length: 7 } || text[0] != '#' || !int.TryParse(text.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out var c)) return null;
        return new Vector3(Linear(c >> 16 & 255), Linear(c >> 8 & 255), Linear(c & 255));
        static float Linear(int v) { var f = v / 255f; return f <= 0.04045f ? f / 12.92f : MathF.Pow((f + 0.055f) / 1.055f, 2.4f); }
    }

    public static Vector3 Of(string kind, Purpose does, Side side) => kind switch
    {
        "gun_works" => new(0.10f, 0.12f, 0.15f), "ammo_works" => new(0.30f, 0.12f, 0.07f), "depot" => new(0.07f, 0.14f, 0.24f), "crate" => new(0.075f, 0.09f, 0.02f) /* v0.1.1 (A2): olive drab */, "drop_crate" => new(0.06f, 0.06f, 0.065f), "kit_crate" => new(0.06f, 0.06f, 0.065f) /* v0.3.2 (v032-orbit): the drops from orbit, the ship's black iron */, "mine" => new(0.36f, 0.24f, 0.07f), "farm" => new(0.13f, 0.22f, 0.06f), "ship" => new(0.25f, 0.26f, 0.27f), "quarry" => new(0.30f, 0.29f, 0.27f), "magazine" => new(0.20f, 0.10f, 0.06f) /* v0.3.4 (v034-stores): cut grey; burnt brown, the ammunition works' kin */,
        _ when side == Side.Bugs => does switch { Purpose.Headquarters => new(0.16f, 0.08f, 0.13f), Purpose.Mine => new(0.20f, 0.12f, 0.08f), Purpose.Farm => new(0.20f, 0.13f, 0.03f), Purpose.Tower => new(0.06f, 0.20f, 0.16f), _ => new(0.13f, 0.09f, 0.10f) },
        _ => does switch { Purpose.Mine => new(0.36f, 0.24f, 0.07f), Purpose.Farm => new(0.13f, 0.22f, 0.06f), Purpose.Works => new(0.30f, 0.12f, 0.07f), Purpose.Depot => new(0.07f, 0.14f, 0.24f), Purpose.Gun or Purpose.SkyGun or Purpose.GunNest /* v0.3.4 (v034-sky): as a gun pit */ => new(0.22f, 0.19f, 0.13f),
            // Build 4 yards (item 8, plan Q 3.7): the hand furnace brick red, the electric furnace grey (BeltDraw adds its yellow band), the electric mine ore brown.
            Purpose.HandFurnace => new(0.26f, 0.07f, 0.04f), Purpose.RepairDepot => new(0.18f, 0.20f, 0.13f) /* Build 5 */, Purpose.AdvancedFurnace => new(0.20f, 0.21f, 0.23f) /* v0.1.1 */, _ => new(0.25f, 0.25f, 0.24f) },
    };

    /// <summary>One or two letters for a sign that stands for such a building.</summary>
    public static string Letter(in BuildingInfo k) => k.Does switch { Purpose.Headquarters => k.Side == Side.Humans ? "SHIP" : "HIVE", Purpose.Mine => k.Digs is { } digs && Array.IndexOf(digs, Good.Stone) >= 0 ? "Q" : "M" /* v0.3.4 (v034-stores): a quarry */, Purpose.Farm => "F", Purpose.Magazine => "Ma" /* v0.3.4 (v034-stores) */, Purpose.Works => k.Name.StartsWith("gun", StringComparison.Ordinal) ? "G" : "A", Purpose.Depot => "D", Purpose.Crate => "C", Purpose.RepairDepot => "R", Purpose.Gun => k.Name.StartsWith("how", StringComparison.Ordinal) ? "H" : "m", Purpose.Burrow => "o", Purpose.Tower => "T",
        Purpose.Home => "Ho", Purpose.HandFurnace or Purpose.AdvancedFurnace => "Fu", Purpose.Bunker => "B", Purpose.Hospital => "+", Purpose.Fitting => "Fi", Purpose.Post => "L", Purpose.Growth => "Gr" /* v0.3.3 (contract; v033-ages): the Hive's grown works */, Purpose.SkyGun => "S", Purpose.GunNest => "N" /* v0.3.4 (v034-sky) */, _ => "" }; // v0.1.8 (ui, item 25): no blank squares on the map for homes, furnaces and the rest
}
