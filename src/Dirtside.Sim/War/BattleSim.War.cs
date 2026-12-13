using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>One building, of either side. A fallen one stays as a ruin: it does nothing, stops nobody, and can be mended.</summary>
[Save.Dropped("RPart"), Save.Dropped("RPaid")] // v0.3.2 (v032-workers, G20): the research line's progress moved to WarState, by research
internal sealed class Structure
{
    /// <summary>Slot: its place in <see cref="WarState.Buildings"/>. Number: what the player and the picture call it, never given twice. Kind: its place in <see cref="BattleData.Buildings"/>.</summary>
    public int Slot, Number, Kind, Version; public Side Side; public float X, Z, Yaw, Built, Hp, Busy; public bool Ruin, Known;
    /// <summary>By <see cref="Good"/>: what is there, what carriers bring, what carriers will fetch.</summary>
    public readonly int[] Has = new int[WarState.Goods], Coming = new int[WarState.Goods], Going = new int[WarState.Goods];
    /// <summary>Patch: the ore it digs, or -1. Recipe: what it makes, or -1. Work: 0..1 of the next piece. Crew: workers there now. Tube: its gun, or -1.</summary>
    public int Patch = -1, Recipe = -1, Crew, Tube = -1; public float Work, RallyX, RallyZ; public int HurtAt = -100000;
    /// <summary>A headquarters' list of things to make (<see cref="BattleData.Makes"/>), and how much of the first is done.</summary>
    public readonly List<int> Queue = new(64); public float Part; public bool Paid;
    /// <summary>Beside <see cref="Queue"/>, one for each: at a fitting hall, the squad a kit is for; at the ship always -1 (Build 5: Fill a squad is gone).</summary>
    public readonly List<int> For = new(64);
    /// <summary>Why it stands still, for the player. "": it doesn't.</summary>
    public string Why = "";
    // ---- build (BattleSim.War.Build.cs). Long: a bank or trench line this many metres long through X, Z along Yaw; Laid: metres of it dug so far. Hands: men's ticks of work since the last count.
    // Mended: team-seconds of mending since iron was last paid. v0.3.2 (v032-workers, G20): the research line's progress is kept by research in WarState.ResearchPart/Paid.
    public float Long, Laid, Hands, Mended;
    // ---- Build 3. RallyOn: the building (Number) those made here go to, or -1: the ground at RallyX, RallyZ. Held: men or sleepers inside now. Teams: Engineer teams working on it.
    // Machine: a Plough's work on it, as Hands is the men's. GainNow: how fast it grows, of its whole a second. Men: by place inside (bunkers, hospitals), the body in it or -1; made once from the kind's room when placed.
    public int RallyOn = -1, Held, Teams; public float Machine, GainNow; public int[]? Men;
    // ---- Build 5 (C0). Doomed: marked for Deconstruct; workers take it down (place-rules W3). Edge: finished within influence.edgeBand of the edge, so its circle is the larger
    // (place-rules W3). Waiting: an ordered ghost not yet paid, waiting for goods; Short: what it waits for (ghosts W3). RuinAt: the tick it fell (ruins fade; buildings-wire W4).
    public bool Doomed, Edge, Waiting; public Good Short; /* v0.1.1: every good it is short of, a bit each (1 << good) */ public int ShortAll; public int RuinAt = -1;
    /// <summary>Build 5 (C0; builders W2): pieces of a line (builders.lineStep metres; a foxhole is one piece): Claims holds the group number + 1 of the team digging each stretch (0: free),
    /// Dug a bit for each piece dug, in any order. Fixed, so nothing is made while the war runs.</summary>
    public readonly int[] Claims = new int[Stretches]; public ulong Dug; public const int Stretches = 64;
    /// <summary>Build 5 (builders W2, item 6): each stretch of a line (BattleSim.War.Build.cs Stretch): Got, metres dug; Put, metres of it laid in the ground (dug or heaped);
    /// Labour, men's ticks of work on it since the last count; Mach, a Plough's work on it since then (team-seconds). FromEnd: a bit for each stretch dug from its far end.
    /// Null until the line is first worked (made once, never each tick).</summary>
    public float[]? Got, Put, Labour, Mach; public ulong FromEnd;
    /// <summary>Build 5 (builders W2, items 3 and 34). Asked: placed by the player's own hand, so a team beyond builders.reach may still take it (the AI commander's are not).
    /// Fox: a foxhole of that squad (its group; -1: not a foxhole), dug only by its own men (item 33). Undo: gang-seconds of workers taking it down (Doomed).</summary>
    public bool Asked; public int Fox = -1; public float Undo;
    /// <summary>v0.1.8 (round 2, item 2): a foxhole being dug goes down, not along: how deep it is scooped so far, as a share of digIn.depth (in steps of a twentieth). Its
    /// cut, timber and all, goes in when it is finished, and the scoop is taken back then (BattleSim.War.Stretches.cs Deepen).</summary>
    public float Scoop;
    /// <summary>Build 5 (C0; fog W2): a bug building as our side last saw it: when (tick; -1 never), where, how far grown, its health, and whether it was a ruin. Drawn instead of what stands now.</summary>
    public int SeenAt = -1; public float SeenX, SeenZ, SeenBuilt, SeenHp; public bool SeenRuin;
    /// <summary>v0.1.1 (track bugrules). Burnt: it fell to flame (only a burnt bug work leaves char). Shut: a bug hole Engineers filled (gone; its tunnel, if any, falls in without a crater).</summary>
    public bool Burnt, Shut;
    // ---- v0.1.2 (C0). Each owned by the track named; until it fills them they stay as set here and change nothing. Saved with the war.
    /// <summary>bugs W1: a bug hole's other end (the hole at the far end of a Tunnel bug's burrow, by Number; -1 none).</summary>
    [Save.Starts(-1)] public int Pair = -1;
    /// <summary>crates W2: which kinds of ammo a crate takes in, a bit each (1 laser cartridges, 2 shells, 4 rockets); 7 all.</summary>
    [Save.Starts((byte)7)] public byte Takes = 7;
    /// <summary>entrench W2: the man (body Id) whose foxhole this is, or -1.</summary>
    [Save.Starts(-1)] public int FoxMan = -1;
    /// <summary>rooms W4: the squad (group number) that secured this Warren or building, or -1; the flag is hung from then on.</summary>
    [Save.Starts(-1)] public int SecuredBy = -1;
    /// <summary>economy W1: a works stood down because it holds enough of what it makes (war.json works.enough).</summary>
    public bool Enough;
    /// <summary>ui-build W4 (B13 gap 45): at the ship, the makes that repeat: each made one goes to the back of the queue again, and waits there while goods are short.</summary>
    public readonly List<int> Repeats = new(8);
    /// <summary>ui-build W4 (B13 gap 47): an outline built over one of ours in place (Improve): that building's Number, taken down when this one is finished; -1 none.</summary>
    [Save.Starts(-1)] public int Improves = -1;
    // ---- v0.3.2 (contract). Each owned by the track named; until it fills them they stay as set here and change nothing. Saved with the war.
    /// <summary>v032-workers (G02): how many fewer labourers than its kind's crew the player wants here (0: the whole crew).</summary>
    public int CrewOff;
    /// <summary>v032-orbit (G01): a weapon drop's kits: sets left by kit number (made once, when it lands), the sets packed, the squad being fitted now (-1 none) and how far (0..1).</summary>
    public int[] KitCount = []; public int KitAll; [Save.Starts(-1)] public int FitSquad = -1; public float FitPart;
    /// <summary>v0.2.1 (track v021-side): the bugs' memory of a building of ours, the mirror of Known and Seen...: BugKnown once a bug has seen it; when (tick; -1 never), how far built,
    /// its health and whether it was a ruin, as the bugs last saw it. Read only in a war played as the bugs (BattleSim.War.SideSight.cs).</summary>
    public bool BugKnown; [Save.Starts(-1)] public int BugSeenAt = -1; public float BugSeenBuilt, BugSeenHp; public bool BugSeenRuin;
    // ---- v0.3.4 (contract, E:/Dirtside-data/v034-prep/contract.md). Each owned by the track named; until it fills them they stay as set here and change nothing. Saved with the war.
    /// <summary>v034-stores (B11): Quarried, stone dug here so far; Benches, steps of its pit cut so far (the quarry's stepped pit).</summary>
    public int Quarried; public byte Benches;
    /// <summary>v034-walls (B01, B02): Out, the side of a wall line its ditch lies on (+1 or -1 of LinePoint's aside; decided once when placed); Ditch, a bit for each ditch stretch filled
    /// (by Shield bugs or a Verger); Open, a gate's leaves (0 shut .. 1 open); GateAt, the wall line (Number) a gate stands on (-1 none); Sealed, resin keeps a gate shut; Clean, team-seconds of
    /// cleaning done on it.</summary>
    [Save.Starts((sbyte)1)] public sbyte Out = 1; public ulong Ditch; public float Open; [Save.Starts(-1)] public int GateAt = -1; public bool Sealed; public float Clean;
    /// <summary>v034-sky (B03, B17): its place in the post-crew list (a Sky gun's or a Gun nest's crew), or -1.</summary>
    [Save.Starts(-1)] public int Post = -1;
    /// <summary>v034-hive (B06, B15): Housing, a warren the bugs grew as housing (it adds room to its place); Price, the share of its price paid (a regrowth on a husk pays less; Take back
    /// gives back from it); Lies, our staying ruin (or a husk) stands as a low block (cover, in the way).</summary>
    public bool Housing; [Save.Starts(1f)] public float Price = 1; public bool Lies;
    // ---- v0.3.5 (contract, E:/Dirtside-data/v035-prep/contract.md). Each owned by the track named; until it fills them they stay as set here and change nothing. Saved with the war.
    /// <summary>v035-siege (C13): Alight, seconds it has burnt (0: not burning); Beat, team-seconds of beating the fire out so far.</summary>
    public float Alight, Beat;
    /// <summary>v035-raid (C17): the tick a young's study here ends (0: none). The view's BuildingNow.Study is the seconds left.</summary>
    public int Study;
    // ---- v0.3.9 (v039-small, N1). Saved with the war.
    /// <summary>Its block stands although it is not finished: begun, it stops shots and looks, and bodies, as the finished building will (BattleSim.Rise).</summary>
    public bool Risen;
    public bool Stands => Built >= 1 && !Ruin;
}

