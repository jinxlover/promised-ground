namespace Dirtside.Sim.Battle;

/// <summary>The numbers of the war (data/battle/war.json, hive.json). They are part of the battle's numbers, so F1, the recording and live changes work for them too.</summary>
public sealed partial class BattleData
{
    public required BuildingData[] Buildings; public required RecipeData[] Recipes; public required MakeData[] Makes; public required SupplyData Supply; public required BuilderData Builders; public required StartData Start; public required SteadyData Steady; public required MarchData March; public required SightData Sight; public required HiveData Hive;
    // ---- Build 3 (EXEC.md section 3 H): read in BattleData.Load, from the game's own when a folder lacks them.
    public required BunkerData Bunker; public required BoardData Board; public required RallyData Rally; public required PloughData Plough; public required MedicsData Medics; public required KitData[] Kits; public required KitSlots Kit;
    public required VeterancyData Veterancy; public required DrawingData Drawing; public required CommanderData Commander;

    /// <param name="Holds">The most of each kind of goods in its store.</param>
    /// <param name="Reach">Depot, ship: how far it serves squads. Mine: how near the ore must be. Gun: how near a store must be. Tower: its link.</param>
    /// <param name="Rate">Mine, farm: pieces a minute with a full crew.</param>
    /// <param name="Crew">Workers it needs (a gun: its own crew, who come with it).</param>
    /// <param name="Seconds">Building time with one team of Engineers at work. A bank: for each metre. A trench line: for each metre too; its price is for each LineStep metres.</param>
    /// <param name="Gap">Metres to the next building of the same kind (mines: 25). 0: none.</param>
    /// <param name="Room">Men it takes inside (bunker, hospital). Ports: where they stand inside a bunker, in its own metres (+Z its front).</param>
    public sealed record BuildingData(string Name, string Shown, string Side, Purpose Does, string Means, float HalfWide, float HalfDeep, float Height, float Health, float Armour, float Seconds, int Crew, int Holds, float Reach, float Rate,
        int Iron, int Copper, int Coal, int Food, int Howitzer, int Mortar, bool CanBuild, string? Needs, float Gap = 0, int Room = 0, PortData[]? Ports = null, int GoodsRoom = 0, float Influence = 0, string[]? BuiltBy = null, int Steel = 0, int Beds = 0, int Pop = 0, string? Improves = null,
        /* v0.3.4 (contract, V034Data.cs says each): */ int Stone = 0, Good[]? Digs = null, float Scorch = 0, StoreRoomData? Stores = null, float Eye = 0, float Sky = 0, string? Fires = null, float Arc = 0, int OnWall = 0, int Page = 0, int Slot = 0) // v0.1.2 (C0; economy W1): Beds: what a home adds to the population cap; Pop: population a gun pit's crew takes. ui-build W4: Improves: the kind this one is built over in place (Improve)
    { public Cost Cost => new(Iron, Copper, Coal, Food, Howitzer, Mortar, Steel: Steel, Stone: Stone); public Side Whose => Side == "bugs" ? Sim.Side.Bugs : Sim.Side.Humans; }

    /// <param name="Raises">Not goods but a vehicle with its crew: "gun_truck". Then Makes is none.</param>
    /// <param name="Needs">Build 4: research that must be known before the works may make it ("" or null: none).</param>
    public sealed record RecipeData(string Name, string Shown, string At, Good Makes, int Many, float Seconds, int Iron, int Copper, int Coal, string? Raises = null, string? Needs = null, int Steel = 0, int Pop = 0) { public Cost Cost => new(Iron, Copper, Coal, 0, Steel: Steel); } // v0.1.2 (C0; economy W1): Pop: population a vehicle raised here takes

    /// <summary>The gun truck: a truck with a machine gun and a crew, made at the gun works.</summary>
    /// <param name="Most">The most at once. Each is also one of the 80 trucks and one of the 128 squads.</param>
    /// <param name="Crew">People on it: the sergeant, the gunner, a loader.</param>
    /// <param name="Health">Its health (an ordinary truck's is in bodies.json).</param>
    /// <param name="CrateEvery">Seconds between two crates it takes from a store in reach.</param>

