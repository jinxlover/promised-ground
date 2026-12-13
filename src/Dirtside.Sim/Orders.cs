using System.Numerics;

namespace Dirtside.Sim;

// What a player may tell the rules. The picture reads ISimView and gives Orders; it never changes the battle any other way.

public enum OrderKind : byte
{
    /// <summary>Go to X, Z and fight on the way only if shot at. What = 1: stand on the line X, Z to ToX, ToZ (drawn with the mouse), facing left of it as one looks along.
    /// What = 2: go into what stands at X, Z: our finished bunker with room, or our cargo truck with seats. The rules find it once, when the order is given, with the same
    /// finder <see cref="ICommanded.CanEnter"/> uses.</summary>
    Move,
    /// <summary>Go to X, Z and fight everything met on the way. What = 1 and 2 as with Move.</summary>
    Attack,
    /// <summary>Stay here and hold.</summary>
    Hold,
    /// <summary>Fall back to the nearest friendly trench or store.</summary>
    Back,
    /// <summary>The group's guns put a block of shells on the line X, Z to ToX, ToZ. What = <see cref="FireSize"/>.</summary>
    Fire,
    /// <summary>The same, in smoke.</summary>
    Smoke,
    /// <summary>Stop firing.</summary>
    Cease,
    /// <summary>Back to the computer's command. In a war: handed to the AI commander. What = 1 Defend, 2 Advance (0: Defend); X, Z = its goal (0, 0: the commander's own choice).
    /// Any other order the player gives that squad takes it back.</summary>
    Auto,
    /// <summary>To and fro between where they are and X, Z, fighting what they meet.</summary>
    Patrol,
    /// <summary>What = 1: shoot only at what is close enough to bite. 0: shoot at will.</summary>
    HoldFire,
    /// <summary>Drop every order, what waits in the queue too, and halt. Automatic fire is back unless fire is held. Guns stop firing at once.</summary>
    Stop,
    /// <summary>Turn on the spot to look towards X, Z. Nobody leaves his cover.</summary>
    Face,
    /// <summary>One man's place for the order that follows in the same tick: What = his number in the group (0 first), X, Z = the place, ToX, ToZ = a point he looks at. The hands send what <see cref="ICommanded.CopyPosts"/> answered, so everybody goes to the very ghost the player saw.</summary>
    Post,
    /// <summary>Go with the group What and fight beside it.</summary>
    Follow,

    // ---- Only in a war (IWar). Group is not a group here unless it says so.
    /// <summary>Build What (<see cref="BuildingInfo.Number"/>) at X, Z; ToX, ToZ: a point it faces, or the end of the line for banks. Group: the Engineers who shall do it, or -1: whoever is free.</summary>
    Build,
    /// <summary>Group = building: an unfinished one is given up and its price comes back, a finished one is taken down for half.</summary>
    Remove,
    // (v0.1.2, C0: First is gone: nothing is put before all others)
    /// <summary>Group = headquarters: make What (<see cref="MakeInfo.Number"/>), after what waits already.
    /// At a fitting hall: What = the kit (<see cref="KitInfo.Number"/>), X = the squad's group number + 1.</summary>
    Make,
    /// <summary>Group = headquarters: the What-th thing waiting is struck out, and paid back.</summary>
    Unmake,
    /// <summary>Group = works: make What (<see cref="RecipeInfo.Number"/>) from now on; -1: stop production.</summary>
    Switch,
    /// <summary>Group = headquarters: who is made there goes to X, Z. What = the building's <see cref="BuildingNow.Number"/> + 1 that they go to (0: the ground at X, Z).</summary>
    Rally,
    /// <summary>Group = Engineers: mend the building What, or (-1) whatever is nearest to X, Z. v0.3.2 (v032-workers, G24): Dir 1, the Mend box: every hurt building of ours whose
    /// middle lies in the box X, Z to ToX, ToZ, one after another; What = this team's place k among the n teams of the order, as k + 1000 * n.</summary>
    Mend,

    // ---- Bands: squads of one kind that fight as one. Given in battles and wars alike; the rules take them before the war-only orders above. Ignored for now (the bands track fills them in).
    /// <summary>Group = the band's head; What = the squad that joins it.</summary>
    Join,
    /// <summary>Group = any member: the whole band falls apart into its squads.</summary>
    Part,

    // ---- Build 4
    /// <summary>The research queue (a war only): What = the research's make number (<see cref="MakeInfo.Number"/>). X = 0: add it at the end of the queue, 1: move it to
    /// the front, -1: take it out of the queue. Group is not used.</summary>
    Research,

