namespace Dirtside.Sim.Battle;

/// <summary>Build 4's numbers (written once by the contracts step, C0). Every number has a line in data/battle/settings.json; each track changes only its own values.
/// Read in BattleData.Load: steer.json and works.json are files of their own; the rest are blocks of war.json, bodies.json, weapons.json and hive.json.</summary>
public sealed partial class BattleData
{
    public required SteerData Steer; public required GunTankData GunTank; public required BattleTankData BattleTank; public required GroundData Ground;
    public required WorksData Works; public required ThrownData Thrown; // v0.1.2 (C0): Fence and Power went with the sonic fence and power

    /// <summary>Direct control (data/battle/steer.json; L-direct-control.md 3.6). Speeds are shares of the body's own walk and run; eyes in metres; fields of view in degrees.
    /// Mouse: degrees a screen point. FollowFrom: metres the RTS camera eases from. Spreads: times the weapon's own. PredictEase: per second back to the rules' place.
    /// Shoulder*: the over-the-shoulder camera's place from the head (m). FarClamp: the farthest a driven view draws (m; v0.1.5: past the largest planet). Truck: the gun truck in hand.
    /// MoveSpread: times the spread while the driven man moves. SquadFollow: metres from their places beyond which his squad is placed round the driven man again (steer-rules).
    /// ChaseBack, ChaseUp: a driven vehicle's chase camera, metres behind and above the hull (steer-look). Room (v0.1.6, fp round 13): metres between the driven man's middle and any other
    /// man's that the others keep, standing or walking (their own push apart is for men side by side; in first person a mate that close filled the corner of the picture).
    /// RoomAhead, RoomCone (v0.1.7b, fp round 15): in front of his look, within RoomCone degrees of it, the room is RoomAhead metres (a kneeling mate 1.6 m in front still filled the corner); RoomTurn: degrees a second the room ahead follows his look.
    /// SquadBack (v0.1.8, fp): his squad follows him in a line this many metres behind him, across his look. Lane, LaneWide (v0.1.8): his line of fire, Lane metres ahead and LaneWide
    /// metres either side of it, that men in the open walking down it or standing in it step out of (they walked single file down it and a rocket killed three). LanePush: m/s of that
    /// step at the lane's middle (less towards its edge). LanePass (degrees): a man whose way is more than this off the lane's is crossing it and passes. LaneAlong, LaneSlack (m): a post
    /// inside the lane counts as reached beside it, within LaneAlong metres along the lane and LaneSlack metres outside its edge.</summary>
    public sealed record SteerData(float CrouchSpeed = 0.6f, float ProneSpeed = 0.35f, float Eye = 1.65f, float CrouchEye = 1.1f, float ProneEye = 0.5f, float Fov = 70, float AdsFov = 40, float ScopeFov = 15,
        float Mouse = 0.12f, float FollowFrom = 15, float AdsSpread = 0.6f, float HipSpread = 1.3f, float PredictEase = 10, float ShoulderRight = 0.6f, float ShoulderBack = 2.2f, float ShoulderUp = 0.4f,
        float FarClamp = 1200, SteerTruckData? Truck = null, float MoveSpread = 1.6f, float SquadFollow = 15, float ChaseBack = 9, float ChaseUp = 4.5f, HeldData? Held = null, SteerRocketData? RocketTruck = null, float Room = 1.6f, float RoomAhead = 3.2f, float RoomCone = 55, float RoomTurn = 120,
        float SquadBack = 5, float Lane = 40, float LaneWide = 1.5f, float LanePush = 4, float LanePass = 50, float LaneAlong = 1, float LaneSlack = 0.5f, /* v0.3.2 (contract; v032-guns, G06; V032Data.cs) */ NestData? Nest = null);
    /// <summary>Build 5 (V 5c and the owner's AAA feel; fp W1): the first-person arms, legs and rifle. ViewFov and Near: the held view's own lens (degrees, m); WorldNear: the world's near plane
    /// while driven (m, moved out of code); Hip and Sights: where the rifle sits (m: right, up, forward; arrays); AdsTime: seconds to the sights; bob, breath and lag of the arms; kick of the
    /// picture (KickBack m, KickUp degrees, KickBackSights m, Settle s, ViewShake degrees); recoil that moves the real aim (KickPitch, KickYaw degrees a shot; Recover degrees a second back);
    /// SprintDrop (m) and SprintTilt (degrees): the arms while sprinting; Slide: seconds of a slide, SlideSpeed: share of the run speed; HitMark, KillMark: seconds the marks show;
    /// the legs view: EyeForward (m the eye sits ahead of the body's middle) and BodyDown (m of body drawn below the eye). v0.1.5: EyeRelief (m from the eye to a weapon's own rear sight
    /// down the sights, when its first-person model has sights); HipTurn (degrees at the hip: muzzle right, muzzle up, cant); SprintTurn (degrees sprinting, the same way round, on the run clip's own carry).
    /// v0.1.6 (fp): TubeHip (m right, up, ahead of the eye): where the launcher's tube joint sits off the sights, on his shoulder (his own held clips; no hip turn, no sprint turn).
    /// v0.1.8 (fp): CellOut, CellIn: shares of the reload between which the weapon's cell is out of it and in his right hand (the first-person reload clip: the hand pulls it at CellOut and strikes the fresh one home at CellIn).</summary>
    public sealed record HeldData(float ViewFov = 55, float Near = 0.02f, float WorldNear = 0.08f, float[]? Hip = null, float[]? Sights = null, float AdsTime = 0.18f, float BobHeight = 0.012f,
        float BobSide = 0.008f, float Breath = 0.003f, float Lag = 0.06f, float KickBack = 0.035f, float KickUp = 1.2f, float KickBackSights = 0.02f, float Settle = 0.12f, float ViewShake = 0.3f,
        float KickPitch = 0.6f, float KickYaw = 0.25f, float Recover = 6, float SprintDrop = 0.12f, float SprintTilt = 25, float Slide = 0.8f, float SlideSpeed = 1.3f, float HitMark = 0.15f,
        float KillMark = 0.5f, float EyeForward = 0.12f, float BodyDown = 1.2f, float EyeRelief = 0.15f, float[]? HipTurn = null, float[]? SprintTurn = null, float[]? TubeHip = null, float Eyepiece = 0.44f,
        float CellOut = 0.27f, float CellIn = 0.645f);
    /// <summary>Build 5: the Sower driven by hand (sower W3): its aim view's field of view (degrees).</summary>
    public sealed record SteerRocketData(float ScopeFov = 20);
    /// <summary>The gun truck driven by hand: gun traverse (rad/s), the gunner's sight (degrees), how its steering falls with speed.</summary>
    public sealed record SteerTruckData(float Traverse = 2.5f, float ScopeFov = 20);

