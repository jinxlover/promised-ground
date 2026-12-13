namespace Dirtside.Sim.Battle;

// v0.3.10 contract (issue 74, docs/reports/v0310-contract.md): every new block of numbers plan 20 names, with its first numbers (section 9) as defaults; the files hold the same.
// Owned by the contract. Each block says the track that reads it; until that track is merged nothing reads it, so the game plays as v0.3.9. What a number means is its line in settings.json.
public sealed partial class BattleData
{
    /// <summary>craft.json aircraft: one row for each kind, in the order of <see cref="CraftKind"/> (v0310-craft).</summary>
    public AircraftData[] Aircraft = [];
    /// <summary>craft.json craftLoads: what a Sparrow hangs, in the order of <see cref="CraftLoad"/> from Cannon (v0310-strike).</summary>
    public CraftLoadData[] CraftLoads = [];
    /// <summary>craft.json craft: every aircraft: how it flies between the strip and its work (v0310-craft).</summary>
    public CraftData Craft = new();
    /// <summary>craft.json cover: a Billygoat over a place or a squad (v0310-cover).</summary>
    public StrikeData Strike = new();
    public CoverData Cover = new();
    /// <summary>craft.json lifting: a Lifter Mach 1 on a trip (v0310-lift).</summary>
    public LiftingData Lifting = new();
    /// <summary>craft.json medicLift: a Lifter Mach 1 with a Medic team aboard (v0310-medics-lifter).</summary>
    public MedicLiftData MedicLift = new();
    /// <summary>craft.json asks: what a sergeant asks for and how often (v0310-asks).</summary>
    public AsksData Asks = new();
    /// <summary>craft.json clinker: the hot clinker aircraft throw out (v0310-rocket-bug).</summary>
    public ClinkerData Clinker = new();
    /// <summary>strip.json airstrip: the strip itself (v0310-strip).</summary>
    public AirstripData Airstrip = new();
    /// <summary>strip.json hangar: a hangar beside the strip (v0310-hangar).</summary>
    public HangarData Hangar = new();
    /// <summary>tactics.json snuffer: the Rocket bug and its darts (v0310-rocket-bug).</summary>
    public SnufferData Snuffer = new();
    /// <summary>tactics.json woods: woods that hide bugs, and burnt ones (v0310-bugs).</summary>
    public WoodsData Woods = new();