    // ---- Build 5 (C0). Until the tracks named fill them, the rules ignore them (Detach answers "Not built yet"). Mend (above) is kept as it was.
    /// <summary>Loose men split off as a new squad (select W1): one order a man, Group = his body Id, What = the Ctrl number (0: none); then Group = -1 with the same What ends it.
    /// The new squads are told by <see cref="ICommanded.CopyMade"/>, refusals by <see cref="ICommanded.DetachWhy"/>.</summary>
    Detach,
    /// <summary>Group = Engineers (or a Plough): repair the vehicle (body Id) What, or (-1) the nearest hurt one to X, Z (builders W2, place-rules W3's hammer).</summary>
    Repair,
    /// <summary>Smart Deconstruct (place-rules W3): the box X, Z to ToX, ToZ; the rules decide from the start point what goes (empty ground: everything of ours in the box, never the ship; else that kind only, e.g. trench lines); Group = a building's Number marks just that one.</summary>
    Deconstruct,
    /// <summary>The Sower's fire mission (sower W3): a full salvo on X, Z, or walked along the line X, Z to ToX, ToZ. What = rockets (0: all it has).</summary>
    FireMission,

    // ---- v0.1.2 (C0). Until the track named fills each, the rules refuse it silently (nothing happens). Entrench, Stance, Fetch, Unload, Give and Share are routed as the
    // B6b critic says (through Walks / GiveMan / TakeBack, never the war-only shortcut), so a lone man or a squad can take them.
    /// <summary>entrench W2: the group digs in where it stands, in the shape of its last formation (IWar.CanEntrench says first whether it can). A lone man digs a foxhole.</summary>
    Entrench,
    /// <summary>entrench W2: the group's stance: What 0 stand, 1 crouch, 2 prone.</summary>
    Stance,
    /// <summary>crates W2: Group = a squad: fetch a crate from the store or crate What (its Number); X = the kinds it takes, a bit each (1 laser cartridges, 2 shells, 4 rockets).</summary>
    Fetch,
    /// <summary>crates W2 and drive W3: Group = a squad carrying a crate: set it down at X, Z. Group = a transport (its group): everyone gets out.</summary>
    Unload,
    /// <summary>crates W2: Group = a crate (its Number): What = the kinds it takes in, a bit each.</summary>
    Takes,
    /// <summary>ui-build W4: Group = an unstarted outline (its Number): turned a quarter (What 1) or back (What -1).</summary>
    Turn,
    /// <summary>ui-build W4: the box X, Z to ToX, ToZ: Deconstruct marks taken off what lies in it (undo).</summary>
    Unmark,
    /// <summary>drive W3: Group = a vehicle (its group): back up to X, Z.</summary>
    Reverse,
    /// <summary>artillery W2 (War/BattleSim.War.Tow.cs): PackUp, SetUp: Group = the battery (howitzers or mortars), What = one gun's place + 1, or 0: every gun of it; pack the gun up to be
    /// dragged or towed, or set it up again where it stands. Tow: Group = a vehicle's squad (or -1 and Man = a transport's body Id), What = the gun's place + 1, or 0: the packed gun nearest X, Z.
    /// A Move to the battery drags its packed guns there.</summary>
    PackUp, SetUp, Tow,
    /// <summary>defences W3: Group = a spotlight (its Number): point it at X, Z; sweep between X, Z and ToX, ToZ.</summary>
    Point, Sweep,
    /// <summary>sergeant W5: Group = a man's body Id: give What (an item) to Man; Share: the squad shares out its kit.</summary>
    Give, Share,
    /// <summary>v0.1.2 (rtsui; B13 gap 17): Group = a squad (a band: each member): its queued order What (0 the first waiting, -1 the last) is moved to X, Z, or with X NaN struck
    /// out. A drawn line moves as a whole. Not part of the battle's number (orders on the queue change no rule).</summary>
    Waypoint,

    // ---- v0.2.1 (playable bugs; E:/Dirtside-data/v021-prep/00-design.md). Only in a war played as the bugs; v021-bugsim answers them, anything else ignores them.
    /// <summary>Group = a nest: grow What Psybugs for it (1 when What is 0) at the nearest standing place of the Hive; each walks to the nest and joins it there.</summary>
    Psybug,
    /// <summary>Group = a nest: it walks to the ore field at X, Z (one the bugs have found) and founds a colony there: its burrow and its psy tower rise when it arrives.</summary>
    Found,
    /// <summary>Group = a nest with a free Tunnel bug, or -1: the free Tunnel bug nearest X, Z. It goes under at X, Z (or at the lone bug hole What, its Number; -1 none) and comes up towards ToX, ToZ.</summary>
    Dig,
    /// <summary>The lesson What (its place in hive.json "lessons") is picked: its points are paid now and it is learnt its settle seconds later. Group is not used (-1).</summary>
    Learn,
    /// <summary>v0.3.1 (contract; v031-medbug): Group = a nest: grow What Medbugs (the bugs' Chrism; 1 when What is 0) for it at the nearest standing place of the Hive; each walks to the
    /// nest and joins it there. The bugs' order only (refused for the ship's side).</summary>
    Chrism,

