namespace Dirtside.Sim.Battle;

// v0.3.1 contract (wave 0), E:/Dirtside-data/v031-prep/contract.md: every new block of numbers the seven plans name, with the plans' first numbers as defaults (the files hold the same).
// Owned by the contract. Each block says the track that reads it; until that track is joined nothing reads it, so the game plays as v0.3.
public sealed partial class BattleData
{
    // ---- Top-level blocks (read in BattleData.Load, "v0.3.1" line).
    /// <summary>weapons.json burst (v031-infantry, plan 05 H2).</summary>
    public BurstData Burst = new();
    /// <summary>tactics.json chrism (v031-medbug, plan 06 A.3).</summary>
    public ChrismData Chrism = new();
    /// <summary>tactics.json press (v031-medbug, plan 06 B.4).</summary>
    public PressData Press = new();
    /// <summary>tactics.json escort (v031-infantry, plan 05 M-q).</summary>
    public EscortData Escort = new();
    /// <summary>hive.json danger, flank, memory (v031-bugmove, plan 03 B.1, B.5, 2.C).</summary>
    public DangerData Danger = new(); public FlankData Flank = new(); public MemoryData Memory = new();
    /// <summary>planet.json ragdoll (v031-melee, plan 07 D.2; the picture reads it).</summary>
    public RagdollData Ragdoll = new();
    /// <summary>bodies.json backs (v031-medbug, plan 06 A.3 review 2): each bug kind's back point where a Medbug clings, written by the bug build. Empty until then.</summary>
    public BackPoint[] Backs = [];

    /// <summary>weapons.json burst: the reach of a burst's danger (Near, men run out) and harm (Far, splinters), times the cube root of its kg.</summary>
    public sealed record BurstData(float Near = 2.3f, float Far = 7.2f);

    /// <summary>tactics.json chrism: the Medbug. Patients under PickBelow of their health within PickReach; climbs on below ClimbCatch m/s over ClimbTime s; spits every SpitEvery s for SpitHeal;
    /// the sac holds Sac; refills in RefillTime s for RefillSap food within RefillReach; grows back one lost part in Regrow s while tending; Worth: whom first.</summary>
    public sealed record ChrismData(float PickBelow = 0.7f, float PickReach = 60, float ClimbCatch = 2.5f, float ClimbTime = 0.8f, float SpitEvery = 1.2f, float SpitHeal = 24, float Sac = 400,
        float RefillTime = 6, float RefillSap = 3, float RefillReach = 150, float Regrow = 20, KindWorth[]? Worth = null,
        /* v0.3.1 (v031-medbug review): Wait m behind a patient that runs, charges or tears; FillNear m from where it fills; SpitClip s of the spit clip; LeapGap, FallGap m beside a patient it lands at */
        float Wait = 1.2f, float FillNear = 1.2f, float SpitClip = 0.9f, float LeapGap = 0.3f, float FallGap = 0.65f);
    /// <summary>One kind's worth to a Medbug (tactics.json chrism.worth); kinds not listed count 1.</summary>
    public sealed record KindWorth(string Name, float Worth = 1);

    /// <summary>tactics.json press: a charge ends on a Move within Arrive m of the point; on an Attack after Calm s with no man within commands.sting of it.</summary>
    public sealed record PressData(float Arrive = 20, float Calm = 10);

    /// <summary>tactics.json escort: men told to follow a vehicle stand in a Ring round it; a seen bug within Hull of a vehicle of ours weighs HullPull m nearer; the Ox waits for a squad more
    /// than Lag m behind, at most WaitMost s at a time.</summary>
    public sealed record EscortData(float Ring = 10, float Hull = 6, float HullPull = 30, float Lag = 40, float WaitMost = 15, float RingShare = 0.7f);

