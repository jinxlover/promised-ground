namespace Dirtside.Sim.Battle;

/// <summary>
/// v0.1.2's numbers (written once by the contracts step, C0; EXEC012 section 2 step 8). Every number has a line in data/battle/settings.json, in a group whose "track" names its owner;
/// each track changes only its own blocks and its own settings group. First numbers from plans B1-B18 as EXEC012 section 0 reconciled them. Balance is the owner's.
/// Read in BattleData.Load: blocks of war.json, weapons.json, tactics.json, hive.json and planet.json, and the new files kills.json, drive.json, stacks.json, items.json and armour.json.
/// Until its track fills it in, nothing reads a block: it changes nothing.
/// </summary>
public sealed partial class BattleData
{
    // ---- war.json
    public required PopulationData Population; public required LabourCarryData Carry; public required GunsData Guns; public required NightData Night; public required LightData Light;
    public required WireData Wire; public required TrapsData Traps; public required DefencesData Defences; public required ClearData Clear; public required TransportData Transport;
    // ---- weapons.json (top level; lasers W2)
    /// <summary>lasers W2: the most bolts in flight at once (a ring sized once); a bolt goes through a body only while its pen is at least BoltPierceAt; BoltFriendClear: a mate within
    /// so many metres along a man's line of fire stands beside him, not in front (every other man of ours on the line holds his fire).</summary>
    public int BoltsMost = 8192; public float BoltPierceAt = 2.6f; public float BoltFriendClear = 0.9f;
    // ---- files of their own
    public required KillsData Kills; public required DriveData Drive; public required StacksData Stacks; public required ItemsData Items; public required ArmourData Armour;

    /// <summary>economy W1 (B15, EXEC012 0): population is a cap. ShipBeds: what the ship beds; LabourersPerMake: labourers a make of Labourers brings; Most: the cap can never pass this.
    /// Homes add their row's beds; every make and gun pit costs its row's pop.</summary>
    public sealed record PopulationData(int ShipBeds = 30, int LabourersPerMake = 4, int Most = 1000);

    /// <summary>economy W1 (B1): what one labourer carries of each good on foot, and the times of lifting, setting down and feeding a works; HowitzerTeam, MortarTeam: men who carry a gun;
    /// PileJoin: metres within which goods set down join a pile; PilesMost: the most piles at once.</summary>
    public sealed record LabourCarryData(int Ore = 10, int IronOre = 10, int Coal = 10, int Food = 10, int Iron = 10, int Copper = 10, int Steel = 5, int Cartridges = 1, int Shells = 4, int Rockets = 2,
        int HowitzerTeam = 4, int MortarTeam = 1, float LiftSeconds = 1.0f, float SetSeconds = 1.0f, float FeedSeconds = 1.4f, float PileJoin = 6, int PilesMost = 60,
        float StuckAfter = 20, float StuckGain = 1, int PickupFails = 2, float ShunFor = 60, float EdgeGap = 1.5f, float EdgeSpread = 1.3f, /* v0.3.4 (contract; v034-stores) */ int Stone = 10); // v0.1.4 (note 4): a stuck carrier gives up; carriers aim at a wall, spread

    /// <summary>artillery W2 (B1 2.9, board q4): a gun turns at Turn (rad/s) with a full crew, never slower than TurnLeast of that with fewer (vehicle turrets: their own rate by the same
    /// share). Gun pits move (B13 gap 14, board q44; War/BattleSim.War.Tow.cs): PackSeconds to pack one up, SetSeconds to set it up again; its crew drag it at DragPace (m/s), at least
    /// DragLeast of them at the trail, packed guns dragged together DragApart m apart; a vehicle of a kind in TowBy tows it, its hitch HitchGap m behind its body, hooked on within HitchReach m,
    /// the gun Trail m behind the hitch; Pick: how near (m) a click must be to a packed gun to tow it; TowWait: seconds a vehicle sent to tow may stand still elsewhere before the gun is let go.</summary>
    public sealed record GunsData(float Turn = 0.8f, float TurnLeast = 0.25f, float PackSeconds = 40, float SetSeconds = 60, float DragPace = 0.35f, int DragLeast = 2, float DragApart = 12,
        float HitchGap = 1.2f, float HitchReach = 5, float Trail = 2.6f, float Pick = 8, string[]? TowBy = null, float TowWait = 6);