    /// <summary>The howitzer tank (war.json "gunTank"): most at once, crew, health, speed on roads and off them (m/s), hull turn and turret traverse (rad/s), seconds to settle before it fires,
    /// shells aboard, seconds to reload, nearest and farthest it shoots (m), seconds between crates it takes.</summary>
    public sealed record GunTankData(int Most = 6, int Crew = 4, float Health = 3000, float Road = 6, float Ground = 3.8f, float Traverse = 0.17f, float Settle = 2, int Shells = 12,
        float Reload = 12, float Least = 120, float Reach = 700, float CrateEvery = 10);

    /// <summary>The battle tank, the Ox (war.json "battleTank"): most at once, health (its plate by side: bodies.json; armour W4 removed the single armour number), speeds (m/s), hull turn and turret traverse (rad/s), crew, reach (m), seconds to reload,
    /// rounds aboard, kg of explosive in a round, the gunner's scope (degrees). The ox track (wave 3): Least, nearest it can hit (m); PitchDown, PitchUp, how far the gun dips and rises
    /// (degrees); Elevate, how fast it does (rad/s); MuzzleUp, MuzzleOut, the muzzle above the ground and ahead of the turret ring (m); Speed, the round's speed (m/s); Calibre (mm);
    /// CrateEvery, seconds between shells taken at a store.</summary>
    public sealed record BattleTankData(int Most = 8, float Health = 4000, float Road = 9, float Ground = 5, float Traverse = 0.6f, int Crew = 4, float Reach = 600,
        float Reload = 7, int Shells = 40, float RoundKg = 3, float ScopeFov = 12, float Least = 14, float PitchDown = 22, float PitchUp = 12, float Elevate = 0.5f, float MuzzleUp = 2.15f,
        float MuzzleOut = 4.7f, float Speed = 900, float Calibre = 110, float CrateEvery = 10, /* v0.3.1 (contract) */ float FriendClear = 11);

