namespace Dirtside.Sim.Battle;

// v0.3.4 contract (wave 0), E:/Dirtside-data/v034-prep/contract.md: every new block of numbers the seven plans name, with the plans' first numbers as defaults (the files hold the same).
// Owned by the contract; each block says the track that reads it, and that track may append numbers to its own record (one record, one owner). Until the track is joined nothing reads
// it, so the game plays as v0.3.3. Numbers added to older records (BuildingData, PortData, MakeData, LessonData, StartData, BunkerData, DrawingData, HiveData, StoreRoomData, LabourCarryData,
// EnoughData, RuinsData, CrewsData, MasonsData, BugPlayerData, HumanAiData, MournerData) are marked "v0.3.4 (contract)" there. Numbers are first numbers; balance is the owner's.
public sealed partial class BattleData
{
    // ---- war.json (read in BattleData.Load, "v0.3.4" line)
    /// <summary>war.json walls (v034-walls, B01).</summary>
    public WallsData Walls = new();
    /// <summary>war.json gate (v034-walls, B02).</summary>
    public GateData Gate = new();
    /// <summary>war.json ridge (v034-walls, B07): the bugs' grown bank.</summary>
    public RidgeData Ridge = new();
    /// <summary>war.json skyGun (v034-sky, B03): the Sky gun pit and its mount.</summary>
    public SkyGunData SkyGun = new();
    /// <summary>war.json skyRound (v034-sky): a 30 mm sky round's burst.</summary>
    public SkyRoundData SkyRound = new();
    /// <summary>war.json gunNest (v034-sky, B17).</summary>
    public GunNestData GunNest = new();
    /// <summary>war.json thatch (v034-thatch, B04): the anti-air vehicle and its mount.</summary>
    public ThatchData Thatch = new();
    /// <summary>war.json muster (v034-garrison, B10): where the Muster hall's men come out, and its trampled yard.</summary>
    public MusterData Muster = new();
    /// <summary>war.json magazine (v034-stores, B13).</summary>
    public MagazineData Magazine = new();
    /// <summary>war.json quarry (v034-stores, B11): the stepped pit a quarry cuts.</summary>
    public QuarryData Quarry = new();
    /// <summary>war.json buildPages (v034-hand, B19): the names of our build list's pages, in order (bug pages are bug words).</summary>
    public string[] BuildPages = ["Work", "Army", "Defences", "Aircraft"];
    // ---- hive.json top-level blocks beside "hive" (so HiveData is not touched for them)
    /// <summary>hive.json warrens (v034-hive, B06): housing the bugs grow.</summary>
    public WarrensData Warrens = new();
    /// <summary>hive.json husk (v034-hive, B15): an unburnt bug work's husk.</summary>
    public HuskData Husk = new();
    /// <summary>hive.json strip (v034-hive, B15): Biters carrying our ruins and wrecks home.</summary>
    public StripData Strip = new();
    /// <summary>hive.json cistern (v034-hive, B16).</summary>
    public CisternData Cistern = new();
    /// <summary>hive.json feeling (v034-hive, B26): the Listening floor (not "listen": that block is our listening posts').</summary>
    public FeelingData Feeling = new();
    /// <summary>hive.json loads (v034-hive, B25): lesson "loads", wide baskets.</summary>
    public LoadsData Loads = new();
    /// <summary>hive.json ridges (v034-walls, B07): the computer Hive's ridges.</summary>
    public HiveRidgesData Ridges = new();

    /// <summary>v034-walls (B01). Every: m of a crib (one book piece); Half: its half thickness; Height: its height (m); Step, StepAt, StepWide: the fire step's height, m inside the axis, radius;
    /// DitchAt: m outside the axis the ditch runs; PieceHp: a crib's health; VsBlast: share of a blast a crib takes; Teeth: share of a bite against its armour; Bite: times for Biters;
    /// VsBlade: times the Verger's blade; Need: what a known wall adds to the Hive's need; Under: chance more of a tunnel raid under a known wall; Redig: team-seconds to dig a filled ditch
    /// stretch again; JointClear: m round a building of ours inside which a crib is a gap; Clear: m from a crib's face within which a body keeps it from standing; Fill: radius of the earth put
    /// back in a ditch; Spill: m out a breached crib's earth spills; CribSeen, CribCut: m past its reach a bug sees a crib between it and its man, and cuts at it.</summary>
    public sealed record WallsData(float Every = 3, float Half = 0.6f, float Height = 2.2f, float Step = 1.3f, float StepAt = 1.5f, float StepWide = 1.4f, float DitchAt = 2.4f, float PieceHp = 3000,
        float VsBlast = 0.5f, float Teeth = 0.5f, float Bite = 2, float VsBlade = 1, float Need = 4, float Under = 0.35f, float Redig = 20, float JointClear = 0.3f,
        float Clear = 0.15f, float Fill = 1.8f, float Spill = 1.2f, float CribSeen = 3, float CribCut = 2.5f,
        /* v0.3.5 (contract; v035-siege, C14): a plated crib's health, the share of a bite against its armour, the share of a blast it takes */ float PlateHp = 6000, float PlateTeeth = 0.3f, float PlateBlast = 0.35f);

