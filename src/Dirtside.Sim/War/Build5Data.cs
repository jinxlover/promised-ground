namespace Dirtside.Sim.Battle;

/// <summary>Build 5's numbers (written once by the contracts step, C0, critic C12). Every number has a line in data/battle/settings.json; each track changes only its own values, and a
/// track that needs a new key adds one line and names it in its report. First numbers from the plans U to AE as their checks and the critic corrected them. Balance is the owner's.
/// Read in BattleData.Load: blocks of war.json, tactics.json, weapons.json, hive.json, steer.json and planet.json; the game's own when a folder lacks them.</summary>
public sealed partial class BattleData
{
    public required LiquidData Liquid; public required InfluenceData Influence; public required RocketTruckData RocketTruck; public required RepairDepotData RepairDepot; public required WrecksData Wrecks;
    public required RuinsData Ruins; public required CrewsData Crews; public required DetachData Detach; public required DigInData DigIn; public required DeconstructData Deconstruct;
    public required VehicleLooksData VehicleLooks; public required PosesData Poses; public required SignsData Signs; public required TemperData Temper; public required RanksData Ranks; public required ShelterData Shelter; public required FlankingData Flanking; public required SelfCareData SelfCare; public required SalvoData Salvo; public required PlanetLook Look;

    /// <summary>Blood and bug juice (U-liquids.md 6, as check-U and the critic corrected it; liquid-sim W2, liquid-look W3). The rules keep a coarse copy in 1 m cells of 32 m tiles, stepped every
    /// StepEvery ticks; the card draws the detail near the camera. Pour: times how much bodies bleed (litres in bodies.json). Soaking and drying in mm an hour; depths in metres.
    /// Flooded: depth that floods a trench (not cover). WadeBlood, WadeJuice: share of a man's speed liquid takes (juice is thick); VehicleWade: times that for vehicles; BugsWade: for bugs.
    /// FireDries: fire dries it this many times faster. PlumeSeconds, PlumeLong: the coloured plume where it reaches a river (seconds, metres). StainFades: hours a dried stain shows.</summary>
    public sealed record LiquidData(int MostTiles = 1024, int StepEvery = 4, float Pipe = 1, float Loss = 0.02f, float SetsFrom = 3, float SetsAfter = 15, float SetFlow = 0.15f,
        float Pour = 3, float BleedSeconds = 40, float TornSeconds = 6, float HitLitres = 0.3f, float SoakDry = 120, float SoakHolds = 30, float SoakWet = 10, float PressedSoak = 0.3f, float ChalkSoak = 0.5f,
        float SoilDries = 5, float Dry = 50, float Film = 2, float Flooded = 0.5f, float WadeBlood = 0.6f, float WadeJuice = 0.8f, float BugsWade = 0.3f, float VehicleWade = 0.5f, float FireDries = 3,
        float PlumeSeconds = 20, float PlumeLong = 30, float StainFades = 24);

    /// <summary>The base's influence (Z5 6; place-rules W3). Each building row's own "influence" (m) is its circle. PerBuilding: metres added to every circle for each building, up to
    /// CountMost; a building finished within EdgeBand m of the edge gets EdgeBonus times its circle. EdgeStep: the commander's step outward. RingOut: the base line's distance outside the edge.</summary>
    public sealed record InfluenceData(float PerBuilding = 0.5f, int CountMost = 80, float EdgeBand = 30, float EdgeBonus = 1.5f, float EdgeStep = 4, float RingOut = 0);

    /// <summary>The Sower, the unguided rocket truck (Z5 9 without rocketsPerShell; sower W3). It fires over the cab. Most at once; crew (from idle workers); health; rockets in a load;
    /// seconds between rockets in a ripple; seconds legs down and up; rack elevation and turntable (rad/s); TraverseMost: turntable most (rad either side, small: it fires over the cab);
    /// Least and Reach (m); spread along and across as a share of the distance; Reload: seconds for a full load; AI: least crowd, ours kept this far from the ellipse, metres it moves after firing.
    /// FireLeast: the rack's lowest firing elevation (rad; lower, the rockets would strike the plate behind the cab). TurnAhead: metres it drives at a time to turn and face a target.</summary>
    public sealed record RocketTruckData(int Most = 6, int Crew = 3, float Health = 2400, int Rockets = 16, float Ripple = 0.25f, float Settle = 3, float Unsettle = 2, float ElevateRate = 0.35f,
        float Traverse = 0.5f, float TraverseMost = 0.26f, float Least = 150, float Reach = 900, float SpreadLong = 0.06f, float SpreadWide = 0.025f, float Reload = 30, int AiCrowd = 25,
        float DangerClose = 60, float Scoot = 80, float FireLeast = 0.14f, float TurnAhead = 15);