    /// <summary>The ground under shelling (war.json "ground"; P-terrain.md 6). MaxDepth: deepest a hole goes below the floor's ground (m). LowReach: how far the floor looks for low ground.
    /// Talus, SlumpRounds, SlumpPerTick: how holes slump. PeakLoss, Levelling: how shelling wears high ground down (Levelling 1: today's rate). CraterFrom: kg from which a blast digs;
    /// HolePerRoot, HoleAdd, HoleMost: the hole's radius from the cube root of the kg. DeepPer, DeepPow, Rim: its depth and lip. WornBare: wear from which ground is bare.</summary>
    public sealed record GroundData(float MaxDepth = 2.5f, float LowReach = 512, float Talus = 2.5f, int SlumpRounds = 4, int SlumpPerTick = 16, float PeakLoss = 0.8f, float Levelling = 1,
        float CraterFrom = 0.8f, float HolePerRoot = 1.25f, float HoleAdd = 0.25f, float HoleMost = 3.4f, float DeepPer = 0.46f, float DeepPow = 0.92f, float Rim = 0.42f, float WornBare = 0.5f);

    /// <summary>Bodies thrown by blasts (bodies.json "thrown"; O-gore.md 4). Least: push under which a body just falls. PerStrength: m/s for each unit of push. MostMan, MostBug: m/s at most.
    /// ElevationLeast/Most: degrees off the ground. Heaviest: bodies wider than this (m) stay. Bounce, Slide: on landing. Aloft: most in the air at once. Again: share of the push a lying corpse takes.
    /// TearNear: share of the blast's near radius inside which limbs come off; TearKg: kg at least.</summary>
    public sealed record ThrownData(float Least = 6, float PerStrength = 0.25f, float MostMan = 9, float MostBug = 11, float ElevationLeast = 20, float ElevationMost = 65, float Heaviest = 2,
        float Bounce = 0.25f, float Slide = 0.6f, int Aloft = 512, float Again = 0.6f, float TearNear = 0.5f, float TearKg = 1);

    /// <summary>The rocket in flight and the back-blast (weapons.json launcher "rocket"; N-rockets.md 5). Boost: m/s leaving the tube; Coast: metres before the motor lights; Sustain: m/s when it has burned; Burn: seconds of the motor; MaxSeconds: then it bursts
    /// in the air. BackCone: degrees behind the tube; BackHurt: metres; BackDamage; BackFear: metres in which men flinch. ReloadShown: seconds the reload is shown. AiWait: seconds the AI waits for
    /// a man behind to move; SideStep: metres it steps aside.</summary>
    public sealed record RocketData(float Boost = 115, float Coast = 11, float Sustain = 295, float Burn = 0.4f, float MaxSeconds = 4.5f, float BackCone = 60, float BackHurt = 3, float BackDamage = 45,
        float BackFear = 10, float ReloadShown = 3, float AiWait = 0.5f, float SideStep = 1.5f);