    // ---- v0.3.2 (contract, E:/Dirtside-data/v032-prep/contract.md). Appended in this order; until the track named fills each, the rules ignore it (nothing happens).
    /// <summary>v032-workers (G02): labourers sent by hand. Group = a block of body slots (slot &gt;&gt; 5, 0..2047); Man = a 32-bit mask of the slots in that block (bit = slot &amp; 31;
    /// -1 all 32). The window finds a body's slot as Id &amp; 0xFFFF (the war's NewId convention). Dir 0: What = a building's Number to work at, carry to, build or take down
    /// (-1: back to the automatic share); Dir 1: What = a wreck's Number to clear; Dir 2: the outline this side placed last; Dir 3: walk to X, Z and wait there.
    /// A mask because the guest may send only 20 orders a second: one right click is at most 8 orders.</summary>
    Labour,
    /// <summary>v032-workers (G02): Group = a mine, farm, furnace or works of ours (its Number); What = the labourers wanted there (0 up to its kind's crew).</summary>
    Crew,
    /// <summary>v032-field (G15): Group = our finished trench line, bunker or supply depot (its Number); What = 1 sets our side's one fall-back flag on it, 0 takes it down.</summary>
    FallFlag,
    /// <summary>v032-guns (G04): Group = a battery, a Sower's squad or a howitzer tank's squad. X, Z, ToX, ToZ = where the shells fall (as Fire). The guns lay onto it and wait; they fire
    /// only when a bug one of ours sees crosses the trip line. What = -1 lifts the battery's Hold (the human computer player's way to end it). Force = given with ours inside (accepted).</summary>
    FireHold,
    /// <summary>v032-guns (G04): Group = a battery. X, Z, ToX, ToZ = the front of a walking barrage; What = its steps (1 .. weapons.json walk.most); it always walks away from the guns.
    /// Force = given with ours inside (accepted).</summary>
    FireWalk,
    /// <summary>v032-guns (G21): Group = an Ox's squad; What = the shell kind it loads: 0 the crew's choice, 1 piercing, 2 blast, 3 smoke.</summary>
    Shell,
    /// <summary>v032-orbit (G01): a call from orbit. Group -1, Man -1; What = the call (its place in war.json "calls"); X, Z = where the stroke began, ToX, ToZ = where it ended
    /// (the same point for a click). The ship's order only.</summary>
    Call,
    /// <summary>v032-bugs (G05): Group = a nest: one of its Psybugs summons where it stands; the nearest household at rest within reach comes up through the ground beside it.
    /// The bugs' order only (refused for the ship's side).</summary>
    Summon,

    // ---- v0.3.3 (contract, E:/Dirtside-data/v033-prep/contract.md). Appended in this order; until the track named fills each, the rules ignore it (nothing happens).
    /// <summary>v033-pit (H06): Group = a nest: grow What Lychs (1 when What is 0, at most hive.json bugPlayer.lychsAtOnce) for it at the nearest standing place of the Hive; each walks
    /// to the nest's burrow mouth. The bugs' order only (refused for the ship's side).</summary>
    Lych,
    /// <summary>v033-pit (H06): Group = a nest: its nearest free Lych goes to lie in wait under X, Z. The bugs' order only.</summary>
    Pit,
    /// <summary>v033-ages (H02): the bug player grows the Hive's next work (Turning place, Hearth, Moulting hall). Group -1, Man -1; What = the work's building kind
    /// (<see cref="BuildingInfo.Number"/>); X, Z, ToX, ToZ as a Build (ToX, ToZ: a point it faces). The bugs' order only.</summary>
    Grow,

    // ---- v0.3.5 (contract, E:/Dirtside-data/v035-prep/contract.md). Appended in this order; until the track named fills each, the rules ignore it (nothing happens).
    /// <summary>v035-orders (C10): Group = a squad of ours; X, Z = the spot. Its able riflemen, leader and machine gunner fire at that spot for war.json fireHere.seconds (the Suppress
    /// code); any move ends it. A squad order (Battle/BattleSim.Orders.cs keeps it out of the war orders). Not queued (Then has no meaning).</summary>
    FireAt,
    /// <summary>v035-orders (C11): Group = a Sky gun or Gun nest of ours (its Number) whose crew is all gone: a new crew is raised at the ship and walks to it.</summary>
    Recrew,
    /// <summary>v035-raid (C17): Group = a squad of ours; What = a bug Warren's Number. The squad clears it, and its first man in takes one young alive in a cradle. A war order (GiveWar).</summary>
    TakeAlive,

