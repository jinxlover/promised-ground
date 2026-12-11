namespace Dirtside.Sim.Battle;

// v0.3.2 contract (wave 0), E:/Dirtside-data/v032-prep/contract.md: every new block of numbers the seven plans name, with the plans' first numbers as defaults (the files hold the same).
// Owned by the contract. Each block says the track that reads it; until that track is joined nothing reads it, so the game plays as v0.3.1. Numbers added to older records
// (SightData, SupplyData, BuilderData, HiveData, SelfCareData, SergeantData, Tube, SteerData, HumanAiData, RagdollData, RoundsLook, PlanetLook) are marked "v0.3.2 (contract)" there.
public sealed partial class BattleData
{
    // ---- Top-level blocks (read in BattleData.Load, "v0.3.2" line).
    /// <summary>war.json overhead and calls (v032-orbit, G01).</summary>
    public OverheadData Overhead = new(); public CallData[] Calls = [];
    /// <summary>war.json mines and flares (v032-field, G10, G16).</summary>
    public MinesData Mines = new(); public FlaresData Flares = new();
    /// <summary>weapons.json hold and walk (v032-guns, G04).</summary>
    public HoldData Hold = new(); public WalkData Walk = new();
    /// <summary>armour.json oxShells (v032-guns, G21).</summary>
    public OxShellsData OxShells = new();

    /// <summary>war.json overhead (v032-orbit): at most Most calls on their way; Mark: s a man points before the canister falls; MarkerFall: s it falls; SmokeWide, SmokeAfter: the orange smoke's width (m)
    /// and how long it stands after the last landing (s). Sky*: where orbital rounds come from (the ship's bearing, degrees; across per metre down; the height they leave; their fall in s). Flight*: the bombing
    /// craft (height and speed over the line, craft in a vee, the gap between them, m before and after the line they are drawn, the dive m). Crush*: a drop crushes within CrushR m, with
    /// that damage and penetration. Scorch: burnt ground as the crater's radius times this. BugDanger: the near danger written over a ring for the Hive's bugs. Clear: m beyond a ring our men step out to.
    /// v032-orbit review: MarkHeld: s the pointing man may be kept from it (pinned, ducking) before the next who sees it takes over; MarkMost: s a call may wait to be pointed out in all
    /// before it is called off and paid back; OffShown: s "Called off" stands on the ground.</summary>
    public sealed record OverheadData(int Most = 4, float Mark = 3, float MarkerFall = 2.5f, float SmokeWide = 6, float SmokeAfter = 10, float SkyYaw = 250, float SkySlant = 0.3f, float SkyHeight = 900,
        float SkyFall = 3, float FlightHeight = 70, float FlightSpeed = 90, int FlightCraft = 3, float FlightGap = 10, float FlightIn = 1200, float FlightOut = 1200, float FlightDive = 400,
        float CrushR = 1.6f, float CrushDamage = 4000, float CrushPen = 6, float Scorch = 1.5f, float BugDanger = 2, float Clear = 6,
        float MarkHeld = 18, float MarkMost = 60, float OffShown = 3);

    /// <summary>war.json calls (v032-orbit): one call from orbit. Kind: shelling, bombing, supply, weapons. Cooldown, Delay (s of smoke); Radius (a click's circle) or Length (a bombing run's line);
    /// Rounds of Kg over Over s, each Damage, Pen, VsBuildings, Spread (m scatter), leaving a fire (FireR m, FireSeconds, FireHot); the price Iron, Shells, Coal; a supply drop's fill
    /// (FillCartridges, FillShells, FillRockets) and Building (its war.json kind); a weapon drop's Kits, Sets of each, FitSeconds to fit a squad within Reach m.</summary>
    public sealed record CallData(string Name = "", string Shown = "", string Means = "", CallKind Kind = CallKind.Shelling, float Cooldown = 300, float Delay = 30, float Radius = 0, float Length = 0,
        int Rounds = 0, float Over = 0, float Kg = 0, float Damage = 0, float Pen = 0, float VsBuildings = 1, float Spread = 0, float FireR = 0, float FireSeconds = 0, float FireHot = 0,
        int Iron = 0, int Shells = 0, int Coal = 0, int FillCartridges = 0, int FillShells = 0, int FillRockets = 0, string Building = "", string[]? Kits = null, int Sets = 0, float FitSeconds = 8, float Reach = 12, /* v0.3.3 (contract; v033-ages): the research (a make name) it needs first, else "Needs Research" */ string? Needs = null,
        /* v0.3.5 (contract): false keeps the row off the calls bar and refused (as a building row's canBuild; the Plug's row until v035-orders flips it) */ bool CanCall = true)
    {
        /// <summary>What the call costs before what a drop packs (the track adds that).</summary>
        public Cost Price => new(Iron, 0, Coal, 0, Shells: Shells);
    }

    /// <summary>war.json mines (v032-field, G10): a belt of pieces like wire, a mine every Every m along in Rows rows Across m apart; Half: m round a mine a foot sets it off; Sniff: m a Biter
    /// finds one; LeastMass: lighter bugs don't set one off; Kg, Damage, Pen: its burst; VsBuildings; VsBlast: share of a blast a mine takes; PieceHp; Tell: m of the same belt found when one goes
    /// off; Dig: s a Biter works one loose; Iron: what it carries home; FetchReach: m a Biter is sent from; Calm: no man of ours this near; CarryPace: its pace home with one in its jaws (share
    /// of its walk); RunFrom: m beyond which it runs to the mine or home rather than walks.</summary>
    public sealed record MinesData(float Every = 4, int Rows = 2, float Across = 3, float Half = 0.6f, float Sniff = 2.5f, float LeastMass = 0.5f, float Kg = 2, float Damage = 450, float Pen = 4,
        float VsBuildings = 1, float VsBlast = 1, float PieceHp = 60, float Tell = 14, float Dig = 6, int Iron = 2, float FetchReach = 90, float Calm = 40, float CarryPace = 0.85f, float RunFrom = 60);

