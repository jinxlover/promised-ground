namespace Dirtside.Sim.Battle;

/// <summary>v0.2.1 (playable bugs; track v021-bugsim): the Hive when a person plays it (hive.json "bugPlayer"). Every number has a line in data/battle/settings.json ("When a person plays it").</summary>
public sealed partial class BattleData
{
    public required BugPlayerData BugPlayer;

    /// <summary>A price in the four goods the Hive keeps.</summary>
    public sealed record PriceData(int Iron = 0, int Copper = 0, int Coal = 0, int Food = 0) { public Cost Cost => new(Iron, Copper, Coal, Food); }

    /// <summary>NestPsybugs: Psybugs a new nest is born with; PsybugsMost: room for Psybugs in a nest; Psybug: the price of one, grown at the nearest place of the Hive; JoinReach: m from its
    /// nest's middle at which a walking Psybug has joined; GrowReach: m from a nest carrying a Psybug in which bug buildings may be grown outside every circle; PointsBug, PointsHuman: lesson
    /// points for each body carried home; QueueMost: nests waiting at one place (16 at most: the queue's fixed size).
    /// PlaceReach: m from a place within which a bug building the person grows belongs to it (v021-bugsim's own number: hive.place counts bugs, not metres).
    /// HiveMouths: m from the Hive within which its burrows' mouths are where a Psybug for a nest is grown at the Hive; FieldPick: m from a field's edge a Found order still picks it;
    /// PsybugsAtOnce: most Psybugs one order grows.</summary>
    public sealed record BugPlayerData(int NestPsybugs, int PsybugsMost, PriceData Psybug, float JoinReach, float GrowReach, int PointsBug, int PointsHuman, int QueueMost, float PlaceReach, float HiveMouths, float FieldPick, int PsybugsAtOnce, /* v0.3.1 (contract) */ PriceData? Chrism = null, int ChrismsMost = 10, int ChrismsAtOnce = 5,
        /* v0.3.3 (contract; v033-pit): a Lych's price (null: no Lychs for the person, and no places kept for them), the most a nest may have, how many one click grows */ PriceData? Lych = null, int LychsMost = 3, int LychsAtOnce = 1,
        /* v0.3.4 (contract; v034-hive, B22): the share of a grown work's price Take back gives; the gardens one place may hold */ float TakeBack = 0.75f, int GardensMost = 4,
        /* v0.3.9 (contract; v039-hive): seconds without a sting before a nest goes back to its order */ float AnswerCalm = 15,
        /* v0.3.10 (v0310-rocket-bug): m at which its bugs see an aircraft in the air, and the share of that at night unless light falls on it */ float SeesCraft = 1200, float SeesCraftNight = 0.4f);
}
