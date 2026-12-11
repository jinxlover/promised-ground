namespace Dirtside.Sim.Battle;

// v0.3.5 contract (wave 0), E:/Dirtside-data/v035-prep/contract.md: every new block of numbers the six plans name, with the plans' first numbers as defaults (the files hold the same).
// Owned by the contract; each block says the track that reads it, and that track may append numbers to its own record (one record, one owner). Until the track is joined nothing reads
// it, so the game plays as v0.3.4. Numbers added to older records (CallData, WallsData, HiveRidgesData, MasonsData, HumanAiData) are marked "v0.3.5 (contract)" there. Numbers are first
// numbers; balance is the owner's.
public sealed partial class BattleData
{
    // ---- war.json (read in BattleData.Load, "v0.3.5" line)
    /// <summary>war.json burning (v035-siege, C13): buildings of ours that burn until beaten out.</summary>
    public BurningData Burning = new();
    /// <summary>war.json fireHere (v035-orders, C10): a squad firing at a spot.</summary>
    public FireHereData FireHere = new();
    /// <summary>war.json recrew (v035-orders, C11): a new crew for a silent post.</summary>
    public RecrewData Recrew = new();
    /// <summary>war.json carcass (v035-bugs, C15): the big dead lie as cover.</summary>
    public CarcassData Carcass = new();
    /// <summary>war.json raid (v035-raid, C17): Take one alive.</summary>
    public RaidData Raid = new();

    /// <summary>v035-siege (C13). CatchUnder: a hit building of ours catches fire under this share of its whole health; Hurt: share of its whole health it loses a second while alight;
    /// Reach: its fire's radius as a share of its smaller half size (v035-siege: the men beating it out round its walls stand outside it); Every: s between the Fire happenings drawn on it; Spread: m from its box within which another of ours may catch;
    /// SpreadEvery: s between tries; SpreadChance: chance each try; BeatSeconds: team-seconds to beat it out; First: what an alight building adds to builders' choice (they go first);
    /// CallReach: m within which labourers on the automatic share are sent to it. v035-siege (its own numbers): Hold: s its fire on the ground is kept alight ahead (renewed each second);
    /// Embers: s its fire burns on after it is beaten out; Ashes: s its fire burns on after it falls or can burn no longer.</summary>
    public sealed record BurningData(float CatchUnder = 0.25f, float Hurt = 0.01f, float Reach = 0.8f, float Every = 10, float Spread = 6, float SpreadEvery = 10, float SpreadChance = 0.25f,
        float BeatSeconds = 20, float First = 200000, float CallReach = 150, float Hold = 2.5f, float Embers = 1, float Ashes = 2);

    /// <summary>v035-orders (C10). Seconds: how long a squad fires at the spot; Near: it stops when it sees a bug within this many m.</summary>
    public sealed record FireHereData(float Seconds = 30, float Near = 40);

    /// <summary>v035-orders (C11). Food: paid for each man of a new crew; Walk: how fast it goes to its post (share of a run).</summary>
    public sealed record RecrewData(int Food = 10, float Walk = 1);

    /// <summary>v035-bugs (C15). LeastMass: a dead bug at least this heavy lies as a block; Wide, High: the block across (share of its size) and high (share of its height);
    /// IronPerMass: iron in it for each unit of weight; Lies: s it lies at most before it rots with what iron is left (v0.3.5 review: a body never gone holds its nest's places).</summary>
    public sealed record CarcassData(float LeastMass = 50, float Wide = 0.8f, float High = 0.45f, float IronPerMass = 0.5f, float Lies = 1200);

    /// <summary>v035-raid (C17). Most: young out of their nursery at once; CallEvery: s between the young's calls; CallReach: m within which Psybugs answer; Guard: bugs take it back with none
    /// of ours within this many m; StudySeconds: s it is studied at the ship; StudyShare: share of the head research the study gives; Pace: carried at this share of a walk; AiEvery: minutes
    /// between the computer player's raids; AiReach: m past its edge it raids within; AiFrom: minutes of war before its first raid.
    /// v035-raid's own (appended): Again: m within which its squad, out of any building, takes a fallen cradle up again; FetchReach: m within which a Basket bug or Biter is sent for an
    /// unguarded cradle; AiMost: minutes before the computer player gives a raid up; ShipReach: m round the ship's ground an Unload counts as on the ship; ShipOut: m past the ship's
    /// longer half the cradle is set down for its study (it is studied while within that and supply.crateSetFrom more); DoorOut: m outside the Warren's way out the cradle is set down;
    /// WishSeconds: s a Take alive is kept while its squad is told elsewhere; AiTell: s between the computer player's orders to its raid squads; FetchMore: m past FetchReach a household
    /// may stand for its bugs to be sent.</summary>
    public sealed record RaidData(int Most = 1, float CallEvery = 20, float CallReach = 400, float Guard = 12, float StudySeconds = 180, float StudyShare = 0.5f, float Pace = 0.5f,
        float AiEvery = 20, float AiReach = 600, float AiFrom = 30, float Again = 30, float FetchReach = 300, float AiMost = 8, float ShipReach = 6, float ShipOut = 3.5f,
        float DoorOut = 2.5f, float WishSeconds = 30, float AiTell = 20, float FetchMore = 150);
}