    /// <summary>defences W3 (B10 7, EXEC012 0): at full night our men see Sight of their day sight and the land is lit Land of day; MostLit: lit circles counted; FireLights: fires light this times
    /// their size; Flash: a shot lights for this many seconds; Bold: bugs press this much harder in the dark; RangedSight: the Glue and Flame bugs see this times as far at night.</summary>
    public sealed record NightData(float Sight = 0.4f, float Land = 0.5f, int MostLit = 256, float FireLights = 1.5f, float Flash = 0.4f, float Bold = 0.8f, float RangedSight = 1.4f);

    /// <summary>defences W3 (B10 3 and 7, no power): the spotlight. Arc: degrees either side of its front it sweeps; On: the share of night from which it shines; Pool: metres across its pool;
    /// Reach: metres out it reaches; Height: its lamp above the ground (m); Sweep: degrees a second; Hold: seconds it holds on bugs it found; Shut: a burst this near (m) shuts the shutters,
    /// ShutFor seconds, and the shutters stop ShutBlast of the blast (it takes that share); Resin: resin landing this near (m) blinds it; Clean: team-seconds of Engineers' work to wipe it;
    /// Worth: what a shining one is worth to the Hive at night; Rushers: Blade bugs a led party sends at it first; Slots: pools of light drawn; SweepAt: the share of its reach it sweeps at; Beam: how bright its beam shows in the night air (picture);
    /// InSmoke (v0.1.7 fixes): the share of its pool's light that falls on smoke and haze (picture; the beam already shows its light in the air).</summary>
    public sealed record LightData(float Arc = 100, float On = 0.4f, float Pool = 22, float Reach = 300, float Height = 7, float Sweep = 6, float Hold = 8, float Shut = 12, float ShutFor = 2,
        float ShutBlast = 0.3f, float Resin = 4, float Clean = 10, float Worth = 3, int Rushers = 6, int Slots = 6, float SweepAt = 0.5f, float Beam = 1, float InSmoke = 0.15f);

    /// <summary>defences W3 (B10 4 and 7): barbed wire: a piece every Every m, a band Half m either side; small bugs pass at Slow of their pace and lose Hurt health a second; our men pass at
    /// MenSlow; each crossing of a big body does Crush to the piece; a Biter's or Shield bug's bite counts Bite times against wire; a bug dying in the band presses BodyPress into it; blasts
    /// do VsBlast of their damage; Cost: its weight in the way maps; Look: metres ahead a led nest looks for wire; DetourMost: the longest way round (m) before a nest mills or crosses;
    /// Press: losses waiting over losses crossing that send a led nest through; PieceHp: a piece's health; Need: what one known wire line adds to what the Hive believes a place needs.</summary>
    public sealed record WireData(float Every = 3, float Half = 1.2f, float Slow = 0.25f, float Hurt = 6, float MenSlow = 0.5f, float Crush = 80, float Bite = 3, float BodyPress = 60, float VsBlast = 0.2f,
        int Cost = 150, float Look = 60, float DetourMost = 400, float Press = 1.5f, float PieceHp = 240, float Need = 2);

    /// <summary>defences W3 (B10 5 and 7): tank traps: one every Every m in Rows staggered rows, a band Half m either side; big bodies pass at Slow of their pace; a Shield bug's lever counts
    /// Lever times against a trap; a Tunnel bug's crossing rams Ram into it; blasts do VsBlast; Lane: metres of gap that let the big ones through; PieceHp: a trap's health; Need: what one known
    /// trap line adds to what the Hive believes a place needs.</summary>
    public sealed record TrapsData(float Every = 3, int Rows = 2, float Half = 2.5f, float Slow = 0.3f, float Lever = 3, float Ram = 400, float VsBlast = 0.1f, float Lane = 6, float PieceHp = 2000, float Need = 3);

    /// <summary>defences W3 (B10 6, q36; builder bugs lay no ramps): BigFrom: a body this wide (radius, m) is big: it walks over wire and flattens it and is held by traps; Fill: seconds of a
    /// Shield bug's work to fill in a stretch of our trench or flatten a stretch of our bank.</summary>
    public sealed record DefencesData(float BigFrom = 1.4f, float Fill = 20);