    /// <summary>war.json flares (v032-field, G16): Dark: share of night before a squad fires one; Every: s between a squad's flares; Spacing: m from another burning flare; Near, Far: m out it is aimed;
    /// Ready: s to fire; Rise: s to the top; Height: m; Sink: m/s as it hangs; Burn: s alight; Fade: the last s dimming; Radius: m of ground it lights; Slots: point lights for flares and Glow:
    /// their strength (the picture); Hold: s he keeps the tube up after it fires; After: s past Ready before he throws or fires again.</summary>
    public sealed record FlaresData(float Dark = 0.35f, float Every = 25, float Spacing = 90, float Near = 30, float Far = 160, float Ready = 1.2f, float Rise = 3, float Height = 140, float Sink = 3.5f,
        float Burn = 35, float Fade = 5, float Radius = 120, int Slots = 3, float Glow = 60, float Hold = 0.4f, float After = 1);

    /// <summary>weapons.json hold (v032-guns, G04): the trip line lies (fastest bug's run) x (flight + Report + the crew's ready) + Margin m out; tripped: Quick salvos, then one every Every s
    /// while bugs cross; Quiet s with none and the guns wait again; Side: m the trip line runs past the block each side.</summary>
    public sealed record HoldData(float Report = 2, float Margin = 4, int Quick = 3, float Every = 10, float Quiet = 10, float Side = 6);
    /// <summary>weapons.json walk (v032-guns, G04): a walking barrage steps Step m every Seconds s, Shells salvos a step, at most Most steps; squads following keep Follow m behind it,
    /// and at least Clear m past the next salvo's danger edge (v032-guns review).</summary>
    public sealed record WalkData(float Step = 20, float Seconds = 21, int Shells = 2, int Most = 12, float Follow = 40, float Clear = 6);

    /// <summary>armour.json oxShells (v032-guns, G21): the Ox's three shell kinds, all from its shells aboard. Swap: share of a reload to change the round in the breech.</summary>
    public sealed record OxShellsData(float Swap = 0.5f, OxPierceData? Pierce = null, OxSmokeData? Smoke = null);
    /// <summary>The piercing slug: Damage and Pen; Through: bodies more it goes through after a kill, keeping Keep each time, finding the next within Reach m; Kg: its small burst on the ground.</summary>
    public sealed record OxPierceData(float Damage = 1400, float Pen = 12, int Through = 2, float Keep = 0.6f, float Reach = 8, float Kg = 0.3f);
    /// <summary>The smoke round's cloud width (m).</summary>
    public sealed record OxSmokeData(float Wide = 14);

    /// <summary>steer.json steer.nest (v032-guns, G06): a machine gun nest taken by hand: Spread (times the hand spread), Arc (degrees a trench lip turns), Fov and ScopeFov (degrees), LipUp
    /// (m the gun sits up on the lip), Pitch (degrees the gun dips or rises); PitAim: m out at most a gun pit taken by hand first aims (v032-guns review).</summary>
    public sealed record NestData(float Spread = 0.5f, float Arc = 120, float Fov = 60, float ScopeFov = 30, float LipUp = 0.15f, float Pitch = 20, float PitAim = 300);

    /// <summary>hive.json hive.summon (v032-bugs, G05): a patrol's Psybug that sees men within See m summons for Seconds s; heard, the nearest household at rest (at least Least bugs) whose burrow
    /// is within Reach m comes through its colony's ways at Speed m/s; the ground heaves Warn s Near m from the Psybug (never within Clear m of a man seen), then they pour out Pour a second.
    /// Food: paid for the dig-up. Again: s before the same household summons again; Every: s before the same place answers again; Most at once; Calm: s with no men seen before the answer
    /// walks home; Heave: m of the heave; Late: s after which bodies still not under stay home.</summary>
    public sealed record SummonData(float Seconds = 6, float See = 300, float Reach = 1500, float Speed = 120, float Warn = 6, float Near = 40, float Clear = 50, int Food = 40, int Least = 40,
        float Again = 240, float Every = 120, int Most = 4, float Calm = 60, float Heave = 7, float Pour = 6, float Late = 60);
    /// <summary>hive.json hive.patrol (v032-bugs, G08): each standing colony keeps Each patrols of Size bugs walking a round (Reach, Far, Wide, Ring m); Hive more from the Hive's own place once
    /// it has turned. First out Start s after the landing; a lost one replaced after Every s; one come home rests Home s. Linger: s at each point; Leg: s before it gives up a point. Seeing men:
    /// it fights at Odds fighters a man or men within Close m, else runs home with the news; back to its round after Calm s with none seen; at Flee of its start it runs home.
    /// HomeAt: m from its spot at which one sent home is home (its rest counts from then); Stung: s it fights on after a sting.</summary>
    public sealed record PatrolData(int Size = 16, int Each = 1, int Hive = 2, float Start = 180, float Every = 300, float Home = 60, float Reach = 6000, float Far = 2500, float Wide = 300,
        float Ring = 1200, float Linger = 20, float Leg = 900, float Odds = 2.5f, float Close = 60, float Flee = 0.5f, float Calm = 45, float HomeAt = 60, float Stung = 5);
}