    // ---- v0.3.9 (contract two). Appended; until the track named fills it, the rules ignore it (nothing happens).
    /// <summary>v039-medics (N5): Group = a Medic team of ours; Man = a man of ours who is hurt: they go and treat him. A war order (GiveWar).</summary>
    Tend,

    // ---- v0.3.10 (contract). Appended; until the track named fills it, the rules ignore it (nothing happens). War orders of the ship's (GiveWar).
    /// <summary>v0310-strip: an airstrip drawn from X, Z (its home end) to ToX, ToZ. What = -1: a new one; else the Number of the strip that is made longer, to ToX, ToZ.</summary>
    StripDraw,
    /// <summary>v0310-craft: What = a <see cref="CraftJob"/>; Group = the Number of an aircraft of ours (<see cref="CraftJob.KeepUp"/>: of a strip); Dir = the load (<see cref="CraftLoad"/>) or how
    /// many to keep up; X, Z, ToX, ToZ: the circle's middle, or the two ends of a route.</summary>
    CraftDo,
    /// <summary>v0310-asks: what a sergeant asked for is sent. Group = the request's Number (<see cref="AskNow.Number"/>), Dir = another load than he asks for (0: his).</summary>
    AskSend,
}

/// <summary>v0.3.10: what a <see cref="OrderKind.CraftDo"/> tells an aircraft (its What).</summary>
public enum CraftJob { ComeHome, FixLoad, KeepUp, MoveCircle, MoveRoute, MedicsOut }

public enum FireSize { Short, Full, UntilTold }

/// <summary>How a squad stands when nothing better offers: cover near each man's place always wins.</summary>
public enum Formation : byte { Line, Loose, Column, Wedge, Ring }

/// <summary>One order for one group. Orders are part of the battle: same seed and same orders at the same ticks, same battle.</summary>
/// <param name="Shape">How they stand there, and walk there while nobody shoots.</param>
/// <param name="Then">True: after what they have been told already (Shift). False: instead of it.</param>
/// <param name="Dir">Build only: which way a grid thing faces, 0..3 (0 = +Z, then a quarter turn each towards +X), turned with R while its ghost is in hand.</param>
/// <param name="Force">Build 5 (item 29, double right-click; men W2): no seeking cover, no breaking off, no going to ground until they arrive. Broken men still run.</param>
/// <param name="Man">v0.1.1 (A3.1, select W2): one man of the group, by body Id, takes the order alone and stays in his squad; -1: the whole group. A man alone takes Move, Attack,
/// Patrol, Follow (he walks to them), Hold, Stop, Back, Face and HoldFire; any other kind goes to his whole group. The next order to his whole squad brings him back into it.</param>
public readonly record struct Order(OrderKind Kind, int Group, float X = 0, float Z = 0, float ToX = 0, float ToZ = 0, int What = 0, Formation Shape = Formation.Line, bool Then = false, byte Dir = 0, bool Force = false, int Man = -1);

/// <summary>Engineers: a squad that builds. It takes every order a squad takes.</summary>
public enum GroupKind : byte { Squad, Howitzers, Mortars, Household, Engineers,
    /// <summary>A gun truck: a truck with a gun and its crew. It takes every order a squad takes and is driven like a truck.</summary>
    Vehicle,
    /// <summary>A Plough: the Engineers' digging machine. It digs trenches and builds in the rear by itself.</summary>
    Plough,
    /// <summary>v0.3.9 (contract two; v039-medics): a Medic team. It takes every order a squad takes, and looks after the wounded by itself.</summary>
    Medics }

/// <summary>v0.3.9 (contract two; v039-signs, G1): the one word over a squad while it is selected, None when it is well.</summary>
public enum SquadStatus : byte { None, UnderFire, Wounded, Pinned, Broken, Routed }

