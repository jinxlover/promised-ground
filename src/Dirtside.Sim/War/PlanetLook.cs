using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>The planet's look (planet.json "look"; item 32, plan AC; look-sheet W1 and look-wire W4 change it, nothing else). The picture only: the rules never read it.
    /// Every key must be in the file: a missing one stops the load with its name (no value hides in code). Colours are linear rgb arrays [r, g, b] in the renderer's own scale;
    /// they have no slider (data file only, the owner's answer). The single numbers each have a settings line.
    /// Sun: elevation in degrees, the way toward it (x, z), its colour, the sky fill. Open air: horizon and zenith radiance, haze a metre, haze height, cloud shadows.
    /// Bounce: the ground's bounce tint and how much AO it keeps. Water: deep water and its mirror. Grade: saturation, contrast, shadow coolness, highlight warmth, exposure.
    /// Liquids (C3): red blood, purple metallic bug juice. The rest are the colours the shaders used to hold as constants, slot by slot (<see cref="ColourNames"/>,
    /// the LOOK_* defines in shaders/lighting.glsl), and the minimap's (map*).</summary>
    public sealed record PlanetLook(
        [property: JsonRequired] float SunElevation, [property: JsonRequired] float[] SunToward, [property: JsonRequired] float[] Sun, [property: JsonRequired] float[] Sky,
        [property: JsonRequired] float[] Horizon, [property: JsonRequired] float[] Zenith, [property: JsonRequired] float Haze, [property: JsonRequired] float HazeHeight, [property: JsonRequired] float Clouds,
        [property: JsonRequired] float[] Bounce, [property: JsonRequired] float BounceAo, [property: JsonRequired] float[] Water, [property: JsonRequired] float WaterMirror,
        [property: JsonRequired] float Saturation, [property: JsonRequired] float Contrast, [property: JsonRequired] float ShadowCool, [property: JsonRequired] float HighlightWarm, [property: JsonRequired] float Exposure,
        [property: JsonRequired] float[] Blood, [property: JsonRequired] float[] Juice, [property: JsonRequired] float JuiceMetal,
        // ---- the shaders' colours, in slot order (ColourNames)
        [property: JsonRequired] float[] SkyGlow, [property: JsonRequired] float[] CloudsSeen, [property: JsonRequired] float[] HazeTint, [property: JsonRequired] float[] GradeCool, [property: JsonRequired] float[] GradeWarm,
        [property: JsonRequired] float[] GradeToe, [property: JsonRequired] float[] CloudShade, [property: JsonRequired] float[] WallLight, [property: JsonRequired] float[] GrassDamp, [property: JsonRequired] float[] GrassMid,
        [property: JsonRequired] float[] GrassStraw, [property: JsonRequired] float[] FarGrassDark, [property: JsonRequired] float[] FarGrassLight, [property: JsonRequired] float[] PressedGrass, [property: JsonRequired] float[] EarthTint,
        [property: JsonRequired] float[] MudTint, [property: JsonRequired] float[] ChalkTint, [property: JsonRequired] float[] EarthUnderSky, [property: JsonRequired] float[] Scorch, [property: JsonRequired] float[] Char,
        [property: JsonRequired] float[] Ash, [property: JsonRequired] float[] Dug, [property: JsonRequired] float[] FarLand, [property: JsonRequired] float[] ShallowWater, [property: JsonRequired] float[] Unseen,
        [property: JsonRequired] float[] BladeDamp, [property: JsonRequired] float[] BladeGreen, [property: JsonRequired] float[] BladeStraw, [property: JsonRequired] float[] BladeBurnt, [property: JsonRequired] float[] BladeFar,
        [property: JsonRequired] float[] ClodDark, [property: JsonRequired] float[] ClodLight, [property: JsonRequired] float[] StoneDark, [property: JsonRequired] float[] StoneLight, [property: JsonRequired] float[] StoneChalk,
        // ---- Build 5's planet (item 32): read by look-wire W4; on build5 they hold the nearest of today's colours and nothing draws them
        [property: JsonRequired] float[] FungusMat, [property: JsonRequired] float[] FungusFlesh, [property: JsonRequired] float[] FungusCap, [property: JsonRequired] float[] Spores, [property: JsonRequired] float[] Spire, [property: JsonRequired] float[] SpireRib, [property: JsonRequired] float[] Basalt, [property: JsonRequired] float[] GlowCrack, [property: JsonRequired] float[] Trodden, [property: JsonRequired] float[] Tephra, [property: JsonRequired] float[] WildAsh, [property: JsonRequired] float[] AshDrift,
        // ---- far smoke columns painted into the sky (AC step 2): [how many round the horizon (0 none, at most 8), how high they climb (sky height 0..1), how dark]
        [property: JsonRequired] float[] SkySmoke,
        // ---- the earth a burst or a hit throws on open ground (look-wire W4; Effects/FxParticles): its colour, and the pale dust puff it rises as
        [property: JsonRequired] float[] Dust, [property: JsonRequired] float[] DustPale,
        // ---- the minimap and far land (Ground/LandMap.cs)
        [property: JsonRequired] float[] MapLow, [property: JsonRequired] float[] MapHigh, [property: JsonRequired] float[] MapStone, [property: JsonRequired] float[] MapWet, [property: JsonRequired] float[] MapBare,
        [property: JsonRequired] float[] MapRoad, [property: JsonRequired] float[] MapWater,
        // ---- blood and bug juice (liquid-look W3): LiquidLook in War/Build5Data.cs; Dirtside.Liquid.LiquidColours checks every key by name
        LiquidLook? Liquid = null,
        // ---- how the ground varies over the planet (look-wire W4): GroundLook below; Dirtside.Ground.GroundNumbers checks every key by name
        GroundLook? Ground = null,
        // ---- v0.1.2 (C0): the day and night (night W1, <see cref="DayLook"/>), the bolts' look (lasers W2), and the night colours (linear rgb; night W1 adds them to the shader slots,
        // which are full at 50): plants' and bugs' glow, the moon and the stars
        DayLook? Day = null, BoltsLook? Bolts = null, float[]? PlantGlow = null, float[]? BugGlow = null, float[]? Moon = null, float[]? Stars = null,
        // v0.1.2 (vehiclelook): what vehicles throw up (dust, mud, splash, spray, exhaust): <see cref="KicksLook"/>
        KicksLook? Kicks = null,
        // v0.1.6 (shells): how the artillery rounds in the air look: <see cref="RoundsLook"/>
        RoundsLook? Rounds = null,
        // v0.1.6 (items 3, 6, 7): the smoke that lingers after a cloud: <see cref="LingerLook"/>
        LingerLook? Linger = null,
        // v0.1.7 (item 6): the one wind, turning slowly: <see cref="WindLook"/>
        WindLook? Wind = null, /* v0.3.1 (contract) */ float[]? Salve = null, float SalveFade = 8, /* v031-melee (review): pools at gore Off */ float[]? PlainWet = null, /* v0.3.2 (contract; v032-orbit): the marker's orange smoke (linear rgb) */ float[]? MarkerSmoke = null,
        /* v0.3.3 (contract): v033-ages the falling sections' engine fire (LandingLook), v033-perf the frame rate's numbers (FramesLook) */ LandingLook? Landing = null, FramesLook? Frames = null,
        /* v0.3.7 (F50): the little glowing plants' brightness by day, times the greyed fungus-cap colour (1: as v0.3.6; the shader reads it from the w of the fungusCap slot) */ float PlantDay = 1,
        // ---- v0.3.8 (contract): one block for each looks-and-speed track, each record in its own file (PlanetLook.Hero.cs, .Light.cs, .Air.cs, .Soil.cs, .Walls.cs, .Shore.cs).
        // Required: a planet.json without one stops the load by its name (the defaults below only let the record follow the optional members before them).
        // A save never carries the look: a loaded war reads today's planet.json with the save's changed numbers (Save/Marks.cs, "BattleData"), so old saves get these blocks too.
        [property: JsonRequired] HeroLook Hero = null!, [property: JsonRequired] LightLook Light = null!, [property: JsonRequired] AirLook Air = null!,
        [property: JsonRequired] SoilLook Soil = null!, [property: JsonRequired] WallsLook Walls = null!, [property: JsonRequired] ShoreLook Shore = null!,
        /* v0.3.10 (comments-lines): the soldiers' comments (PlanetLook.Comments.cs) */ [property: JsonRequired] CommentsLook Comments = null!, /* v0.3.10 (v0310-picture): our aircraft (PlanetLook.Craft.cs) */ [property: JsonRequired] CraftLook Craft = null!, /* v0.3.10 (v0310-picture): airstrips and hangars (PlanetLook.Strip.cs) */ [property: JsonRequired] StripLook Strip = null!)
    {
        /// <summary>The shaders' colour slots, in order: slot i is the LOOK_* define with value i in shaders/lighting.glsl (a test holds them together). Up to <see cref="Slots"/>.</summary>
        public static readonly string[] ColourNames = ["skyGlow", "cloudsSeen", "hazeTint", "gradeCool", "gradeWarm", "gradeToe", "cloudShade", "wallLight", "grassDamp", "grassMid", "grassStraw", "farGrassDark",
            "farGrassLight", "pressedGrass", "earthTint", "mudTint", "chalkTint", "earthUnderSky", "scorch", "char", "ash", "dug", "farLand", "shallowWater", "unseen", "bladeDamp", "bladeGreen", "bladeStraw",
            "bladeBurnt", "bladeFar", "clodDark", "clodLight", "stoneDark", "stoneLight", "stoneChalk", "fungusMat", "fungusFlesh", "fungusCap", "spores", "spire", "spireRib", "basalt", "glowCrack", "trodden", "tephra", "wildAsh", "ashDrift", "skySmoke", "dust", "dustPale"];
        /// <summary>Colour slots in the frame block (FrameLighting.LookColours, LOOK_SLOTS in lighting.glsl).</summary>
        public const int Slots = 50;

        /// <summary>The colour slots as the frame block takes them, made once.</summary>
        [JsonIgnore] public float[][] Colours { get; } = Checked(SunToward, Sun, Sky, Horizon, Zenith, Bounce, Water, Blood, Juice, [SkyGlow, CloudsSeen, HazeTint, GradeCool, GradeWarm, GradeToe, CloudShade, WallLight, GrassDamp,
            GrassMid, GrassStraw, FarGrassDark, FarGrassLight, PressedGrass, EarthTint, MudTint, ChalkTint, EarthUnderSky, Scorch, Char, Ash, Dug, FarLand, ShallowWater, Unseen, BladeDamp, BladeGreen, BladeStraw,
            BladeBurnt, BladeFar, ClodDark, ClodLight, StoneDark, StoneLight, StoneChalk, FungusMat, FungusFlesh, FungusCap, Spores, Spire, SpireRib, Basalt, GlowCrack, Trodden, Tephra, WildAsh, AshDrift, SkySmoke, Dust, DustPale], [MapLow, MapHigh, MapStone, MapWet, MapBare, MapRoad, MapWater]);

        /// <summary>v0.3.8 (contract): the six tracks' blocks, and v0.3.10's comments, are each there (a "hero": null in the file stops the load too, by name).</summary>
        [JsonIgnore] public bool BlocksChecked { get; } = (Hero, Light, Air, Soil, Walls, Shore, Comments) is ({ }, { }, { }, { }, { }, { }, { })
            ? true : throw new InvalidDataException("planet.json look: hero, light, air, soil, walls, shore and comments are each needed");

        private static float[][] Checked(float[] toward, float[] sun, float[] sky, float[] horizon, float[] zenith, float[] bounce, float[] water, float[] blood, float[] juice, float[][] slots, float[][] map)
        {
            if (toward is not { Length: 2 }) throw new InvalidDataException("planet.json look: sunToward needs [x, z]");
            foreach (var c in (float[][])[sun, sky, horizon, zenith, bounce, water, blood, juice, .. map]) if (c is not { Length: 3 }) throw new InvalidDataException("planet.json look: every colour needs [r, g, b]");
            if (slots.Length != ColourNames.Length || slots.Length > Slots) throw new InvalidDataException("planet.json look: the colour slots and their names disagree");
            for (var i = 0; i < slots.Length; i++) if (slots[i] is not { Length: 3 }) throw new InvalidDataException($"planet.json look: {ColourNames[i]} needs [r, g, b]");
            return slots;
        }
    }

    /// <summary>v0.3.3 (contract; v033-ages, H02): a falling section's look (planet.json look.landing). Engines: by section (its building name), its nozzles in the model's metres
    /// (x right, y up, z forward); Flame: the back-blast's size; Light: one warm point light's strength; Smoke: the exhaust's colour (linear rgb); DustFrom: m above the ground dust is thrown.
    /// v033-ages (review): Reach: the light's reach (m); Glow: its colour (linear rgb); SmokeChance: a bell's chance of a puff of smoke a tick; Sway: radians it rocks across and along at the
    /// top of its fall (none on the ground); Dust: m from the spot the dust is thrown, nearest and farthest, and how much farther right at the ground.</summary>
    public sealed record LandingLook(Dictionary<string, float[][]>? Engines = null, float Flame = 2.5f, float Light = 60, float[]? Smoke = null, float DustFrom = 40, float Reach = 40,
        float[]? Glow = null, float SmokeChance = 0.35f, float[]? Sway = null, float[]? Dust = null);
    /// <summary>v0.3.3 (contract; v033-perf, H04): Relight: smoke light grids redone a frame; RelightNew: new clouds lit at once on top; GroundCoarse: from how many metres of ground a pixel the
    /// far ground is shaded once per 2x2 pixels (planet.json look.frames).
    /// v0.3.8 (speed): BounceWideFrom: from this view width (m) the bounce light is worked out
    /// on every other pixel (G04); GrassWide: from this view width (m) grass ends where a tuft is under a pixel (G05); GrassNear: full grass this near (m) a low camera, times the close-up
    /// share (G28); GroundCoarser: from how many metres of ground a pixel the far ground is shaded once per 4x4 pixels (G06).
    /// v0.3.8 (speed back, ground P8): StoneHull: far stones under this many pixels wide are drawn as an 8-triangle hull, eased into it up to half as wide again.
    /// v0.3.8 (speed back, bodies): CrowdBetween: where the bodies' in-between detail level sits between the middle and the far level's triangles, as powers (0.5 their
    /// geometric mean; P4).</summary>
    public sealed record FramesLook(int Relight = 4, int RelightNew = 2, float GroundCoarse = 0.2f, float BounceWideFrom = 100, float GrassWide = 150,
        float GrassNear = 30, float GroundCoarser = 0.9f, float StoneHull = 3, float CrowdBetween = 0.5f);

    /// <summary>How the ground varies over the planet (planet.json "look" "ground"; item 32, look-wire W4). The picture only: the rules never read it. Every key is needed:
    /// Dirtside.Ground.GroundNumbers checks them and stops with the missing one's name. Colours stay in the colour slots; these are amounts.
    /// Alive: share of the land alive (fungus) at landing; the rest is ash and basalt. Flesh, Caps: share of living ground in fleshy patches and pale caps. Drifts: share of ash in pale drifts.
    /// BasaltSteep: slope (rise a metre) from which bare dead ground is basalt. AshTufts: share of tufts left on ash. TuftHeight: tufts' height (1 as made); TuftCurl: how much they curl.
    /// CrackWidth, CrackEvery (m): the glowing cracks' width and spacing in the volcanic districts; CrackDark: how dark the cracks' fissures are (0 none).
    /// Districts: how many volcanic districts; DistrictRadius (m); DistrictFar (m): at least this far from any start; StartClear (m): never a glowing crack this near a start.
    /// Spores, Embers: drifting motes near the camera (0 none, at most 600 together); MoteReach (m): how far from the camera; Vents: smoke columns over vents near the camera (at most 2).</summary>
    public sealed record GroundLook(float? Alive = null, float? Flesh = null, float? Caps = null, float? Drifts = null, float? BasaltSteep = null, float? AshTufts = null, float? TuftHeight = null,
        float? TuftCurl = null, float? CrackWidth = null, float? CrackEvery = null, float? CrackDark = null, int? Districts = null, float? DistrictRadius = null, float? DistrictFar = null,
        float? StartClear = null, int? Spores = null, int? Embers = null, float? MoteReach = null, int? Vents = null);

    [Save.Made("the built-in planet.json, read once for pictures made without a battle; a war carries its own look in its data")] private static PlanetLook? _gameLook;
    /// <summary>The game's own look (the built-in planet.json), read once: for pictures made without a battle's data (the minimap, the renderer before a battle hands it its own).</summary>
    public static PlanetLook GameLook => _gameLook ??= ReadLook(Read("planet.json"));
    /// <summary>The "look" block of a planet file. A missing key fails here, by name.</summary>
    public static PlanetLook ReadLook(JsonElement planet) => planet.GetProperty("look").Deserialize<PlanetLook>(Json) ?? throw new InvalidDataException("planet.json: look is empty");
}