    /// <summary>v034-walls (B02). Open: m within which one of ours heading to it opens it; Shut: m within which a bug shuts it; Gap: m round its span a body holds it open; Swing: s the
    /// leaves take; Hold: s at least between two changes; Bite: times for Biters; Snap: m from a wall's axis it snaps on; Apart: m between two gates on a wall; Clean: team-seconds to clean resin; Causeway: radius of the earth under it, and how far past its leaves the ditch and step stop;
    /// FastReach: m further out at most a fast vehicle opens it; Held: s one of ours stands held at it before it opens; Heading: cosine within which one of ours heads at it; Seal: a Glue
    /// throw's splash times this seals it.</summary>
    public sealed record GateData(float Open = 12, float Shut = 15, float Gap = 0.5f, float Swing = 2, float Hold = 3, float Bite = 4, float Snap = 4, float Apart = 12, float Clean = 20,
        float Causeway = 2.2f, float FastReach = 24, float Held = 0.5f, float Heading = 0.3f, float Seal = 2.4f);

    /// <summary>v034-walls (B07). Every: m of a piece; Half: its band's half width (m); Height, Radius: the mound; MenSlow: our men's pace on it; PieceHp: a piece's health; VsBlast: share of a blast;
    /// CharredR, CharredH: a burnt piece's hump (shares of Radius, Height); Front, FrontReach: m aside of its growing front the Masons stand, m from it they count.</summary>
    public sealed record RidgeData(float Every = 3, float Half = 2.0f, float Height = 2.2f, float Radius = 2.4f, float MenSlow = 0.35f, float PieceHp = 2400, float VsBlast = 0.6f,
        float CharredR = 0.7f, float CharredH = 0.25f, float Front = 2, float FrontReach = 3);

    /// <summary>The sky mount rule's numbers (v034-sky writes the rule, BattleSim.War.SkyGun.cs; v034-thatch uses it): Reach (m, true 3D), Least, Most (degrees it lays), Lowest (m above the
    /// ground a burst may be), Traverse, Elevate (rad/s with a whole crew), Rate (rounds/s), Burst (rounds), Pause (s between bursts), Speed (m/s of a round), AimError (degrees), FuzeError
    /// (share of the range), Barrels, Fan (degrees between barrels), MuzzleUp, MuzzleOut (m from the mount's foot), Look (s between target picks), OnBearing (degrees laid within which it
    /// fires), HandCone (degrees round the crosshair a flyer sets the fuze by hand). Gap (v034-sky): m between two barrels side by side.</summary>
    public sealed record SkyMountData(float Reach = 350, float Least = 8, float Most = 85, float Lowest = 12, float Traverse = 1.2f, float Elevate = 0.9f, float Rate = 4, int Burst = 8, float Pause = 1.2f,
        float Speed = 900, float AimError = 0.6f, float FuzeError = 0.04f, int Barrels = 2, float Fan = 0, float MuzzleUp = 1.6f, float MuzzleOut = 1.2f, float Look = 0.25f, float OnBearing = 1.5f, float HandCone = 4,
        float Gap = 0.36f);

    /// <summary>v034-sky (B03). Mount: the twin mount (SkyMountData); Rounds: ready rounds by the mount at most; PerShell: rounds in one Shells good; HoodShare: share of a blast that reaches
    /// the crew under the hood; Posts: [left, ahead, turn degrees] of the layer, loader and spotter in the mount's own frame (they turn with the hood). Hood: m round the mount the hood
    /// covers (its crew within it are hidden and shielded).</summary>
    public sealed record SkyGunData(SkyMountData? Mount = null, int Rounds = 40, int PerShell = 10, float HoodShare = 0.15f, float[][]? Posts = null, float Hood = 1.6f) { public SkyMountData M => Mount ?? new(); }

    /// <summary>v034-sky: a sky round's burst (kg as Blast's size; Damage; Pen). It reaches only what flies.</summary>
    public sealed record SkyRoundData(float Kg = 0.08f, float Damage = 140, float Pen = 2);

    /// <summary>v034-sky (B17). Arc: degrees of its fire, centred on its facing; Rounds: belts' rounds kept by the gun at most; Muzzle: the gun's height (m); Posts: [left, ahead, turn degrees]
    /// of the gunner and the loader in the gun's frame (they turn with it); Magazine: rounds in one belt; Out: m from the post to the muzzle.</summary>
    public sealed record GunNestData(float Arc = 120, int Rounds = 2400, float Muzzle = 1.15f, float[][]? Posts = null, int Magazine = 200, float Out = 1.0f);