/// <summary>A group at a glance, for the player's eye and hand. Ammo, Nerve: 0..1. Skill: 0 green .. 1 veterans. Officer: one is with them or near. Opens: metres from which they shoot by themselves.
/// Suspended: hold fire is on but off while an attack order lasts. Queued: orders waiting after this one (<see cref="ICommanded.CopyQueue"/>).
/// Squads: how many squads fight as this group (a band; 1 alone). Level: veterancy of its able men, 0..3, rounded. ToNext: 0..1 of the way to the next level. Kits: a bit for each kit kind
/// (<see cref="KitInfo.Number"/>) its men carry. Aide: 0 the player's own; 1 Defend, 2 Advance under the AI commander. Asleep: men lying gassed.
/// Team (v0.1.1, owed-rules): an Engineers team's number in this war, 1 for the first raised; kept by the rules and saved. 0: not a team.
/// v0.1.2 (C0): Carrying: the squad carries a crate now (crates W2; the panel lights Unload). Stance: as set, 0 stand, 1 crouch, 2 prone (entrench W2). HoldFire: Hold fire was given and lasts
/// through moves (entrench W2; HoldsFire says whether they hold their fire this moment).</summary>
public readonly record struct GroupInfo(int Number, Side Side, GroupKind Kind, float X, float Z, float ToX, float ToZ, int Able, int Full, float Ammo, float Nerve, bool Player, string Doing, float Skill = 0, bool Officer = false, bool HoldsFire = false, float Opens = 0, bool Suspended = false, int Queued = 0,
    int Squads = 1, int Level = 0, float ToNext = 0, uint Kits = 0, byte Aide = 0, int Asleep = 0, int Team = 0,
    bool Carrying = false, byte Stance = 0, bool HoldFire = false, // v0.1.2 (C0)
    int Packed = 0, // v0.1.2 (artillery W2): guns of a battery out of their pits (packed up, dragged, towed): a Move to the battery drags them
    bool Flight = false, // v0.3.3 (contract; v033-bomber): a household of the Hive raised as a flight of Mourners (its panel is the Flight panel)
    float FireX = float.NaN, float FireZ = float.NaN, // v0.3.5 (contract; v035-orders, C10): where the squad fires here now (NaN: it doesn't)
    bool Idle = false, /* v0.3.9 (contract two; v039-signs) */ SquadStatus Status = SquadStatus.None, /* v0.3.10 (contract): the Number of the aircraft the squad is in, -1 none */ int Craft = -1); // v0.3.6 (contract): idle now. Squads, vehicles and Engineers: Holding or Ready with nothing queued (filled by the contract); a household: the person's, with nothing left to do (v036-bughand, where told)

/// <summary>How well a place hides a man: in the open, behind low cover, behind high cover.</summary>
public enum CoverLevel : byte { Open, Low, High }

/// <summary>Where one man would stand if an order were given now: for the ghosts. Cover: 0 in the open .. 1 hidden. Act: how he would stand (<see cref="Act.Aim"/>, <see cref="Act.TakeCover"/>). Trench: in one.
/// Level: the cover as the player sees it.</summary>
public readonly record struct PostGuess(int Body, float X, float Z, float Yaw, float Cover, Act Act, bool Trench, CoverLevel Level = CoverLevel.Open);

/// <summary>Whether a group could go into what stands at a point (a bunker or a truck) if told now. Fit: how many of its men there is room for. Why: when it can't, in a few words. Truck: it is a truck.
/// v0.1.2 (C0; rooms W4): Rooms, Windows: the rooms and windows of the building it would go into (0: none, or not a building with rooms).
/// v0.3.10 (v0310-hand, for the medics' lifter, issue 83): Craft: the answer is about our aircraft with this Number (0: it isn't about one); Can: a Medic team goes aboard.</summary>
public readonly record struct EnterGuess(bool Can, int Fit, string Why, bool Truck = false, int Rooms = 0, int Windows = 0, int Craft = 0);

/// <summary>What the player would get from a fire order given now. Seconds until the first salvo lands, how loose it will be, how many of ours are inside.
/// v0.1.2 (C0; artillery W2, B8 critic 4): Mark: the patch every shell lands in (<see cref="LandMark"/>); Danger: the reach (m) round it in which our men are in danger (the halo).
/// v0.3.2 (contract; v032-guns, G04): Steps: the steps a Walk could really make (capped by reach and walk.most); EndX, EndZ: where its last step lands. 0 for any other order.</summary>
public readonly record struct FireGuess(bool Can, string Why, float Seconds, float Spread, int Shells, int Left, int Enemies, int Ours, bool Seen, float Deep, float Wide, LandMark Mark = default, float Danger = 0,
    int Steps = 0, float EndX = 0, float EndZ = 0);

/// <summary>What a battery is doing with its order. Lands: seconds until the next salvo bursts, out of Of. Left: salvos still to come (-1: until told). Seen: somebody watches the place.
/// v0.1.2 (C0; artillery W2): Mark: the patch of the salvo now in the air.
/// v0.3.2 (contract; v032-guns, G04), each 0 for a plain Field: Mode 0 Field, 1 Hold, 2 Walk; Laid: a Hold laid and waiting (no shell spent); Waiting: held back because ours stand inside;
/// TripX, TripZ to TripToX, TripToZ: a Hold's trip line; Step of Steps: a Walk's step now; EndX, EndZ: where its last step lands.</summary>
public readonly record struct FireNow(bool Busy, bool Smoke, bool Seen, float X, float Z, float ToX, float ToZ, float Deep, float Lands, float Of, int Left, LandMark Mark = default,
    byte Mode = 0, bool Laid = false, bool Waiting = false, float TripX = 0, float TripZ = 0, float TripToX = 0, float TripToZ = 0, int Step = 0, int Steps = 0, float EndX = 0, float EndZ = 0);

