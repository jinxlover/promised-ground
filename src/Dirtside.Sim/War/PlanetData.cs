namespace Dirtside.Sim.Battle;

/// <summary>How planets are made (data/battle/planet.json). Metres. Only a new war reads it.</summary>
public sealed partial class BattleData
{
    public required PlanetData Planet;

    public sealed record PlanetData(PlanetSize[] Sizes, OreData[] Ores, FieldData Fields, FairData Fair, LandData Land, OreLookData? OreLook = null)
    {
        /// <summary>How ore fields look on the ground (the defaults when planet.json says nothing).</summary>
        public OreLookData Look => OreLook ?? new();
    }

    /// <summary>How an ore field looks (picture only; Build 3). LumpsPer100m2: lumps on each 100 square metres; LumpSmall, LumpBig: their size (m); Steps: how many stages it empties in;
    /// Rim: share of the field's radius that thins out at its edge; EmptyLumps: lumps left on a field dug out.</summary>
    /// <summary>v0.1.2 (C0; ui-build W4, B5 critic 3): a found field's ring while an Ore Mine is in hand: brighter (colour) and wider (m).</summary>
    public sealed record RingPlacingData(string Colour = "#fff2b8", float Width = 1.2f);
    public sealed record OreLookData(float LumpsPer100m2 = 1.5f, float LumpSmall = 0.3f, float LumpBig = 0.8f, int Steps = 8, float Rim = 0.25f, int EmptyLumps = 6, string RingColour = "#d8cfa8", float RingWidth = 0.6f, RingPlacingData? RingPlacing = null); /* v0.1.2 (C0; ui-build W4): the ring while an Ore Mine is in hand */ // v0.1.1 (A3 note 19): the faint ring round a found field (the picture only)

    /// <param name="Near">The two headquarters stand at least this far apart; Far: at most.</param>
    /// <param name="Scale">Times every distance of fields and fairness round each headquarters. v0.1.2 (maps W2, B9 2): Small's on every size, so a bigger planet is more of Small, not Small blown up.</param>
    /// <param name="District">The square in which each ore has its chance (Small's on every size: the same number of fields per km2).</param>
    /// <param name="Stretch">How much the land between the two sides is stretched: how much more slowly fields get richer beyond the home ground, and how many more ranges lie across the way.</param>
    /// <param name="Regions">Kinds of country on the planet (each kind once, then again).</param>
    public sealed record PlanetSize(string Name, string Shown, float Across, float Near, float Far, float Scale, float District, float RiverEvery, float Stretch = 1, int Regions = 8); // v0.1.2 (C0; maps W2, B9 2): Stretch: how much the land between the sides is stretched; Regions: kinds of country

    /// <summary>One thing in the ground. Coal, stone, crude and heavy ore are there already, unused: give them a <see cref="Good"/> and set "used".</summary>
    /// <param name="FromUs">Clear and Within are measured from our ship alone: the advanced things, so that nobody needs them early.</param>
    public sealed record OreData(string Name, string Shown, Good Good, bool Used, bool FromUs, string Colour, float Chance, int Amount, float Clear, float Within, int Pool, float PoolFrom, float PoolTo, int First, string? Glint = null, int Near = 0, float NearFrom = 0, float NearTo = 0); // v0.1.1 (A3 note 19): Glint: the colour of the top of each lump (null: its own colour). v0.1.4 (note 5, the owner): Near: a small field this rich beside our ship only, NearFrom..NearTo m from it (0: none), for the starter kit's mine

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