/// <summary>Everything a war has beyond a battle. Only the thread that steps touches it, except that bodies may read it while they move.</summary>
internal sealed class WarState(WarSetup setup, Planet planet, Footing g, ILand land)
{
    public const int Goods = 13, Most = IWar.MostBuildings; /* Build 5: Good.Rockets; v0.1.1: Good.Steel; v0.1.2 (C0): Most from IWar.MostBuildings; v0.3.4 (contract): Good.Stone */ public readonly WarSetup Setup = setup; public readonly Planet Planet = planet; public readonly WayMaps Ways = new(g, land, planet.Map is { } m && m.Half == g.Half ? m.Overview : null); public readonly Squares Squares = new(g.Half); public Sight Sight = null!; /* v0.2.1 (v021-side): the bugs' own eyes, made with Sight in every war, fed only in a war played as the bugs */ public Sight BugSight = null!;
    public readonly List<Structure> Buildings = new(Most); public int NextNumber = 1000; public Structure Ship = null!, Hive = null!;
    public readonly HashSet<string> Known = [];
    public readonly PlaceView[] Shown = new PlaceView[Most + 64]; public int ShownN; /* who looks about in the next tick, and round whom the ground is made ready */ public int Look0 = -1, Look1 = -1, Look2 = -1; public readonly int[] Looked = new int[BattleSim.MostEyes]; public readonly BattleSim.Ride[] Rides = BattleSim.Ride.Many(BattleSim.TruckSlots);
    /// <summary>Awake bugs are near our people or buildings. When there was last a blow, and when something of ours was last lost.</summary>
    public bool Clash; public int FoughtAt = -100000, LostAt = -100000;
    /// <summary>The first tick on which one of ours hurt one of theirs; -1: not yet.</summary>
    public int WokenAt = -1;
    /// <summary>Grows whenever cover is made or lost (a trench dug, a bunker built or broken), so idle squads look again.</summary>
    public int CoverVersion;
    /// <summary>The AI troop commander (Build 3, item 21): what it was told, its lines, its seat. Its brain is made again from this after a load.</summary>
    public readonly AideState Aide = new();
    /// <summary>By side and goods: what went in (dug, made) and out (used) so far, and the same two minutes ago in steps of ten seconds.</summary>
    public readonly long[,] In = new long[3, Goods], Out = new long[3, Goods]; public readonly long[,,] InWas = new long[12, 3, Goods], OutWas = new long[12, 3, Goods]; public int Mark;
    /// <summary>Build 5 (C0, C11; War/BattleSim.War.Wrecks.cs): wrecks of trucks, Sowers and Ploughs that stay until cleared. Fixed: nothing is made while the war
    /// runs. WreckCount: how many are used; NextWreck: the next number given (never twice).</summary>
    public readonly Wreck[] Wrecks = new Wreck[MostWrecks]; public int WreckCount, NextWreck = 1; public const int MostWrecks = 256;
    /// <summary>v0.1.1 (owed-rules): Engineers teams raised in this war so far; the next is "Engineer team TeamsMade + 1". Saved, so numbers go on after a load.</summary>
    public int TeamsMade;
    /// <summary>v0.3.9 (v039-medics): the same for Medic teams, with their own numbers.</summary>
    public int MedicTeamsMade;
    // ---- v0.3.2 (contract). Each owned by the track named. Saved.
    /// <summary>v032-workers (G20): each research's progress (0..1) and whether its price was paid, by make number, kept when it is moved behind another. Sized to the makes on first use
    /// (an old save: empty until then).</summary>
    public float[] ResearchPart = []; public bool[] ResearchPaid = [];
    /// <summary>v032-field (G15): the building (Number) our side's one fall-back flag stands on, or -1.</summary>
    [Save.Starts(-1)] public int FallFlag = -1;
    // ---- v0.3.3 (contract). Owned by v033-ages (H02). Saved.
    /// <summary>The age step whose section is coming (its make number, -1 none); AgeStage: 0 none, 1 its spot is kept while it is researched, 2 it falls; AgeKind: the section's building kind
    /// (-1 none); AgeX, AgeZ, AgeYaw: where it stands; AgeLands: the battle second it touches down. The age itself is worked out from Known (never saved).</summary>
    [Save.Starts(-1)] public int AgeMake = -1; public byte AgeStage; [Save.Starts(-1)] public int AgeKind = -1; public float AgeX, AgeZ, AgeYaw, AgeLands;
    // ---- v0.3.5 (contract, E:/Dirtside-data/v035-prep/contract.md). Each owned by the track named. Saved.
    /// <summary>v035-bugs (C16): the war's fresh craters, a ring of MostCraters (CraterN: the next slot written; the oldest is replaced): where, how wide (m), the tick it was made
    /// (CraterAt -1: the slot is free), Mason-seconds of healing done on it, and the Masons at work on it now.</summary>
    public const int MostCraters = 64;
    public readonly float[] CraterX = new float[MostCraters], CraterZ = new float[MostCraters], CraterR = new float[MostCraters], CraterWork = new float[MostCraters];
    public readonly int[] CraterAt = Free(MostCraters); public readonly byte[] CraterMasons = new byte[MostCraters]; public int CraterN;
    /// <summary>v035-raid (C17): a study's share of research that found nothing queued at the ship; the next research takes it.</summary>
    public float StudyOwed;
    private static int[] Free(int n) { var a = new int[n]; Array.Fill(a, -1); return a; }
}

/// <summary>Build 5 (C11): one wreck that waits to be cleared. Used: the place is taken. IronBack: what clearing it gives back.</summary>
internal struct Wreck { public bool Used; public int Number; public float X, Z, Yaw; public WreckKind Kind; public int IronBack; /* v0.3.1 (contract; v031-melee): 0 on its wheels, 1 side, 2 roof */ public byte Lies;
    /// <summary>Build 5 (builders W2): Doomed: marked to be cleared (Deconstruct or the clear cursor, place-rules W3, through BattleSim.DoomWreck); workers go and clear it.
    /// Work: gang-seconds of clearing done (war.json wrecks.clearSeconds clears it).</summary>
    public bool Doomed; public float Work;
    /// <summary>v0.3.4 (contract; v034-hive, B15): Of, a ruin's shadow (Kind Ruin): the fallen building's Number + 1 (0: a plain wreck); First, the iron it held when it was made (it sinks as Biters strip it).</summary>
    public int Of, First;
    /// <summary>v0.3.10: BugSaw: the bugs have looked at it where it lies (a person who plays them is told of no other; StepBugSight, AddWreck). Fell: the tick it was made, 0 in a war saved before.</summary>
    public bool BugSaw; public long Fell; }

// The joint between the battle and the war. The battle goes on as it always did; here is what is different on a large map: who comes when, everybody's eyes and long ways, places given
// to new bodies, and the fixed order in which the war's parts are done. The parts themselves: .Supply.cs, .Build.cs, .Hive.cs, .Steady.cs. Shown in .View.cs.
public sealed partial class BattleSim
{
    private WarState? _w; private int _gangs; /* v0.3.4 (contract; v034-sky): the post crews' squads, after the gangs (0 until v034-sky raises them in MusterWar) */ private int _postSquads; private ushort[] _gen = []; internal const int TruckSlots = 80; private const int SquadSlots = MostEyes, TubeSlots = 48, WorkerSlots = 240, Gang = 40, SparePages = 2500, MostTrodden = 5000;

    /// <summary>A war from its number: the same number, setup, numbers and orders give the same war.</summary>
    public static BattleSim NewWar(ulong seed, WarSetup war, BattleData? data = null, int threads = 0)
    {
        var d = data ?? BattleData.Load(); return new BattleSim(new BattleSetup(seed, Math.Clamp(war.Bugs, 0, d.Hive.Most), 0, Planet.Field(seed, war, d), threads) { Data = d, War = war });
    }

    private void BeginWar(BattleSetup setup)
    {
        _w = new WarState(setup.War!, setup.Field.Planet ?? throw new ArgumentException("A war needs a field made by NewWar."), _g, setup.Field.Land!.Land); setup.Field.Land!.MostTrodden = MostTrodden; setup.Field.Land.Spare(SparePages);
    }

    // ---- Places for bodies. Everybody is an empty place at first; a place is given again when all of its group are dead and gone.

    private (Squad[], Tube[], Household[], Body[]) MusterWar(BattleSetup setup)
    {
        var bodies = new List<Body>(); var squads = new List<Squad>(); var tubes = new List<Tube>(); var id = 0; var size = Math.Clamp(_d.Squads.Size, 1, Math.Max(1, _d.Squads.Most)); /* v0.1.2 (squads W4): never more than squads.most */ var crew = _d.Squads.Crew; var p = _w!.Planet;
        Squad Group(int count, Order order, Trade trade)
        {
            var q = new Squad(count) { I = squads.Count, First = bodies.Count, Count = count, Leader = bodies.Count, OldLeader = bodies.Count, Order = order, Nerve = 1, Spare = true, Trade = trade, Player = true, RearX = p.ShipX, RearZ = p.ShipZ, X = p.ShipX, Z = p.ShipZ }; squads.Add(q);
            for (var m = 0; m < count; m++) { q.PostNode[m] = -1; bodies.Add(Nobody(id++, q.I, m, Side.Humans)); } return q;
        }
        for (var s = 0; s < SquadSlots; s++) Group(size, Order.Reserve, Trade.Soldiers);
        for (var t = 0; t < TubeSlots * 2; t++) tubes.Add(new Tube { Mortar = t >= TubeSlots, Missing = true, X = p.ShipX, Z = p.ShipZ, Yaw = -MathF.PI / 2, First = bodies.Count, Count = Group(crew, Order.Guns, Trade.Crew).Count });
        for (var n = 0; n < TruckSlots; n += Gang) { Group(Math.Min(Gang, TruckSlots - n), Order.Guns, Trade.Trucks); _gangs++; } for (var n = 0; n < WorkerSlots; n += Gang) { Group(Gang, Order.Guns, Trade.Workers); _gangs++; } _postSquads = 0; var posts = Math.Clamp(_d.Crews.Posts, 0, 256); var postSize = Math.Clamp(_d.Crews.PostSize, 1, 8); _posts = new Post[posts]; for (var n = 0; n < posts; n++) { var pq = Group(postSize, Order.Guns, Trade.Crew); _posts[n] = new Post { First = pq.First, Count = pq.Count }; _postSquads++; } /* v0.3.4 (v034-sky): war.json crews.posts squads of crews.postSize, after the gangs (Trade.Crew, Order.Guns): the Sky guns' and Gun nests' crews (BattleSim.War.Posts.cs) */
        var hd = _d.Household; var houses = new Household[Math.Min((_d.Hive.Most + hd.Size - 1) / hd.Size + 6 + OpeningSlots(p), (65000 - bodies.Count) / Math.Max(1, hd.Size))]; /* v0.1.1: the colonies of the landing and the watchers come on top, as many as fit (a colony with no room left has fewer nests) */ for (var h = 0; h < houses.Length; h++) { houses[h] = new Household { I = h, First = bodies.Count, Count = hd.Size, HomeX = p.HiveX, HomeZ = p.HiveZ, X = p.HiveX, Z = p.HiveZ, Plan = Plan.Leave, Spare = true, Player = true }; for (var m = 0; m < hd.Size; m++) bodies.Add(Nobody(id++, h, m, Side.Bugs)); }
        if (bodies.Count > 65000) throw new InvalidOperationException("Too many bodies for one war."); _gen = new ushort[bodies.Count]; return (squads.ToArray(), tubes.ToArray(), houses, bodies.ToArray());
    }