/// <summary>v0.1.2 (C0; artillery W2, B8 1): the shape of a landing patch. Disc: a circle Wide across; Block: a rectangle Wide across and Deep along; Oval: an ellipse Wide across and Deep along;
/// Walk: a salvo walked along a line, Deep long and Wide across (a rounded strip).</summary>
public enum MarkShape : byte { Disc, Block, Oval, Walk }

/// <summary>v0.1.2 (C0; artillery W2, B8 1): one landing patch, owned by the rules: middle, the way along (unit), its width across and depth along, and how far it grows by misses (m).
/// <see cref="Holds"/> is the one test the rules' counting and the picture's halos share, so they never disagree.</summary>
public readonly record struct LandMark(Vector2 Mid, Vector2 Along, float Wide, float Deep, float Grow, MarkShape Shape)
{
    /// <summary>Whether the point lies in the patch grown by extra metres. Disc: within Wide/2 + Grow + extra of the middle; Block: within Grow + extra of the rectangle (rounded corners);
    /// Oval: inside the ellipse of half axes Wide/2 + extra across and Deep/2 + extra along; Walk: within Wide/2 + Grow + extra of the line Deep long through the middle. Pure.</summary>
    public bool Holds(Vector2 point, float extra = 0)
    {
        var a = Along.LengthSquared() > 1e-8f ? Vector2.Normalize(Along) : new Vector2(0, 1); var d = point - Mid; float along = Vector2.Dot(d, a), across = a.X * d.Y - a.Y * d.X;
        float hw = MathF.Max(0, Wide / 2), hd = MathF.Max(0, Deep / 2), g = MathF.Max(0, Grow) + extra;
        switch (Shape)
        {
            case MarkShape.Disc: return d.LengthSquared() <= (hw + g) * (hw + g);
            case MarkShape.Block: { float u = MathF.Max(0, MathF.Abs(across) - hw), v = MathF.Max(0, MathF.Abs(along) - hd); return u * u + v * v <= g * g; }
            case MarkShape.Oval: { float rx = hw + extra, ry = hd + extra; if (rx <= 0 || ry <= 0) return false; return across * across / (rx * rx) + along * along / (ry * ry) <= 1; }
            default: { var t = Math.Clamp(along, -hd, hd); var u = across; var v = along - t; var r = hw + g; return u * u + v * v <= r * r; }
        }
    }
}

/// <summary>What the player's hands do to the one body he drives by hand (Build 4, direct control), sent once a frame while he drives it.</summary>
/// <param name="Body">The body's Id; -1 lets go (back to commanding).</param>
/// <param name="Move">W A S D: x right, y forward, each -1..1, against the body's (or hull's) own facing.</param>
/// <param name="Yaw">Where he looks: radians, as <see cref="BodyView.Yaw"/>.</param>
/// <param name="Pitch">Radians up (+) or down (-).</param>
/// <param name="AimX">The ground point aimed at (the howitzer tank's aim view, and where the cursor is in the shoulder and aim views).</param>
/// <param name="View">1 first person (a vehicle: the gunner's sight), 2 over the shoulder (a vehicle: the chase camera), 3 the howitzer tank's top-down aim view.</param>
/// <param name="Craft">v0.3.10 (v0310-cover): the Number of the aircraft whose gun he holds, 0 none: Body is then -1. A field of its own, as a body's Id can be the same number.</param>
public readonly record struct Steer(int Body, System.Numerics.Vector2 Move, float Yaw, float Pitch, SteerKeys Keys, float AimX, float AimZ, byte View, int Craft = 0);

/// <summary>The keys held while driving a body by hand (<see cref="Steer"/>).</summary>
[Flags]
public enum SteerKeys : ushort { None = 0, Fire = 1, Scope = 2, Sprint = 4, Crouch = 8, Prone = 16, Reload = 32, NextWeapon = 64, Grenade = 128, Vault = 256,
    /// <summary>Build 5: crouch pressed while sprinting: a slide (steer.json held.slide; fp W1). Sent once, on the press; until fp W1 reads it nothing changes.</summary>
    Slide = 512,
    /// <summary>Build 5: the Sower's legs up or down (Space in direct control; sower W3).</summary>
    Legs = 1024 }

