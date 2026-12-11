namespace Dirtside.Sim.Battle;

// v0.3.3 contract (wave 0), E:/Dirtside-data/v033-prep/contract.md: every new block of numbers the seven plans name, with the plans' first numbers as defaults (the files hold the same).
// Owned by the contract. Each block says the track that reads it; until that track is joined nothing reads it, so the game plays as v0.3.2. Numbers added to older records
// (KindData, HouseholdData, FireHouseholdData, SquadTactics, KillMove, BugPlayerData, HiveData, LessonData, MakeData, VeterancyData, CallData, PlanetLook) are marked "v0.3.3 (contract)" there.
public sealed partial class BattleData
{
    // ---- Top-level blocks (read in BattleData.Load, "v0.3.3" line).
    /// <summary>tactics.json verger (v033-hill, H01): the Hill bug's blade, joint and lead.</summary>
    public VergerData Verger = new();
    /// <summary>tactics.json mourner (v033-bomber, H08): the Bomber bug's flight, stone and trade.</summary>
    public MournerData Mourner = new();
    /// <summary>war.json ages (v033-ages, H02): the falling sections.</summary>
    public AgesData Ages = new();
    /// <summary>hive.json growths (v033-ages, H02): the Hive's three works (a top-level block beside "hive", so HiveData is not touched for it).</summary>
    public GrowthsData Growths = new();

    /// <summary>hive.json hive.lych (v033-pit, H06): the Lych. Most: Lychs with a job at once; Every: s between the Hive's placings; SeenUses, SeenWithin: a 256 m square where its bodies saw our
    /// men or wheels at least so many separate times within so many s is a used way; Reach: m from a free Lych's nest; Search, Step: m round the last sighting searched, every so many m;
    /// BareLeast: the least bare earth that counts without a road or a stop; RoadWeight, StoodWeight: what a road and a vehicle's stop add; StoodLeast: s a vehicle stands still for a stop;
    /// Apart: m between two Lychs' spots; Clear: m from our buildings and trenches; UnderMost: m it travels under ground; Speed: m/s under ground; BurrowTime: s to dig in; Settle: s before its
    /// cracked ring shows; MarkLinger: s its tremor mark stays after it settles; Wait: s before it moves on; Patience: s before it takes anyone; Trigger: m from its spot a man sets it off;
    /// Pit: the pit's radius (m); Pullers, PullReach, PullAt, PullTime, PullAlone: who hauls a man out (how many, from how far, standing how far from him, s of two hauling, times as long
    /// alone); OutTime: s he climbs out; Spent, SpentPace: s at half pace after a strike; Defend: m at which a Lych at home fights; TrackHarm: damage to the track or wheel set over it;
    /// VehicleBlow: times its strike through the side plate; UnderShare: of a burst's harm through its lid; FireHurt: a fire on its lid a second; Crack, CrackFaint: the cracked ring's
    /// radius (m) and strength; GrowWant: free Lychs at home the Hive keeps; Takes: the roles it opens under (Role names). v033-pit: WalkMost: s it walks before it digs in where it
    /// stands; Arrive: m from its dig-in point that counts as there; HomeAt: m from its nest that counts as home; HoleAt: m from a bug hole it goes in by; MoveOn: m at least it moves on;
    /// FireFlush: share of its health under which a fire drives it out; MissSpeed, MissUp: the knock (m/s, up) when it cannot hold a man; BackStep: m steps walked back for the dig-in
    /// point; WheelsWorth: times a sighting with wheels counts.</summary>
    public sealed record LychData(int Most = 12, float Every = 60, int SeenUses = 3, float SeenWithin = 1800, float Reach = 3000, float Search = 60, float Step = 2, float BareLeast = 0.25f,
        float RoadWeight = 1, float StoodWeight = 0.5f, float StoodLeast = 20, float Apart = 60, float Clear = 8, float UnderMost = 400, float Speed = 1, float BurrowTime = 3, float Settle = 60,
        float MarkLinger = 30, float Wait = 1800, float Patience = 600, float Trigger = 2, float Pit = 1.6f, int Pullers = 2, float PullReach = 25, float PullAt = 1.2f, float PullTime = 1.2f,
        float PullAlone = 2.5f, float OutTime = 1.6f, float Spent = 90, float SpentPace = 0.5f, float Defend = 15, float TrackHarm = 450, float VehicleBlow = 1, float UnderShare = 0.5f,
        float FireHurt = 40, float Crack = 1.4f, float CrackFaint = 0.35f, int GrowWant = 6, string[]? Takes = null,
        float WalkMost = 900, float Arrive = 3, float HomeAt = 8, float HoleAt = 4, float MoveOn = 10, float FireFlush = 0.85f, float MissSpeed = 3, float MissUp = 40, float BackStep = 10,
        float WheelsWorth = 1.5f);