    // ---- tactics.json bugs (BugTactics): plan 03's blocks.
    /// <summary>bugs.stride (plan 03 A.3-A.4). Beat: [least, most] seconds; Stops: the stop share table; Reach: [least, most] metres of a dash end pick; BreakAngles: degrees.</summary>
    public sealed record StrideData(float[]? Beat = null, float[]? Stops = null, float Dash = 1.3f, float Alternate = 0.7f, float Calm = 0.25f, float Hard = 0.9f, float DangerFull = 1.5f, float[]? BreakAngles = null,
        float RushSwerve = 0.4f, float LaneEvery = 20, int Picks = 4, float[]? Reach = null, float Pace = 1, float DashMost = 1.45f, float Lunge = 6, float Steepest = 0.5f, float Narrow = 6, float Yield = 0.35f,
        float Brake = 0.1f, float OddReach = 0.8f, float OffWay = 0.25f, float BreakHurt = 0.6f);
    /// <summary>bugs.front (plan 03 A.5, B.5): metres of front per bug, and the last metres over which it closes in; a lone household's horns over the last HornStretch m, each bug spread
    /// across its horn by HornSpread of its front place.</summary>
    public sealed record FrontData(float Wide = 0.6f, float Close = 25, float HornStretch = 120, float HornSpread = 0.25f);
    /// <summary>bugs.march (plan 03 A.1): kinds slower than this (m/s) don't set the household's march.</summary>
    public sealed record MarchLeastData(float Least = 3.5f);
    /// <summary>bugs.crowd (plan 03 A.6): a bug with no room at a man takes cover within Cover m, still within Back m of him.</summary>
    public sealed record CrowdCoverData(float Cover = 10, float Back = 14);
    /// <summary>bugs.hurt (plan 03 A.6): below this share of health a bug pulls back: to a free Medbug within Medbug m, else Rear m behind its household, into cover within Cover m of
    /// that spot (and no further than Within m from it), holding Hold s.</summary>
    public sealed record HurtBackData(float Back = 0.33f, float Medbug = 120, float Rear = 30, float Cover = 15, float Within = 16, float Hold = 30);
    /// <summary>bugs.cover (plan 03 B.3): how much cover weighs against danger in a dash end pick; what a crater (a dip deeper than Dip m), a trench lip and a wreck or big carcass give.</summary>
    public sealed record CoverWeightData(float Weight = 0.8f, float Crater = 0.6f, float Lip = 0.5f, float Wreck = 0.7f, float Dip = 0.35f);
    /// <summary>bugs.pick (plan 03 B.5): a man the others depend on weighs this many times a plain rifleman.</summary>
    public sealed record PickData(float Depend = 2);
    /// <summary>bugs.will (plan 03 B.4). Bands: [press above, hold above, fall back above], else home.</summary>
    public sealed record WillData(float PerLoss = 2, float Danger = 0.1f, float Back = 0.05f, float Psybug = 0.15f, float Prize = 0.2f, float HoldMost = 25, float RallyBack = 150, float Rally = 30,
        float Turn = 40, float[]? Bands = null, int Tries = 2, float RallyNear = 30, float RallyWait = 40, float RoundLeast = 60, float RoundMost = 220, float ViaNear = 40, float ViaWait = 60);

    // ---- hive.json.
    /// <summary>hive.json hive.regroup (v031-regroup, plan 02): at this share of Start left, within Reach m; busy ones follow for Wait s; a household led home is home within Home m of
    /// its spot; an order to a household that emptied this many Gone s ago is refused as "Joined another".</summary>
    public sealed record RegroupData(float At = 0.3f, float Reach = 500, float Wait = 60, float Home = 60, float Gone = 300, /* v0.3.9 (v039-households): a nest nothing calls back, its middle within Still m for Idle s and nobody of it fighting, stands idle */ float Idle = 20, float Still = 15);
    /// <summary>hive.json danger (plan 03 B.1): half-lives (s), what each event writes, way map cost, ceilings and the near map's pages.</summary>
    public sealed record DangerData(float Near = 90, float Far = 1800, float Death = 1, float DeathRing = 0.5f, float DeathFar = 0.25f, float Hit = 0.15f, float Burn = 0.5f, float BurnFar = 0.1f,
        float Carried = 2, float GunWeight = 0.5f, float WayWeight = 60, float WayMost = 400, float Least = 0.02f, float NearMost = 6, float FarMost = 12, int Pages = 1024);
    /// <summary>hive.json flank (plan 03 B.5): degrees spread, hold point metres out, seconds to wait, a lone household's horns (m), bearings tried.</summary>
    public sealed record FlankData(float Spread = 100, float Hold = 180, float Wait = 60, float Horns = 35, int Bearings = 8);
    /// <summary>hive.json memory (plan 03 2.C): seconds a failed attack is remembered, the need it adds, the turn away from its bearing (degrees).</summary>
    public sealed record MemoryData(float Window = 3600, float NeedUp = 1.3f, float Turn = 45);

