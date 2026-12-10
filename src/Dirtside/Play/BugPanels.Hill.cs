using System.Globalization;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.3 (v033-hill, H01): the Great Comb's panel, under its counts: "Vergers 1 / 2" once the Hive knows "hill" (the bodies of kind bug_verger alive and the Verger households in its
// queue, as the rules count them for "No room", of hive.json hive.verger.most as the battle goes by it now; the files' own when the battle can't say).
// The Verger tile and the queue's "Verger household" are the contract's (BugPanels.cs). Nothing is made per frame: the line is kept once made for each pair of numbers.
public sealed partial class BugPanels
{
    private static readonly Lazy<int> VergersMost = new(() => { try { return Math.Max(0, BattleData.Load().Hive.Verger?.Most ?? 2); } catch (Exception e) when (e is IOException or FormatException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException) { return 2; } });
    private static readonly Dictionary<(int, int), string> _vergers = [];
    private IReadOnlyList<KindInfo>? _vergerKinds; private int _vergerKind = -1; private readonly QueueNow[] _vergerQueue = new QueueNow[32];

    partial void VergerLines(PlayContext c, IUi ui, IWar w, in BuildingNow b, in PlaceNow p)
    {
        if (!Known("hill") || !((uint)b.Kind < (uint)w.BuildingKinds.Count && w.BuildingKinds[b.Kind].Name == "hive")) return;
        if (!ReferenceEquals(_vergerKinds, w.Kinds)) { _vergerKinds = w.Kinds; _vergerKind = -1; for (var k = 0; k < w.Kinds.Count; k++) if (w.Kinds[k].Name == "bug_verger") { _vergerKind = k; break; } }
        if (_vergerKind < 0) return; var n = 0; foreach (ref readonly var v in w.Bodies) if (v.Kind == _vergerKind && v.Side == Side.Bugs && v.Act != Act.Dead) n++;
        var q = w.CopyQueue(b.Number, _vergerQueue); for (var i = 0; i < q; i++) if (_vergerQueue[i].Nest == 2) n++; // the Verger households waiting here count, as the rules count them (VergersAlive)
        var most = (c.Battle as IChanging ?? c.Live?.Sim as IChanging)?.Data.Hive.Verger is { } now ? Math.Max(0, now.Most) : VergersMost.Value; ui.Text(Vergers(n, most), n >= most && most > 0 ? Palette.Warn : Ui.Bone, 14);
    }

    /// <summary>"Vergers 1 / 2" (the bugs' words; "Hill bugs" behind them), made once for each pair.</summary>
    private static string Vergers(int alive, int most)
    {
        lock (_vergers)
        {
            if (_vergers.TryGetValue((alive, most), out var s)) return s;
            return _vergers[(alive, most)] = $"{BugUi.Word("count.vergers", "Vergers")} {alive.ToString(CultureInfo.InvariantCulture)} / {most.ToString(CultureInfo.InvariantCulture)}";
        }
    }
}