    /// <summary>What a headquarters makes. A research entry unlocks what "needs" its name, or raises one number by a share.</summary>
    /// <param name="Needs">Research that must be known before it can be ordered: all of them (Build 4: a list, for the research tree's several prerequisites).</param>
    /// <param name="Icon">The research tree's picture for its card ("": none yet; the research track draws them).</param>
    /// <param name="Raises">Research only: the number it raises ("supply.truckCarries", "mines.rate"), by the share By (0.5: half as much again).</param>
    public sealed record MakeData(string Name, string Shown, string At, Made Made, string Means, float Seconds, int Iron, int Copper, int Coal, int Food, string[]? Needs = null, string? Raises = null, float By = 0, string? Icon = null, int Steel = 0, int Pop = 0, string[]? Makeup = null, /* v0.3.3 (contract; v033-ages): the age a research belongs to (0 none); an age step's section (a war.json building name) */ int Age = 0, string? Wing = null, /* v0.3.4 (contract; v034-garrison, B10): more building kinds where it may be made (the Muster hall, the Quarters) */ string[]? Also = null, /* v0310-hangar: nobody can make, learn or see it yet (the hand track, 90, takes it away) */ bool Hidden = false) { public Cost Cost => new(Iron, Copper, Coal, Food, Steel: Steel); } // v0.1.2 (C0; economy W1): Pop: population it takes; Makeup: a squad made from a list in data, one man each ("role" or "role:kit", economy W1: the Clearing squad)

    /// <param name="Fetch">How far a squad's runner goes for a crate.</param>
    /// <param name="CutFor">Seconds a walk is drawn red after a man carrying on it was lost (v0.1.2, economy W1: trucks carry no goods; labourers carry on foot, war.json carry).</param>
    /// <param name="DigRich">Ore left in a field at which a mine digs at its rate; richer faster (up to DigMost times), poorer slower (down to a quarter).</param>
    /// <param name="ScorchEvery">Seconds of work after which a mine or works burns a little more of its ground.</param>
    public sealed record SupplyData(float Fetch, int BombsPerShell, int RocketsPerCrate, int RoundsPerCrate, float CutFor, float DigRich, float DigMost, float ScorchEvery,
        int CrateCartridges = 240, int CrateShells = 400, int CrateRockets = 120, float CrateLow = 0.5f, float CrateReach = 60, int RunnerRounds = 1, int RunnerShells = 4, int RunnerRockets = 2,
        float CarryPace = 0.75f, int GunStack = 10, float GunStackFrom = 250, int CrateTeam = 4, float CratePace = 0.55f, float CrateLift = 1.6f, float[]? CrateCorners = null, float CrateSetFrom = 8, float CrateStuck = 10, float CrateHigh = 0.35f, /* v0.3.2 (contract; v032-field, G19): a depot is running short under ShortShare of its ammunition room with none brought in ShortAfter s */ float ShortShare = 0.25f, float ShortAfter = 45, /* v0.3.9 (contract; v039-upkeep): a squad fetches a crate from a depot at most this far (m) */ float CrateFrom = 600, /* v0.3.9 (v039-fix-sites): the metres a crate team may walk round a wall or a river without coming nearer, and the seconds a squad waits after its own fetch came to nothing */ float CrateRound = 600, float CrateRetry = 60); // v0.1.1 (A2, supply W1); v0.1.2 (C0; crates W2): a crate holds 10x inside, the same outside; a team of CrateTeam carries it at CratePace of a walk, lifting in CrateLift s, hands at CrateCorners [along, across] m from its middle; it is set down within CrateSetFrom m, or where a team stood CrateStuck s; carried, its floor is CrateHigh m off the ground (crates W2): ammo crates, runners, hands, gun stacks

