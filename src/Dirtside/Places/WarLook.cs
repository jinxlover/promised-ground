using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>The colours of the war's stand-ins, the same on the ground, on the map and in the signs. Linear.</summary>
public static class WarLook
{
    public static readonly Vector3 Ours = new(0.80f, 0.17f, 0.012f), Theirs = new(0.30f, 0.50f, 0.03f);

    public static Vector3 Of(Good g) => g switch
    {
        Good.Rounds => new(0.55f, 0.36f, 0.07f), Good.Shells => new(0.17f, 0.24f, 0.10f), Good.Iron => new(0.42f, 0.11f, 0.05f), Good.Copper => new(0.06f, 0.34f, 0.27f), Good.Nitre => new(0.72f, 0.66f, 0.34f), Good.Food => new(0.60f, 0.44f, 0.10f), Good.Howitzer or Good.Mortar => new(0.13f, 0.15f, 0.17f), _ => new(0.3f, 0.28f, 0.25f),
    };

    public static Vector3 Of(string kind, Purpose does, Side side) => kind switch
    {
        "gun_works" => new(0.10f, 0.12f, 0.15f), "ammo_works" => new(0.30f, 0.12f, 0.07f), "depot" => new(0.07f, 0.14f, 0.24f), "mine" => new(0.36f, 0.24f, 0.07f), "farm" => new(0.13f, 0.22f, 0.06f), "ship" => new(0.25f, 0.26f, 0.27f),
        _ when side == Side.Bugs => does switch { Purpose.Headquarters => new(0.16f, 0.08f, 0.13f), Purpose.Mine => new(0.20f, 0.12f, 0.08f), Purpose.Farm => new(0.20f, 0.13f, 0.03f), Purpose.Tower => new(0.06f, 0.20f, 0.16f), _ => new(0.13f, 0.09f, 0.10f) },
        _ => does switch { Purpose.Mine => new(0.36f, 0.24f, 0.07f), Purpose.Farm => new(0.13f, 0.22f, 0.06f), Purpose.Works => new(0.30f, 0.12f, 0.07f), Purpose.Depot => new(0.07f, 0.14f, 0.24f), Purpose.Gun => new(0.22f, 0.19f, 0.13f), _ => new(0.25f, 0.25f, 0.24f) },
    };

    /// <summary>One or two letters for a sign that stands for such a building.</summary>
    public static string Letter(in BuildingInfo k) => k.Does switch { Purpose.Headquarters => k.Side == Side.Humans ? "SHIP" : "HIVE", Purpose.Mine => "M", Purpose.Farm => "F", Purpose.Works => k.Name.StartsWith("gun", StringComparison.Ordinal) ? "G" : "A", Purpose.Depot => "D", Purpose.Gun => k.Name.StartsWith("how", StringComparison.Ordinal) ? "H" : "m", Purpose.Burrow => "o", Purpose.Tower => "T", _ => "" };
}