    /// <summary>rooms W4 (B17 7.2): clearing a building: men in an entry team, seconds between men at a door, seconds after a grenade, seconds a room is held before it counts as cleared,
    /// the least seconds in a room, the share of men at windows, how well a man at a window hides.</summary>
    public sealed record ClearData(int EntryTeam = 4, float EntryGap = 0.35f, float GrenadeWait = 1.2f, float ClearHold = 1.5f, float ClearLeast = 3, float WindowShare = 0.75f, float WindowHide = 0.65f);

    /// <summary>bugs W1 (B3): Psybug messengers carry the Hive's news: Keep: messengers kept running; Every: seconds between them; Most: at once.</summary>
    public sealed record MessengerData(int Keep = 1, float Every = 120, int Most = 12);

    /// <summary>drive W3 (B12): the CX-12 Troop Transport's bench seats, the men nearest the flap who shoot, and how much worse they aim while it moves (times their spread).</summary>
    public sealed record TransportData(int Seats = 11, int FlapShooters = 4, float MoveAim = 1.6f);

    /// <summary>economy W1 (B1, 3-hour run issue 6): a works stands down while the side holds this much of what it makes (by good), and starts again below.</summary>
    public sealed record EnoughData(int Cartridges = 400, int Shells = 400, int Iron = 400, int Copper = 300, int Coal = 300, int Food = 600, int Howitzer = 4, int Mortar = 4, int IronOre = 400,
        int Rockets = 100, int Steel = 100, /* v0.3.4 (contract; v034-stores) */ int Stone = 0);

    /// <summary>night W1 (B4 5): the day. Length: seconds of war a whole day (0 or less: no night); Night: the share of the day the sun is down; Start: the share of the day the war begins at
    /// (0 midnight, 0.5 noon); NoonHeight: the sun's height at noon (degrees); Step: the light moves in steps of this (degrees); OurLamps: our lamps' glow at night; LampSlots: point lights;
    /// PlantGlow, BugGlow: how bright plants and bugs glow at night; BugFade: seconds a bug's glow takes to fade when it dies. Moon: its strength, height and size; Keys: colours through the day
    /// (picture only; their colours have no slider). The rules read Length, Night, Start and NoonHeight (<see cref="DayTime"/>). Plants: most glowing plants in each 8 m square of living
    /// ground; PlantNear: drawn within so many metres of the camera; PlantWet: how much thicker they stand on banks and wet ground; Headlamps: how bright a vehicle's two lamps are at night.
    /// v0.1.3 (look, playtest #8/#32): night cuts what our soldiers see, not what the player sees of his own side. OursFill: a soft cool light on our men, labourers and vehicles
    /// at full night (a share of their colour); OursRim: the pale edge round them; OursPlaces: the same soft light on our buildings. LakeMoon (playtest #44): the moon's sheen on lakes and rivers at night. The picture only.</summary>
    public sealed record DayLook(float Length = 1440, float Night = 0.3f, float Start = 0.28f, float NoonHeight = 30, float Step = 0.25f, float OurLamps = 2.5f, int LampSlots = 20, float PlantGlow = 0.2f,
        float BugGlow = 0.35f, float BugFade = 6, MoonLook? Moon = null, DayKey[]? Keys = null, int Plants = 16, float PlantNear = 260, float PlantWet = 0.6f, float Headlamps = 1,
        float OursFill = 0.12f, float OursRim = 0.3f, float OursPlaces = 0.07f, float LakeMoon = 0.08f);
    /// <summary>night W1: the moon's light (a share of the sun's), its height (degrees) and its disc (degrees across).</summary>
    public sealed record MoonLook(float Strength = 0.025f, float Height = 28, float Size = 1.6f);
    /// <summary>night W1: one moment of the day (At: share of the day) and its colours (linear rgb) and exposure.</summary>
    public sealed record DayKey(string Name, float At, float[]? Sun = null, float[]? Sky = null, float[]? Horizon = null, float[]? Zenith = null, float[]? HazeTint = null, float[]? SkyGlow = null, float Exposure = 1);

