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
    /// <summary>Group = building. What = 1: before all others, for Engineers, for trucks. Only one thing of a side is first. 0: no longer.</summary>
    First,
    /// <summary>Group = headquarters: make What (<see cref="MakeInfo.Number"/>), after what waits already. For Fill a squad, X = the chosen squad's group number + 1 (0: the thinnest squad).
    /// At a fitting hall: What = the kit (<see cref="KitInfo.Number"/>), X = the squad's group number + 1.</summary>
    Make,
    /// <summary>Group = headquarters: the What-th thing waiting is struck out, and paid back.</summary>
    Unmake,
    /// <summary>Group = works: make What (<see cref="RecipeInfo.Number"/>) from now on; -1: stand still.</summary>
    Switch,
    /// <summary>Group = headquarters: who is made there goes to X, Z. What = the building's <see cref="BuildingNow.Number"/> + 1 that they go to (0: the ground at X, Z).</summary>
    Rally,
    /// <summary>Group = building: trucks keep What percent of its room filled, 0 to 100.</summary>
    Want,
    /// <summary>Group = Engineers: mend the building What, or (-1) whatever is nearest to X, Z.</summary>
    Mend,

    // ---- Bands: squads of one kind that fight as one. Given in battles and wars alike; the rules take them before the war-only orders above. Ignored for now (the bands track fills them in).
    /// <summary>Group = the band's head; What = the squad that joins it.</summary>
    Join,
    /// <summary>Group = any member: the whole band falls apart into its squads.</summary>
    Part,
}

public enum FireSize { Short, Full, UntilTold }

/// <summary>How a squad stands when nothing better offers: cover near each man's place always wins.</summary>
public enum Formation : byte { Line, Loose, Column, Wedge, Ring }

/// <summary>One order for one group. Orders are part of the battle: same seed and same orders at the same ticks, same battle.</summary>
/// <param name="Shape">How they stand there, and walk there while nobody shoots.</param>
/// <param name="Then">True: after what they have been told already (Shift). False: instead of it.</param>
public readonly record struct Order(OrderKind Kind, int Group, float X = 0, float Z = 0, float ToX = 0, float ToZ = 0, int What = 0, Formation Shape = Formation.Line, bool Then = false);

/// <summary>Engineers: a squad that builds. It takes every order a squad takes.</summary>
public enum GroupKind : byte { Squad, Howitzers, Mortars, Household, Engineers,
    /// <summary>A gun truck: a truck with a gun and its crew. It takes every order a squad takes and is driven like a truck.</summary>
    Vehicle,
    /// <summary>A Plough: the Engineers' digging machine. It digs trenches and builds in the rear by itself.</summary>
    Plough }

/// <summary>A group at a glance, for the player's eye and hand. Ammo, Nerve: 0..1. Skill: 0 green .. 1 veterans. Officer: one is with them or near. Opens: metres from which they shoot by themselves.
/// Suspended: hold fire is on but off while an attack order lasts. Queued: orders waiting after this one (<see cref="ICommanded.CopyQueue"/>).
/// Squads: how many squads fight as this group (a band; 1 alone). Level: veterancy of its able men, 0..3, rounded. ToNext: 0..1 of the way to the next level. Kits: a bit for each kit kind
/// (<see cref="KitInfo.Number"/>) its men carry. Aide: 0 the player's own; 1 Defend, 2 Advance under the AI commander. Asleep: men lying gassed.</summary>
public readonly record struct GroupInfo(int Number, Side Side, GroupKind Kind, float X, float Z, float ToX, float ToZ, int Able, int Full, float Ammo, float Nerve, bool Player, string Doing, float Skill = 0, bool Officer = false, bool HoldsFire = false, float Opens = 0, bool Suspended = false, int Queued = 0,
    int Squads = 1, int Level = 0, float ToNext = 0, uint Kits = 0, byte Aide = 0, int Asleep = 0);

/// <summary>How well a place hides a man: in the open, behind low cover, behind high cover.</summary>
public enum CoverLevel : byte { Open, Low, High }

/// <summary>Where one man would stand if an order were given now: for the ghosts. Cover: 0 in the open .. 1 hidden. Act: how he would stand (<see cref="Act.Aim"/>, <see cref="Act.TakeCover"/>). Trench: in one.
/// Level: the cover as the player sees it.</summary>
public readonly record struct PostGuess(int Body, float X, float Z, float Yaw, float Cover, Act Act, bool Trench, CoverLevel Level = CoverLevel.Open);

/// <summary>Whether a group could go into what stands at a point (a bunker or a truck) if told now. Fit: how many of its men there is room for. Why: when it can't, in a few words. Truck: it is a truck.</summary>
public readonly record struct EnterGuess(bool Can, int Fit, string Why, bool Truck = false);

/// <summary>What the player would get from a fire order given now. Seconds until the first salvo lands, how loose it will be, how many of ours are inside.</summary>
public readonly record struct FireGuess(bool Can, string Why, float Seconds, float Spread, int Shells, int Left, int Enemies, int Ours, bool Seen, float Deep, float Wide);

/// <summary>What a battery is doing with its order. Lands: seconds until the next salvo bursts, out of Of. Left: salvos still to come (-1: until told). Seen: somebody watches the place.</summary>
public readonly record struct FireNow(bool Busy, bool Smoke, bool Seen, float X, float Z, float ToX, float ToZ, float Deep, float Lands, float Of, int Left);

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
}