/// <summary>What the driven body can do now, for the hands' sight and the panel (<see cref="ICommanded.Steering"/>). Default: nobody is driven.</summary>
/// <param name="Body">The driven body's Id, or -1.</param>
/// <param name="Able">He can be driven; when not, <paramref name="Why"/> says why it stopped in a few words (dead, asleep, carried, gone).</param>
/// <param name="Rounds">Rounds in the weapon now; Magazines: full ones left. Reload: 0..1 of the way through a reload (0 none).</param>
/// <param name="Spread">Radians of spread now (moving, firing, fear and wounds add to it).</param>
/// <param name="HullYaw">Vehicles: hull and turret facing, gun elevation (radians), speed (m/s), shells aboard; Settled: stopped long enough to fire (the howitzer tank).</param>
/// <param name="Least">The howitzer tank: the nearest and farthest it can shoot (m), where the shell would land now, its flight in seconds, whether the gun is on the
/// bearing, and a word for the panel: "Ready", "Settling", "Turning" or "Loading".</param>
/// <param name="Rockets">Build 5, the Sower (sower W3): rockets left in the rack; Legs 0 up, 1 going down, 2 down, 3 going up; RackPitch: the rack's elevation (radians); SpreadLong, SpreadWide:
/// the landing ellipse's half-axes (m) along and across the flight; Rippling: a salvo is leaving now. Its word ("Settling", "Ready", "Turning", "Loading") is <paramref name="Word"/>.</param>
/// <param name="KickPitch">Build 5 (fp W1): the recoil on the driven man's aim now (radians up; KickYaw to his left): the rules fire along the hands' aim plus this, and it comes back.
/// Slide: the share of a slide still to go (0 none). Tube (v0.1.8 ui, item 18): the driven launcher has his tube up; Rounds is then his rockets and Word stays his stance.</param>
/// <param name="Mode">v0.3.2 (contract; v032-guns, G06): 0 as before, 1 a gun pit taken by hand (the howitzer tank's aim view), 2 a machine gun nest (a bunker's slit, or a gunner's
/// gun set on a trench's lip). Smoke: the pit's next shell is smoke. ArcMid, ArcHalf: the nest's arc (radians, as Yaw). EyeX, EyeY, EyeZ: the slit or the lip (Y above sea level, as the
/// ground). ShellKind, Loaded (G21, the Ox): the kind wanted (0 the crew's choice, 1 piercing, 2 blast, 3 smoke) and the kind in the breech.
/// v0.3.4 (contract): Mode 3 a sky mount (v034-sky's Sky gun, v034-thatch's Thatch): TurretYaw, TurretPitch the mount, Least the lowest it lays (radians), Reach (m), Shells the rounds
/// ready, Fuze the range (m) the next round bursts at (v034-thatch, v034-sky).</param>
public readonly record struct SteerNow(int Body = -1, bool Able = false, string Why = "", int Rounds = 0, int Magazines = 0, float Reload = 0, float Spread = 0,
    float HullYaw = 0, float TurretYaw = 0, float TurretPitch = 0, float Speed = 0, int Shells = 0, bool Settled = false,
    float Least = 0, float Reach = 0, float LandX = 0, float LandZ = 0, float Flight = 0, bool OnBearing = false, string Word = "",
    int Rockets = 0, byte Legs = 0, float RackPitch = 0, float SpreadLong = 0, float SpreadWide = 0, bool Rippling = false,
    float KickPitch = 0, float KickYaw = 0, float Slide = 0, bool Tube = false,
    byte Mode = 0, bool Smoke = false, float ArcMid = 0, float ArcHalf = 0, float EyeX = 0, float EyeY = 0, float EyeZ = 0, byte ShellKind = 0, byte Loaded = 0, /* v0.3.4 (contract) */ float Fuze = 0, /* v0.3.10 (v0310-cover): the aircraft whose gun is in hand (its Number, 0 none): Mode 4, Body -1 */ int Craft = 0)
{
    public static SteerNow Nobody => new(-1);
}

/// <summary>Build 5 (item 24, the profile cards; select W1): one man as his card shows him. Role and Slot as <see cref="BodyView.Role"/> and Slot; Level 0..3 and ToNext 0..1 (veterancy, his rank);
/// Health 0..1; Rounds and Mags of his weapon; Kit: a bit for each kit kind he carries; Officer: he is one; Where as <see cref="BodyView.Where"/>; Group: his squad; Heavy: a heavy wound;
/// Broken: running in panic (not controllable). Ammo: 0..1, rounds and magazines out of a full load (select W1).</summary>
public readonly record struct ManInfo(byte Role, byte Slot, byte Level, float ToNext, float Health, int Rounds, int Mags, int Grenades, uint Kit, bool Officer, byte Where, int Group, bool Heavy = false, bool Broken = false, float Ammo = 1,
    /* v0.3.9 (contract two): v039-temper's rank earned (0 none) and temper (0 not given yet); v039-medics' marks */ byte Rank = 0, byte Temper = 0, BodyMarks Marks = BodyMarks.None);

/// <summary>v0.3.9 (contract two; v039-think, N3): what one body has in mind, asked for only while somebody looks at it (<see cref="ICommanded.CopyThought"/>); never sent every frame.
/// Body: its Id; Group: its group, -1 none. Told: the order its group has, HasOrder false: none; ByHand: a person gave it. What, Because: its last choice and the reason, as codes stored
/// where the choice was made. X, Z: where it means to go or aim (NaN nowhere). Target: the body it is after, Follows: the body it follows, -1 none. Nerve: 0..1.
/// Reached: a bug that a nest or a Psybug reaches (true for anybody else).</summary>
public readonly record struct ThoughtNow(int Body, int Group, bool HasOrder, OrderKind Told, bool ByHand, Battle.Choice What, Battle.Why Because, float X = float.NaN, float Z = float.NaN,
    int Target = -1, int Follows = -1, float Nerve = 1, bool Reached = true);