    /// <summary>lasers W2 (B16 3.7): how bolts look (picture only). Colours by weapon (ByWeapon: rifle and pistol blue, gun red, marksman and short gun green, linear rgb, no slider);
    /// Core, Sheath, Halo: brightness of the core, its sheath and the halo; Most, DrawnMost, LightsMost: bolts kept, drawn and lit at once; Air, NightAir: glow in the air by day and night;
    /// BurnCool: seconds a burn takes to cool; Scorch, Smoulder: how dark a burn and how long it smoulders; Empties: spent cartridges kept, EmptiesFade: seconds they lie.
    /// Light: how bright a bolt's light; Reach: how far each weapon's bolt lights (m); Cell: metres a square of the light grid; PerCell: most bolt lights a square; InAir: the nearest
    /// bolts that glow in clear air; InVolume: bolt lights a step through smoke takes; Smoke: how much of a bolt behind thick smoke still shows; Flash: seconds a strike's flash lasts;
    /// Muzzle: seconds the emitter's bloom lasts; SleeveHeat: seconds of a long burst before the sleeve glows; ScorchSize: a missed bolt's black mark on the ground (m).
    /// v0.1.3 (look, playtest #25/#27): OnSurfaces: the share of a bolt's light that falls on the ground, men and bugs (its light in smoke and air is Light); Soft: within so many metres
    /// of the bolt its light grows no stronger, so a man firing is lit, never bleached.
    /// v0.1.6 (item 5): HeatHits, HeatFade: a body's burns glow in the bolt's colour only once this many hits have come close together; each hit adds one, and what has
    /// gathered falls to a third in HeatFade seconds. Fewer, slower hits leave only the black scorch.
    /// v0.1.7 (item 5): InSmoke, the share of a bolt's light that falls on smoke, dust and gas (OnSurfaces is its share on the ground, men and bugs); Marks, how bright
    /// a laser's muzzle bloom and the sparks and glowing pit of its strike are (1 = as in v0.1.6).
    /// v0.1.7 fixes: AirWidth, NightAirWidth: how wide a bolt's glow in the air spreads by day and at night, in its reaches (at night it used to spread over the whole picture).
    /// v0.1.8 (night): AirMost, the most all bolts' glow in the air may add to a pixel, and SmokeMost, the most their light may give smoke, dust and gas, both as shares of
    /// the picture's white at its exposure, so the cap holds the same by day and night (at night the exposure is four times the day's and the glow flooded the view).</summary>
    public sealed record BoltsLook(BoltColours? ByWeapon = null, float Core = 4, float Sheath = 1.5f, float Halo = 0.6f, int Most = 8192, int DrawnMost = 4096, int LightsMost = 24, float Air = 0.4f,
        float NightAir = 1, float BurnCool = 3, float Scorch = 0.6f, float Smoulder = 4, int Empties = 512, float EmptiesFade = 60, float Light = 40, BoltReach? Reach = null, float Cell = 8,
        int PerCell = 24, int InAir = 16, int InVolume = 8, float Smoke = 0.25f, float Flash = 0.08f, float Muzzle = 0.05f, float SleeveHeat = 6, float ScorchSize = 0.25f,
        float OnSurfaces = 0.4f, float Soft = 1.5f, float HeatHits = 6, float HeatFade = 1, float InSmoke = 1, float Marks = 1, float AirWidth = 1.5f, float NightAirWidth = 2,
        float AirMost = 0.25f, float SmokeMost = 2, float GroundReach = 0.5f); // v0.1.8 (round 2, item 8): GroundReach, the share of its reach within which a bolt lights the ground, men and bugs, fading softly to nothing at its edge
    /// <summary>lasers W2: how far each weapon's bolt lights (m).</summary>
    public sealed record BoltReach(float Rifle = 6, float Gun = 8, float Marksman = 5, float Shortgun = 4, float Pistol = 6);
    public sealed record BoltColours(float[]? Rifle = null, float[]? Pistol = null, float[]? Gun = null, float[]? Marksman = null, float[]? Shortgun = null);

