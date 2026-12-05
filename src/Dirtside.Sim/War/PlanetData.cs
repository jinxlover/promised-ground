namespace Dirtside.Sim.Battle;

/// <summary>How planets are made (data/battle/planet.json). Metres. Only a new war reads it.</summary>
public sealed partial class BattleData
{
    public required PlanetData Planet;

    public sealed record PlanetData(PlanetSize[] Sizes, OreData[] Ores, FieldData Fields, FairData Fair, LandData Land);

    /// <param name="Near">The two headquarters stand at least this far apart; Far: at most.</param>
    /// <param name="Scale">Times every distance of fields and fairness: a small planet is a small copy.</param>
    /// <param name="District">The square in which each ore has its chance.</param>
    public sealed record PlanetSize(string Name, string Shown, float Across, float Near, float Far, float Scale, float District, float RiverEvery);

    /// <summary>One thing in the ground. Coal, stone, crude and heavy ore are there already, unused: give them a <see cref="Good"/> and set "used".</summary>
    /// <param name="FromUs">Clear and Within are measured from our ship alone: the advanced things, so that nobody needs them early.</param>
    public sealed record OreData(string Name, string Shown, Good Good, bool Used, bool FromUs, string Colour, float Chance, int Amount, float Clear, float Within, int Pool, float PoolFrom, float PoolTo, int First);

    /// <param name="Richer">A field this far from both starts is 2 to the power Power times as rich as one beside them.</param>
    /// <param name="Finds">Our people find ore this near to them.</param>
    public sealed record FieldData(float Least, float Most, float Richer, float Power, float PoolLuck, float FirstFrom, float FirstTo, float Radius, float RadiusRoot, float Finds);

    /// <param name="Reach">What each side can grow into first: all wild ore within this.</param>
    /// <param name="Least">Less than this there and the layout is thrown away.</param>
    /// <param name="Even">Neither side has more than this many times the other's.</param>
    /// <param name="Walk">The way from one headquarters to the other is at most this many times the straight line.</param>
    /// <param name="Patience">After this many layouts thrown away the rules give way a little, so that every number has a planet.</param>
    public sealed record FairData(float Reach, int Least, float Even, float Walk, int Patience);

    /// <param name="Ranges">Mountain ranges on a planet of 32 km; Between: how many of them lie between the two sides.</param>
    /// <param name="Steep">Slope from which the ground counts as steep.</param>
    public sealed record LandData(float RiverHalf, float FordEvery, float FordHalf, int Ranges, int Between, float RangeLength, float RangeHeight, float RangeHalf, float PassEvery, int Lakes, float LakeHalf, float Steep, float SteepCost, float WoodCost, float FordCost, float SlopeCost);
}
