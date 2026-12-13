using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (rtsui; the owner's note "Hover says what a man is doing", 3-hour run issue 16; B13 gap 33): the mouse on one of our men says in a few words what he is doing
/// ("Hauling iron", "Crew: Ore Mine", "Fetching a crate", "Stuck"), from the rules' job (BodyView.Job, JobOf) and data/interface.json "jobs"; the hint line shows the same words.
/// The mouse resting on a bug our side sees now, or a click on one, shows what it is: its name, its health, what it does ("carries orders" for a running Psybug). Only what
/// the rules say our side may know (IWar.InspectBug). Words are made once per job and kept: nothing is made each frame.
/// </summary>
public sealed class HoverLabel : IPlayPart
{
    private static readonly Vector4 Bone = new(0.85f, 0.83f, 0.76f, 1), Dim = new(0.62f, 0.60f, 0.55f, 1);
    private static Vector4 Red => Palette.Bad;
    private readonly HoverRest _rest = new(InterfaceData.Now.Hover); private readonly Dictionary<int, string> _said = []; private readonly List<LabelLine> _lines = new(4);
    /// <summary>v0.3.2 (v032-workers, G02): a carrier's words by (job, good, how many): "Hauling 10 iron". Kept, as the others are.</summary>
    private readonly Dictionary<long, string> _carried = [];
    /// <summary>v0.1.8 (ui, item 7): the group's word while it digs; while the hole's own label shows under the mouse ("Digging in, 26%"), the man there says nothing; beside his hole he still says it.</summary>
    private const string DiggingIn = "Digging in";
    private Vector2 _mouse; private bool _over; private float _dt; private int _under = -1, _pinned = -1;

    public string Name => "Hover";
    /// <summary>Before the hands (60), so a click on a bug is seen before they let go of what they hold; nothing is taken from the input.</summary>
    public int Order => 55;

    public HoverLabel(PlayContext c) { }

    /// <summary>The words for each job (BodyJob), from data/interface.json "jobs" by the job's name with a small first letter; "" when none.</summary>
    public static string[] JobWords(InterfaceData d)
    {
        var names = Enum.GetNames<BodyJob>(); var words = new string[names.Length];
        for (var i = 0; i < names.Length; i++) { var key = char.ToLowerInvariant(names[i][0]) + names[i][1..]; words[i] = d.Jobs.TryGetValue(key, out var w) ? w : ""; }
        return words;
    }
    private static readonly Lazy<string[]> Words = new(() => JobWords(InterfaceData.Now));

    /// <summary>A job's words with what it is about filled in: {good} the good's name, {building} the building kind's name. Pure, for the checks.</summary>
    public static string Fill(string words, string good, string building) => Fill(words, good, building, 0);
    /// <summary>v0.3.2 (v032-workers): and {many}, how many he carries (none known: the word and its space go).</summary>
    public static string Fill(string words, string good, string building, int many) => words.Replace("{many} ", many > 0 ? "{many} " : "", StringComparison.Ordinal).Replace("{many}", many > 0 ? many.ToString(System.Globalization.CultureInfo.InvariantCulture) : "", StringComparison.Ordinal)
        .Replace("{good}", good.ToLowerInvariant(), StringComparison.Ordinal).Replace("{building}", building, StringComparison.Ordinal);

    public void Update(PlayContext c, PlayInput input)
    {
        _mouse = input.Mouse; _over = input.OverPanel; _dt = input.Dt; _under = -1; c.HoverJob = "";
        if (_over || c.MapOpen || c.Direct != DirectView.None) { _rest.Step(-1, _dt); return; }
        var body = c.Pick(input.Mouse, 16); _under = body;
        if (input.LeftPressed) _pinned = body >= 0 && c.War is { } w && w.InspectBug(body).Health > 0 ? body : -1; // a click on a seen bug keeps its card; a click elsewhere lets it go
        if (_pinned >= 0 && input.Pressed.Contains("Escape") && c.Chosen.Count == 0) { input.Take("Escape"); _pinned = -1; }
    }

    public void Draw(PlayContext c, IUi ui)
    {
        if (ui is not Ui real || real.Project is not { } project || DevPart.Reading) return; /* v0.3.9 (v039-think): the Thoughts readout says it all; one at a time */ var shown = _rest.Step(_under, _dt);
        Calls(c, real, project);
        if (_under >= 0 && Find(c, _under, out var b))
        {
            if (b.Where == 7 && CraftHand.Of(c).Over == b.Within) { c.HoverJob = ""; } // v0.3.10 (v0310-hand): aboard the aircraft under the mouse: its own label says what it does
            else if (b.Side == Side.Humans && b.Act != Act.Dead && c.Me == Side.Humans /* v0.2.1: what a man is doing is read only by his own side */) { var words = JobOf(c, b, out var group); c.HoverJob = words; if (words == "" || group >= 0 && (c.Chosen.Contains(group) || c.Tagged?.Invoke(group) == true) || words == DiggingIn && c.DigLabel) words = "";
                var thought = b.Role is RoleHand or RoleDriver ? "" : Thinks(c, b.Id); if (thought == words) thought = ""; // v0.3.9 (v039-signs): and what is on his mind, a man in hand too
                if ((words != "" || thought != "") && project(Where(b), b.Lift + 2.3f, out var at)) { _lines.Clear(); if (words != "") _lines.Add(new LabelLine(words, Bone, 14)); if (thought != "") _lines.Add(new LabelLine(thought, words == "" ? Bone : Dim, 13)); c.Labels.Say("hover job", at, Labels.Chosen + 10, CollectionsMarshal.AsSpan(_lines)); } } // v0.1.8 (ui, item 2): a man of a group in hand says nothing more: its tag says what they do
            else if (b.Side == Side.Bugs && shown == _under && _under != _pinned) Bug(c, project, b, false);
        }
        if (_pinned >= 0) { if (Find(c, _pinned, out var p) && p.Act != Act.Dead && Bug(c, project, p, true)) { } else _pinned = -1; }
    }

    private const byte RoleHand = 14, RoleDriver = 15;
    private int _mind = -1; private long _mindAt; private string _thought = "";
    /// <summary>v0.3.9 (v039-signs): one short thought, looked up four times a second at most: long enough to read.</summary>
    private string Thinks(PlayContext c, int id)
    {
        var now = Environment.TickCount64; if (id == _mind && now - _mindAt < 250) return _thought; if (id != _mind) _thought = ""; _mind = id; _mindAt = now; if (c.Battle.CopyThought(id, out var t) && t.Body == id) _thought = SignWords.Thought(t); return _thought;
    }

    private readonly Dictionary<int, string> _callKeys = []; private readonly Vector2[] _callsAt = new Vector2[64]; private static readonly Vector2 CallPlate = new(40, 28);
    /// <summary>v0.3.9 (v039-signs): a small plate with the medic's hand over each of our wounded who calls for one. Close enough to see a man; from further off the squad's word says it.
    /// Men who lie so close together that their plates would touch have one plate between them.</summary>
    private void Calls(PlayContext c, Ui ui, Ui.Projection project)
    {
        if (c.Me != Side.Humans || c.MapOpen || c.Camera.ViewWidthMetres > InterfaceData.Now.Hover.CallsTo) return; var plates = 0;
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if ((b.Marks & BodyMarks.CallsMedic) == 0 || b.Side != Side.Humans || b.Act == Act.Dead || !project(Where(b), b.Lift + 1.1f, out var at) || at.X < 0 || at.Y < 0 || at.X > ui.Size.X || at.Y > ui.Size.Y) continue;
            var near = false; for (var k = 0; k < plates && !near; k++) { var d = Vector2.Abs(at - _callsAt[k]); near = d.X < CallPlate.X && d.Y < CallPlate.Y; } if (near) continue; if (plates < _callsAt.Length) _callsAt[plates++] = at;
            if (!_callKeys.TryGetValue(b.Id, out var key)) _callKeys[b.Id] = key = "calls " + b.Id; c.Labels.Say(key, at, Labels.Trouble, [new LabelLine("", Bone, 16, Icon: "mark.medic")]);
        }
    }

    /// <summary>The card of a bug our side sees: name, health, what it does. False: our side may know nothing of it now.</summary>
    private bool Bug(PlayContext c, Ui.Projection project, in BodyView b, bool pinned)
    {
        if (c.War is not { } w) return false; var info = w.InspectBug(b.Id); if (info.Health <= 0) return false; if (!project(Where(b), b.Lift + c.Battle.Kinds[b.Kind].Height + 0.6f, out var at)) return true;
        _lines.Clear(); _lines.Add(new LabelLine(BugName(c, info.Kind), Bone, 15)); var doing = Doing(info.Doing); if (doing != "") _lines.Add(new LabelLine(doing, Dim, 13));
        c.Labels.Say(pinned ? "inspect bug" : "hover bug", at, Labels.Chosen + 5, CollectionsMarshal.AsSpan(_lines), Red, info.Health); return true;
    }

    /// <summary>What a bug does, as the rules' code says it (BattleSim.InspectBug): plain words.</summary>
    public static string Doing(byte code) => code switch { 1 => "Attacking", 2 => "Falling back", 3 => "Carrying", 4 => "Carries orders", 5 => "Burrowing", 6 => "Building", 7 => "Coming up", 8 => "At work", 9 => "Fighting", 10 => "Treating", 11 => "Summoning", 12 => "Patrolling", /* v0.3.3 (contract): v033-pit, v033-hill, v033-bomber (BattleSim.V033.cs BugDigsIn..BugFlies) */ 13 => "Digging in", 14 => "Spent", 15 => "Filling in", 16 => "Bombing", 17 => "Flying", /* v0.3.4 (contract; v034-hive: BattleSim.V034.cs BugStrips..BugFeels) */ 18 => "Stripping", 19 => "Mending", 20 => "Feeling", /* v0.3.5 (contract; v035-bugs: BattleSim.V035.cs BugHeals) */ 21 => "Healing", /* v0.3.10 (contract; v0310-rocket-bug: BattleSim.V0310.cs BugGrows) */ 22 => "Growing", _ => "Resting" }; // v0.3.1 (v031-medbug): 10 a Medbug at its patient; v0.3.2 (v032-bugs): 11 a Psybug summoning, 12 a patrol's bug

    private string BugName(PlayContext c, int kind)
    {
        if (_said.TryGetValue(-1 - kind, out var s)) return s; var name = (uint)kind < (uint)c.Battle.Kinds.Count ? c.Battle.Kinds[kind].Name : "bug";
        s = InterfaceData.Now.App.FieldBook.GetValueOrDefault(name)?.Name is { Length: > 0 } n ? n : name.StartsWith("bug_", StringComparison.Ordinal) ? char.ToUpperInvariant(name[4]) + name[5..] : name; _said[-1 - kind] = s; return s;
    }

    /// <summary>A man's job in a few words: the rules' job, or with none, what his group does now, or how he moves. group: his group when the words are what its tag says
    /// (its Doing), else -1: only then may the tag stand for them.</summary>
    private string JobOf(PlayContext c, in BodyView b, out int group)
    {
        group = -1; var job = b.Job; var words = Words.Value; var g = c.Battle.GroupOf(b.Id); var doing = "";
        if (c.Sight is { } st && g >= 0) foreach (ref readonly var x in st.Groups) if (x.Number == g && x.Side == Side.Humans) { doing = x.Doing; break; }
        if (job != 0 && job < words.Length && words[job] != "")
        {
            var key = job << 16 | b.JobOf; string? s;
            if (job == (byte)BodyJob.Carrying && b.Load.Any) { var many = (long)key << 16 | b.Load.Amount; if (!_carried.TryGetValue(many, out s)) { var good = c.War is { } w && Enum.IsDefined((Good)b.JobOf) ? w.NameOf((Good)b.JobOf) : "goods"; s = _carried[many] = Fill(words[job], good, "", b.Load.Amount); } } // v0.3.2 (v032-workers): how many he carries
            else if (!_said.TryGetValue(key, out s)) { var good = c.War is { } w && Enum.IsDefined((Good)b.JobOf) ? w.NameOf((Good)b.JobOf) : "goods";
            var building = c.Sight is { } sight && b.JobOf < sight.Kinds.Count ? sight.Kinds[b.JobOf].Shown : "a building"; s = _said[key] = Fill(words[job], good, building);
            if (job is (byte)BodyJob.CarryingCrate or (byte)BodyJob.FetchingCrate && b.JobOf > 0 && c.Sight is { } cs && b.JobOf < cs.Kinds.Count && cs.Kinds[b.JobOf].Does == Purpose.Cradle) s = _said[key] = job == (byte)BodyJob.CarryingCrate ? "Carrying the cradle" : "Fetching the cradle"; } // v0.3.5 (v035-raid): a young in its cradle, not a crate
            if (s == doing) group = g; return s; // v0.1.8 (round 2, item 3): "Digging in" as his job and as his squad's doing is said once
        }
        if (doing != "") { group = g; return doing; }
        var act = b.Act switch { Act.Walk => BodyJob.Walking, Act.Run or Act.Crawl => BodyJob.Running, Act.Aim or Act.Fire or Act.Throw or Act.Strike => BodyJob.Fighting, Act.Reload => BodyJob.Reloading, Act.Ride => BodyJob.Riding, Act.Dig => BodyJob.Digging, _ => BodyJob.Idle };
        return words[(int)act];
    }

    private static void Say(PlayContext c, string key, Vector2 at, string words, Vector4 ink, int weight) => c.Labels.Say(key, at, weight, [new LabelLine(words, ink, 14)]);
    private static Vector2 Where(in BodyView b) => new((float)b.X, (float)b.Z);
    private static bool Find(PlayContext c, int id, out BodyView found) { foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == id) { found = b; return true; } found = default; return false; }

    public void Dispose() { }
}