    /// <summary>Smelting (data/battle/works.json "works"). The hand furnace and the advanced furnace (v0.1.2: coal-fired, crewed by labourers; belts, inserters, yards and power are gone);
    /// coal's energy (kJ); seconds an idle labourer waits before he walks home; iron ore beside the ship at the start; the share of an engineer's digging
    /// rate each rifleman beside him adds.</summary>
    public sealed record WorksData(MachineData HandFurnace, float CoalKj = 4000, float IdleLeave = 180, int StartIronOre = 40, float MateShare = 0.25f, MachineData? AdvancedFurnace = null, EnoughData? Enough = null, float IdleShare = 120, float IdleYard = 3, float IdleGap = 2.5f); // v0.1.2 (C0; economy W1): Enough
    /// <summary>A furnace: how many ore (and coal) go in and come out each time and in how many seconds.</summary>
    public sealed record MachineData(int Ore = 0, int Coal = 0, int Makes = 0, float Seconds = 0);

    /// <summary>Tunnels (hive.json "tunnel"; R-tunnels-probes.md 7). Most at once; head speed (m/s); food for each 100 m (before any hit it assumes our reach is the longest small-arms reach in weapons.json); how far outside the known reach it
    /// comes up; the chance a hole comes up under troops once it knows "beneath"; how far underground it feels footsteps; it opens within (m); seconds of heave before; bugs a second out;
    /// nests a tunnel; share crushed when it falls in; tremor reach and blur (m); a listening post hears tunnels within, blur;
    /// the share of an attack's nests that go by tunnel; the hole's radius (m); seconds a tunnel raid fights before it goes home.</summary>
    public sealed record TunnelData(int Most = 24, float Speed = 1.5f, float Food = 30, float Outside = 30, float UnderChance = 0.35f, float Feel = 40, float OpenWithin = 8,
        float Warn = 4, float Pour = 6, int PerTunnel = 2, float Crushed = 0.5f, float Tremor = 80, float TremorBlur = 25, float PostHears = 600, float PostBlur = 5,
        float Share = 0.34f, float Hole = 3.5f, float Lasts = 180, float Rise = 0.8f, float HeaveSize = 6, float WalkOut = 3,
        float Reach = 900, float Through = 5, float Inside = 120, float Saves = 0.25f, int Pairs = 24, float DigFood = 20); // v0.1.2 (C0; bugs W1, the Tunnel bug burrows): Reach: farthest a burrow (m); Through: m/s underground; Inside: seconds it takes; Saves: share of a march it saves; Pairs: most hole pairs; DigFood: food a burrow // Build 5 (item 36; fog W2): seconds a bug takes to rise out of the hole; metres of a moving heave; metres it walks out along the lip before it spreads
    /// <summary>Probes and the offensive (hive.json "probe"; R section 6): probes at once, loss and seconds before one is called back, our men rising by so many, its loss per man expected,
    /// the margin it wants (RMin well probed .. RMax unprobed), the bonus for slow answers, seconds after a probe it strikes within, metres that join a sector; what it believes it needs:
    /// Base plus PerMan a man, PerGun a gun, PerLine a piece of trench, bank or fence. Build 4 probes track: seconds before a sector is probed again; metres from it a probe waits before it hits;
    /// seconds a probe still counts for confidence (fully within StrikeWithin); what each fresh sighting adds and the most they add; an answer slower than so many seconds is slow; how far men,
    /// guns and lines count round an aim; the chance a probe goes by tunnel; the least and most a probe's measure scales the men it saw; and Defend's sum (base, per man, margin).</summary>
    public sealed record ProbeData(int Probes = 3, float ProbeLoss = 0.35f, float ProbeTime = 90, int ReactMen = 10, float ExpectLoss = 6, float RMin = 1.2f, float RMax = 3, float SlowReact = 0.3f,
        float StrikeWithin = 180, float SectorJoin = 400, float Base = 100, float PerMan = 10, float PerGun = 120, float PerLine = 30,
        float Again = 300, float Edge = 450, float Remember = 600, float SightWorth = 0.1f, float SightMost = 0.5f, float SlowAfter = 30, float MenWithin = 400, float GunsWithin = 900, float LinesWithin = 400,
        float ByTunnel = 0.3f, float ScaleLeast = 0.3f, float ScaleMost = 4, float DefendBase = 60, float DefendPerMan = 12, float DefendMargin = 1.5f);
}