    /// <summary>One kind of aircraft. Weights in tonnes, speeds in m/s, lengths and heights in m. Lift, Roll: 0, it goes straight up.</summary>
    public sealed record AircraftData(string Name, string Shown, float Full = 0, float Light = 0, float Home = 0, float Lift = 0, float LiftLight = 0, float Roll = 0,
        float RollLight = 0, float Speed = 0, float Work = 0, float High = 0, float Low = 0, float Turn = 0, float Health = 0, int Crew = 0, int Coal = 0, int Boxes = 0,
        float Tall = 4, float Long = 12, int Engines = 1, float Wide = 10); // v0310-craft: its size, for where its middle is, what bursts beside it, and who can pass it on the ground
    /// <summary>One load. The last four: the price of one pass hung.</summary>
    public sealed record CraftLoadData(string Name, string Shown, int Passes = 0, int Count = 0, float Damage = 0, float Pen = 0, float Kg = 0, float Wide = 0, float Seconds = 0,
        float Danger = 0, int Up = 0, int Shells = 0, int Coal = 0, int Rockets = 0, int Iron = 0, /* v0310-hangar: the research it needs beside Flying; how often the ground crew hang it, against the others (0: only when told) */ string? Needs = null, int Mix = 0, /* v0310-strike: its harm to buildings, times */ float VsBuildings = 1);
    /// <summary>Every aircraft: how it flies between the strip and its work.</summary>
    public sealed record CraftData(int Most = 64, int Lines = 8, int LineMost = 4, float Each = 80, float SmokeLeast = 8, float SmokeMost = 60, float Climb = 12, float Sink = 10,
        float LookAhead = 400, float Clear = 15, float Cruise = 60, float Taxi = 6, float Hold = 180, float KeepCoal = 4, float KeepFor = 360, int KeepMost = 2, float LoadTime = 14,
        float BeltTime = 7, float ClinkerTime = 3, float Mend = 15, float Crews = 0.75f, float VsHeart = 0.2f, float Glide = 4, float CookLeast = 4, float CookMost = 12,
        float WreckBurns = 60, float IronBack = 0.25f,
        float LandRoll = 1.12f, float Approach = 0.08f, float Push = 6, float HurtHome = 0.6f, float EngineLost = 0.2f, float EngineLeast = 0.4f,
        float Relit = 0.5f, float SetDown = 0.3f, float SetDownReach = 160, float SetDownAgain = 5, float Spirals = 0.35f, float GlideFast = 45, float GlideSlow = 14, float FallMost = 25, float CrashWide = 0.3f, float WreckHot = 60, float OutHurt = 0.4f, // v0310-down // v0310-craft
        /* v0310-hangar: coal tipped in, one pass taken off; how long one waits before it goes before a take-off; how long it still flies without coal; mended by its own crew in the field */
        float CoalTime = 5, float OffTime = 10, float Before = 60, float Dry = 60, float Patch = 5,
        /* v0310-asks: Bomber bugs gone for so long: those who left the ground for them come down again */ float RaidCalm = 20);
    /// <summary>v0310-strike: a Sparrow over its line. CannonFrom, RocketsFrom: it opens fire this far before the line (m); CannonSpeed: a round (m/s); Tries: times round before it gives up; RunIn: the straight way it needs before the
    /// line; Late: how long after the smoke one still comes (s); Hangs, Loads: the longest wait in its bay, and while it is loaded or mended there (s); Snap: a click this near takes a known Rocket bug; Follows, FollowsLate: the bug walked
    /// this far before the line goes with it, before and after the smoke. The crew's own choice: Crowd bugs, CrowdWide m across: small bombs; Hard: front armour from which rockets; Wall: bugs this near turn a wall of smoke. Apart, ApartRun: seconds between two on one line, as they turn in and on the run; Aside: smoke this far off the line is laid again (m).</summary>
    public sealed record StrikeData(float CannonFrom = 170, float RocketsFrom = 320, float CannonSpeed = 700, int Tries = 3, float RunIn = 600, float Late = 20, float Hangs = 360, float Loads = 900, float Snap = 60, float Follows = 6, float FollowsLate = 25,
        int Crowd = 20, float CrowdWide = 14, float Hard = 4.5f, float Wall = 250, float Apart = 3, float ApartRun = 2.5f, float Aside = 25);
    /// <summary>A Billygoat over a place or a squad.</summary>
    public sealed record CoverData(float Circle = 60, float CircleLeast = 40, float CircleMost = 90, float Over = 120, float Reach = 250, int Rounds = 450, int Rockets = 12,
        float Reload = 60, float Ours = 8, float Wind = 50, /* v0310-hangar: the shells its gun takes when it is empty */ int Shells = 30,
        /* v0310-cover: how wide it flies inside its circle (share); the share of its rounds it leaves with at least; its crew's look round (s); the chin gun: rounds a second, in a burst, the pause (s), degrees a
           second it turns, how loose (degrees) */
        float Orbit = 0.5f, float Enough = 0.5f, float Look = 0.5f, float Rate = 8, int Burst = 12, float Pause = 1.5f, float GunTurn = 90, float Loose = 0.35f,
        /* v0310-cover: rockets: nearest (m), s between two pairs, how near a burst may come to ours (m). The door gun: reach (m), rounds of it that take one of the chin gun's, s to change sides.
           The lamp: the ground it lights (m). The wind: s after which a cloud under it is gone */
        float RocketLeast = 60, float RocketPause = 4, float RocketClear = 10, float DoorReach = 150, int DoorShare = 10, float DoorSwap = 3, float Lamp = 20, float Blows = 6,
        /* v0310-cover, out of the code. Its rounds: a shorter drag is a click (m); no tighter round (m); so near to them it begins them (m); off the map's edge beside a ring (m); the share of its time up to which it turns round for
           a new circle; how dark it is when its crew go by the lamp; whose its hits are: our men so near the circle (m); shown as firing (s) */
        float Drag = 10, float RoundLeast = 15, float Joins = 60, float Edge = 30, float TurnBack = 0.5f, float Dark = 0.5f, float MenNear = 60, float Shows = 0.5f,
        /* the guns: the wait when ours are in the way (s); laid (degrees); how far on past their reach rounds fly (times); with no bug there: how fast it wanders (radians a second) over how much of the circle; the door gun turns
           (degrees a second); the push it has lost at the end of its way (share) */
        float Held = 0.5f, float Laid = 1.5f, float Farther = 1.15f, float Search = 0.35f, float SearchWide = 0.7f, float DoorLaid = 2, float DoorTurn = 120, float DoorFarther = 1.4f, float DoorWeakens = 0.3f,
        /* rockets: between the two of a pair (s), too near (m), laid to the side and in height, how far and how fast its nose dips (radians); when it has stopped (m/s, m); how long it hangs still, and waits after that in vain (s).
           The wind: from below (m), metres over the ground for each m/s */
        float RocketPair = 0.35f, float RocketNear = 5, float RocketLaid = 0.05f, float RocketDip = 0.12f, float DipDown = 0.5f, float DipUp = 0.3f, float DipRate = 1.5f, float Stopped = 0.6f, float StoppedNear = 0.3f, float Faces = 20, float GaveUp = 10, float WindHigh = 45, float WindSpread = 0.28f,
        /* what the crew pick: the nearest to the middle of the circle first; these are added or taken off, in metres: the way from the aircraft (share), a Rocket bug, other armour, the one they fire at, a turn of the gun (a
           radian), the other door; for rockets: a Rocket bug, the one it has turned to */
        float PickFar = 0.2f, float PickRocket = 60, float PickBig = 20, float PickSame = 15, float PickTurn = 8, float PickSwap = 25, float PodsRocket = 400, float PodsSame = 60);
    /// <summary>A Lifter Mach 1 on a trip.</summary>
    public sealed record LiftingData(int Seats = 12, int Stretchers = 4, int Sitting = 6, int Crates = 2, float Ground = 20, float Square = 16, float Hole = 6, float RopeUp = 8,
        float RopeTime = 12, int Ropes = 4, int Bugs = 10, float BugsNear = 60, float Wait = 60, float RouteShare = 0.5f, int RouteWounded = 1,
        /* v0310-lift: how far from the place asked for it may look for room; how steep the square may be; metres flown on one coal; its doors' seconds; seconds between two men in, and out by each way; m/s down a rope; as many bugs this near drive it off */
        float Reach = 48, float Steep = 0.06f, float Range = 8000, float Shut = 1.5f, float InEach = 0.5f, float OutEach = 0.6f, float RopePace = 5, float Upon = 20,
        /* a route: the place is this wide; seconds between two flights; a crate filled, a crate rolled out; m/s of the hook; the door guns: their reach, rounds a second each */
        float RouteNear = 60, float RouteAgain = 30, float CrateTime = 8, float CrateOut = 3, float HookPace = 2, float GunReach = 80, float GunRate = 5,
        /* the trip: s between two looks at its landing place; over it from (m); s it waits for men under it; this near (squares) they are there; they go on to a click this near its square (m); its doors wait for men this far off (times Reach);
           one in its bay, one with a route: so many m farther off when a lifter is picked; beside the place as it waits its turn (m); behind its ramp, where those it brought home gather (m) */
        float Look = 0.5f, float Over = 90, float StepAside = 6, float There = 2, float AtClick = 4, float Late = 1.5f, float BayFar = 200, float RouteFar = 400, float Aside = 30, float HomeOut = 14,
        /* its men: m/s in, out, and of a stretcher; s for one still on his way in; m between two in the queue; m they keep from its square, how much farther its posts wait, and how near they may stay; where those left behind wait, how spread */
        float InPace = 2, float OutPace = 2.6f, float RollPace = 1.2f, float InMost = 6, float Queue = 1, float Clear = 3, float ClearWait = 2, float ClearStays = 6, float LeftWait = 13, float LeftWide = 4,
        /* its ropes: rad/s as it turns; s to fall, to be wound in, between two men on one; s it may hang unsteadily; how far off it looks (holes); the highest building under it, the deepest water under them (m) */
        float RopeTurn = 0.5f, float RopeFall = 1.2f, float RopeIn = 2, float RopeEach = 1.5f, float Steady = 40, float RopeReach = 3, float RopeOver = 3.5f, float RopeWater = 0.5f,
        /* its place, m from: the map's edge, another lifter (beside its length), one that is parked, a strip's end, the middle of a wall or trench */
        float Edge = 20, float Apart = 3, float Parked = 1, float StripOff = 2, float LineOff = 1.2f,
        /* the seconds shown before the click: its pace (share); a busy one; rising; getting in; getting out; down to its ropes' height; each flight more */
        float GuessPace = 0.85f, float GuessBusy = 60, float GuessRise = 12, float GuessIn = 22, float GuessOut = 12, float GuessHang = 8, float GuessAgain = 50,
        /* a route: a click this near is the same one (squares); s it stands at least; a stretcher this near (m) it waits for, so many times Ground at most; where stretchers wait beside its square (m); s between two rolled out; the hook up, times
           HookPace */
        float RouteSame = 2, float StandsLeast = 4, float BearerNear = 25, float BearerTimes = 2, float RampOut = 4, float RackEach = 1, float HookUp = 2, /* waiting its turn over a place, s between two looks for another */ float TurnLook = 3,
        /* its door guns: the chance to hit at the muzzle, less by 1 at the end of their reach; at least; at most; a miss, m aside for each m */
        float GunHit = 1.05f, float GunLeast = 0.15f, float GunMost = 0.9f, float GunLoose = 0.03f);
    /// <summary>A Lifter Mach 1 with a Medic team aboard.</summary>
    public sealed record MedicLiftData(float Reach = 4000, float Alone = 10, float BedFar = 300, float Group = 40, float Doors = 60, float Waits = 8, float Clear = 80,
        int LeaveBugs = 5, float LeaveNear = 60, float Again = 180, float Health = 0.6f, float Door = 40,
        /* v0310-medics-lifter: at home its doors open for one of the team this near (m), and it doesn't leave while one is this near (m); the longest it stands by the beds with nothing done (s); with a stretcher: m/s up and down its
           ramp, s to turn at the rack, s to turn about on the ground; how high it flies to them and to their beds (m) */
        float Comes = 30, float BayNear = 60, float Stays = 120, float RackPace = 1.3f, float RackTurn = 0.5f, float Swing = 2.5f, float High = 25);
    /// <summary>What a sergeant asks for and how often.</summary>
    public sealed record AsksData(float Lasts = 5, int Pressed = 25, float PressedNear = 80, int Crowd = 40, float CrowdNear = 300, float HardNear = 400, int Wounded = 3,
        float WoundedFor = 120, float Rounds = 0.25f, float Twice = 180, float Leaves = 130, float Shown = 25, float Marked = 60, float Quiet = 30, float Squad = 120, float Apart = 150,
        int Ignored = 3, float QuietMost = 240,
        /* v0310-asks: bugs this many behind a squad told to pull back; the s without a bug after which a place is pressed anew; s until a squad whose wish can't be met is looked at again; reports this near each other are one crowd (m);
           the line is tried so many times, each so much farther out (m); his smoke stands so far behind his men (m) */
        int Chased = 8, float Calm = 20, float Again = 10, float Together = 40, float Step = 8, int Tries = 4, float Behind = 15);
    /// <summary>The hot clinker aircraft throw out.</summary>
    public sealed record ClinkerData(float Heat = 3, float Burns = 2, float Late = 100, float Fire = 6,
        /* v0310-rocket-bug */ float Throws = 350, float Wide = 1.5f, float Breaks = 3, float Low = 12, float Dive = 25, float Margin = 60);
    /// <summary>The strip itself.</summary>
    public sealed record AirstripData(int Most = 8, float Piece = 30, float Wide = 24, float Level = 36, float Light = 420, float Full = 600, float Longest = 900, float Slope = 0.015f,
        float Cut = 2.5f, float Bank = 6, float Open = 12, float OpenFar = 300, float OpenWide = 30, int Iron = 4, int Stone = 8, float Work = 60, float LevelWork = 20, float StoneWork = 20, float Earth = 5, float MendWork = 20, int MendIron = 1,
        int MendStone = 2, float Crater = 1, float Gap = 8, float Landing = 20, float Lamp = 12, int WayCost = 4);
    /// <summary>A hangar beside the strip. v0310-hangar: Snap, how far off its place the pointer may be; Winch, how fast an aircraft is drawn into its bay; Turn, how fast it turns on the spot; Apart, how far apart those without a bay stand beside the ship; Bombers, Bomber bugs this near send the one beside the strip back in; Falls, the harm to what stands in it when it comes down.</summary>
    public sealed record HangarData(int Most = 32, float Lane = 14, float Apron = 20, float Deep = 22, int Shells = 120, int Coal = 80, int Rockets = 24, float Snap = 15, float Winch = 1.5f, float Turn = 0.6f, float Apart = 18, float Bombers = 1500, float Falls = 1200,
        /* how many times as fast it burns with its coal store full; the harm a second to what stands in it while it burns */ float Burns = 2, float Fire = 30,
        /* v0310-trolley: the seconds a piece of work in a bay stands still for labourers who don't come to it, before it goes on without them; at half of that others are sent */ float Waits = 50);
    /// <summary>The Rocket bug and its darts.</summary>
    public sealed record SnufferData(int Darts = 4, float Regrow = 90, int Coal = 10, int Food = 15, float Gap = 3, int InAir = 12, int AtOnce = 2, float Slow = 60, float Fast = 220,
        float Push = 2.5f, float Reach = 700, float Least = 60, float Turn = 1.2f, float Damage = 500, float Feels = 900, float FeelsNight = 1200, float Low = 15, float LowFrom = 250,
        float Behind = 150, float BehindMost = 300, float Moves = 80, float Scald = 5,
        /* v0310-rocket-bug */ int Most = 3, float Every = 600, float Posts = 120, float RankBack = 18, float Near = 6, float Leaves = 12, float Settle = 1, float SetUp = 2.6f,
        float Rise = 2.8f, float Launch = 1.8f, float LetGo = 0.8f, float PackUp = 2.8f, float Calm = 20, float Top = 5, float Stalk = 1.43f,
        float Blind = 0.5f, float Slows = 37, float Cone = 0.6f, float FireHeat = 2, float Hit = 5, float Wet = 4, float Kg = 0.4f, float Harm = 60,
        float Home = 300, float HomeLeast = 240, float HomeEvery = 300, float ScaldHarm = 80, float Bladder = 6, float RearArc = 60, float RootAt = 1.4f, float RootUp = 0.9f,
        float MarksmanPull = 400, float SquadPull = 30, float LauncherPull = 120, float TankPull = 250, float Marked = 180, float MarkBlur = 120,
        /* v0310-bugs-seen: where a missile's nose stands when its stalk lets it go */ float TipBack = 0.8f, float TipUp = 4.5f, float TipApart = 0.5f);
    /// <summary>Woods that hide bugs, and burnt ones.</summary>
    public sealed record WoodsData(float Hides = 0.5f, float Burns = 30);
}