    // ---- kills.json (v031-melee, plan 07).
    /// <summary>kills.charge.by: one charging kind's numbers (A.2-A.8).</summary>
    public sealed record ChargeKind(string Name, int Least = 3, float Look = 25, float Length = 32, float Wide = 1.2f, float Speed = 4.5f, float WindUp = 1.2f, float Overshoot = 6, float Skid = 4,
        float WheelTurn = 1.6f, float Cooldown = 25, float KnockSpeed = 9, float KnockUp = 40, float Under = 0.6f, float UnderStrike = 0.5f, float Stumble = 2, float RamShare = 1, float MaulReach = 20,
        float ShoveMost = 120, float HitHigh = 1.8f);
    /// <summary>A bite of a maul move before (or after) its kill beat (A.7): at seconds, the part torn ("arm", "leg", "head", "halves"), flung at m/s along way (radians from the bug's heading).</summary>
    public sealed record KillBite(float At = 0, string Tear = "", float Fling = 0, float Way = 0);
    /// <summary>kills.wound (B): TornBleed, PackWeight, ReArm, and each small kind's strike; BigStagger: seconds a big bug's blow staggers a man; StaggerPush: metres a stagger moves him.</summary>
    public sealed record WoundData(float TornBleed = 2.5f, float PackWeight = 3, float ReArm = 3, WoundKind[]? By = null, float BigStagger = 0.8f, float StaggerPush = 0.3f);
    public sealed record WoundKind(string Name, float Cock = 0.2f, float Stagger = 0.3f, float Tear = 0, float Below = 40, WoundAim? Aim = null, WoundAim? TrenchAim = null);
    /// <summary>Where a blow lands, shares that add to 1.</summary>
    public sealed record WoundAim(float Arm = 0, float Leg = 0, float Body = 0, float Head = 0, float Rifle = 0);

    // ---- planet.json ragdoll (plan 07 D.2): the picture only.
    /// <summary>v031-ragdoll: Patch, PatchSpacing: the ground under each live ragdoll, a height field of so many samples a side so far apart (m), filled from the drawn ground (trenches
    /// and craters too); Pieces: torn limbs kept as ragdoll pieces at once (flying or lying); PinClose: seconds a bug's grip takes to close on the point it holds; Thrash, ThrashEvery: how
    /// hard (rad/s) a living man held by a bug flails his limbs, and how often he changes how.</summary>
    public sealed record RagdollData(int Most = 48, float Near = 150, float Rate = 60, int Threads = 2, float Follow = 40, float FollowDamp = 1, float Settle = 0.15f, float SettleFor = 0.6f,
        float Longest = 8, int Stills = 2048, float Blend = 0.35f, float Effort = 0.35f, float Living = 0.1f, int Patch = 64, float PatchSpacing = 0.16f, int Boxes = 32, int Others = 64,
        /* v031-ragdoll */ int Pieces = 256, float PinClose = 0.25f, float Thrash = 5, float ThrashEvery = 0.25f, int Fills = 6, float PatchRange = 16, float PatchEdge = 0.45f,
        /* v0.3.2 (contract; v032-ragdoll, G17): dead bugs near the camera as live ragdolls */ int BugMost = 32, float BugNear = 120, int BugSlots = 16, int BugSlotsBig = 4, int BugSizeBands = 4, float BugCurl = 1.5f, float BugCurlHz = 3,
        float BugCharCurl = 1.6f, float BugLeastMass = 0.06f, float BugPatch = 1.4f, int BugStills = 2048,
        /* v0.3.7 (v037-ragdolls): FollowDamp is now a share of critical damping (F24); FollowFrom m off the rules' spot before a resting body is pulled (F24); FillsNew ground patches a frame for
           ragdolls that have not stepped yet (F45); BugPatchBig samples a side under a big bug (F34); GroundStill m the ground under a resting dead man or bug may move before it no longer lies there (F25) */
        float FollowFrom = 1, int FillsNew = 12, int BugPatchBig = 128, float GroundStill = 0.05f);

    /// <summary>bodies.json backs: a bug kind's back point (metres ahead of its middle, up from the ground) where a Medbug clings; rules, table and picture all use it.</summary>
    public sealed record BackPoint(string Name, float Ahead = 0, float Up = 0);
}
