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
        // ---- the minimap and far land (Ground/LandMap.cs)
        [property: JsonRequired] float[] MapLow, [property: JsonRequired] float[] MapHigh, [property: JsonRequired] float[] MapStone, [property: JsonRequired] float[] MapWet, [property: JsonRequired] float[] MapBare,
        [property: JsonRequired] float[] MapRoad, [property: JsonRequired] float[] MapWater,
        // ---- blood and bug juice (liquid-look W3): LiquidLook in War/Build5Data.cs; Dirtside.Liquid.LiquidColours checks every key by name
        LiquidLook? Liquid = null)
    {
        /// <summary>The shaders' colour slots, in order: slot i is the LOOK_* define with value i in shaders/lighting.glsl (a test holds them together). Up to <see cref="Slots"/>.</summary>
        public static readonly string[] ColourNames = ["skyGlow", "cloudsSeen", "hazeTint", "gradeCool", "gradeWarm", "gradeToe", "cloudShade", "wallLight", "grassDamp", "grassMid", "grassStraw", "farGrassDark",
            "farGrassLight", "pressedGrass", "earthTint", "mudTint", "chalkTint", "earthUnderSky", "scorch", "char", "ash", "dug", "farLand", "shallowWater", "unseen", "bladeDamp", "bladeGreen", "bladeStraw",
            "bladeBurnt", "bladeFar", "clodDark", "clodLight", "stoneDark", "stoneLight", "stoneChalk", "fungusMat", "fungusFlesh", "fungusCap", "spores", "spire", "spireRib", "basalt", "glowCrack", "trodden", "tephra", "wildAsh", "ashDrift", "skySmoke"];
        /// <summary>Colour slots in the frame block (FrameLighting.LookColours, LOOK_SLOTS in lighting.glsl).</summary>
        public const int Slots = 48;

        /// <summary>The colour slots as the frame block takes them, made once.</summary>
        [JsonIgnore] public float[][] Colours { get; } = Checked(SunToward, Sun, Sky, Horizon, Zenith, Bounce, Water, Blood, Juice, [SkyGlow, CloudsSeen, HazeTint, GradeCool, GradeWarm, GradeToe, CloudShade, WallLight, GrassDamp,
            GrassMid, GrassStraw, FarGrassDark, FarGrassLight, PressedGrass, EarthTint, MudTint, ChalkTint, EarthUnderSky, Scorch, Char, Ash, Dug, FarLand, ShallowWater, Unseen, BladeDamp, BladeGreen, BladeStraw,
            BladeBurnt, BladeFar, ClodDark, ClodLight, StoneDark, StoneLight, StoneChalk, FungusMat, FungusFlesh, FungusCap, Spores, Spire, SpireRib, Basalt, GlowCrack, Trodden, Tephra, WildAsh, AshDrift, SkySmoke], [MapLow, MapHigh, MapStone, MapWet, MapBare, MapRoad, MapWater]);

        private static float[][] Checked(float[] toward, float[] sun, float[] sky, float[] horizon, float[] zenith, float[] bounce, float[] water, float[] blood, float[] juice, float[][] slots, float[][] map)
        {
            if (toward is not { Length: 2 }) throw new InvalidDataException("planet.json look: sunToward needs [x, z]");
            foreach (var c in (float[][])[sun, sky, horizon, zenith, bounce, water, blood, juice, .. map]) if (c is not { Length: 3 }) throw new InvalidDataException("planet.json look: every colour needs [r, g, b]");
            if (slots.Length != ColourNames.Length || slots.Length > Slots) throw new InvalidDataException("planet.json look: the colour slots and their names disagree");
            for (var i = 0; i < slots.Length; i++) if (slots[i] is not { Length: 3 }) throw new InvalidDataException($"planet.json look: {ColourNames[i]} needs [r, g, b]");
            return slots;
        }
    }

    private static PlanetLook? _gameLook;
    /// <summary>The game's own look (the built-in planet.json), read once: for pictures made without a battle's data (the minimap, the renderer before a battle hands it its own).</summary>
    public static PlanetLook GameLook => _gameLook ??= ReadLook(Read("planet.json"));
    /// <summary>The "look" block of a planet file. A missing key fails here, by name.</summary>
    public static PlanetLook ReadLook(JsonElement planet) => planet.GetProperty("look").Deserialize<PlanetLook>(Json) ?? throw new InvalidDataException("planet.json: look is empty");
}
