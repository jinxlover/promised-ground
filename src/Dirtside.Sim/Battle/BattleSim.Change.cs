namespace Dirtside.Sim.Battle;

/// <summary>A battle whose numbers may be changed between steps, without starting again.</summary>
public interface IChanging
{
    /// <summary>The numbers it goes by now.</summary>
    BattleData Data { get; }
    /// <summary>From the next step on it goes by these. Same seed, same orders and same changes at the same ticks: same battle.</summary>
    void Change(BattleData to);
}

// Nearly every number is read where it is used, so a change acts at once by itself. Here are the ones that were copied when the battle began.
public sealed partial class BattleSim : IChanging
{
    public BattleData Data => _d;

    public void Change(BattleData to)
    {
        var was = _d; if (ReferenceEquals(was, to) || _online is not null) return; /* v0.3: an online war goes by the numbers both games were started with */ if (to.Kinds.Length != was.Kinds.Length || to.Shells.Length != was.Shells.Length || to.Buildings.Length != was.Buildings.Length || to.Makes.Length != was.Makes.Length || to.Recipes.Length != was.Recipes.Length) throw new ArgumentException("Changed numbers must be for the same kinds and shells."); if (Door is { } door && !door.Pass(_tick, to)) return; _d = to;
        for (var i = 0; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Act == Act.Dead || b.Gone && b.Under <= 0) continue; // Those in a burrow come out again.
            // Health: everybody keeps the share he has left. The fallen don't: what a man on the ground has left isn't a share of anything.
            var full = to.Kinds[b.Kind].Health * (b.Side == Side.Bugs ? to.Shells[b.Shell].Health : 1); var old = was.Kinds[b.Kind].Health * (b.Side == Side.Bugs ? was.Shells[b.Shell].Health : 1);
            if (full != old) { if (!b.Down) b.Hp *= full / b.Full; b.Full = full; }
            if (b.Side == Side.Bugs) { float s = to.Shells[b.Shell].Speed, o = was.Shells[b.Shell].Speed; if (s != o) b.Pace *= s / MathF.Max(0.01f, o); continue; }
            // Skill: everybody keeps his place between the worst and the best. Courage moves with what he is used to.
            if (b.Role != Role.Crew && (to.People.SkillLeast != was.People.SkillLeast || to.People.SkillMost != was.People.SkillMost)) { var wide = was.People.SkillMost - was.People.SkillLeast; var at = wide > 0.001f ? Math.Clamp((b.Skill - was.People.SkillLeast) / wide, 0, 1) : 0.5f; b.Skill = MathF.Max(0.05f, to.People.SkillLeast + (to.People.SkillMost - to.People.SkillLeast) * at); }
            if (to.People.Nerve != was.People.Nerve && !b.Broken) b.Nerve += to.People.Nerve - was.People.Nerve;
            Supply(ref b.Mags, ref b.OwedMags, b.Role == Role.Gunner ? to.Gun.Magazines - was.Gun.Magazines : to.Rifle.Magazines - was.Rifle.Magazines);
            if (b.Role != Role.Crew) Supply(ref b.Grenades, ref b.OwedGrenades, to.Grenade.Each - was.Grenade.Each); if (b.Role == Role.Launcher) Supply(ref b.Mounds, ref b.OwedRockets, to.Launcher.Magazines - was.Launcher.Magazines);
        }
        foreach (var h in _houses)
        {
            h.Nerve = to.Bugs.NerveLeast + (to.Bugs.NerveMost - to.Bugs.NerveLeast) * h.Boldness; if (h.Seam == 2) h.Signal = to.Shells[2].Signal;
        }
        foreach (var t in _tubes) Supply(ref t.Rounds, ref t.Owed, t.Mortar ? to.Mortar.Rounds - was.Mortar.Rounds : to.Howitzer.Rounds - was.Howitzer.Rounds);
        if (_w is not null) { ChangeWar(was, to); return; } if (to.Squads.DumpLoads != was.Squads.DumpLoads) { Supply(ref _dump, ref _dumpOwed, to.Squads.DumpLoads - was.Squads.DumpLoads); ref var p = ref _places[_tubes.Length]; p.Full = _dump / (float)Math.Max(1, to.Squads.DumpLoads); p.Holds = new Cargo(1, (ushort)_dump); }
    }

    /// <summary>The difference is handed out or taken back. What can't be taken because it is used up already is owed, so that there and back again changes nothing.</summary>
    private static void Supply(ref int have, ref int owed, int more) { if (more == 0) return; var n = have - owed + more; have = Math.Max(0, n); owed = Math.Max(0, -n); }
    private int _dumpOwed;
}