    /// <param name="Near">Metres from the wall at which Engineers work.</param>
    /// <param name="Mend">Health a second that one team mends, for MendIron iron every 10 seconds.</param>
    /// <param name="DigAfter">Seconds a squad stands before its engineer begins to heap banks.</param>
    /// <param name="DeadLie">Seconds the dead lie before they are gone, if nobody fetches them.</param>
    /// <param name="SmallArms">Share of a rifle's or machine gun's damage that counts against a building (before its armour).</param>
    /// <param name="Kit">Banks one squad engineer heaps in one place before his kit is empty; it is full again when the squad has moved on.</param>
    /// <param name="SquadEngineer">What a squad's own engineer builds, as a share of a team of Engineers (his squad digs with him).</param>
    /// <param name="LineStep">Metres of a bank or trench line that one price pays for.</param>
    /// <param name="Longest">The longest bank or trench line one order draws.</param>
    /// <param name="DugStrike">Share of a bug's blow that reaches a man standing in a dug trench line (it must reach down to him).</param>
    /// <param name="HandDig">Build 4: how fast a worker digs a bank or trench line, as a share of one man of an Engineer team.</param>
    /// <param name="HandsPerLine">Build 4: most workers on one line given to them.</param>
    /// <param name="DugBlast">Share of a blast's splinters that reach a man in a dug trench line, unless it falls right beside him.</param>
    public sealed record BuilderData(float Near, float Busy, float Mend, int MendIron, float TakenDown, float Steep, float DigAfter, float BankSeconds, float BankHeight, float BankRadius, float DeadLie,
        float SmallArms = 0.25f, int Kit = 8, float SquadEngineer = 0.5f, float LineStep = 10, float Longest = 300, float DugStrike = 0.6f, float DugBlast = 0.15f,
        float TeamAdds = 0.5f, int TeamsMost = 4, float UnderFire = 0.5f, float FrontBonus = 150, float PloughPenalty = 300, float HandDig = 0.5f, int HandsPerLine = 8,
        float Reach = 180, float StretchLeast = 6, int TeamsPerStretch = 1, int HelpersMost = 2, int HandsPerGang = 4, float ManGap = 2, float DigSide = 1.6f,
        int CopyMost = 200, int UndoMost = 20, int QueueMany = 5, float Piece = 2, int PiecesLeast = 4, /* v0.3.1 (contract) */ float PressedRate = 0.5f, /* v0.3.2 (contract; v032-workers): a labourer's share of an Engineer on an outline sent to by hand; metres within which he goes on to the next */ float HandBuild = 0.25f, float HandNext = 30, /* v0.3.2 (v032-workers, review): a building under this share of its health is hurt (Engineers mend it, the Mend box takes it) */ float Hurt = 0.98f); // v0.1.8 (item 7): Piece: metres of trench cut into the ground at a time as it is dug; a line is cut in PiecesLeast at least (a foxhole grows as it is dug). v0.1.2 (ui-build W4): pieces in one copy, placings Ctrl+Z can take back, what Shift+click on a make tile queues
    // Build 5 (V 6b, C7; builders W2): Reach: a team takes jobs by itself only within this of its anchor (its last Move or Hold spot); a line is cut into LineStep stretches, a leftover under
    // StretchLeast joins the one before; TeamsPerStretch teams each, HelpersMost more on the stretch with most left; workers in gangs of HandsPerGang; men ManGap apart, DigSide aside.

    /// <summary>One place inside a bunker. X, Z: metres from its middle (+Z the front); Yaw: the way he looks, radians from the front; Arc: degrees he may shoot across. Kind: "mg", "rifle", "door" or "wait".</summary>
    /// v0.3.4 (contract; v034-garrison, B09): Y, the floor of that place above the building's foot (m); Kind "ring": a turning gun ring (the gun tower).
    public sealed record PortData(string Name, float X, float Z, float Yaw, float Arc, string Kind, float Y = 0);

