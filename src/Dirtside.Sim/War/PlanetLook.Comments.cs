using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.10 (comments-lines): planet.json look.comments: when, where and how often our soldiers say something, the picture only. Every key is needed (a missing one stops the load
    /// by name). The words are in data/comments.json (Play/CommentLines.cs). Seconds and metres; each has a line in settings.json, with the same ends as <see cref="Check"/>.
    /// Near, Far: the view's width (m) under which the bubbles are all there, and over which there are none; StartShare: how much must be faded in before a new one starts.
    /// AfterZoom: quiet after zooming in or a jump. Most, MostDirect: on screen at once; in direct control. Gap, GapUrgent: between two new ones.
    /// Window, InWindow: at most so many in so long; of those WindowFight for Fight and Quiet ones, and KeepFirst kept for importance 1 (<see cref="Kept"/>).
    /// SquadRest: a squad's rest after it spoke. ManUrgent.. : the same man again, by class; SquadUrgent..: the same squad and situation; ViewUrgent, ViewFight: the same situation in view;
    /// ViewQuiet: between any two Quiet ones. ChanceFight, ChanceQuiet, ChanceSmallKill: thrown once for each thing that happens. SameWords, RareWords: the same line again.
    /// ShowShort: two words or fewer; ShowWord: each word more; FadeIn, FadeOut: inside that (<see cref="Shows"/>). Drop: too late to say it. AnswerFrom, AnswerTo: when the second man answers.
    /// Shaken, ShakenNervous, ShakenSteady: nerve under which a usual, a nervous, a steady man sounds afraid. AfterDeath, DeathNear: no owner's line so long, so near.
    /// QuietAfter: no fight in view before Quiet talk; FreshAfter: no bugs before "seen first"; OverAfter: no bugs before "over". Fastest: the highest game speed with comments.
    /// AskAgain, AskNear, AskSent: a request said once more; who else may say it (m); "They're sending one." within so long of the click. DirectMetres: how far off a man may speak in direct
    /// control. Size: letters (points); Reach: furthest from his head (points). Look: how often a second the men are looked over; Offers: men offered for room at once.
    /// Mate, Round, OwnFire, Heave, BigBug, CrowdMetres and CrowdBugs, Wrecked, AnswerNear: how near (m; bugs) each must be. RoundFrom, RoundTo: warned of a round so long before it lands.
    /// LeadFrom, LeadTo: when the new man in charge speaks.
    /// v0.3.10 (comments-talk), what a line's conditions mean: BugsNear, BugsSeen, FarBugs (m), ManyBugs; SmallHit, BadlyHurt (shares of his health); LowRounds, LowShells (shares of a full
    /// load); MenNear, BodiesNear (m); OneOrder: orders to several squads this close together are one order; Lasts: how long something must last before he speaks of it; RoomClear: inside so
    /// long and no bug seen; Dusk, Dark: shares of full night; AlmostBuilt: share of a building.
    /// v0.3.10 (comments-air), aircraft: StrikeNear: how far from the edge of a strike men speak of it before it lands (m); StrikeSoon: so long before it lands "here it comes"; StrikeAfter, StrikeSeen: so long after its last
    /// burst, and how near (m), they speak of what it did. CraftSeen: how near its line a Sparrow in its run is seen coming (m). CrewSlow: an aircraft's crew speak only below this speed (m/s); CrewHit: the share of its health
    /// one hit must take; CraftBugs: bugs this near a lifter with open doors (m). FallNear: men this near where an aircraft comes down (m); WreckNear, WreckAfter: how near its wreck (m), and how long after it struck. YardNear: how
    /// near an aircraft its ground crew, or the men a lifter takes in, must be (m). RocketSeen: how far from our men a Rocket bug our side sees is called out (m).</summary>
    public sealed record CommentsLook(
        [property: JsonRequired] float Near, [property: JsonRequired] float Far, [property: JsonRequired] float StartShare, [property: JsonRequired] float AfterZoom,
        [property: JsonRequired] int Most, [property: JsonRequired] int MostDirect, [property: JsonRequired] float Gap, [property: JsonRequired] float GapUrgent,
        [property: JsonRequired] float Window, [property: JsonRequired] int InWindow, [property: JsonRequired] int WindowFight, [property: JsonRequired] int KeepFirst,
        [property: JsonRequired] float SquadRest, [property: JsonRequired] float ManUrgent, [property: JsonRequired] float ManFight, [property: JsonRequired] float ManQuiet,
        [property: JsonRequired] float SquadUrgent, [property: JsonRequired] float SquadFight, [property: JsonRequired] float SquadQuiet,
        [property: JsonRequired] float ViewUrgent, [property: JsonRequired] float ViewFight, [property: JsonRequired] float ViewQuiet,
        [property: JsonRequired] float ChanceFight, [property: JsonRequired] float ChanceQuiet, [property: JsonRequired] float ChanceSmallKill,
        [property: JsonRequired] float SameWords, [property: JsonRequired] float RareWords,
        [property: JsonRequired] float ShowShort, [property: JsonRequired] float ShowWord, [property: JsonRequired] float FadeIn, [property: JsonRequired] float FadeOut,
        [property: JsonRequired] float Drop, [property: JsonRequired] float AnswerFrom, [property: JsonRequired] float AnswerTo,
        [property: JsonRequired] float Shaken, [property: JsonRequired] float ShakenNervous, [property: JsonRequired] float ShakenSteady,
        [property: JsonRequired] float AfterDeath, [property: JsonRequired] float DeathNear,
        [property: JsonRequired] float QuietAfter, [property: JsonRequired] float FreshAfter, [property: JsonRequired] float OverAfter, [property: JsonRequired] int Fastest,
        [property: JsonRequired] float AskAgain, [property: JsonRequired] float AskNear, [property: JsonRequired] float AskSent, [property: JsonRequired] float DirectMetres,
        [property: JsonRequired] float Size, [property: JsonRequired] float Reach, [property: JsonRequired] float Look, [property: JsonRequired] int Offers,
        [property: JsonRequired] float Mate, [property: JsonRequired] float Round, [property: JsonRequired] float OwnFire, [property: JsonRequired] float Heave,
        [property: JsonRequired] float BigBug, [property: JsonRequired] float CrowdMetres, [property: JsonRequired] int CrowdBugs, [property: JsonRequired] float Wrecked,
        [property: JsonRequired] float AnswerNear, [property: JsonRequired] float RoundFrom, [property: JsonRequired] float RoundTo, [property: JsonRequired] float LeadFrom, [property: JsonRequired] float LeadTo,
        // v0.3.10 (comments-talk): what the lines' own conditions go by (TalkWhen)
        [property: JsonRequired] float BugsNear, [property: JsonRequired] float BugsSeen, [property: JsonRequired] float FarBugs, [property: JsonRequired] int ManyBugs,
        [property: JsonRequired] float SmallHit, [property: JsonRequired] float BadlyHurt, [property: JsonRequired] float LowRounds, [property: JsonRequired] float LowShells,
        [property: JsonRequired] float MenNear, [property: JsonRequired] float BodiesNear, [property: JsonRequired] float OneOrder, [property: JsonRequired] float Lasts,
        [property: JsonRequired] float RoomClear, [property: JsonRequired] float Dusk, [property: JsonRequired] float Dark, [property: JsonRequired] float AlmostBuilt,
        // v0.3.10 (comments-air): aircraft (Play/CommentAir.cs)
        [property: JsonRequired] float StrikeNear, [property: JsonRequired] float StrikeSoon, [property: JsonRequired] float StrikeAfter, [property: JsonRequired] float StrikeSeen, [property: JsonRequired] float CraftSeen,
        [property: JsonRequired] float CrewSlow, [property: JsonRequired] float CrewHit, [property: JsonRequired] float CraftBugs, [property: JsonRequired] float FallNear, [property: JsonRequired] float WreckNear,
        [property: JsonRequired] float WreckAfter, [property: JsonRequired] float YardNear, [property: JsonRequired] float RocketSeen)
    {
        /// <summary>Of <see cref="InWindow"/>, how many are kept for importance 1: never all of them, or everything else would be silent.</summary>
        [JsonIgnore] public int Kept => Math.Min(KeepFirst, InWindow - 1);

        /// <summary>Seconds a line of so many words shows, its fades inside.</summary>
        public float Shows(int words) => ShowShort + ShowWord * Math.Max(0, words - 2);

        /// <summary>The share a view so many metres wide gives: 1 up to Near, 0 from Far on, even between.</summary>
        public float Share(float width) => Math.Clamp((Far - width) / (Far - Near), 0, 1);

        /// <summary>Checked once, when it is read: a number out of range stops the load with its name. No end is low enough to switch the comments off, and Far always lies above Near.</summary>
        [JsonIgnore] public bool Checked { get; } =
            Check("near", Near, 30, 120) & Check("far", Far, 130, 400) & Check("startShare", StartShare, 0.05f, 0.95f) & Check("afterZoom", AfterZoom, 0, 5) & Check("most", Most, 1, 8) & Check("mostDirect", MostDirect, 1, 4)
            & Check("gap", Gap, 0.25f, 5) & Check("gapUrgent", GapUrgent, 0.1f, 3) & Check("window", Window, 5, 60) & Check("inWindow", InWindow, 1, 30) & Check("windowFight", WindowFight, 1, 30) & Check("keepFirst", KeepFirst, 0, 3)
            & Check("squadRest", SquadRest, 0, 30) & Check("manUrgent", ManUrgent, 1, 60) & Check("manFight", ManFight, 1, 120) & Check("manQuiet", ManQuiet, 10, 900)
            & Check("squadUrgent", SquadUrgent, 1, 60) & Check("squadFight", SquadFight, 1, 120) & Check("squadQuiet", SquadQuiet, 10, 900) & Check("viewUrgent", ViewUrgent, 0, 30) & Check("viewFight", ViewFight, 0, 60) & Check("viewQuiet", ViewQuiet, 5, 300)
            & Check("chanceFight", ChanceFight, 0.1f, 1) & Check("chanceQuiet", ChanceQuiet, 0.1f, 1) & Check("chanceSmallKill", ChanceSmallKill, 0.01f, 1) & Check("sameWords", SameWords, 0, 900) & Check("rareWords", RareWords, 0, 1800)
            & Check("showShort", ShowShort, 1, 6) & Check("showWord", ShowWord, 0, 2) & Check("fadeIn", FadeIn, 0, 0.5f) & Check("fadeOut", FadeOut, 0, 0.5f) & Check("drop", Drop, 0.5f, 3) & Check("answerFrom", AnswerFrom, 0.2f, 1.4f) & Check("answerTo", AnswerTo, 1.5f, 5)
            & Check("shaken", Shaken, 0.35f, 0.9f) & Check("shakenNervous", ShakenNervous, 0.35f, 0.95f) & Check("shakenSteady", ShakenSteady, 0.3f, 0.9f) & Check("afterDeath", AfterDeath, 0, 300) & Check("deathNear", DeathNear, 0, 300)
            & Check("quietAfter", QuietAfter, 5, 300) & Check("freshAfter", FreshAfter, 1, 120) & Check("overAfter", OverAfter, 1, 60) & Check("fastest", Fastest, 1, 8)
            & Check("askAgain", AskAgain, 2, 120) & Check("askNear", AskNear, 2, 60) & Check("askSent", AskSent, 0.5f, 10) & Check("directMetres", DirectMetres, 10, 200)
            & Check("size", Size, 10, 28) & Check("reach", Reach, 10, 80) & Check("look", Look, 2, 10) & Check("offers", Offers, 1, 32)
            & Check("mate", Mate, 2, 60) & Check("round", Round, 2, 60) & Check("ownFire", OwnFire, 1, 40) & Check("heave", Heave, 2, 60) & Check("bigBug", BigBug, 5, 150) & Check("crowdMetres", CrowdMetres, 1, 12) & Check("crowdBugs", CrowdBugs, 1, 20)
            & Check("wrecked", Wrecked, 5, 150) & Check("answerNear", AnswerNear, 2, 60) & Check("roundFrom", RoundFrom, 2, 10) & Check("roundTo", RoundTo, 0, 1.5f) & Check("leadFrom", LeadFrom, 0, 3) & Check("leadTo", LeadTo, 3, 10)
            & Check("bugsNear", BugsNear, 5, 60) & Check("bugsSeen", BugsSeen, 30, 250) & Check("farBugs", FarBugs, 20, 200) & Check("manyBugs", ManyBugs, 3, 100) & Check("smallHit", SmallHit, 0.02f, 0.5f) & Check("badlyHurt", BadlyHurt, 0.05f, 0.9f)
            & Check("lowRounds", LowRounds, 0.05f, 0.9f) & Check("lowShells", LowShells, 0.05f, 0.9f) & Check("menNear", MenNear, 1, 15) & Check("bodiesNear", BodiesNear, 5, 100) & Check("oneOrder", OneOrder, 0.5f, 10) & Check("lasts", Lasts, 0.25f, 5)
            & Check("roomClear", RoomClear, 1, 10) & Check("dusk", Dusk, 0.2f, 0.7f) & Check("dark", Dark, 0.75f, 1) & Check("almostBuilt", AlmostBuilt, 0.5f, 0.98f)
            & Check("strikeNear", StrikeNear, 10, 120) & Check("strikeSoon", StrikeSoon, 2, 15) & Check("strikeAfter", StrikeAfter, 0, 15) & Check("strikeSeen", StrikeSeen, 20, 250) & Check("craftSeen", CraftSeen, 50, 1500)
            & Check("crewSlow", CrewSlow, 5, 60) & Check("crewHit", CrewHit, 0.01f, 0.5f) & Check("craftBugs", CraftBugs, 10, 200) & Check("fallNear", FallNear, 5, 100) & Check("wreckNear", WreckNear, 10, 120)
            & Check("wreckAfter", WreckAfter, 0, 10) & Check("yardNear", YardNear, 10, 100) & Check("rocketSeen", RocketSeen, 40, 250);

        private static bool Check(string name, float v, float least, float most) => v >= least && v <= most ? true : throw new InvalidDataException($"planet.json look.comments.{name}: {v} is out of range");
    }
}