    /// <summary>The number of whoever stands in a place next: the place, and how often it was given before. Never the same twice in one war.</summary>
    /// <remarks>v0.3.10 (contract): every body put in a place comes through here, so what was kept for the last one goes here.</remarks>
    private int NewId(int slot) { if (_w is null) return slot; FreeBody0310(slot); return slot | ++_gen[slot] << 16; }
    /// <summary>The place of a body by its number, or -1.</summary>
    private int SlotOf(int id) { if (id < 0) return -1; var s = _w is null ? id : id & 0xFFFF; return s < _b.Length && _b[s].Id == id ? s : -1; }

    private bool Empty(int first, int count) { for (var i = first; i < first + count; i++) if (_b[i].Act != Act.Dead || !_b[i].Gone) return false; return true; }

    /// <summary>A squad where nobody is (any more), or -1.</summary>
    private int FreeSquad() { for (var pass = 0; pass < 2; pass++) for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (pass == 0 ? q.Used == 0 : Empty(q.First, q.Count)) { q.Used = 0; return k; } } return -1; }
    private int FreeHouse() { for (var pass = 0; pass < 2; pass++) foreach (var h in _houses) if (pass == 0 ? h.Used == 0 : Empty(h.First, h.Count)) { h.Used = h.Start = 0; return h.I; } return -1; }

    /// <summary>New soldiers or Engineers stand at a place, armed and ready. The squad's number, or -1: no room. This is how the ship delivers.</summary>
    private int TeamNumber(Trade trade) => _w is null ? 0 : trade == Trade.Engineers ? ++_w.TeamsMade : trade == Trade.Medics ? ++_w.MedicTeamsMade : 0;
    private int RaiseSquad(Trade trade, int many, float x, float z)
    {
        var k = FreeSquad(); if (k < 0) return -1; var q = _squads[k]; LeaveBand(q); many = Math.Min(many, q.Count); q.Trade = trade; q.Team = TeamNumber(trade); /* owed-rules: a team's number, kept after a load */ q.Site = -1; q.Way = q.Kills = 0; q.HoldFire = false; q.Shape = Formation.Line; q.Fetcher = -1; q.Player = true; q.SeenN = q.Able = q.Fit = 0; Fresh039(q); Fresh0310(q); FreshMind(q); MenIn(q, MixedMen, 0, many, x, z);
        for (var m = 0; m < many; m++) if (trade == Trade.Medics) Become(ref _b[q.First + m], Role.Medic); /* v0.3.9 (v039-medics): a Medic team is medics only */ else if (trade == Trade.Engineers || m == 5) _b[q.First + m].Role = Role.Engineer; q.Order = Order.Hold; return k;
    }

    /// <summary>A whole household stands at a place and waits there. Its number, or -1: no room. This is how the Hive delivers. Seam: its shell (<see cref="BattleData.Shells"/>).
    /// Burrow: where it comes up and goes home (<see cref="DigBurrow"/>); -1: the nearest there is. Fire: a fire nest, with Flame bugs (tactics.json "fireHousehold"; Build 3, item 2).
    /// Guards: the Hive's own guards (<see cref="HiveGuards"/>): never the person's, so raised whole in a war played as the bugs too.
    /// v0.3.3 (contract): Kind in place of the old fire flag (<see cref="NestMixed"/>, <see cref="NestFire"/>, <see cref="NestHill"/>: a Verger first, then the plain mix (v033-hill);
    /// <see cref="NestFlight"/>: a flight of Mourners and nothing else (v033-bomber)). Lychs (v033-pit) are born in mixed and fire nests once the Hive knows "pits".</summary>
    private int RaiseHouse(int size, int seam, float x, float z, int burrow = -1, byte kind = NestMixed, bool guards = false)
    {
        var at = FreeHouse(); if (at < 0) return -1; FreshHouse0310(at); var h = _houses[at]; var hd = _d.Household; size = Math.Min(size, h.Count); var fire = kind == NestFire; var flight = kind == NestFlight && MournerKind >= 0; /* v0.3.3 (contract; v033-bomber): a flight of Mourners and nothing else: no places kept for the person's Psybugs, Medbugs or Lychs */ var played = PersonBugs && !guards && !flight; var lychs0 = LychPlaces(played); if (lychs0 > 0) size = Math.Max(1, size - lychs0); /* v0.3.3 (contract; v033-pit): a war played as the bugs keeps bugPlayer.lychsMost places for the person's Lychs */ if (played) size = Math.Max(1, size - Math.Max(0, Bp.PsybugsMost)); /* v0.2.1: a war played as the bugs: its Psybug places are left empty, for the person to fill */ var medbugs = !guards && !flight && ChrismKind >= 0; if (played && medbugs) size = Math.Max(1, size - Math.Max(0, Bp.ChrismsMost - (int)MathF.Round(size * (fire ? _d.FireHousehold.Chrisms : _d.Household.Chrisms)))); /* v0.3.1 (v031-medbug, plan 06 A.9): and the places for Medbugs the person may add */ h.Forced = false; h.Seam = (byte)seam; h.Boldness = _dice.Unit(); h.Nerve = _d.Bugs.NerveLeast + (_d.Bugs.NerveMost - _d.Bugs.NerveLeast) * h.Boldness; h.Signal = seam == 2 ? _d.Shells[2].Signal : 1; h.Used = h.Start = size; h.Target = -1; h.Attacks = h.Shock = 0; h.StungAt = -100000;
        Array.Clear(h.Gun); Array.Clear(h.Heat); if ((uint)burrow < (uint)_burrows.Length) h.Burrow = burrow; else for (var k = 0; k < _burrows.Length; k++) { float a = _burrows[k].X - x, b = _burrows[k].Z - z, c = _burrows[h.Burrow].X - x, e = _burrows[h.Burrow].Z - z; if (a * a + b * b < c * c + e * e) h.Burrow = k; } h.HomeX = _burrows[h.Burrow].MouthX; h.HomeZ = _burrows[h.Burrow].MouthZ;
        int Share(float s, int least) => Math.Min(size, Math.Max(least, (int)MathF.Round(size * s))); var fh = _d.FireHousehold;
        int biers = size >= 60 ? (int)MathF.Round(size * (fire ? fh.Biers : hd.Biers)) : 0, shields = Share(fire ? fh.Shovellers : hd.Shovellers, 1), beadles = played ? Math.Min(size, Math.Max(0, Bp.NestPsybugs)) : Share(fire ? fh.Beadles : hd.Beadles, 2), censers = Share(fire ? fh.Censers : hd.Censers, 0), tapers = fire ? Share(fh.Tapers, 1) : 0, porters = Share(fire ? fh.Porters : hd.Porters, 0), masons = _w is not null && size >= 60 ? Math.Min(size / 4, Math.Max(0, Md.PerNest)) : 0; /* v0.1.1 (A6.7): builders */ var biters = fire ? 0 : Share(hd.Biters, 0); /* v0.1.2 (defences W3): the wire-cutters */ var chrisms = medbugs ? Share(fire ? fh.Chrisms : hd.Chrisms, 0) : 0; /* v0.3.1 (v031-medbug): the Medbugs, from the Blade bugs' share */ var edge = _g.Half - 4;
        var vergers = kind == NestHill && VergerKind >= 0 ? 1 : 0; var snuffers = kind == NestSnuffer && SnufferKind >= 0 ? 1 : 0; /* v0.3.10 (v0310-rocket-bug) */ var lychs = !guards && !played && LychKind >= 0 && Knows(Lesson.Pits) ? Share(fire ? fh.Lychs : hd.Lychs, 0) : 0; /* v0.3.3 (contract): v033-hill's Verger, first; v033-pit's Lychs, after the Medbugs */
        if (flight) biers = shields = beadles = censers = tapers = porters = masons = biters = chrisms = lychs = vergers = 0; // v0.3.3 (contract; v033-bomber): every place a Mourner
        for (var m = 0; m < size; m++)
        {
            var left = m; Role role; if (flight) role = Role.Mourner; else if (left < vergers) role = Role.Verger; else if ((left -= vergers) < snuffers) role = Role.Snuffer; else if ((left -= snuffers) < biers) role = Role.Bier; else if ((left -= biers) < shields) role = Role.Shield; else if ((left -= shields) < beadles) role = Role.Beadle; else if ((left -= beadles) < censers) role = Role.Censer; else if ((left -= censers) < tapers) role = Role.Taper; else if ((left -= tapers) < porters) role = Role.Porter; else if ((left -= porters) < masons) role = Role.Mason; else if ((left -= masons) < biters) role = Role.Biter; else if ((left -= biters) < chrisms) role = Role.Chrism; else if ((left -= chrisms) < lychs) role = Role.Lych; else role = Role.Swarm;
            var shell = role == Role.Beadle ? 2 : role is Role.Porter or Role.Mason or Role.Biter or Role.Chrism or Role.Verger or Role.Lych or Role.Mourner or Role.Snuffer /* v0.3.3: plain shells (the Verger's heavy ore is its paint) */ ? 0 : _dice.Chance(role == Role.Swarm ? hd.SeamShare : 0.75f) ? seam : 0; var (ahead, aside) = Rank(role, left, size, shields, biers); var i = h.First + m; _b[i] = Insect(NewId(i), h, m, role, shell, ahead, aside); Stand(ref _b[i], Math.Clamp(x + ahead, -edge, edge), Math.Clamp(z + aside, -edge, edge), -1); _task[i] = new Task { Duty = Duty.Rest, X = x + ahead, Z = z + aside, Node = -1, Other = -1 }; if ((uint)i < (uint)_tends.Length) _tends[i] = -1; if ((uint)i < (uint)_fill.Length) _fill[i] = -1; /* v0.3.1: no link left from a body that had this place */
        }
        if (PersonBugs) { for (var i = h.First; i < h.First + h.Count && i < _errand.Length; i++) _errand[i] = ErrandNone; if (at < _hive.Held.Length) _hive.Held[at] = false; } // v0.2.1 (a war played as the bugs): a slot raised again is nobody's errand (a Psybug walking to join), and the swarm's
        h.Able = size; h.Fighters = h.AbleThen = size - chrisms - lychs; if (snuffers > 0) FindSnuffers(); /* v0.3.10 (v0310-rocket-bug) */ MarkFlight(at, flight); Settled(h, x, z); HouseRaisedCount(size); /* v0.3.6 (v036-bughand, D24): the Records' households raised and bugs grown */ return at; // v0.3.1: Medbugs are not fighters (Muster counts the same); v0.3.3: nor are Lychs
    }

    /// <summary>A new household waits where it is for the Hive's word.</summary>
    private void Settled(Household h, float x, float z) { NewWill(h); /* v0.3.1 (v031-bugmove): a nest raised in a used place starts with a whole will */ h.Player = true; h.Awake = !PersonBugs && _w!.WokenAt >= 0 && (_tick - _w.WokenAt) * Dt > _d.Hive.Wake; /* v0.2.1: in a war played as the bugs a new nest sleeps until it is used */ /* v0.1.1: at a woken colony, GrowHive wakes it once its place is known */ h.X = h.GoX = h.MassX = x; h.Z = h.GoZ = h.MassZ = z; h.Goal = _g.CellAt(x, z); h.Way = 0; h.Since = _tick; h.Plan = Plan.Mass; h.Because = WhyDoing(HiveMind.Home); h.Did = Choice.Nothing; /* v0.3.10 (issue 66): a reason from the start, and none left of the nest that had this place before */ Publish(h); }

    /// <summary>The Hive digs a burrow at one of its new places: nests raised with it (<see cref="RaiseHouse"/>) come up there and go home there. Its number, or -1: no room for the building. One thread.
    /// The building starts at built 0 and rises over its own time like every bug building (Build 3, item 4: no ready-made burrows).</summary>
    private int DigBurrow(float x, float z, float yaw) => DigDen(x, z, yaw, out _);
    private int DigDen(float x, float z, float yaw, out Structure? den)
    {
        den = Place(BuildingKind("bug_burrow"), x, z, yaw, 0); if (den is null) return -1; var b = new Burrow { X = x, Z = z, Yaw = yaw, MouthX = x + MathF.Sin(yaw) * 5.2f, MouthZ = z + MathF.Cos(yaw) * 5.2f }; Array.Resize(ref _burrows, _burrows.Length + 1); _burrows[^1] = b; HeapBurrow(b); return _burrows.Length - 1;
    }

    /// <summary>A dead man still on the field is taken off it, so that a new hand can have his place at once (workers and drivers). A bug carrying him lets go. One thread.</summary>
    private void TakeOff(int i) { ref var b = ref _b[i]; if (b.Carrier >= 0 && b.Carrier < _b.Length && _b[b.Carrier].Carries == i) { _b[b.Carrier].Carries = -1; _b[b.Carrier].Load = 0; } b.Carrier = -1; b.Gone = true; FreeBody0310(i); /* v0.3.10 (contract) */ }

    // ---- Buildings

    private BattleData.BuildingData KindOf(Structure s) => _d.Buildings[s.Kind];
    private int BuildingKind(string name) => Array.FindIndex(_d.Buildings, b => b.Name == name);
    private static Block Box(BattleData.BuildingData d, float x, float z, float yaw) => new(d.Name, x, z, yaw, d.HalfWide, d.HalfDeep, d.Height) { Door = d.Does == Purpose.Gate }; // v0.3.4 (v034-walls): a gate's leaves are a door to every way map
    private static bool Solid(BattleData.BuildingData d) => d.HalfWide > 0 && d.Does is not (Purpose.Bank or Purpose.Burrow or Purpose.Gun or Purpose.Trench or Purpose.Pile or Purpose.Wire or Purpose.Traps or Purpose.Mines or Purpose.Wall or Purpose.Ridge or Purpose.SkyGun or Purpose.GunNest or Purpose.Airstrip /* v0310-strip: a line of plate */); /* v0.3.4 (contract): walls and ridges are lines of pieces (v034-walls stands each crib); Sky guns and Gun nests are pits, as gun pits (v034-sky) */ /* v0.3.2 (v032-field): mines too */ /* v0.1.2 (defences W3): wire and traps are lines of pieces, never one block */ // Build 4: men step over pipes and past the fence's posts; v0.1.2 (economy W1): and over piles
    private Structure? Find(int number) { foreach (var s in _w!.Buildings) if (s.Number == number) return s; return null; }

    // v0.3.6 (contract, D01) house rule: walk w.Buildings by index (for (var bi = 0; bi < w.Buildings.Count; bi++)) wherever the loop's body can build, take down, wreck, drop a load,
    // refund or give an order. Place sets a slot or appends, and a foreach throws on its next step after either.
    /// <summary>A building is there from now on: an outline at built = 0, finished at 1. Null: no room (see <see cref="Room"/>), or the kind doesn't exist.
    /// When all places are taken, the oldest ruin gives its place: first an outline that was given up, then any ruin. Its number is never given again.</summary>
    private Structure? Place(int kind, float x, float z, float yaw, float built)
    {
        var w = _w!; if ((uint)kind >= (uint)_d.Buildings.Length) return null; var slot = FadedRuin(); if (slot < 0) slot = w.Buildings.Count < WarState.Most ? w.Buildings.Count : OldestRuin(); if (slot < 0) return null; if (slot < w.Buildings.Count) { RuinGoes(w.Buildings[slot]); FreeBuilding0310(w.Buildings[slot]); /* v0.3.10 (contract) */ } /* v0.3.4 (contract; v034-hive): a staying ruin's block and shadow go first */ var d = _d.Buildings[kind]; // Build 5 (buildings-wire W4): a ruin that has faded away gives its place first
        var s = new Structure { Slot = slot, Number = w.NextNumber++, Kind = kind, Side = d.Whose, X = x, Z = z, Yaw = yaw, Built = built, Hp = d.Health, RallyX = x, RallyZ = z, Known = d.Whose == Side.Humans }; if (d.Room > 0) { s.Men = new int[d.Room]; Array.Fill(s.Men, -1); } if (slot == w.Buildings.Count) w.Buildings.Add(s); else w.Buildings[slot] = s; s.Hp = FullHp(s); /* v0.3.4 (contract; v034-garrison): Plating */
        if (d.Does == Purpose.Mine) s.Patch = PatchAt(x, z, d.Reach, d); /* v0.3.4 (contract; v034-stores): only a field of what the row digs */ if (d.Whose == Side.Bugs && d.Does == Purpose.Mine) CutDig(s); /* v0.1.1 (A1.7): a dig is cut into the ground (BattleSim.War.BugRules.cs) */ if (d.Does == Purpose.Works) s.Recipe = Array.FindIndex(_d.Recipes, r => r.At == d.Name); if (built >= 1) Finish(s); return s;
    }

    /// <summary>True: one more building fits into this war.</summary>
    private bool Room() => _w!.Buildings.Count < WarState.Most || OldestRuin() >= 0;
    /// <summary>The place of the ruin that goes first when the war is full: an outline given up before one that stood, the older before the newer. Never a headquarters. -1: none.</summary>
    private int OldestRuin()
    {
        var w = _w!; var best = -1; for (var k = 0; k < w.Buildings.Count; k++) { var s = w.Buildings[k]; if (!s.Ruin || s == w.Ship || s == w.Hive || IsSection(s) /* v0.3.3 (v033-ages): a section's ruin stays */) continue; if (best < 0) { best = k; continue; } var b = w.Buildings[best]; if ((s.Built < 1) != (b.Built < 1) ? s.Built < 1 : s.Number < b.Number) best = k; } return best;
    }

    /// <summary>Build 5 (buildings-wire W4): the place of a ruin that has faded away (war.json ruins.fade seconds after it fell): it is gone, its place free. Never a headquarters. -1: none.</summary>
    private int FadedRuin() { var w = _w!; for (var k = 0; k < w.Buildings.Count; k++) if (RuinGone(w.Buildings[k])) return k; return -1; }
    /// <summary>Build 5 (buildings-wire W4): how far a ruin has faded, 0 just fallen .. 1 gone; 0 for anything standing and for the headquarters, whose ruins stay (the war is over).</summary>
    private float RuinAge(Structure s) { var age = !s.Ruin || s.RuinAt == -1 || s == _w!.Ship || s == _w.Hive || IsSection(s) /* v0.3.3 (v033-ages): a fallen section never fades, a grey monument */ ? 0 : _d.Ruins.Fade <= 0 ? 1 : Math.Clamp((_tick - s.RuinAt) * Dt / _d.Ruins.Fade, 0, 1); if (s.Ruin && s.RuinAt != LongFaded) HuskAge(s, ref age); /* v0.3.4 (contract; v034-hive): a husk's age and our staying ruins' */ return age; }
    /// <summary>owed-rules review: the RuinAt of a ruin that is gone at once (taken down quietly, or never finished): faded long before any tick of the war. -1 stays "not fallen".</summary>
    private const int LongFaded = int.MinValue / 2;
    private bool RuinGone(Structure s) => s.Ruin && RuinAge(s) >= 1;

    /// <summary>v0.3.4 (contract; v034-stores): row, when given, the mine row that would dig it: only a field of a good it digs (BuildingData.Digs; null: every good but stone).</summary>
    private int PatchAt(float x, float z, float reach, BattleData.BuildingData? row = null) { var best = -1; var bd = 1e9f; for (var k = 0; k < _w!.Planet.Patches.Length; k++) { var p = _w.Planet.Patches[k]; if (row is not null && !Digs(row, p.Good)) continue; var d = Vector2.Distance(new(p.X, p.Z), new(x, z)) - p.Radius; if (p.Left > 0 && d <= reach && d < bd) { bd = d; best = k; } } return best; }
    /// <summary>v0.3.4 (contract; v034-stores): a mine row digs this good (its "digs" list; none given: every good but stone).</summary>
    private static bool Digs(BattleData.BuildingData row, Good g) => row.Digs is { } digs ? Array.IndexOf(digs, g) >= 0 : g != Good.Stone;

    /// <summary>v0.3.9 (v039-small, N1; the owner: "units shoot through buildings that are in construction and they shouldnt do that"): once work on an outline has begun, its whole block stands,
    /// so shots and looks stop at it as at the finished building. An outline nobody has begun blocks nothing. One built over a standing one of ours (Improve) waits while that one stands: its
    /// block does it already. A gate's leaves don't swing before it is finished, so until then it is no door: the ways go round it. Bodies inside walk out (Move refuses only steps in), and whoever keeps a place in there gets one outside (StepOut).
    /// One thread, where buildings grow.</summary>
    private void Rise(Structure s)
    {
        if (s.Risen || s.Ruin || s.Built <= 0 || s.Built >= 1 || s.Long > 0) return; var d = KindOf(s); if (!Solid(d) || s.Improves >= 0 && Find(s.Improves) is { Ruin: false } || HangarWaitsForGround(s) /* v0310-hangar */) return;
        s.Risen = true; StandBlock(s, d, Box(d, s.X, s.Z, s.Yaw) with { Door = false }, true) /* v0310-hangar: one box, or a hangar's walls */; _w!.Ways.Changed(s.X, s.Z, d.HalfWide + d.HalfDeep); _w.CoverVersion++; StepOut(s);
    }

    /// <summary>The last stone is laid: it stands in the way, works, and can be hurt.</summary>
    private void Finish(Structure s)
    {
        if (IsStrip(s) && StripMended(s)) return; /* v0310-strip: a strip that was only mended is no new building */ HangarReady(s); /* v0310-hangar: its ground first */ if (s.Improves >= 0) Improved(s); /* v0.1.2 (ui-build W4): built over an old one (Improve): it comes down first (BattleSim.War.BuildUi.cs) */ DecideEdge(s); /* Build 5 (item 19): an edge building's circle is the larger (BattleSim.War.Influence.cs) */ var d = KindOf(s); s.Built = 1; s.Risen = false; /* v0.3.9 (v039-small): its own block takes the place of the outline's */ s.Ruin = false; s.Version++; if (Solid(d)) { StandBlock(s, d, Box(d, s.X, s.Z, s.Yaw), true); _w!.Ways.Changed(s.X, s.Z, d.HalfWide + d.HalfDeep); StepOut(s); /* v0.3.9 (v039-fix-sites) */ } if (s.Side != Side.Bugs && d.Does is not (Purpose.Mines or Purpose.Airstrip /* v0310-strip: bare already */) /* v0.3.2 (v032-field): a belt leaves no worn patch to give it away */) GroundWear(_field.Land!, s.X, s.Z, MathF.Max(3, MathF.Max(d.HalfWide, d.HalfDeep) * 1.5f), 0.85f, true, s.Side); /* v0.1.1 (A1 W6): no grey wear round bug works */ if (d.Does == Purpose.Gun) SetGun(s); Finished034(s); /* v0.3.4 (contract): v034-sky posts a crew, v034-walls a gate fills its ditch */ _h.Add(new Happening(HappeningKind.Built, 0, s.Number, -1, (ushort)s.Kind, s.X, s.Z, 0, default, MathF.Max(d.HalfWide, d.HalfDeep))); InfluenceMoved(s);
    }

    /// <summary>It falls: the ground is open again, what was in it is lost, a ruin stays.</summary>
    private void Wreck(Structure s, bool quiet = false)
    {
        if (s.Ruin) return; NetFell(s); /* v0.1.4 (note 9): a linked store's pooled goods aren't lost (BattleSim.War.Store.cs) */ Evict(s); var d = KindOf(s); var stood = s.Built >= 1; s.Ruin = true; s.RuinAt = stood && !quiet && d.Does != Purpose.Pile ? _tick : LongFaded; /* final pass: a pile blown apart is scattered, no ruin stands */  /* owed-rules review: LongFaded, not a tick before the fade, which was below 0 in a war's first ruins.fade seconds and so never faded */ /* Build 5 (buildings-wire W4): a ruin fades from now (RuinAge); one taken down or never finished is gone at once */ s.Doomed = false; if (stood) InfluenceMoved(s); /* Build 5: a ruin gives no influence */ s.Hp = 0; s.Busy = 0; s.Version++; MagazineFalls(s, quiet); /* v0.3.4 (contract; v034-stores): before its goods are lost */ Array.Clear(s.Has); if ((stood || s.Risen /* v0.3.9 (v039-small): or begun */) && Solid(d)) { s.Risen = false; StandBlock(s, d, Box(d, s.X, s.Z, s.Yaw), false); _w!.Ways.Changed(s.X, s.Z, d.HalfWide + d.HalfDeep); } if (s.Tube >= 0) { _tubes[s.Tube].Missing = true; _tubes[s.Tube].Rounds = 0; s.Tube = -1; }
        StripFell(s, quiet); HangarFell(s, quiet); // v0.3.10 (contract)
        FellBurning(s, quiet); // v0.3.5 (contract; v035-siege, C13): a building that falls alight falls Burnt (BattleSim.V035.cs)
        if (_flaming && !quiet) s.Burnt = true; // v0.1.1 (A1 W7, W10): flame brought it down (BattleSim.War.BugRules.cs)
        if (stood && !quiet && (s.Side == Side.Bugs ? s.Burnt : d.HalfWide > 0)) if (_field.Land is { } scorched) GroundScorch(scorched, s.X, s.Z, s.Side == Side.Bugs ? MathF.Max(3, MathF.Max(d.HalfWide, d.HalfDeep)) : MathF.Max(d.HalfWide, d.HalfDeep), Side.Nobody); // Build 5 (buildings-wire W4): the soil under it is burnt, and stays so when the ruin has faded; v0.1.1: under a bug work only if flame killed it
        if (d.Does == Purpose.BugHole && !quiet) BlownIn(s); // v0.1.1 (A1.10): explosives closed it (BattleSim.War.BugRules.cs)
        _h.Add(new Happening(HappeningKind.Wrecked, 0, s.Number, -1, (ushort)s.Kind, s.X, s.Z, 0, default, MathF.Max(d.HalfWide, d.HalfDeep))); if (s.Side == Side.Humans && !quiet) Lost(); if (s.Side == Side.Bugs && !quiet) BugsLost(); // v0.2.1: fast time stops on the Hive's losses in a war played as the bugs
        Fell(s, stood, quiet); // v0.3.4 (contract): the ruin is made; v034-sky frees the post, v034-walls cuts the gate's gap, v034-hive keeps our ruin or a husk (BattleSim.War.V034.cs)
    }

    /// <summary>A pit gets its gun and its crew: the first place of that kind nobody has.</summary>
    private void SetGun(Structure s)
    {
        if (SetUpGun(s)) return; // v0.1.2 (artillery W2): a packed gun set up again keeps its own crew and shells (BattleSim.War.Tow.cs)
        var mortar = KindOf(s).Mortar > 0; var k = Array.FindIndex(_tubes, t => t.Mortar == mortar && t.Missing && Empty(t.First, t.Count)); if (k < 0) { s.Why = "No room for more guns"; return; } var t = _tubes[k]; t.Missing = false; t.X = s.X; t.Z = s.Z; t.Yaw = s.Yaw; t.Rounds = t.Left = t.Ranged = 0; t.Busy = false; t.Error = -1; s.Tube = k; var q = _squads[Infantry + k]; q.Used = q.Count; q.X = s.X; q.Z = s.Z;
        GunPosts(t, q); for (var m = 0; m < q.Count; m++) { _b[q.First + m] = Person(NewId(q.First + m), q.I, m, Role.Crew, 1); Stand(ref _b[q.First + m], q.PostX[m], q.PostZ[m], -1); SetPost(q.First + m); } // v0.1.6 (crews): at their posts round the gun (BattleSim.GunCrew.cs)
        if (k < _places.Length) { ref var p = ref _places[k]; p.X = t.X; p.Z = t.Z; p.Yaw = t.Yaw; p.Full = 0; p.Version++; }
    }

    // ---- The beginning

    private Vector3[] WarLookouts() { var l = new Vector3[Infantry]; Array.Fill(l, Nowhere); return l; }
    private static readonly Vector3 Nowhere = new(1e6f, 0, 1e6f);

    private PlaceView[] WarPlaces() { var big = (ushort)Array.FindIndex(_kinds, k => k.Name == "gun_howitzer"); var small = (ushort)Array.FindIndex(_kinds, k => k.Name == "gun_mortar"); return _tubes.Select((t, i) => new PlaceView { Id = i, Kind = t.Mortar ? small : big, Side = Side.Humans, X = t.X, Z = t.Z, Yaw = t.Yaw, Built = 1, Health = 1, Full = Math.Clamp(t.Rounds / (float)(t.Mortar ? _d.Mortar.Rounds : _d.Howitzer.Rounds), 0, 1), Version = 1 }).ToArray(); }

    /// <summary>The ship has landed, the Hive has always been there. Everybody goes to his place.</summary>
    private void SettleWar()
    {
        var w = _w!; w.Sight = new Sight(_g.Half, _houses.Length); w.BugSight = new Sight(_g.Half, Infantry); /* v0.2.1: the bugs' eyes, its Bugs by squad */ w.Sight.See(w.Planet.ShipX, w.Planet.ShipZ, _d.Sight.Landed); var p = w.Planet; var s = _d.Start; var hv = _d.Hive; float sx = p.ShipX, sz = p.ShipZ; Structure Put(string name, float x, float z, float yaw = -MathF.PI / 2) => Place(BuildingKind(name), x, z, yaw, 1) ?? throw new InvalidDataException($"war.json has no {name}");
        w.Ship = Put("ship", sx, sz); w.Ship.RallyX = sx - 55; void Stock(Structure b, Good g, float n) { b.Has[(int)g] = (int)MathF.Round(n); } var k = MathF.Max(0, w.Setup.Stock);
        Stock(w.Ship, Good.Iron, s.Iron * k); Stock(w.Ship, Good.Copper, s.Copper * k); Stock(w.Ship, Good.Coal, s.Coal * k); Stock(w.Ship, Good.Food, s.Food * k); Stock(w.Ship, Good.Cartridges, s.Cartridges * k); Stock(w.Ship, Good.Shells, s.Shells * k); Stock(w.Ship, Good.IronOre, _d.Works.StartIronOre * k); /* Build 4: ore beside the ship, so the first hand furnace has something on day one */
        Stock(w.Ship, Good.Stone, s.Stone * k); // v0.3.4 (v034-stores, B11): stone to land with (war.json start.stone), so walls can go up from minute one
        for (var g = 0; g < s.Howitzers + s.Mortars; g++) { var mortar = g >= s.Howitzers; var b = Put(mortar ? "mortar_pit" : "howitzer_pit", sx - (mortar ? 85 : 60), sz + (g - (s.Howitzers + s.Mortars - 1) / 2f) * 14 + 30); if (b.Tube >= 0) { var t = _tubes[b.Tube]; t.Rounds = (mortar ? _d.Mortar.Rounds : _d.Howitzer.Rounds) / 2; } }
        var squads = Math.Clamp(w.Setup.Squads, 0, SquadSlots - s.Engineers); for (var q = 0; q < squads; q++) RaiseSquad(Trade.Soldiers, _d.Squads.Size, sx - 130 - q / 12 * 14, sz + (q % 12 - (Math.Min(12, squads) - 1) / 2f) * 26); for (var q = 0; q < s.Engineers; q++) RaiseSquad(Trade.Engineers, 4, sx - 45, sz - 20 + q * 14);
        for (var n = 0; n < _d.Steady.Landed && squads > 0; n++) Commission(sx, sz); // hands: officers land with the ship
        for (var n = 0; n < s.Transports; n++) RaiseHand(Trade.Trucks, sx - 30, sz + 34 + n * 6); var landing = s.Workers * 4 + (w.Setup.Works ? Math.Max(0, _d.StarterKit.Workers) : 0); /* owed-rules: the kit's own hands land too; v0.1.2: start.workers groups of four labourers stay free to carry */ for (var n = 0; n < landing; n++) RaiseHand(Trade.Workers, sx - 26 - n % 4 * 2, sz - 34 - n / 4 * 2);
        if (w.Setup.Works) StarterKit(); // v0.1.1 (item 14): every war begins with the starter kit built (below); after the guns and the people, so it stands on neither. v0.1.2: with homes enough for the landing
        // The Hive: burrows round its foot, nests lying round them, the nearest to us first.
        var hive = w.Hive = Put("hive", p.HiveX, p.HiveZ, MathF.PI / 2); Stock(hive, Good.Iron, hv.Iron); Stock(hive, Good.Copper, hv.Copper); Stock(hive, Good.Coal, hv.Coal); Stock(hive, Good.Food, hv.Food); var dug = new Burrow[Math.Clamp(hv.Burrows, 1, 24)];
        for (var n = 0; n < dug.Length; n++) { var a = (n + 0.5f) * MathF.Tau / dug.Length; float x = p.HiveX + 62 * MathF.Cos(a), z = p.HiveZ + 62 * MathF.Sin(a), yaw = MathF.Atan2(MathF.Cos(a), MathF.Sin(a)); dug[n] = new Burrow { X = x, Z = z, Yaw = yaw, MouthX = x + MathF.Sin(yaw) * 5.2f, MouthZ = z + MathF.Cos(yaw) * 5.2f }; Put("bug_burrow", x, z, yaw); } _burrows = dug; HeapBurrows();
        var pits = 0; foreach (var o in p.Patches) if (Vector2.Distance(new(o.X, o.Z), new(p.HiveX, p.HiveZ)) < 220 && pits++ < hv.Pits) Put("hive_pit", o.X, o.Z, MathF.PI / 2); for (var n = 0; n < hv.Gardens; n++) { var a = MathF.PI * 0.6f + n * 0.5f; Put("hive_garden", p.HiveX + 105 * MathF.Cos(a), p.HiveZ + 105 * MathF.Sin(a), 0); }
        var left = w.Setup.Bugs; var size = _d.Household.Size; for (int n = 0, ring = 0, at = 0; left > 0; n++) { var r = 110 + ring * 44; var fit = (int)(MathF.Tau * r / 62); var a = (at + 0.5f * (ring & 1)) * MathF.Tau / fit; var part = Math.Min(left, size); if (part < 20 && n > 0 || RaiseHouse(part, SeamOf(_dice.Below(64)), p.HiveX + r * MathF.Cos(a), p.HiveZ + r * MathF.Sin(a)) < 0) break; left -= part; if (++at >= fit) { at = 0; ring++; } }
        BeginHive(); SettleColonies(); // v0.1.1 (A6): the colonies of the landing are places 1..n (BattleSim.War.HiveOpen.cs); v0.1.2 (C0, B3): the Hive no longer knows our landing for free
        for (var n = 0; n < Infantry; n++) if (_squads[n].Used > 0) { See(n); _g.Look(n); } Warm();
    }

    /// <summary>v0.1.1 (item 14): the starter kit (war.json starterKit), built and finished within starterKit.within metres of the ship, each where a player's own building of that kind
    /// may stand (CanBuild: inside the ship's border, nothing in the way, a mine on its ore), at spots from the map's own dice like the ship's. Mines first (on the nearest field of their
    /// ore), then the hand furnace (crewed before the works), then the rest as listed, the supply depots last: one beside the works (v0.1.1b), and "depot:mines" beside the first mine
    /// (v0.1.2, B1 2.7: the dug ore has somewhere near to go). They work at once with the labourers who land. v0.1.2 (economy W1): then homes (starterKit.more) until the landing fits
    /// under the population cap with starterKit.room to spare, as many as fit within the ring.</summary>
    private void StarterKit()
    {
        var kinds = _d.StarterKit.Kinds ?? []; var dice = new Dice(Dice.Mix(Seed ^ 0x5717E2C1UL)); var within = MathF.Max(60, _d.StarterKit.Within);
        Structure? works = null, mine = null; // v0.1.1b (note 27): the supply depot stands beside the works, so the men carrying its ammunition have a short walk
        for (var pass = 0; pass < 4; pass++) foreach (var e in kinds)
        {
            var c = e.IndexOf(':'); var name = c < 0 ? e : e[..c]; var ore = c < 0 ? null : e[(c + 1)..]; var kind = BuildingKind(name); var does = kind < 0 ? Purpose.Bank : _d.Buildings[kind].Does;
            if ((name == "mine" ? 0 : name == "hand_furnace" ? 1 : does == Purpose.Depot ? 3 : 2) != pass) continue;
            if (does == Purpose.Depot && ore == "mines") { KitOne(name, null, ref dice, within, mine ?? works); continue; } // v0.1.2 (B1 2.7): the second depot, by the mines
            var s = KitOne(name, ore, ref dice, within, pass == 3 ? works : null); if (does == Purpose.Works && works is null) works = s; if (name == "mine" && mine is null) mine = s;
        }
        var more = _d.StarterKit.More; for (var n = 0; n < 40 && BuildingKind(more) >= 0 && PopUsed() + Math.Max(0, _d.StarterKit.Room) > PopCap() && PopCap() < _d.Population.Most; n++) if (KitOne(more, null, ref dice, within) is null) break;
    }

    /// <summary>v0.1.4 (note 5, the owner: "The starter copper mine was outside my area of influence, its too far away from the rest of the base"): a kit building stands only where the
    /// player could build it, with its whole footprint inside the influence of what stands already (the ship's, for the mines, which go first); a mine on the side of its field nearest
    /// the ship (the spots tried nearest first). One that can't fit inside is left out, never put outside. Its spots on the stack: nothing is made.</summary>
    private Structure? KitOne(string name, string? ore, ref Dice dice, float within, Structure? near = null)
    {
        var w = _w!; var kind = BuildingKind(name); if (kind < 0) return null; float sx = w.Planet.ShipX, sz = w.Planet.ShipZ; Patch? field = null; var kd = _d.Buildings[kind]; var whole = MathF.Sqrt(kd.HalfWide * kd.HalfWide + kd.HalfDeep * kd.HalfDeep); // the footprint's corners
        if (ore is not null) { if (!Enum.TryParse<Good>(ore, true, out var good)) return null; var bd = float.MaxValue; foreach (var o in w.Planet.Patches) { if (o.Good != good || o.Left <= 0) continue; var d = Vector2.Distance(new(o.X, o.Z), new(sx, sz)) - o.Radius; if (d < bd && d <= within) { bd = d; field = o; } } if (field is null) return null; }
        const int tries = 160; var n = 0; Span<float> xs = stackalloc float[tries], zs = stackalloc float[tries], key = stackalloc float[tries]; Span<int> at = stackalloc int[tries];
        for (var t = 0; t < tries; t++)
        {
            float x, z; if (field is not null) { var a = dice.Range(0, MathF.Tau); var r = MathF.Sqrt(dice.Unit()) * field.Radius * 0.85f; x = field.X + r * MathF.Sin(a); z = field.Z + r * MathF.Cos(a); } // its middle on the ore (CanBuild)
            else if (near is not null && t < 80) { var a = dice.Range(0, MathF.Tau); var r = dice.Range(22, 50); x = near.X + r * MathF.Sin(a); z = near.Z + r * MathF.Cos(a); } // beside the works first; else anywhere in the ring, as before
            else { var a = dice.Range(0, MathF.Tau); var r = dice.Range(35, within); x = sx + r * MathF.Sin(a); z = sz + r * MathF.Cos(a); }
            xs[n] = x; zs[n] = z; key[n] = field is null ? t : (sx - x) * (sx - x) + (sz - z) * (sz - z); n++;
        }
        for (var i = 0; i < n; i++) at[i] = i; key[..n].Sort(at[..n]); // on a field: the spots nearest the ship first; elsewhere in the order drawn
        for (var j = 0; j < n; j++)
        {
            var i = at[j]; float x = xs[i], z = zs[i];
            if (NeedsInfluence(kd) && EdgeDepth(x, z) < whole) continue; // the whole building inside the influence
            var l = MathF.Max(1, MathF.Sqrt((sx - x) * (sx - x) + (sz - z) * (sz - z))); var o2 = new Dirtside.Sim.Order(OrderKind.Build, -1, x, z, x + (sx - x) / l * 10, z + (sz - z) / l * 10, What: kind); // its front towards the ship
            if (!CanBuild(o2).Can || PeopleUnder(kind, x, z)) continue; var s = Place(kind, x, z, Faces(o2), 1); if (s is null) return null; var k = _d.StarterKit; var does = KindOf(s).Does; var most = KindOf(s).Holds;
            if (does == Purpose.Works) { s.Has[(int)Good.Iron] = Math.Clamp(k.WorksIron, 0, most); s.Has[(int)Good.Coal] = Math.Clamp(k.WorksCoal, 0, most); } else if (does == Purpose.HandFurnace) s.Has[(int)Good.Coal] = Math.Clamp(k.FurnaceCoal, 0, most); // v0.1.1b (note 27): the kit lands stocked, so ammunition comes in the first minutes
            return s;
        }
        return null;
    }

    /// <summary>True: somebody who landed stands where a kit building of this kind would (its footprint and 3 m round it). Once, at the landing.</summary>
    private bool PeopleUnder(int kind, float x, float z)
    {
        var d = _d.Buildings[kind]; var r = MathF.Max(d.HalfWide, d.HalfDeep) + 3; for (var i = 0; i < FirstBug && i < _b.Length; i++) { ref var b = ref _b[i]; if (b.Gone || b.Side != Side.Humans || b.Act == Act.Dead) continue; if ((b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z) < r * r) return true; } return false;
    }


    private int SeamOf(int n) { var name = _d.Household.Seams[n % _d.Household.Seams.Length]; return Array.FindIndex(_d.Shells, s => s.Name == name); }

    /// <summary>One worker, or one truck with its driver. False: no room. Kind: the body kind of a truck ("truck"; a Plough is "plough").</summary>
    private bool RaiseHand(Trade trade, float x, float z, string kind = "truck") => RaiseHandAt(trade, x, z, kind) >= 0;
    /// <summary>v0.3.2 (v032-workers, G02): as RaiseHand, giving the body's place (-1: no room). A labourer raised in a place starts with no job given by hand.</summary>
    private int RaiseHandAt(Trade trade, float x, float z, string kind = "truck")
    {
        for (var g = Infantry + _tubes.Length; g < _squads.Length; g++)
        {
            var q = _squads[g]; if (q.Trade != trade) continue; for (var m = 0; m < q.Count; m++) { var i = q.First + m; if (_b[i].Act != Act.Dead) continue; if (!_b[i].Gone) TakeOff(i); if (trade != Trade.Trucks) kind = "worker"; var k = Array.FindIndex(_d.Kinds, n => n.Name == kind); _b[i] = Person(NewId(i), g, m, trade == Trade.Trucks ? Role.Driver : Role.Hand, 1) with { Kind = (byte)k, Hp = _d.Kinds[k].Health, Full = _d.Kinds[k].Health, Rounds = 0, Mags = 0, Grenades = 0 }; q.PostX[m] = x; q.PostZ[m] = z; q.Used = Math.Max(q.Used, m + 1); Stand(ref _b[i], x, z, -1); SetPost(i); if (trade == Trade.Workers) NoTie(i - FirstWorker); return i; }
        }
        return -1;
    }

    /// <summary>The ground round everybody is worked out before the first step, not in it. Changes nothing but the time.</summary>
    internal void Warm() { if (_w is null) return; CareAgain(); /* v0310-fix-lift: what isn't saved, and is asked before its second comes */ Parallel.For(0, _b.Length, i => { ref var b = ref _b[i]; if (!b.Gone) _g.Walk(b.X, b.Z); }); Parallel.For(0, Infantry, k => { var q = _squads[k]; if (q.Able > 0) _g.Prepare(new Vector3(q.X, 0, q.Z), 0, 1); }); }

    // ---- In the step

    /// <summary>The war's own part of a tick, one thread, always in this order. Groups have thought, nobody has moved yet.</summary>
    /// <remarks>v0.3.7 (pace, F19): each part has its own clock (W, BattleSim.cs WarParts), measuring only; the order is as before.</remarks>
    private void StepWar()
    {
        var t = System.Diagnostics.Stopwatch.GetTimestamp();
        StepDefences(); /* v0.1.2 (defences W3): the night, spotlights, wire and traps (BattleSim.War.Wire.cs) */ W(0, ref t); Survey(); W(1, ref t); Ask(); W(2, ref t); StepRides(); W(3, ref t);
        if (!Frozen(Side.Humans))
        {
            StepSupply(); W(4, ref t); StepBuilding(); W(5, ref t); StepMaking(); W(6, ref t); StepCalls(); W(7, ref t); StepKitCrates(); /* v0.3.2 (contract; v032-orbit, BattleSim.V032.cs) */ W(8, ref t); StepPosts(); /* v0.3.4 (contract; v034-sky): the Sky guns and Gun nests, one thread */ W(9, ref t); StepAide(); W(10, ref t);
            if (!PlayedByPerson(Side.Humans)) StepHumanMind(); /* v0.3: whenever no person plays the ship (a far one who left too); v0.2.1 (humanai): the ship played by the computer in a war played as the bugs (BattleSim.War.HumanMind.cs) */ W(11, ref t);
            if (_tick % 20 == 7) { StepDigIn(); StepRepairDepots(); } /* Build 5 (C0): once a second */ W(12, ref t); StepAges(); /* v0.3.3 (contract; v033-ages): a section falls (BattleSim.V033.cs) */ W(13, ref t);
        }
        if (!Frozen(Side.Bugs)) { StepHive(); W(14, ref t); if (_tick % 5 == 3) StepVergers(); W(15, ref t); StepFlights(); /* v0.3.3 (contract): v033-hill, v033-bomber (BattleSim.V033.cs) */ W(16, ref t); }
        FindOre(); W(17, ref t); StepSight(); W(18, ref t); Rot(); W(19, ref t); if (_tick % 200 == 0) Marks(); _w!.Ways.Turn(_tick); W(20, ref t); _g.Tidy(_tick); W(21, ref t); ChooseEyes(); W(22, ref t); if (_tick % 1200 == 0) _field.Land!.Tidy(); W(23, ref t);
        if (_tick % ISimView.TicksPerSecond == 7) { StepMedics(); StepChrisms(); /* v0.3.1 (contract; v031-medbug, BattleSim.War.Chrism.cs) */ } W(24, ref t); StepDanger(); /* v0.3.1 (v031-bugmove): the danger maps fade and are swept (BattleSim.War.Danger.cs) */ W(25, ref t);
        if (_tick % ISimView.TicksPerSecond == 11) Step035(); /* v0.3.5 (contract): v035-siege fires, v035-bugs the big dead, v035-raid the young (BattleSim.V035.cs) */ Step0310(); /* v0.3.10 (contract): the aircraft and all about them (BattleSim.V0310.cs) */ W(26, ref t);
    }

    /// <summary>Once a second everybody who has far to go says where, so the maps he walks by are kept.</summary>
    private void Ask()
    {
        var w = _w!; for (var k = _tick % 20; k < Infantry; k += 20) { var q = _squads[k]; if (q.Way > 0 && q.Able > 0) { if (q.Order is Order.Reinforce or Order.Counter or Order.FallBack) SetOut(q); else q.Way = 0; } }
        for (var k = _tick % 20; k < _houses.Length; k += 20) { var h = _houses[k]; if (h.Able == 0) continue; float dx = h.GoX - h.X, dz = h.GoZ - h.Z; if (dx * dx + dz * dz < 50 * 50 && h.Plan != Plan.Attack) h.Way = 0; else { var legs = h.Plan == Plan.Attack && h.Leg != 0 && !h.Forced; float gx = legs ? h.Leg == 3 ? h.ViaX : h.RallyX : h.GoX, gz = legs ? h.Leg == 3 ? h.ViaZ : h.RallyZ : h.GoZ; var home = !legs && HomeGround(gx, gz); h.Way = 1 + w.Ways.Ask(home ? w.Hive.X : gx, home ? w.Hive.Z : gz, _tick, h.X, h.Z, bug: !h.Forced && HearsHive(h)); } /* v0.3.1 (03 B.2): a household that hears the Hive goes round its killing grounds; a charge (06) and the cut off take the plain way. (03 B.4) Falling back, its map leads to the leg's point (the rally, then the new side), not the aim */ }
    }

    private void SetOut(Squad q) => q.Way = 1 + _w!.Ways.Ask(q.GoX, q.GoZ, _tick, q.X, q.Z);
    private bool HomeGround(float x, float z) { float dx = x - _w!.Hive.X, dz = z - _w.Hive.Z; return dx * dx + dz * dz < 260 * 260; }

    /// <summary>The dead are gone after a while, so their places serve again.</summary>
    private void Rot() { var lie = _d.Builders.DeadLie; for (var i = _tick % 40; i < _b.Length; i += 40) { ref var b = ref _b[i]; if (b.Act == Act.Dead && !b.Gone && b.Carrier < 0 && b.ActTime > lie && !IsCarcass(i) /* v0.3.5 (contract; v035-bugs, C15): a big dead bug lying as cover never rots while it holds iron */) b.Gone = true; } }

    private void Marks() { var w = _w!; w.Mark = (w.Mark + 1) % 12; for (var s = 0; s < 3; s++) for (var g = 0; g < WarState.Goods; g++) { w.InWas[w.Mark, s, g] = w.In[s, g]; w.OutWas[w.Mark, s, g] = w.Out[s, g]; } }


    // ---- Eyes and ways

    /// <summary>While the table is made: two squads look about from where they stand, and the ground for the next is made ready in four parts.</summary>
    private void LookWar(int part) { var w = _w!; if (part < LookPieces) _g.LookPart(part / Footing.LookParts, part % Footing.LookParts); else if (w.Look2 >= 0 && _squads[w.Look2] is { Able: > 0 } q) _g.Prepare(new Vector3(q.X, 0, q.Z), part - LookPieces, 4); }
    /// <summary>v0.3.11 (frame): the two looks' pieces of work while the table is made, and the four of the ground for the next.</summary>
    private const int LookPieces = 2 * Footing.LookParts, WarEyes = LookPieces + 4;
    /// <summary>Just before: the two stand where they look from now (nobody may ask for a squad's eyes where they no longer are).</summary>
    private void BeginLooks() { var w = _w!; for (var n = 0; n < 2; n++) { var k = n == 0 ? w.Look0 : w.Look1; if (k >= 0) if (_squads[k].Able == 0) _g.Lookout[k] = Nowhere; else See(k); _g.BeginLook(n, k); } }
    private void See(int squad) { var q = _squads[squad]; _g.EyeIn(squad, -1); if (RoomEyeOf(q, out var eye)) { _g.Lookout[squad] = eye; return; } /* v0.1.2 (rooms W4): at its highest manned window */ var tower = false; TowerEye(q, ref eye, ref tower); if (tower) { _g.Lookout[squad] = eye; _g.EyeIn(squad, BunkerOf(q)?.Slot ?? -1); /* v0.3.4 (v034-garrison, review 1): it looks over its own roof's edge */ return; } /* v0.3.4 (contract; v034-garrison): told into a gun tower, up at its roof line */ _g.Lookout[squad] = new Vector3(q.X, _g.Walk(q.X, q.Z) + 1.4f, q.Z); }

    /// <summary>From here in the long way hands over to the near one (m), and how far out the near one is still asked: as far as it looks (Footing.Link).</summary>
    private const float NearFrom = 60, NearKeeps = 150;

    /// <summary>A person's way in a war: far off, down his squad's map; near, the fine way round what stands. Worked out twice a second, when the goal moves, and on reaching a corner.</summary>
    /// <remarks>v0.3.10 (issue 66): the hand-over. The map stops leading 64 m from the middle of its goal's 64 m square, up to 109 m from the goal itself, and the near way began at 60 m: between
    /// the two a man went straight at the goal. So one led round a long wall by the near way was turned straight back at it as soon as the way round took him past 60 m, and walked to and
    /// fro. Now: where the map doesn't lead, the near way is asked; once it gets there he keeps to it, past 60 m too; and where it doesn't (a wall longer than it looks), he keeps to the map inside 60 m.</remarks>
    private float LongWay(ref Body b, float x, float z)
    {
        float dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz), gx = x - b.WayGX, gz = z - b.WayGZ, wx = b.WayX - b.X, wz = b.WayZ - b.Z; var same = b.WayAt > 0 && gx * gx + gz * gz < 1;
        var near = d < NearFrom || same && b.WayFine && d < NearKeeps; if (same && _tick - b.WayAt < 10 && wx * wx + wz * wz > (near ? 0.5f : 4)) return b.WayLong;
        var way = b.Side == Side.Humans && (uint)b.Group < (uint)_squads.Length ? _task[_squads[b.Group].First + b.Slot].Way - 1 : -1; b.WayAt = _tick; b.WayGX = x; b.WayGZ = z; b.WayFine = false;
        if (!near) { if (Along(ref b, way, false)) return b.WayLong = d; if (d >= NearKeeps) { b.WayX = x; b.WayZ = z; return b.WayLong = d; } }
        var fine = _g.Way(b.X, b.Z, x, z, out var fx, out var fz); b.WayFine = fine < 1e8f;
        if (!b.WayFine && way >= 0 && _w!.Ways.EndsWithin(way, x, z, d) /* only while its end is nearer the goal than he is, or he would pace between the two */ && Along(ref b, way, true)) return b.WayLong = d; b.WayX = fx; b.WayZ = fz; return b.WayLong = fine < 1e8f || d < NearFrom ? fine : d;
    }

    /// <summary>The next point down a way map, smoothed, looking ahead (v0.1.2, squads W4); step by step where something stands between. Close: to the map's very end. False: the map doesn't lead from here.</summary>
    private bool Along(ref Body b, int way, bool close)
    {
        if (way < 0 || !_w!.Ways.Next(way, b.X, b.Z, out var x, out var z, smooth: true, close: close)) return false; if (!_g.Clear(b.X, b.Z, x, z) && _w.Ways.Next(way, b.X, b.Z, out var sx, out var sz, 2, close: close)) { x = sx; z = sz; }
        b.WayX = x; b.WayZ = z; return true;
    }

    /// <summary>The same for a bug: down its household's map, until it is near. Round the Hive they know every stone.</summary>
    /// <remarks>v0.1.2 (defences W3, B10 critic 3): near the goal bodies walk straight, so wire stood before a trench would never turn them by the way maps alone: a small bug about to walk into
    /// standing wire, whose Psybug didn't choose to go through, turns along it to the nearer gap or end (or mills along it past wire.detourMost; BattleSim.War.Wire.cs WireTurn).</remarks>
    private bool WayOut(ref Body b, Household h, float tx, float tz, float d, out float ox, out float oz)
    {
        var found = WayDown(ref b, h, tx, tz, d, out ox, out oz); if (WireTurn(ref b, h, found ? ox : tx - b.X, found ? oz : tz - b.Z, out var wx, out var wz)) { ox = wx; oz = wz; return true; } return found;
    }

    private bool WayDown(ref Body b, Household h, float tx, float tz, float d, out float ox, out float oz)
    {
        ox = oz = 0; if (d < 60 || h.Way == 0 || HomeGround(tx, tz) && HomeGround(b.X, b.Z) || !_w!.Ways.Next(h.Way - 1, b.X, b.Z, out var nx, out var nz, smooth: true)) return false; // v0.1.2 (squads W4): smoothed, looking ahead
        ox = nx - b.X; oz = nz - b.Z; var l = MathF.Max(0.1f, MathF.Sqrt(ox * ox + oz * oz)); var lane = LaneOf(b) * 26; /* v0.3.1 (03 A.5): the lane drifts, so no bug keeps one file the whole way */ float ux = ox / l, uz = oz / l; ox -= uz * lane; oz += ux * lane; if (_g.Clear(b.X, b.Z, b.X + ox, b.Z + oz)) return true;
        // Something stands there: straight down the map, and round a corner step by step.
        if (!_g.Clear(b.X, b.Z, nx, nz) && _w.Ways.Next(h.Way - 1, b.X, b.Z, out var mx, out var mz, 2)) { nx = mx; nz = mz; } ox = nx - b.X; oz = nz - b.Z; return true;
    }

    /// <summary>v0.3.1 (v031-bugmove, 03 A.5): a bug's place across the war lane, -0.5 .. 0.5: from its Id, drifting to a new place every tactics bugs.stride.laneEvery seconds (eased, not a jump).</summary>
    private float LaneOf(in Body b)
    {
        var every = MathF.Max(1, Sd.LaneEvery) * ISimView.TicksPerSecond; var t = (_tick + ((uint)b.Id * 2654435761u >> 20)) / every; var n = (uint)MathF.Floor(t); var f = t - n; f = f * f * (3 - 2 * f);
        float a = Unit(Mix((uint)b.Id, n)), c = Unit(Mix((uint)b.Id, n + 1)); return a + (c - a) * f - 0.5f;
    }

    /// <summary>A bug of a sleeping nest that lies where it should needs hardly any thought; so does one of an awake nest that waits where no enemy is near (hive: crowds that wait are cheap).</summary>
    private bool Still(int i, ref Body b, Household h) => b.Act == Act.Idle && b.Hurt <= 0 && (_tick + i & 15) != 0 && h.Plan == Plan.Mass && (!h.Awake || b.Threat < 0 && _tick - h.StungAt > 100 && CalmAt(b.X, b.Z, Side.Bugs));
    /// <summary>Sleeping nests think seldom, empty ones never.</summary>
    private bool Dozes(Household h) => h.Used == 0 || !h.Awake && (_tick + h.I) % 80 != 0;

    private ulong HashWar(ulong h)
    {
        var w = _w!; foreach (var s in w.Buildings) { h = Dice.Mix(h ^ BitConverter.SingleToUInt32Bits(s.Hp) ^ (ulong)BitConverter.SingleToUInt32Bits(s.Built) << 32); for (var g = 1; g < WarState.Goods; g++) h = Dice.Mix(h ^ (ulong)(uint)s.Has[g]); h = Dice.Mix(h ^ (ulong)(uint)s.Queue.Count ^ BitConverter.SingleToUInt32Bits(s.Part + s.Work)); } h = Dice.Mix(h ^ (ulong)(uint)w.Sight.Version); foreach (var p in w.Planet.Patches) h = Dice.Mix(h ^ (ulong)(uint)p.Left ^ (p.Found ? 1UL << 40 : 0)); foreach (var r in w.Rides) if (r.Lift != Lift.None) h = Dice.Mix(h ^ (ulong)r.Lift ^ (ulong)(uint)r.Squad << 8 ^ (ulong)(uint)r.Since << 32); return Dice.Mix(h ^ (ulong)(uint)w.WokenAt ^ w.Ways.Worn);
    }
}