    /// <param name="EnterEach">Seconds for one man to go in at the door (two at a time).</param>
    /// <param name="Blast">Share of a blast that reaches men inside; PortBlast: when it bursts within PortNear metres of his port. SwapAfter: seconds before a man with nothing to shoot moves to a free port that has.</param>
    /// <param name="RunnerWait">Build 4: seconds since the bunker was last struck during which its runner waits inside; he goes out otherwise, even with bugs near the walls (the owner).</param>
    public sealed record BunkerData(float EnterEach = 0.6f, float Blast = 0.1f, float PortBlast = 0.5f, float PortNear = 1.5f, float SwapAfter = 2, float RunnerWait = 5, /* v0.3.4 (contract; v034-garrison): ports this high (m) are above gas and ground fire */ float GasHigh = 2, /* v0.3.4 (v034-garrison, B09): a squad inside sees from this far over the roof (m) */ float EyeOver = 0.3f);
    /// <summary>Squads boarding a truck by order. Each: seconds for one man; Reach: metres from which they get on.</summary>
    public sealed record BoardData(float Each = 0.6f, float Reach = 8);
    /// <summary>A rally on a building: they stand round it, this many metres out from its walls.</summary>
    public sealed record RallyData(float Around = 3);
    /// <summary>The Plough, the Engineers' digging machine. Most: at once. Crew: people on it. LineTeams, BuildTeams: it works as so many teams of Engineers on trench lines and on the rest.
    /// WorkReach: metres from its work. KeepAway: it backs off from bugs this near; Calm: seconds without them before it goes back.</summary>
    public sealed record PloughData(int Most = 4, float Health = 3000, float LineTeams = 4, float BuildTeams = 2, float WorkReach = 6, float KeepAway = 80, float Calm = 20,
        float StandOff = 5.5f, float ReachMost = 7.5f, float Slew = 1.2f, float[]? Spoil = null, float Scoop = 3, float SpoilBank = 0.9f);
    // Build 5 (AD; plough W4): it stands StandOff m from the piece it digs and reaches ReachMost; the deck slews at Slew rad/s; a scoop every Scoop seconds digs one piece; the spoil heap
    // (Spoil: metres out from the line to the heap's middle, its radius, its height) is dumped at the back toward base and counts as a bank (BattleSim.War.Cover.cs SpoilBank).
    /// <summary>Medics carry gassed sleepers to a hospital. Reach: metres they go for one; Danger: no bugs this near; Calm: for so many seconds. Carry: their speed carrying, a share. Wake: seconds a sleeper needs in the hospital.
    /// Build 5 (C2; the men track): Light: the share of men going down whose wound is light (bandaged, up in the field); the rest are heavy (carried to the hospital). Heal: seconds a heavy wound
    /// needs in the hospital. HeavyBleed: seconds a bandaged heavy wound lies before he bleeds out if nobody carries him.</summary>
    public sealed record MedicsData(float Reach = 60, float Danger = 80, float Calm = 10, float Carry = 0.6f, float Wake = 60, float Light = 0.4f, float Heal = 120, float HeavyBleed = 600, /* v0.3.1 (contract) */ float LimbHeal = 240,
        /* v0.3.9 (v039-medics): seconds between an open job's calls; how far a squad's medic goes to a bleeding man (Reach: to one he carries); how far a Medic team works round its place; how far from the ship a squad's medic still carries a man there; seconds to heal in the ship's bay; seconds a front bearer waits for the second; m between the bearers; m of the bed above the ground */ float Ask = 3, float CallReach = 40, float TeamReach = 150, float ShipReach = 500, float ShipHeal = 240, float WaitFor = 12, float Gap = 2.3f, float Bed = 0.55f,
        /* a man down: seconds alone before he binds himself; m he crawls to cover and how fast; seconds of blood left at which he is too weak to crawl or raise an arm. A leg wound: its share of wounds, the pace, seconds it still limps once bound */ float SelfAfter = 25, float Crawl = 8, float CrawlPace = 0.35f, float Weak = 20, float LegShare = 0.25f, float Limp = 0.7f, float LimpFor = 90, /* v0.3.9 (v039-motions): the most a limping man makes, a share of a run; m between a man and the one he drags by the collar */ float LimpRun = 0.42f, float DragGap = 1.1f, /* the ship's bay: m out from the ship and to one side, between men in a row and between rows, men in a row */ float BayOut = 30, float BayAside = 14, float BayGap = 1.6f, float BayRow = 2.2f, int BayWide = 5);
    /// <summary>One kind of squad kit, fitted at a fitting hall. Needs: its research. Swap: the job (Battle/State.cs Role) that Many riflemen take; Grenades: each man then carries; Reach: added to their throw;
    /// Armour: added front and side; Walk: times their speed; Treat: medics treat this share faster; Charges: the engineer carries; Smoke: grenades that become smoke tins.</summary>
    public sealed record KitData(string Name, string Shown, string Means, string? Needs, float Seconds, int Iron, int Copper, int Coal, int Food, string? Swap = null, int Many = 0, int Grenades = 0, float Reach = 0,
        float Armour = 0, float Walk = 1, float Treat = 0, int Charges = 0, int Smoke = 0) { public Cost Cost => new(Iron, Copper, Coal, Food); }
    /// <summary>Kits one squad may carry.</summary>
    public sealed record KitSlots(int Slots = 2);
    /// <summary>Veterancy, earned only in battle and kept by each man. Contact: a second in contact; Kill: his kill (KillShield, KillBier for those); Wound: a wound he lives through; Mate: each squad mate for a kill.</summary>
    public sealed record VeterancyData(float Contact = 0.5f, float Kill = 3, float KillShield = 6, float KillBier = 15, float Wound = 2, float Mate = 0.5f, LevelData[]? Levels = null, /* v0.3.3 (contract; v033-hill) */ float KillVerger = 45);
    /// <summary>One level: from Xp on. Nerve: added; Reload, Walk: times; Armour: added front and side.</summary>
    public sealed record LevelData(string Name, string Shown, float Xp, float Nerve, float Reload, float Armour, float Walk);
    /// <summary>Drawing lines (banks, trenches). Snap: an end snaps onto another line's end this near (m), or SnapPixels on screen if more; MiddleSnap: onto a line's middle; AngleStep: degrees of a straight line with Shift.</summary>
    public sealed record DrawingData(float Snap = 6, float SnapPixels = 14, float MiddleSnap = 3, float AngleStep = 15, float Grid = 1, float RowGap = 1.5f, /* v0.3.4 (contract; v034-hand): EdgeSnap m a free building snaps flush to ours; WallSnap m a gate or tower finds a wall; DragPixels a press moved further is a drag */ float EdgeSnap = 2.5f, float WallSnap = 6, float DragPixels = 9); // Build 5 (b5-ghosts): Grid: free buildings snap to a world grid of so many metres; RowGap: metres between buildings laid in a dragged row
    /// <summary>The AI commander (plan I 4.5). It never makes troops and never spends. Metres and seconds.</summary>
    public sealed record CommanderData(float Gap = 150, float PerSquad = 25, float LineMin = 40, float LineMost = 300, float Pause = 90, float Alarm = 300, float ScreenAhead = 60, int Screen = 1, float FrontShare = 0.6f,
        int ReserveEvery = 5, int KeepLines = 2, int KeepPerLine = 1, float ReserveBack = 40, float AmmoGo = 0.5f, int RoundsGo = 6, float BreakShare = 0.34f, float Retake = 30, float StopShort = 1000, float StartReach = 200,
        float HelpReach = 150, int MinSquads = 2, float Think = 2, float BunkerReach = 40,
        float HqNear = 400, float InnerClear = 15, float SupportGap = 35, float FieldClear = 60, float SideLong = 60, int SidesLeast = 6, int SidesMost = 16, float GateWide = 6, int SupportSides = 3,
        float ReserveLong = 40, int OutlinesAhead = 3, float ThreatReach = 800, float ThreatHalfLife = 600, float HiveWeight = 20, float QuietWeight = 2, float CounterWait = 10,
        float ReplanEvery = 6, float ReassignEvery = 10, float SideMargin = 0.25f, float CalmFor = 10, float GarrisonShare = 0.25f, int GarrisonMin = 1, float SowerBeyond = 150);
    // Build 5 (Y 3 as check-Y corrected it, AE 30; commander W4): the base line follows the influence edge (innerClear outside it); defence in depth (support, field of fire, sides,
    // gates, reserve, outlines); threats from bugs only, sticky (sideMargin, reassignEvery), re-planned at most every replanEvery s, the alarm off only after calmFor s quiet;
    // on Advance a garrison (garrisonShare, at least garrisonMin) stays; its Sowers fire only at seen bugs sowerBeyond m past the base line.