    /// <summary>lasers W2 (B16 2.2): a laser weapon's bolt. Colour: a name in planet.json look.bolts; Speed (m/s), Length and Width (m) of the bolt drawn; Pierce: bodies it may go through after
    /// the first, each at PierceKeep of the damage, within PierceReach m; Bolts: bolts a pull (the short gun's fan).</summary>
    public sealed record BoltData(string Colour = "blue", float Speed = 220, float Length = 2.5f, float Width = 0.05f, int Pierce = 1, float PierceKeep = 0.5f, float PierceReach = 6, int Bolts = 1);

    /// <summary>kills W3 (B7 2.4, board q25-q27): kill moves. Most: at once; Share: of a bug's kills done by a move; MostThrow: top speed of a throw (m/s); FurrowMost: men the Furrow's
    /// blade sweeps (the struck man dies, the rest are knocked); TugReach: a second Blade bug for a tug within (m); Moves: each move (KillMove); Knock: men knocked down alive; Charge: the
    /// Tunnel bug's charge; Ring: bugs at one man at once (the rest keep RingGap m further out and wait, or take another man).</summary>
    public sealed record KillsData(int Most = 256, float Share = 1, float MostThrow = 14, int FurrowMost = 4, float TugReach = 2, KillMove[]? Moves = null, KnockData? Knock = null, ChargeData? Charge = null,
        int Ring = 3, float RingGap = 1.2f, /* v0.3.1 (contract) */ WoundData? Wound = null);
    /// <summary>One kill move. Bug: the kind that does it ("" for a death by fire, Victim "fire"). Victim: stand, trench, lying, any, fire. Busy: seconds before the bug acts again; Length: of the
    /// move (the clips are made to it). SaveWindow: the kill beat, seconds after the grab: until then he is held alive and badly wounded, and killing the bug drops him alive.
    /// Needs: "arms" (a bug with both arms gone can't), "partner" (a second free bug of its kind within TugReach). Lifts: it lifts a man out of a trench (the jaw moves). Tear, Tear2: the part
    /// torn off (arm, arm_l, arm_r, leg, leg_l, leg_r, head, halves: in two at the waist), at TearAt, Tear2At seconds. ThrowAt, ThrowSpeed (m/s, 0: no throw), ThrowUp (degrees),
    /// ThrowWay (degrees from the bug's heading, + to its right). Ahead, Aside, Lift: where he is held against the bug (m; the bake writes them). Sweep: men in front also knocked (the Furrow).
    /// Mark: what the move leaves on him for the picture (resin, paste, char).</summary>
    public sealed record KillMove(string Name, string Bug = "", string Victim = "stand", float Weight = 1, float Busy = 1.2f, float Length = 1.2f, float SaveWindow = 0.6f, string Needs = "",
        bool Lifts = false, string Tear = "", float TearAt = 0, string Tear2 = "", float Tear2At = 0, float ThrowAt = 0, float ThrowSpeed = 0, float ThrowUp = 0, float ThrowWay = 0,
        float Ahead = 1, float Aside = 0, float Lift = 0, int Sweep = 0, string Mark = "", /* v0.3.1 (contract) */ KillBite[]? Bites = null, float LetGo = 0, float PartnerAhead = 0, float PartnerAside = 0, float Partner2Ahead = 0, float Partner2Aside = 0,
        /* v0.3.3 (contract; v033-pit): Bake: tools/killbake may bake the man's clip (false: his clip is Mixamo, never baked over); Takes: dead at the end, he is pulled under (TakenUnder) */ bool Bake = true, bool Takes = false);
    /// <summary>kills W3: Lie: seconds a knocked man lies; By: by bug kind, the chance a blow that doesn't kill knocks a man down, and how fast and steeply he flies.</summary>
    public sealed record KnockData(float Lie = 1.6f, KnockBy[]? By = null, float GetUp = 4.5f); // v0.1.2 (humans W5): GetUp, seconds he takes to stand after lying (the get-up clips are cut to it)
    public sealed record KnockBy(string Name, float Share = 0.5f, float Speed = 5, float Up = 30);
    /// <summary>kills W3 (board q27): the Tunnel bug's charge. Least: men bunched in its path before it charges; Look: how far ahead it looks (m); Length: how far it runs (m); Wide: the path,
    /// either side of its body (m); Speed: m/s; Cooldown: seconds before the next; KnockSpeed, KnockUp: how the men it doesn't kill fly. Men in trenches are never counted or struck.</summary>
    public sealed record ChargeData(int Least = 3, float Look = 25, float Length = 32, float Wide = 1.2f, float Speed = 4, float Cooldown = 25, float KnockSpeed = 9, float KnockUp = 40, /* v0.3.1 (contract) */ float Lie = 3, int PressLeast = 1, float ThrowAside = 70, float Dive = 0.5f, float DiveSpeed = 3.5f, float DiveLie = 0.8f, float MaulFor = 20, int Ruts = 8, float Bounce = 0.2f, float ShoveStill = 0.5f, float TipHurt = 30, float TipCrush = 90, ChargeKind[]? By = null, /* v031-melee (review) */ float TipThrowUp = 30, float TipThrowLeast = 1.5f, float RoofHarm = 2, float CrushKnock = 0.5f, float CrushUp = 5, float DiveSight = 60, float DiveUp = 15);

