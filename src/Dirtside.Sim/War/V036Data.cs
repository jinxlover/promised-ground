namespace Dirtside.Sim.Battle;

// v0.3.6 contract (wave 0), E:/Dirtside-data/v036-prep/contract.md: every new block of numbers the five plans name, with the plans' first numbers as defaults (the files hold the same).
// Owned by the contract; each block says the track that reads it, and that track may append numbers to its own record (one record, one owner) with a settings line. Until the track is
// joined nothing reads it, so the game plays as v0.3.5. Numbers added to older records (RallyData, LiquidData, HiveData, BugPlayerData, LessonData, MakeData, HumanAiData) are marked
// "v0.3.6 (contract)" there or below. Numbers are first numbers; balance is the owner's.
public sealed partial class BattleData
{
    // ---- war.json (read in BattleData.Load, "v0.3.6" line)
    /// <summary>war.json bore (v036-bore, D09-D16): the Deep Bore, the same for both sides.</summary>
    public BoreData Bore = new();

    /// <summary>A price in data with every good the Deep Bore may ask (bore.ours, bore.theirs).</summary>
    public sealed record BorePrice(int Iron = 0, int Copper = 0, int Coal = 0, int Food = 0, int Steel = 0, int Stone = 0) { public Cost Cost => new(Iron, Copper, Coal, Food, Steel: Steel, Stone: Stone); }

    /// <summary>v036-bore (D09-D16). Seconds: drilling time; Reach: farthest target from the rig or the mouth (m); Radius: the ring it takes (m; at most 64, the online op limit);
    /// Kg, Damage, Pen, VsBuildings: ours' blast (munition BoreBlast, 22); Crater: the bowl's radius (m, at most 64); Deep: deepest the bowl may go (m; a floor only, at most 30);
    /// Ring: small craters round the bowl; Again: s before the rig or the Hive may bore again; Clear: s before landing our people leave the ring; Glow: s before landing light comes up;
    /// CutNear: a tunnel's head, a Lych or a charge this near the line cuts it (m); Diggers: bugs that go below; LeastDiggers: below this many crew at the mouth it stops;
    /// HqLeast: a headquarters hit by a landing bore is kept above this share of its health (at least 1 Hp); Grace: s a headquarters in the ring can't fall; Refund: share of the price of what
    /// it wrecked given back to that side; Flood: litres of water poured into the bowl over FloodSeconds; RigsMost: rigs a side may have (at least 1: never off); Ours, Theirs: the price of a bore.
    /// (critic, in data) OpenNear: the crew opens the mouth this near its spot (m); WalkMost: it opens where it stands after walking this long (s); CrewNear: crew counted this near the mouth (m);
    /// HeapEvery: a spoil heap every (s); HeapFrom, HeapTo: heaps this far from the mouth (m); RingAt: small craters at this share of the ring; RingSize: small crater size (share of the bowl);
    /// Shown: a cut or landed bore is shown this long (s).</summary>
    public sealed record BoreData(float Seconds = 180, float Reach = 600, float Radius = 60, float Kg = 580, float Damage = 3000, float Pen = 6, float VsBuildings = 1, float Crater = 25,
        float Deep = 12, int Ring = 6, float Again = 600, float Clear = 20, float Glow = 20, float CutNear = 10, int Diggers = 12, int LeastDiggers = 4, float HqLeast = 0.25f, float Grace = 180,
        float Refund = 0.5f, float Flood = 1500000, float FloodSeconds = 60, int RigsMost = 1, BorePrice? Ours = null, BorePrice? Theirs = null,
        float OpenNear = 15, float WalkMost = 900, float CrewNear = 25, float HeapEvery = 30, float HeapFrom = 10, float HeapTo = 14, float RingAt = 0.7f, float RingSize = 0.25f, float Shown = 5);

    /// <summary>v0.3.6 (contract; v036-minds, v036-bore): the ship's computer player. BoreWorth: known bug works in a ring that make it worth a bore (v036-bore).</summary>
    public sealed partial record HumanAiData
    {
        public int BoreWorth { get; init; } = 4;
    }
}