    public sealed record StartData(int Iron, int Copper, int Coal, int Food, int Cartridges, int Shells, int Engineers, int Workers, int Transports, int Mortars, int Howitzers, int PatchNear, int PatchFar, /* v0.3.4 (contract; v034-stores) */ int Stone = 0);

    /// <param name="Far">Times the ordinary range at which green soldiers open fire; Near: the same for veterans.</param>
    /// <param name="Aim">How much better veterans hit: this share less spread.</param>
    /// <param name="Officer">How much of that an officer gives to green ones near him.</param>
    /// <param name="Landed">Officers who land with the ship, each with a squad of his own.</param>
    /// <param name="Flee">Metres broken men run, away from the bugs they know of.</param>
    /// <param name="Loose">Metres between men in the loose formation. Tight, Wide: the least and most between men on a line drawn with the mouse.</param>
    /// <param name="Ring">Least radius of a ring. Eye: how high the gunner of a gun truck looks and shoots from, over the ground.</param>
    public sealed record SteadyData(float Far, float Near, float Aim, float Officer, float OfficerReach, int Landed = 2, float Flee = 150, float Loose = 7, float Tight = 1.5f, float Wide = 8, float Ring = 4, float Eye = 2.6f);

    /// <summary>Metres. Far, Building: how far people and buildings see the land. Bugs: how far both see bugs. Landed: what is known round the ship at the start.</summary>
    public sealed record SightData(float Far, float Building, float Bugs, float Landed, /* v0.3.2 (contract; v032-playtest): every man's own sight round him (m), and seconds a bug stays on the map after it is seen */ float Close = 30, float Forget = 90);