/// <summary>A battle somebody can command. Everything here is called between steps, from one thread.</summary>
public interface ICommanded : ISim
{
    void Give(in Order order);
    int CopyGroups(Span<GroupInfo> into);
    /// <summary>The group a body belongs to, or -1.</summary>
    int GroupOf(int body);
    FireGuess Guess(in Order fire);
    /// <summary>Where the first shells of such an order should fall, one for each gun, and the block they fill (it may have been drawn to a crowd close by).</summary>
    int CopyStakes(in Order fire, Span<System.Numerics.Vector2> into, out FireNow block) { block = default; return 0; }
    /// <summary>What a battery's order has come to.</summary>
    FireNow Firing(int group) => default;
    /// <summary>The very places the men of a squad would take if this order (Move, Attack) were given now. Asking changes nothing.</summary>
    int CopyPosts(in Order go, Span<PostGuess> into) => 0;
    /// <summary>The same for several squads at once, side by side and never two men in one hole: one order for each squad, all with the same line and shape. Their men follow one another in the answer, in the order of the orders.</summary>
    int CopyPosts(ReadOnlySpan<Order> go, Span<PostGuess> into) { var n = 0; foreach (var o in go) n += CopyPosts(o, into[n..]); return n; }
    /// <summary>What a group has been told to do after this, for the lines of a queue on the ground.</summary>
    int CopyQueue(int group, Span<Order> into) => 0;
    /// <summary>Where the men of a moving squad will stand when they get there (the ghosts of an order already given).</summary>
    int CopyGoing(int group, Span<PostGuess> into) => 0;
    /// <summary>Whether this group could go into what stands at X, Z (Move or Attack with What = 2). Asking changes nothing.</summary>
    EnterGuess CanEnter(int group, float x, float z) => new(false, 0, "");
    /// <summary>The groups fighting as one band with this one, itself included; 0 if it stands alone.</summary>
    int CopyBand(int group, Span<int> into) => 0;
    /// <summary>v0.1.2 (squads W4): many squads, one click. One order for each group (as the player sees them) for a plain click with them all in hand: side by side across the way
    /// they go, each as wide as its men stand, all in the chosen formation (v0.1.3: one line, one column or one ring; never rows), each on its own side. Returns how many orders; give them as they are. Asking changes nothing.</summary>
    int LineUp(ReadOnlySpan<int> groups, in Order click, Span<Order> into) { var n = 0; foreach (var g in groups) if (n < into.Length) into[n++] = click with { Group = g }; return n; }
    /// <summary>v0.1.2 (squads W4): whether these groups may join. Null: they may; otherwise the words why not (v0.1.3: too many men is no reason; see CopyJoined).</summary>
    string? JoinRefused(ReadOnlySpan<int> groups) => null;
    /// <summary>v0.1.3 (orders, #41): the bands the last joins made or filled (their heads): past squads.most men, joins given together make as many full bands as they can and one with the rest.</summary>
    int CopyJoined(Span<int> into) => 0;
    /// <summary>Build 4: the player drives one body by hand (<see cref="Sim.Steer"/>). Body -1 lets go. Default: nothing happens.</summary>
    void Steer(in Steer steer) { }
    /// <summary>Build 4: what the driven body can do now. Default: nobody is driven.</summary>
    SteerNow Steering() => SteerNow.Nobody;

    // ---- Build 5 (C0; select W1 fills them)
    /// <summary>One man for his profile card, by body Id. False: no such man.</summary>
    bool CopyMan(int body, out ManInfo man) { man = default; return false; }
    /// <summary>The squads the last <see cref="OrderKind.Detach"/> made (their group numbers), so the hands select them and keep them as a Ctrl group.</summary>
    int CopyMade(Span<int> into) => 0;
    /// <summary>Why the last Detach left men out or refused, in a few words ("": it didn't).</summary>
    string DetachWhy => "";

    // ---- v0.1.1 (select W2)
    /// <summary>Whether this man (body Id) holds fire now: told so alone (<see cref="Order.Man"/>), or with his squad. Default: no.</summary>
    bool ManHoldsFire(int body) => false;
    /// <summary>v0.3.9 (contract two; v039-think): what this body has in mind now, by its Id. False: nobody there, or nothing known. Asking changes nothing.</summary>
    bool CopyThought(int body, out ThoughtNow thought) { thought = default; return false; }
}