    /// <summary>v034-thatch (B04). Most: at once; Crew; Rounds aboard at most; PerShell: rounds in one Shells good; CrateEvery: s between two refills from a store in reach; Moving: share of
    /// the mount's turning while the hull moves; Mount: its three-barrel mount (SkyMountData). Appended by v034-thatch: Health (what it is made with), Road, Ground (m/s on roads and off them),
    /// FollowGap (m from the squad it follows within which it stops).</summary>
    public sealed record ThatchData(int Most = 4, int Crew = 3, int Rounds = 450, int PerShell = 10, float CrateEvery = 10, float Moving = 0.6f, SkyMountData? Mount = null,
        float Health = 2400, float Road = 7.5f, float Ground = 5, float FollowGap = 18) { public SkyMountData M => Mount ?? new(Least: 5, Traverse: 1.0f, Elevate: 0.8f, Rate: 6, Burst: 12, Pause: 1.5f, AimError: 0.8f, Barrels: 3, Fan: 1.5f, MuzzleUp: 2.85f, MuzzleOut: 2.4f); }

    /// <summary>v034-garrison (B10). Out: m past a line building's front its made men come out; Yard: radius (m) of the ground each squad made there tramples; Wear: how much each squad
    /// wears it (bare ground that never grows back); Rally: m past the front a new line's meeting point stands until the player sets one; PlateKeep: steel the ship's computer player keeps
    /// over a Plated bunker's price before it plates one (B27).</summary>
    public sealed record MusterData(float Out = 4, float Yard = 3, float Wear = 0.25f, float Rally = 14, int PlateKeep = 30);

    /// <summary>v034-stores (B13). Cartridges, Shells, Rockets: its room of each; BlowsAt: share of its whole room over which it goes up when it falls; BlastKg, BlastDamage, BlastPen: the blast;
    /// VsBuildings: times against buildings.</summary>
    public sealed record MagazineData(int Cartridges = 1200, int Shells = 600, int Rockets = 200, float BlowsAt = 0.25f, float BlastKg = 60, float BlastDamage = 2100, float BlastPen = 5, float VsBuildings = 2);

    /// <summary>v034-stores (B11). StepEvery: stone dug per step cut; Steps: steps at most; StepDepth: m each step goes down; Inset: m in from the footprint's edge.</summary>
    public sealed record QuarryData(int StepEvery = 600, int Steps = 4, float StepDepth = 0.6f, float Inset = 1.5f);

    /// <summary>v034-hive (B06). Low, Tall: bugs of room a housing warren adds; TallGrowth: the growth a tall one needs; Most: housing warrens one place holds; Every: s between the computer Hive's
    /// looks; Full: the share of its room at which the computer Hive grows one.</summary>
    public sealed record WarrensData(int Low = 250, int Tall = 750, int TallGrowth = 3, int Most = 6, float Every = 120, float Full = 0.85f);

    /// <summary>v034-hive (B15). Lasts: s an unburnt bug work's husk stays; Share: of the price paid to grow it again on its husk; Start: how far grown it starts; Snap: m within which a growing
    /// is put on a husk of its kind.</summary>
    public sealed record HuskData(float Lasts = 1200, float Share = 0.4f, float Start = 0.5f, float Snap = 8);

    /// <summary>v034-hive (B15). Reach: m a free Biter goes for a ruin or wreck; Calm: m with no man of ours; Trip: iron one Biter carries; Seconds: s of work for a load; Most: Biters at once.</summary>
    public sealed record StripData(float Reach = 300, float Calm = 60, int Trip = 5, float Seconds = 8, int Most = 8);

    /// <summary>v034-hive (B16). Room: of each good a standing Cistern adds; Spill: share of its part of the store that lies in its husk when it falls; Far: m from a dig to its burrow over which
    /// the computer Hive grows one.</summary>
    public sealed record CisternData(int Room = 1500, float Spill = 0.5f, float Far = 150);

    /// <summary>v034-hive (B26). Reach: m a Listening floor feels; Every: s between its feelings; Blur: m a felt mark is moved by at most; Lasts: s a felt ring is shown.</summary>
    public sealed record FeelingData(float Reach = 600, float Every = 10, float Blur = 40, float Lasts = 60);

    /// <summary>v034-hive (B25). Basket: what a Basket bug carries once "loads" is known.</summary>
    public sealed record LoadsData(int Basket = 10);

    /// <summary>v034-walls (B07): the computer Hive's ridges. After: s since a place was last threatened within which it grows them; Out: m from the place; Piece: m of each line; Pieces: lines;
    /// Near: m within which a Ridge already counts.</summary>
    public sealed record HiveRidgesData(float After = 600, float Out = 75, float Piece = 30, int Pieces = 3, float Near = 150,
        /* v0.3.5 (contract; v035-bugs, C09): arcs it tries for a place's ridges, each further out by OutMore m */ int Rings = 3, float OutMore = 40);
}