    /// <param name="RideFrom">Squads told to move at least this far are fetched by a truck.</param>
    /// <param name="RideReach">If an empty one is this near.</param>
    /// <param name="Boarding">Seconds a truck waits for those who aren't in yet.</param>
    /// <param name="GetOut">They get out this far before the place.</param>
    /// <param name="RoadFaster">How much faster trucks are on a worn road.</param>
    /// <param name="Wading">How much of everybody's speed deep water takes.</param>
    public sealed record MarchData(float RideFrom, float RideReach, float Boarding, float GetOut, float RoadFaster, float Wading);

    /// <param name="Most">The most bugs alive at once.</param>
    /// <param name="Wake">Seconds from the first wound until the whole hive is awake.</param>
    /// <param name="Keep">Share of the fighters that stays at home.</param>
    /// <param name="Most1">The most nests in one attack.</param>
    /// <param name="Between">Seconds between attacks at boldness 0.5.</param>
    /// <param name="GiveUp">Losses at which an attack is called back.</param>
    /// <param name="Returns">Share of a body's price that comes back when it is carried home.</param>
    /// <param name="Link">How far the Hive's own link reaches.</param>
    /// <param name="Grace">Minutes of calm at the start: its carriers and new places keep Spare metres from our buildings.</param>
    /// <param name="Home">Bugs the Hive's own place feeds; Place: bugs a new place feeds.</param>
    /// <param name="Spread">Seconds between two new places, at least. Reach: how far from its places it goes to raise one. Full: share of room taken before it spreads.</param>
    /// <param name="Dig">Seconds a worker digs or picks to fill a basket; Basket: pieces in one. Fetch: how far from a burrow carriers go for the dead.</param>
    /// <param name="Guard">Metres round a place in which our people are attacked. Hear: round a hurt building of theirs, they find who did it.</param>
    /// <param name="Gather">Metres from its aim at which an attack gathers. Long: seconds an attack may last. Strong: fighters it must have before it goes for the ship. Scout: seconds between scouting parties.</param>
    /// <param name="Guess">Metres: the circle in which orbit saw the Hive at the landing, shown on the map until the Hive is found. 0: none.</param>
    /// <param name="Change">How fast it changes: the share of new nests that take the shell that did best against what killed most of them. 0: never.</param>
    public sealed record HiveData(int Most, int Iron, int Copper, int Coal, int Food, int Pits, int Gardens, int Burrows, float Wake, float Think, float Keep, float Boldness, int Most1, float Between, float GiveUp, float Far, float Unknown,
        float Returns, float Link, float LinkPsybug, float Waver, float Spread, float Workers,
        float Grace = 60, float Spare = 800, int Home = 4000, int Place = 1500, float Reach = 6000, float Full = 0.9f, float Dig = 8, int Basket = 5, float Fetch = 400,
        float Guard = 1200, float Hear = 1000, float Gather = 800, float Long = 1200, int Strong = 4000, float Scout = 600, float Change = 0.5f, float Guess = 2500,
        float Delay = 2.5f, int Orders = 22, int OrdersPer = 5, float Eyes = 350, float SoakShare = 0.4f, float BreachAt = 60, float SoakSpent = 0.35f, float MainWait = 120, float FireNests = 0.3f, LessonData[]? Lessons = null, CarryData? Carry = null, TunnelData? Tunnel = null, ProbeData? Probe = null,
        OpeningData? Opening = null, ColoniesData? Colonies = null, MasonsData? Masons = null, ListenData? Listen = null, HoleData? Hole = null, BurrowHeapData? BurrowHeap = null, DigCutData? DigCut = null,
        MessengerData? Messenger = null, int Places = 128, /* v0.3.1 (contract) */ RegroupData? Regroup = null, /* v0.3.2 (contract; v032-bugs, V032Data.cs) */ SummonData? Summon = null, PatrolData? Patrol = null, /* v0.3.3 (contract, V033Data.cs): v033-pit hive.lych, v033-hill hive.verger */ LychData? Lych = null, HillData? Verger = null,
        /* v0.3.4 (contract; v034-thatch, B05): what a known Sky gun adds to its worth once Mourners were lost to sky rounds */ float SkyWorth = 3); // v0.1.1 (V011Data.cs); DigCut: track bugrules. v0.1.2 (C0; bugs W1): Messenger (Psybug runners), Places: the most places the Hive keeps in mind