    /// <summary>drive W3 (B12 2.11): one block per vehicle body kind, and Plan: how computer drivers find their way.</summary>
    public sealed record DriveData(DrivePlan? Plan = null, DriveKind? Truck = null, DriveKind? Plough = null, DriveKind? Howitzer_tank = null, DriveKind? Battle_tank = null, /* v0.3.4 (v034-thatch, B04): the Thatch's hull */ DriveKind? Thatch = null);
    /// <summary>drive W3 (B12 2.4): computer drivers plan on a grid of Cell-metre squares, Side squares across, round the vehicle and the way ahead; a plan looks at Most squares at most;
    /// PerTick plans are made a tick (the rest wait their turn); a way is planned Again every so many seconds while driving (men move). Ruts: wheel and track marks pressed into the
    /// ground in one pass (twice a second), most at once. WetCell: metres of the squares bog is read in. Bog: liquid this deep (m) is as soft as the softest bog.</summary>
    public sealed record DrivePlan(float Cell = 2, int Side = 128, int Most = 9000, int PerTick = 2, float Again = 4, int Ruts = 24, float WetCell = 8, float Bog = 0.6f);
    /// <summary>drive W3 (B12 2.11, B13 gaps 1-3 and 15; board q40, q41, q52-q57): how one kind of vehicle drives.
    /// Size: Long, Wide (its box). Speed: Brake (m/s each second), ReverseMost (m/s). Ground: ClimbMost (rise a metre it climbs; steeper is refused), DownMost (downhill it runs up to this share over its top speed before the brakes hold), SideMost (tilt across it takes; steeper is
    /// refused: it never tips), RoughSlow, SoftSlow (how much rough and soft ground slow it), Grip, GripSoft (sideways grip, times 8.83 m/s2, on firm and soft ground: faster than that in a bend
    /// and it runs wide). Hitting: CrushSpeed (faster than this it runs down men and small bugs; our men only when driven by hand), CrushMass (lighter than this is run down; heavier is a ram),
    /// CrushHarm (hurt each m/s), RamSpeed, RamHarm (a ram faster than this hurts both, each m/s). Computer drivers: StuckAfter (s without headway: a try), BackUp (m backed on a try or a turn),
    /// LookAhead, LookPerSpeed (m ahead it steers at, more by speed), WayPoints (points of its way kept), WaitMost (s it waits for a man in the way before it creeps on at Creep m/s),
    /// Tries (tries before "Can't get there"), ReverseNear (a move behind it nearer than this backs up by itself), FallBack (m that Fall back reverses first), WithWalkers (sent with men on
    /// foot it keeps to this share of their pace). Ruts: one stroke every RutEvery m, RutWidth wide, pressing RutPress on firm ground. Trenches: TrenchGap (widest crossed, m along the way),
    /// TrenchCrawl (m/s while over one). Bog: BogAt (softness 0..1 where it bogs; computer drivers go round), BogCrawl (m/s at worst: it always gets out).
    /// Wheels: Wheelbase (m), SteerMost (rad), SteerRate, SteerBack (rad/s: turning the wheels, and back to the middle when let go), CraterDeep (a hole deeper than this is gone round).
    /// Tracks: Gauge (m between them), PivotRate (rad/s, on the spot), PivotSoft (share of it in soft ground), TurnDrag (speed lost turning), Churn (how much a pivot wears the ground).</summary>
    public sealed record DriveKind(float Long = 6, float Wide = 2.5f, float Brake = 5, float ReverseMost = 3, float ClimbMost = 0.45f, float DownMost = 0.2f, float SideMost = 0.45f, float RoughSlow = 0.8f,
        float SoftSlow = 0.8f, float Grip = 0.6f, float GripSoft = 0.35f, float CrushSpeed = 1.6f, float CrushMass = 3, float CrushHarm = 12, float RamSpeed = 3, float RamHarm = 8, float StuckAfter = 3,
        float BackUp = 6, float LookAhead = 6, float LookPerSpeed = 0.8f, float RutEvery = 2, float RutWidth = 0.35f, float RutPress = 0.25f, int WayPoints = 24, float WaitMost = 4, float Creep = 0.7f,
        int Tries = 3, float ReverseNear = 40, float FallBack = 30, float WithWalkers = 0.9f, float TrenchGap = 1.9f, float TrenchCrawl = 0.8f, float BogAt = 0.55f, float BogCrawl = 0.5f,
        float Wheelbase = 0, float SteerMost = 0, float SteerRate = 0, float SteerBack = 0, float CraterDeep = 0, float Gauge = 0, float PivotRate = 0, float PivotSoft = 0, float TurnDrag = 0, float Churn = 0, /* v0.3.1 (contract) */ float CgHigh = 0, float Track = 0, float Gyre = 0, float OnSide = 0, float TipHarm = 0, float RockDamp = 0.5f, float SeatHigh = 0, float RightSeconds = 20, int RightTeams = 2, float RightRoll = 2)
    {
        /// <summary>It steers its front wheels (else it runs on tracks).</summary>
        public bool Wheels => Wheelbase > 0;
    }