    /// <summary>tactics.json verger (v033-hill, H01): the Hill bug. Seek, Ahead: a dug stretch or gun pit this near (m) and within so many degrees of its way is taken; OrderNear: a line this
    /// near where its household was sent is its line; Step, StepAt: m walked (or s standing) between blade steps; BladeAhead, BladeHalf, BladeDeep: the blade's box (m beyond its radius, half
    /// wide, deep); Clear: m ahead of the blade our men are thrown out first; ThrowSpeed, ThrowUp, ThrowLie, ThrowHurt: a man thrown out of a trench (m/s, degrees, s lying, health);
    /// DownSpeed: m/s the dead and down are lifted out; SweepSpeed, SweepUp: a man in the open knocked aside; Crush, Ram: times wire.crush and traps.ram in the blade; Blade, BladePen: damage a
    /// second and penetration against our buildings; Joint, JointNear, JointAt: times the damage of a hit from behind or above near the joint, within so many m, its place as a share of its
    /// radius ahead of its middle; FrontArc: degrees either side of its nose never at the joint; Link: m of its circle; Shock: s its household falters when it falls; Lead, LeadWait: the attack
    /// goes in when it is this near its line (m) or after so many s; Turf, TurfEvery, TurfFor: the smooth ground behind it (radius m, every m, while it filled within s); LauncherPull,
    /// TankPull: m nearer it counts in a launcher's or a tank's choice; Report: bugs a report counts it as; StuckAfter: s without moving before it takes the way map; LegLoss: its pace falls by
    /// so much a leg lost; HurtAt, HurtPace: below this share of its health it walks at this share of its pace; RunFar: m from its line or point beyond which it runs; LineAhead: m on along
    /// the line it walks to; LinkMore: m beyond its body its household is linked; JointUp: the joint's height as a share of its height, where launchers aim.</summary>
    public sealed record VergerData(float Seek = 60, float Ahead = 100, float OrderNear = 40, float Step = 1.5f, float StepAt = 1, float BladeAhead = 1, float BladeHalf = 6.5f, float BladeDeep = 3.5f,
        float Clear = 3, float ThrowSpeed = 8, float ThrowUp = 40, float ThrowLie = 2.5f, float ThrowHurt = 12, float DownSpeed = 3, float SweepSpeed = 6.5f, float SweepUp = 30, float Crush = 4,
        float Ram = 3, float Blade = 600, float BladePen = 8, float Joint = 2.5f, float JointNear = 3, float JointAt = 0.45f, float FrontArc = 60, float Link = 20, float Shock = 6, float Lead = 30,
        float LeadWait = 240, float Turf = 5, float TurfEvery = 3, float TurfFor = 8, float LauncherPull = 120, float TankPull = 300, float Report = 30, float StuckAfter = 4,
        float LegLoss = 0.22f, float HurtAt = 0.35f, float HurtPace = 0.8f, float RunFar = 30, float LineAhead = 8, float LinkMore = 10, float JointUp = 0.7f);

    /// <summary>hive.json hive.verger (v033-hill, H01): the computer Hive's Vergers. Every: s between the Vergers it grows; Most: alive at once (households waiting in a queue counted), for either
    /// player; LineReach: m from the way to its aim within which a Verger household is sent at a trench line; Worth: a known trench or bank line's worth while a Verger household is free; GatherWait: s from the attack's start it waits at most for the slow Verger household
    /// to reach where they gather.</summary>
    public sealed record HillData(float Every = 900, int Most = 2, float LineReach = 400, float Worth = 3, float GatherWait = 1800);