    /// <summary>One thing the Hive can learn (<see cref="Lesson"/>), once After is known and MeleeLost, Bill (its melee dead for each of ours) or HumansHome are reached; Settle: seconds until it uses it.</summary>
    /// <remarks>v0.3.3 (contract): TrenchLost: its bugs killed by men firing from a trench (v033-hill); FarLost: by bursts fired from far off (v033-bomber); Growth: the Hive's growth it needs
    /// first (v033-ages; 0 and 1: from the start).</remarks>
    public sealed record LessonData(string Name, string Shown, string? After = null, int MeleeLost = 0, float Bill = 0, int HumansHome = 0, float Settle = 0, int BreachLost = 0, int Points = 0, int TrenchLost = 0, int FarLost = 0, int Growth = 0, /* v0.3.4 (contract): SkyLost, Mourners lost to sky rounds (v034-thatch, lesson "round"); BodiesHome, the dead carried home (v034-hive, lesson "loads") */ int SkyLost = 0, int BodiesHome = 0);
    /// <summary>Bugs mark bodies in a fight and carry them off after. MarkReach: how near a bug marks one; QuietReach: no fight this near; Calm: for so many seconds.</summary>
    public sealed record CarryData(float MarkReach = 30, float QuietReach = 120, float Calm = 20);
}