    /// <summary>rooms W4 (B17 7.2): Warrens (the bugs' storeyed stacks). Arrays are [least, most]. HiveStacks, HiveRuins: round the Hive; WildRuinsPerKm2; FromShip, Apart (m); SlopeMost;
    /// Most: in a war (counted in IWar.MostBuildings); ThroatRadius (m); ResidentShare: share of a nest that lives inside; PourEach: seconds between bugs pouring out; BreachHit: blast
    /// damage that breaches a wall; CollapseAt: health share at which a floor falls; CollapseHurt: what a fall does; SealSeconds, HoleClimb, ResinSeal: holes sealed and climbed.
    /// ClimbPerMetre: seconds more a metre of wall; ClimbRadius: the biggest bug that climbs (m); ClimbReach: bugs this near one of our buildings with rooms climb it; ClimbMost: at once on one building;
    /// EggEach: seconds a man takes to break a clutch; ChargeWall: what a breaching charge does to a wall; LeaveMost: seconds men take to walk out before they are put out; HeartHealth, HeartCharge:
    /// the Hive's heart and what a thrown charge does to it; HiveGuards: elite guards inside the Hive.</summary>
    public sealed record StacksData(int[]? PerNest = null, int[]? ColonyRuins = null, int HiveStacks = 8, int HiveRuins = 6, float WildRuinsPerKm2 = 0.08f, float FromShip = 1500, float Apart = 24,
        float SlopeMost = 0.25f, float[]? Ring = null, float[]? HiveRing = null, int Most = 768, float ThroatRadius = 1.1f, float ResidentShare = 0.4f, float PourEach = 0.15f, float BreachHit = 600,
        float CollapseAt = 0.5f, float CollapseHurt = 40, float SealSeconds = 120, float HoleClimb = 3, float ResinSeal = 8,
        float ClimbPerMetre = 0.45f, float ClimbRadius = 1.05f, float ClimbReach = 16, int ClimbMost = 4, float EggEach = 1.2f, float ChargeWall = 1500, float LeaveMost = 12, float HeartHealth = 6000, float HeartCharge = 1500, int HiveGuards = 24);