    /// <summary>The repair depot (the owner's Q4; supply W2, vehicles-wire W4). Reach: vehicles parked this near are mended (m); AtOnce: how many at a time; Mend: health a second;
    /// IronPer: health mended for one iron; RocketsRoom: rockets it stores; DriveBelow: idle damaged trucks below this share of health drive there by themselves.</summary>
    public sealed record RepairDepotData(float Reach = 25, int AtOnce = 2, float Mend = 40, float IronPer = 100, int RocketsRoom = 64, float DriveBelow = 0.5f, /* v0.3.9 (contract; v039-upkeep): no bug within Calm m before a vehicle goes; a depot at most CallReach m away */ float Calm = 80, float CallReach = 600);

    /// <summary>Wrecks (C11): seconds a team of workers takes to clear one; IronBack: the share of the vehicle's iron that clearing gives back.</summary>
    public sealed record WrecksData(float ClearSeconds = 30, float IronBack = 0.25f);
    /// <summary>Building ruins fade (owner): Fade, seconds until a ruin is gone.</summary>
    public sealed record RuinsData(float Fade = 120, /* v0.3.4 (contract; v034-hive, B15): share of its iron price left in our ruin; s to clear one; a ruin's block is so much of its height, at least so many m */ float IronBack = 0.25f, float ClearSeconds = 40, float CoverShare = 0.35f, float CoverLeast = 1.2f);
    /// <summary>Crews from idle workers (owner's Q3): Engineers, a Plough, the Sower. A rifle squad takes tactics squads.size.</summary>
    public sealed record CrewsData(int Engineers = 4, int Plough = 2, int Sower = 3, int Transport = 1, string[]? Priority = null, float FreeAfter = 10, /* v0.3.4 (contract; v034-sky): post crews in the war (squads after the gangs) and the men in each */ int Posts = 32, int PostSize = 3, /* v0.3.9 (v039-medics): men in a Medic team */ int Medics = 4); // v0.1.2 (C0): Transport: its driver (drive W3); Priority: building kinds crewed first, in order; FreeAfter: seconds a building stands stalled before its labourers are freed (economy W1)
    /// <summary>Ctrl+number on selected men (AA 4): the most men one Detach takes.</summary>
    public sealed record DetachData(int MostMen = 64);
    /// <summary>Entrench (v0.1.2, entrench W2; was: dig in on arrival): a lone man's foxhole is Foxhole metres of trench; Most: most dug-in pieces in the war at once.
    /// JoinNear: a new trench's end this near (m) another of our trench lines reaches it.
    /// Depth (v0.1.4, note 8): how deep (m) every trench and foxhole is cut below the ground; the rules (Earth, Footing, cover, shots) and the picture read this one number.
    /// A man standing on the floor (eyes 1.65 m up) looks and fires over the lip; crouching he is hidden. No man is ever raised off the drawn floor.
    /// Heap (v0.1.4): how high (m) the earth thrown out stands beside a trench (was 0.46 m, over the eyes of a man on the floor of a 1.45 m trench).</summary>
    public sealed record DigInData(float Foxhole = 2, int Most = 300, float JoinNear = 6, float Depth = 1.45f, float Heap = 0.12f,
        float ManMetre = 38, float RingSide = 5, float JoinTurn = 30, // v0.1.2 (entrench W2, B6 data keys): ManMetre: seconds a man digs a metre; RingSide: longest straight piece of a ring trench; JoinTurn: degrees an end bends to join
        float ScoopCover = 0.25f); // v0.1.8 (round 2 fix): a foxhole being dug is cover once its scoop is this share of full depth (1: only when finished)
    /// <summary>Smart Deconstruct (item 11; place-rules W3): seconds of work for each thing taken down, and the share of its price that comes back.</summary>
    public sealed record DeconstructData(float PerThing = 4, float Share = 0.25f);
    /// <summary>Vehicle models by health (W; vehicles-wire W4): the damaged model below DamagedBelow of full health, the wreck at WreckAt and under.</summary>
    public sealed record VehicleLooksData(float DamagedBelow = 0.5f, float WreckAt = 0, float ThickBelow = 0.3f, float WreckSmoke = 60, float SmokeSeen = 450);

    /// <summary>Poses (item 2, AE item 2, the owner's Q11; men W2). Out of cover a man picks one pose at each new order and keeps it: Calm when nothing presses, Pressed under fire or with bugs
    /// near; the gunner, the launcher and the sergeant have their own. Aim: times the spread in each pose; Hide: the share of ranged hits that still land on him in each pose.</summary>
    public sealed record PosesData(PoseMix? Calm = null, PoseMix? Pressed = null, string Gunner = "prone", string Launcher = "crouch", string Sergeant = "stand", PoseMix? Aim = null, PoseMix? Hide = null,
        PoseMix? Pace = null); // v0.1.2 (entrench W2): a squad set crouched or prone moves at this share of a run (stand: upright, 1)
    /// <summary>One number for each pose: a share to pick it, or what it changes.</summary>
    public sealed record PoseMix(float Stand = 1, float Crouch = 1, float Prone = 1);