    /// <summary>tactics.json mourner (v033-bomber, H08): the Bomber bug. Aloft: m above which a living Mourner flies; Cruise, Least, LookAhead: cruise height over the highest ground ahead, never
    /// under, how far ahead it looks (m); Climb, Sink: m/s; Fly, CarrySpeed, CarryHigh: m/s, m/s, m carrying; Turn: rad/s; FileGap, FileStagger: m behind, m aside in file; Run, RunFlat,
    /// RunSlope, SlopeLeast: the take-off run (m/s; m on the flat, on a slope; the grade that counts as a slope); GlideFrom, Glide, LandTime: the landing (m out, height per metre, s);
    /// FleeNear: men this near a whole perched Mourner and it takes off; Sight, Look, FiredWithin: m, s between looks, s since a body fired; AimSlack, DropClip, StruckNear: m, s, m;
    /// SeekMost, RaidReach, LeadAge, Raids: m searched round the order's point, m from the roost, s a far lead lasts, stones per Hive order; Reload: s perched to take a stone; OutMost: s a
    /// flight on its errand stays linked outside every circle; WingShare, Spiral, FallKills: share of hits from below on a wing, rad/s, m/s impact that kills; FlameReach, OverSmoke: m;
    /// CarryReach, LiftTime, PairGap, PairUp, Hang: the trade (m, s, m, m, m); FlightSize, FlightsPerPlace, FlightsMost; FarFrom: m beyond which a burst's dead teach "sky"; Stone: its blast.
    /// v0.3.3 (v033-bomber, review): RunProbe: m round it looked down for a slope to run; RunStuck, RunSlack: a run held up this many s plus this many times its own time tries another way;
    /// LiftMost: s at a body before it gives up; HomeNear: m, a lame one is home; GlideSpeed: share of fly gliding in; TouchNear, TouchHigh: m from the spot and m high it touches down;
    /// CircleMost: s circling when put up before it tries to land; FleeClear: fleeNear times this clear of men to land; SeekRing: m round the order's point it circles; GlideSlack: m added
    /// to where the glide begins; FileCatch, FileSlow, FileFast, FileLead: in file, m behind for the fastest catch-up, the least and most share of its speed, m ahead of its place it aims;
    /// GlideTurn: its turn times this gliding; SpiralDrag: share of its speed lost a second falling; AheadWeight: m a mark behind it counts further; RaidGap: s between the Hive calling raids
    /// home; CallHome: s outside every circle before the Hive calls a raid home; LineStep, LineHeld: the trade's look from a burrow to a body for our wire or a trench we hold (m apart,
    /// m from one of ours).</summary>
    public sealed record MournerData(float Aloft = 0.6f, float Cruise = 25, float Least = 8, float LookAhead = 40, float Climb = 2, float Sink = 3, float Fly = 6, float CarrySpeed = 4.5f, float CarryHigh = 15,
        float Turn = 0.6f, float FileGap = 9, float FileStagger = 2, float Run = 4, float RunFlat = 30, float RunSlope = 12, float SlopeLeast = 0.08f, float GlideFrom = 40, float Glide = 0.3f,
        float LandTime = 1.2f, float FleeNear = 25, float Sight = 300, float Look = 1, float FiredWithin = 20, float AimSlack = 2, float DropClip = 0.8f, float StruckNear = 0.8f, float SeekMost = 600,
        float RaidReach = 3000, float LeadAge = 600, int Raids = 3, float Reload = 20, float OutMost = 300, float WingShare = 0.5f, float Spiral = 2.5f, float FallKills = 12, float FlameReach = 3,
        float OverSmoke = 10, float CarryReach = 2500, float LiftTime = 2, float PairGap = 1.6f, float PairUp = 0.3f, float Hang = 1.2f, int FlightSize = 5, int FlightsPerPlace = 1, int FlightsMost = 6,
        float FarFrom = 400, float RunProbe = 20, float RunStuck = 4, float RunSlack = 3, float LiftMost = 32, float HomeNear = 3, float GlideSpeed = 0.75f, float TouchNear = 3, float TouchHigh = 1.5f,
        float CircleMost = 15, float FleeClear = 1.5f, float SeekRing = 80, float GlideSlack = 10, float FileCatch = 40, float FileSlow = 0.8f, float FileFast = 1.3f, float FileLead = 20, float GlideTurn = 1.6f,
        float SpiralDrag = 0.3f, float AheadWeight = 60, float RaidGap = 30, float CallHome = 240, float LineStep = 4, float LineHeld = 15, StoneData? Stone = null,
        /* v0.3.4 (contract; v034-thatch, B05): m past a known sky gun's reach a flight bends round; s a felt place counts; how far out of the ring the bent goal lies (times its reach) */ float GunMargin = 60, float FeltAge = 120, float BendOut = 1.15f);
    /// <summary>tactics.json mourner.stone (v033-bomber): the stone's Blast numbers (near 1.1 m, far 3.6 m at 0.12 kg).</summary>
    public sealed record StoneData(float Kg = 0.12f, float Damage = 260, float Pen = 4, float VsBuildings = 0.5f);

    /// <summary>war.json ages (v033-ages, H02): Fall: s a section falls; Height: m above the ground it starts; Slant: m across per metre down along overhead.skyYaw; CrushOut: m beyond its
    /// footprint the crush reaches; Scorch: burnt ground, its half-size times this; Clear: m beyond its footprint our men step out to; Search, Step: m round a spot searched for a free one, m
    /// between tries; Spots: by step (age_2, age_3, age_4) candidate spots in the ship's own metres (x right, z forward), the first that fits wins; Gap: with no spots given, m behind the ship
    /// beyond the section's own size it lands (v033-ages, review).</summary>
    public sealed record AgesData(float Fall = 14, float Height = 900, float Slant = 0.3f, float CrushOut = 1.5f, float Scorch = 1.8f, float Clear = 10, float Search = 60, float Step = 6, float[][][]? Spots = null, float Gap = 50);

    /// <summary>hive.json growths (v033-ages, H02): Again: s before the computer Hive puts a work down again after one was brought down while growing; Reserve: food it keeps back when it pays;
    /// Rows: growth 2, 3, 4 in order; At: m from the Great Comb a work is put (least, most) when its row gives none (v033-ages, review).</summary>
    public sealed record GrowthsData(float Again = 300, float Reserve = 200, GrowthRow[]? Rows = null, float[]? At = null);
    /// <summary>One growth: Building: its war.json kind; Dead: bodies carried home (either side, all war) before it may be put down; Room: bugs more the Great Comb's place holds while it
    /// stands; Warrens: tall warrens put down in the Comb's ring when it first stands; At: m from the Great Comb it is put (least, most).</summary>
    public sealed record GrowthRow(string Building = "", int Dead = 0, int Room = 1000, int Warrens = 2, float[]? At = null, /* v0.3.3 (v033-ages): its label, so the settings (F1) can name its numbers */ string Name = "");
}