    /// <summary>sergeant W5 (B18 3.2, minus weapons as items, rations and weight): the things men carry. List: each item (code name, shown, kind, the most in one slot, the weapon it fits);
    /// Inventory: pack slots, the reach (m) for giving and taking, seconds to hand a thing over; Ground: the most things lying at once; Loadouts: what each job lands with ("item:count").</summary>
    public sealed record ItemsData(ItemData[]? List = null, InventoryData? Inventory = null, GroundItemsData? Ground = null, LoadoutData[]? Loadouts = null);
    public sealed record ItemData(string Name, string Shown = "", string Kind = "ammo", int Most = 1, string? Fits = null);
    public sealed record InventoryData(int Slots = 8, float Reach = 2, float HandSeconds = 1.5f);
    public sealed record GroundItemsData(int Most = 2048);
    public sealed record LoadoutData(string Name, string[]? Take = null);

    /// <summary>armour W4 (B12, B13 gaps 4-13; the owner: part damage as detailed as can be): every vehicle's parts and what hits do to them (data/battle/armour.json, its "_" says each).
    /// Through, Slope: what goes through the hull's plate (through + (pen - plate) x slope, 0..1); Scratch: share of a blow's damage the hull takes even when it doesn't go through; Pass: share
    /// left after each part it meets; *Depth: metres in a blow, spit, fragment, ram or bolt reaches past the plate; BlowPen + BlowPenMass x sqrt(mass): a bug's blow against plate; SpitPen;
    /// FragEach: fragment damage for each traced fragment (at most 4); SeatHurt: share of what reaches a seat that hurts its man; MoveOver: seconds before another of the crew takes an empty
    /// seat; NoLoader, BreechSlow: reload times; BarrelLoose: spread times; OpticsDamaged, OpticsGone, NoCommander: reach times; EngineFire, RackFire, CookOff: chances when they are
    /// hit; BurnSeconds, BurnHurt (health a second), PutOut (a second for each crewman), BurnCook (a burning rack, a second), CookDelay (s), FireCatch (flame on it); smoke: SmokeWide,
    /// SmokeAhead (m), SmokeCool (s), UnderAttack (s since the last hit); mending: FieldMend, DepotMend (times), DepotIron (iron a part); Calm (m from bugs for the crew to mend);
    /// PickBug (m from an attack order's point to the bug the Ox takes as its own).</summary>
    public sealed record ArmourData(ArmourKind[]? Kinds = null, ArmourDoes[]? Does = null, float DamagedAt = 0.6f, float Through = 0.5f, float Slope = 0.25f, float Scratch = 0.15f, float Pass = 0.55f,
        float BlowDepth = 1.4f, float SpitDepth = 0.6f, float FragDepth = 1, float RamDepth = 0.8f, float BoltDepth = 2.5f, float BlowPen = 1.5f, float BlowPenMass = 0.6f, float SpitPen = 1.5f,
        float FragEach = 60, float SeatHurt = 1, float MoveOver = 6, float NoLoader = 2, float BreechSlow = 1.5f, float BarrelLoose = 3, float OpticsDamaged = 0.7f, float OpticsGone = 0.4f,
        float NoCommander = 0.8f, float EngineFire = 0.35f, float RackFire = 0.25f, float CookOff = 0.5f, float BurnSeconds = 25, float BurnHurt = 30, float PutOut = 0.04f, float BurnCook = 0.05f,
        float CookDelay = 0.6f, float FireCatch = 0.08f, float SmokeWide = 9, float SmokeAhead = 14, float SmokeCool = 20, float UnderAttack = 6, float FieldMend = 1, float DepotMend = 4,
        float DepotIron = 3, float Calm = 40, float PickBug = 5);
    /// <summary>One vehicle's layout: Body (bodies.json kind), Sower (the truck body with the Sower's shell), Box [long, wide, high] m, Smoke (uses a load), RackKg (a cook-off's burst).</summary>
    public sealed record ArmourKind(string Name, string Body = "", bool Sower = false, float[]? Box = null, int Smoke = 0, float RackKg = 0, ArmourModule[]? Modules = null);
    /// <summary>One part: what it does (a row of Does, or a seat: driver, gunner, loader, commander), its middle At [forward, right, up] and Size [long, wide, high], metres.</summary>
    public sealed record ArmourModule(string Name, string Does = "", float[]? At = null, float[]? Size = null);
    /// <summary>What a kind of part is: health, seconds a full crew takes to mend it when destroyed (half when damaged), Slow: speed or turning left while damaged.</summary>
    public sealed record ArmourDoes(string Name, float Health = 200, float Fix = 30, float Slow = 1);
}
