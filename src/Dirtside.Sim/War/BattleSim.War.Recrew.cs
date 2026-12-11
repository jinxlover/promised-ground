using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.5 (v035-orders, C11; E:/Dirtside-data/v035-prep/plan-v035-orders.md section 2): Crew it again. A Sky gun or Gun nest of ours, standing, whose crew are all dead or gone: its panel's
// "Crew it again" (OrderKind.Recrew, Group the building's Number) pays war.json recrew.food a man from the stores at once (refused when short: "Not enough food"; with no room under the
// population cap: "Needs homes"; a crew still standing: "Still crewed") and a new crew of the post's size is raised at the ship's side nearest the post. They run to it (recrew.walk of a run;
// PostWork) while its word is "Crew coming". The new men need free places in the post list: the post's own (its dead gone), else a free post's, which the gun takes over (the old one's
// dead lie where they fell and its wounded go aboard as from a fallen post); with neither, the crew is owed and raised as soon as places are free. The ship's computer player does the
// same instead of tearing the post down (HumanPosts). One thread (orders, StepPosts); nothing allocated per tick.
public sealed partial class BattleSim
{
    private const byte RecrewStill = 1, RecrewHomes = 2, RecrewFood = 3;
    private const string RecrewStillWords = "Still crewed";

    private BattleData.RecrewData RC => _d.Recrew;
    /// <summary>The food a new crew of this many men costs.</summary>
    private Cost RecrewCost(int crew) => new(0, 0, 0, Math.Max(0, RC.Food) * Math.Max(1, crew));
    /// <summary>The words for a refused Crew it again (the post's Why for a few seconds).</summary>
    private static string RecrewRefused(byte why) => why switch { RecrewStill => RecrewStillWords, RecrewHomes => NeedsHomes, _ => NotEnough[(int)Good.Food] };

    /// <summary>GiveWar, OrderKind.Recrew: pay for a new crew and raise it now if places are free.</summary>
    partial void RecrewOrder(in Told o)
    {
        if (_w is not { } w || w.Ship.Ruin || Find(o.Group) is not { } s || s.Side != Side.Humans || !s.Stands || s.Doomed || s.Built < 1 || (uint)s.Post >= (uint)_posts.Length) return;
        var k = s.Post; var p = _posts[k]; if (p.Missing || p.Kind == 0 || p.Owed || p.Coming) return; var q = _squads[FirstPostSquad + k];
        if (Standing(q) > 0) { Refuse(p, RecrewStill); return; }
        var crew = Math.Clamp(KindOf(s).Crew, 1, q.Count); if (!PopRoom(crew)) { Refuse(p, RecrewHomes); return; }
        var cost = RecrewCost(crew); if (!Pay(Side.Humans, cost)) { Refuse(p, RecrewFood); return; }
        p.Owed = true; p.OwedFood = cost.Food; p.Refused = 0; RecrewStep(k, p, s);
    }

    private void Refuse(Post p, byte why) { p.Refused = why; p.RefusedAt = _tick; }

    /// <summary>Once a second (StepPosts) and on the order: an owed crew is raised when places are free and there is room; a crew coming has come when every able man of it is at his place.</summary>
    private void RecrewStep(int k, Post p, Structure s)
    {
        if (p.Coming)
        {
            var q = _squads[FirstPostSquad + k]; var away = 0; var able = 0;
            for (var i = p.First; i < p.First + p.Count; i++) { ref readonly var b = ref _b[i]; if (!b.Able) continue; able++; var slot = i - p.First; float dx = b.X - q.PostX[slot], dz = b.Z - q.PostZ[slot]; if (dx * dx + dz * dz > 16) away++; }
            if (able == 0 || away == 0) p.Coming = false; return;
        }
        if (!p.Owed) return; var crew = Math.Clamp(KindOf(s).Crew, 1, _squads[FirstPostSquad + k].Count); if (!PopRoom(crew)) return; // no room yet (more were made meanwhile): it waits, paid
        if (!Empty(p.First, p.Count))
        {
            var free = -1; for (var n = 0; n < _posts.Length && free < 0; n++) if (n != k && _posts[n].Missing && Empty(_posts[n].First, _posts[n].Count)) free = n; if (free < 0) return; // no free places yet: it waits
            k = MovePost(k, free, s); p = _posts[k];
        }
        p.Owed = false; p.OwedFood = 0; p.Coming = true; p.Broken = false; p.BugAt = -100000; StandCrew(k, s, true);
    }

    /// <summary>The gun takes over a free post's places (from post k to post to): its kind, place, ready rounds and mount go with it; the old post is left as a fallen one's (Missing: any of its
    /// men left alive go aboard; its dead lie). Returns the post the building now has.</summary>
    private int MovePost(int k, int to, Structure s)
    {
        var a = _posts[k]; var b = _posts[to];
        b.Kind = a.Kind; b.Missing = false; b.Broken = false; b.X = a.X; b.Z = a.Z; b.Yaw = a.Yaw; b.Rounds = a.Rounds; b.Building = a.Building; b.Slot = a.Slot; b.BugAt = b.ShotAt = -100000; b.RallyX = b.RallyZ = float.NaN; b.Mount = a.Mount;
        b.Owed = a.Owed; b.OwedFood = a.OwedFood; b.Coming = false; b.Refused = 0;
        a.Missing = true; a.Rounds = 0; a.Broken = false; a.Mount.Firing = false; a.Mount.Target = -1; a.Building = -1; a.Slot = -1; a.Owed = a.Coming = false; a.OwedFood = 0; a.Refused = 0;
        if (_steerPost == k) _steerPost = to; s.Post = to; return to;
    }
}