    /// <summary>Soldiers care about their own lives (item 26, AB 26; men W2). Lead: seconds ahead a falling danger counts; Clear: metres out of a danger circle; Lane: metres from a fire lane;
    /// Reach: metres a man looks for cover under fire, at most every Every seconds; SquadReach: a squad's idle-cover reach under fire; Crouch, Prone: the press that lowers his pose;
    /// Overrun: bugs to able men that make a spot hopeless; Spent: the share of the squad below which, with bugs near, it is hopeless; Rest: seconds before it tries again;
    /// RescueSafe: no bug this near a wounded man before mates go to him; Dangers: most danger circles at once.</summary>
    public sealed record SelfCareData(float Lead = 2, float Clear = 3, float Lane = 1.5f, float Reach = 8, float Every = 3, float SquadReach = 12, float Crouch = 0.2f, float Prone = 0.5f,
        float Overrun = 2.5f, float Spent = 0.4f, float Rest = 30, float RescueSafe = 15, int Dangers = 128,
        float DefendReach = 250, float DefendNear = 45, float DefendBack = 20, float DefendAlarm = 15, /* v0.3.1 (contract) */ float JobBack = 1, float HandsFlee = 30, float HandsBack = 20, float BackClear = 15, float PinnedCrawl = 3, float TrenchClear = 5, int DefendPer = 15, int DefendMost = 3, float DefendQuiet = 20, float ShelledR = 6, float ShelledFor = 30, float Outnumber = 6, float LeaveBy = 30, float CoverFor = 3, float GasClear = 15, string CrowdPose = "crouch", float AgreeReach = 60, /* v0.3.1 (infantry review) */ float ShelledNear = 40, float DuckFor = 0.6f, float SidestepMost = 3, /* v0.3.2 (contract; v032-field, G15): the fall-back flag is used within FlagReach m, with no seen bug within FlagSafe m of it, when the squad stands further than FlagThere m from it */ float FlagReach = 600, float FlagSafe = 30, float FlagThere = 25, float ArmsLength = 2.4f, float RunnerShoots = 5, float CrawlSpeed = 0.35f, float CoverKeep = 3, float CrawlLook = 2); // v0.1.3 (orders, #9): idle rifle squads go for bugs in the base within DefendReach m, to DefendNear m short of them; back after DefendBack s quiet; a bug's blow on our people is an alarm for DefendAlarm s

    /// <summary>The Sower's rocket (Z5 9; sower W3): explosive kg, damage, armour it goes through; the fire each burst leaves (radius m, seconds, heat); and its motor and back-blast.</summary>
    public sealed record SalvoData(float Kg = 3, float Damage = 600, float Pen = 4, float FireR = 3, float FireSeconds = 8, float FireHot = 40, SalvoRocket? Rocket = null, float VsBuildings = 1);
    /// <summary>The motor (as RocketMotor): speed off the rack and top speed (m/s), metres before it lights, seconds it burns, most seconds aloft; the back-blast cone (degrees), hurt within (m), its damage, and fear to 25 m.</summary>
    public sealed record SalvoRocket(float Boost = 60, float Coast = 2, float Sustain = 320, float Burn = 1.2f, float MaxSeconds = 14, float BackCone = 50, float BackHurt = 12, float BackDamage = 60, float BackFear = 15);
    // PlanetLook (planet.json "look") lives in War/PlanetLook.cs (look-sheet W1).

    /// <summary>How blood and bug juice look (planet.json "look" "liquid"; liquid-look W3). Linear rgb colours and single numbers, all needed: the picture checks every key
    /// and stops with the missing one's name (Dirtside.Liquid.LiquidColours). No defaults in code: the colours live in the data file only.</summary>
    public sealed record LiquidLook(float[]? BloodDeep = null, float[]? BloodDry = null, float[]? BloodThrough = null, float[]? JuiceDeep = null, float[]? JuiceDry = null, float[]? JuiceThrough = null,
        float[]? SoakBlood = null, float[]? SoakJuice = null, float? BloodRough = null, float? BloodDryRough = null, float? JuiceRough = null, float? JuiceSetRough = null, float? JuiceDryMetal = null,
        float? Shimmer = null, float? ShimmerSet = null, float? FilmScale = null, float? SoakDarken = null, float? SoakTint = null, float? PlumeStrength = null,
        float[]? BloodAbsorb = null, float[]? JuiceAbsorb = null, float? BloodMurk = null, float? JuiceMurk = null, float? Ripple = null); // v0.1.7 (item 4): pools read as liquid (Liquid/LiquidColours.cs)
}
