using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (comments-talk): what has just happened, for CommentPart. From the rules' own list of happenings (OnTick) and from what changed on each man and squad since the last look. A thing that
// happens is kept for half a second (look.comments.drop), a few that stay true a little longer; then it is dropped, never told late. The dice are thrown once, as it is written down.
// Whatever the list tells that our side may not see is left out at once (IWar.Hides).
public sealed partial class CommentPart
{
    /// <summary>One thing that happened. Born: the man it is about, or who says it himself; 0 nobody. Is: what it makes true. Near: how far round X, Z it was itself (m). Other: the big bug's Born, the
    /// body that struck him, or the building's Number.</summary>
    private struct Thing { public int Serial, Born, Squad, Other; public Talk Talk; public UInt128 Is; public float X, Z, Near, From, To, Began; }

    private const float StillTrue = 3; // seconds: what stays true a little after it happened (a fight that is over, a load set down)
    private const int Plug = 21; // the bore charge's munition (Battle/BattleSim.V035.cs OrbitPlug)
    private const byte RoleLeader = 1, RoleMedic = 2, RoleEngineer = 13, RoleHand = 14, RoleFlamer = 17; // Battle/State.cs Role
    private readonly Thing[] _things = new Thing[64]; private int _thingsN, _serial; private readonly (float X, float Z, float At)[] _deaths = new (float, float, float)[32]; private int _deathsN;
    private float _hitAt = Never, _orderFrom = Never, _orderSaid = Never, _overSaid = Never, _night = -1; private bool _foughtAtNight;

    private void Late() { var n = 0; for (var i = 0; i < _thingsN; i++) if (_things[i].To >= _now) _things[n++] = _things[i]; Array.Clear(_things, n, _thingsN - n); _thingsN = n; }

    /// <summary>Writes it down, if the dice let it. chance below 0: as its class has it. The same thing about the same man, or close by, is one thing: a barrage makes hundreds. Full: a more
    /// important one takes the place of the least.</summary>
    private void Thinks(Talk talk, int born, int squad, float x, float z, UInt128 says, BattleData.CommentsLook k, float near = 0, float chance = -1, float from = 0, float lasts = 0, int other = -1, float began = 0)
    {
        var t = _lines.Of(talk); if (t.Lines.Length == 0) return; for (var i = 0; i < _thingsN; i++) { ref var o = ref _things[i]; if (o.Talk == talk && (born != 0 ? o.Born == born : o.Born == 0 && o.Squad == squad && Vector2.DistanceSquared(new(o.X, o.Z), new(x, z)) < 64)) { if (near > 0) { o.Is |= says; o.Near = MathF.Max(o.Near, near); o.To = MathF.Max(o.To, _now + k.Drop); } return; } }
        if (_dice.NextSingle() >= (chance < 0 ? Chance(t.Class, k) : chance)) return; var at = _thingsN; if (at < _things.Length) _thingsN++; else { at = 0; for (var i = 1; i < _things.Length; i++) if (_lines.Of(_things[i].Talk).Importance > _lines.Of(_things[at].Talk).Importance) at = i; if (_lines.Of(_things[at].Talk).Importance <= t.Importance) return; }
        _things[at] = new Thing { Serial = ++_serial, Born = born, Squad = squad, Other = other, Talk = talk, Is = says, X = x, Z = z, Near = near, From = _now + from, To = _now + from + MathF.Max(k.Drop, lasts), Began = began };
    }

    public void OnTick(PlayContext c)
    {
        if (!_on || c.War is not { } war || c.Sight is not { } sight) return; var k = Numbers(c); var far = (_direct ? k.DirectMetres : c.Camera.ViewWidthMetres * 1.2f) + 60; var far2 = far * far; int hit = -1, by = -1, shell = -1; var shellAt = Vector2.Zero; var shellFar = 0f; float plugX = float.NaN, plugZ = float.NaN; AirStep();
        foreach (ref readonly var h in c.Battle.Happenings)
        {
            AirTick(c, h); if (h.Kind is not (HappeningKind.Hit or HappeningKind.Death or HappeningKind.Blast or HappeningKind.Shot or HappeningKind.Fire or HappeningKind.Gas or HappeningKind.Spray or HappeningKind.Heave or HappeningKind.Wrecked)) continue;
            float x = (float)h.X, z = (float)h.Z, dx = x - _at.X, dz = z - _at.Y; if (dx * dx + dz * dz > far2) { if (h.Kind == HappeningKind.Blast) shell = -1; continue; }
            switch (h.Kind)
            {
                case HappeningKind.Shot: if (h.What == 2 && _watch.ById(h.Body) is >= 0 and var fires) Thinks(Talk.Throws, _watch.Men[fires].Born, _watch.Men[fires].Squad, x, z, Bit(TalkWhen.Rocket), k); break; // his rocket left the tube
                case HappeningKind.Blast:
                    // Whose it was. What comes from the sky is nobody's on the ground, nor is a mine (13) or our Magazine going up (20): such a burst names only who pointed there, or whoever holds the list's first place. And only within its reach: what burns or is shot elsewhere in this tick is not his either.
                    shell = h.What is >= 13 and <= 15 or 20 or Plug or >= 22 and <= 28 ? -1 : h.Body; shellAt = new(x, z); shellFar = c.Battle is IChanging { Data.Burst: { } reach } ? 4 + reach.Far * MathF.Cbrt(MathF.Max(0, h.Size)) : 16; if (h.What == Plug) { plugX = x; plugZ = z; } if (h.What is 0 or 1 or 10 or 14 or 15 or Plug or >= 23 and <= 25 or 27 or 28 && c.Battle is IChanging { Data.Burst: { } burst }) Thinks(Talk.OwnFire, 0, -1, x, z, 0, k, near: burst.Far * MathF.Cbrt(MathF.Max(0, h.Size))); break; // our howitzers, mortars, Sowers, the ship's shells, bombs and bore charge, our aircraft's (BattleSim's munitions)
                case HappeningKind.Hit:
                {
                    var m = _watch.ById(h.Body); hit = h.Body; by = h.Other >= 0 ? h.Other : Vector2.DistanceSquared(shellAt, new(x, z)) <= shellFar * shellFar ? shell : -1; if (m < 0) break; _hitAt = _fightAt = _now; ref var man = ref _watch.Men[m]; _watch.Squads[man.Squad].Fought = true;
                    Thinks(Talk.Hit, man.Born, man.Squad, x, z, h.Size <= k.SmallHit ? Bit(TalkWhen.SmallHit) : 0, k, other: h.Other); break;
                }
                case HappeningKind.Death: Died(h, hit == h.Body && !war.Hides(h) ? by : -1, x, z, k); break; // a bug that died where nobody looks: nobody knows
                case HappeningKind.Fire: if (h.Other != Happening.PutOut && !war.Hides(h)) Thinks(Talk.BurnOrGas, 0, -1, x, z, Bit(TalkWhen.Fire), k, near: h.Size / 2); break;
                case HappeningKind.Gas: if (h.Other != Happening.BlownAway /* v0.3.10 (v0310-cover) */ && !war.Hides(h)) Thinks(Talk.BurnOrGas, 0, -2, x, z, Bit(TalkWhen.Gas), k, near: h.Size); break;
                case HappeningKind.Spray: if (!war.Hides(h)) Thinks(Talk.BurnOrGas, 0, -3, x, z, 0, k, near: h.Size); break;
                case HappeningKind.Heave: if (MathF.Abs(x - plugX) + MathF.Abs(z - plugZ) < 1) break; /* our own bore charge, told just before it: nobody is under them */ if (!war.Hides(h)) Thinks(Talk.GroundMoves, 0, -1, x, z, 0, k, near: h.Size); break;
                case HappeningKind.Wrecked: // Lift: only a floor of it came down
                    if (h.Lift == 0 && h.What < sight.Kinds.Count && sight.Kinds[h.What] is { Side: Side.Bugs } gone && !war.Hides(h)) Thinks(Talk.BugPlaceGone, 0, -1, x, z, gone.Does == Purpose.BugHole ? Bit(TalkWhen.Hole) : 0, k, near: 0.01f, lasts: StillTrue, other: h.Body); break;
            }
        }
    }

    private void Died(in Happening h, int by, float x, float z, BattleData.CommentsLook k)
    {
        if (_watch.ById(h.Body) is >= 0 and var dead)
        {
            ref var man = ref _watch.Men[dead]; ref var q = ref _watch.Squads[man.Squad]; _hitAt = _fightAt = _now; _deaths[_deathsN++ % _deaths.Length] = (x, z, _now); if (_deathsN >= 2 * _deaths.Length) _deathsN -= _deaths.Length;
            Thinks(man.Role == RoleLeader ? Talk.SergeantDown : Talk.MateKilled, man.Born, man.Squad, x, z, Bit(TalkWhen.Killed) | (q.Lost > 0 ? Bit(TalkWhen.NotFirst) : 0), k); q.Lost++; q.Fought = true; return;
        }
        // A bug: the hit just before it says who did it.
        if (_watch.ById(by) is not (>= 0 and var m)) return; var big = false; for (var i = 0; i < _watch.BigN && !big; i++) big = _watch.Big[i].Id == h.Body; ref var he = ref _watch.Men[m];
        Thinks(Talk.Kill, he.Born, he.Squad, x, z, big ? Bit(TalkWhen.Big) : 0, k, chance: big ? 1 : k.ChanceSmallKill);
    }

    /// <summary>What changed since the last look. A man who has just come into view is only looked at.</summary>
    private void Happens(PlayContext c, BattleData.CommentsLook k)
    {
        for (var i = 0; i < _watch.N; i++)
        {
            ref var m = ref _watch.Men[i]; if (m.Had < 0) continue; ref var w = ref _watch.Was[m.Had]; ref var q = ref _watch.Squads[m.Squad];
            if (m.Shoots || m.Act is Act.Throw or Act.Strike) q.Fought |= q.Bug >= 0;
            if (m.Down && !w.Down) Thinks(m.Role == RoleLeader ? Talk.SergeantDown : Talk.MateDown, m.Born, m.Squad, m.X, m.Z, 0, k);
            if (m.Role == RoleLeader && w.Role != RoleLeader && m.Squad == w.Squad && m.Group >= 0) Thinks(Talk.NewSergeant, m.Born, m.Squad, m.X, m.Z, 0, k, from: float.Lerp(k.LeadFrom, k.LeadTo, _dice.NextSingle()));
            if (m.Broken && !w.Broken) Thinks(Talk.Breaks, m.Born, m.Squad, m.X, m.Z, 0, k); else if (!m.Broken && w.Broken && !m.Down) Thinks(Talk.Steadies, m.Born, m.Squad, m.X, m.Z, 0, k);
            if (m.Killer >= 0 && w.Killer < 0) Thinks(Talk.Grabbed, m.Born, m.Squad, m.X, m.Z, 0, k);
            if (m.Down && !m.Asleep && (m.Tended && !w.Tended || m.Act == Act.OnStretcher && w.Act != Act.OnStretcher)) Thinks(Talk.Wounded, m.Born, m.Squad, m.X, m.Z, 0, k);
            if (m.Rank > w.Rank) Thinks(Talk.DayOrBar, m.Born, m.Squad, m.X, m.Z, 0, k, lasts: k.QuietAfter + k.ViewQuiet); // earned after a fight, and still true when it is quiet enough to say so
            if (m.Where == WhereIs.Room && !m.Cleared && m.InRoom == _now && !ToClear(c, m)) m.Cleared = true; // he walks into a building of ours, or one that is secured: nothing to say of it
            if (m.Where == WhereIs.Room && !m.Cleared && _now - m.InRoom >= k.RoomClear) { m.Cleared = true; if (_watch.Nearest(m.X, m.Z, 10, out _) < 0) Thinks(Talk.Clearing, m.Born, m.Squad, m.X, m.Z, Bit(TalkWhen.RoomClear), k, lasts: StillTrue); }
            if (m.Act != w.Act) Acts(c, m, w, k);
        }
        for (var i = 0; i < _watch.BigN && !_first; i++) { ref var b = ref _watch.Big[i]; if (b.Close && !_watch.BigHad(b.Born)) Thinks(Talk.BigBug, b.Born, -1, _watch.BugX[b.Bug], _watch.BugZ[b.Bug], 0, k, other: b.Born); }
        for (var s = 0; s < CommentWatch.MostSquads; s++) if (_watch.Squads[s].Men > 0) Fights(c, s, k);
        Day(c, k);
    }

    /// <summary>He does something else now.</summary>
    private void Acts(PlayContext c, in SeenMan m, in SeenMan w, BattleData.CommentsLook k)
    {
        if (m.Cares && !w.Cares && m.Role == RoleMedic)
        {
            var p = _watch.Patient(m); if (p >= 0) Thinks(Talk.MedicArrives, m.Born, m.Squad, m.X, m.Z, (m.Act == Act.DragMan ? Bit(TalkWhen.Dragging) : Bit(TalkWhen.Treating)) | ((_watch.Men[p].PartsLost & 0b11110) != 0 /* an arm or a leg; bit 0 is his rifle */ ? Bit(TalkWhen.LimbGone) : 0), k);
        }
        if (w.Act is Act.SetDown or Act.CrateLower) Thinks(Talk.Hauling, m.Born, m.Squad, m.X, m.Z, Bit(TalkWhen.JustSetDown), k, lasts: StillTrue);
        if (w.Act == Act.Dig && _watch.Squads[m.Squad].Diggers == 0 && Group(c, m.Squad) is not { Doing: "Digging in" }) Thinks(Talk.Digging, m.Born, m.Squad, m.X, m.Z, Bit(TalkWhen.JustDone), k, lasts: StillTrue);
        if (m.Job == BodyJob.Crew && m.Squad > CommentWatch.Hands) { Crews(c, m, w, k); return; }
        switch (m.Act)
        {
            case Act.Reload: Thinks(Talk.Reload, m.Born, m.Squad, m.X, m.Z, m.Charge == 0 ? Bit(TalkWhen.Empty) : 0, k); break;
            case Act.Throw: Thinks(Talk.Throws, m.Born, m.Squad, m.X, m.Z, 0, k); break; // a grenade or a charge: he knows (Knows)
            case Act.Stack: Thinks(Talk.Clearing, 0, m.Squad, m.X, m.Z, Bit(TalkWhen.AtDoor), k, near: 0.01f); break;
            case Act.EnterRoom when ToClear(c, m): Thinks(Talk.Clearing, m.Born, m.Squad, m.X, m.Z, 0, k); break;
            case Act.Signal when m.Role == RoleLeader && Group(c, m.Squad) is { } g:
            {
                if (_now - _orderFrom > k.OneOrder) _orderFrom = _now; var go = Vector2.Distance(new(g.X, g.Z), new(g.ToX, g.ToZ)); var dig = g.Doing == "Digging in"; if (!dig && !(go > 8)) break; // told to hold, to shoot: he has nothing to pass on in words
                Thinks(Talk.OrderPassed, m.Born, m.Squad, g.ToX, g.ToZ, dig ? Bit(TalkWhen.Dig) : Bit(TalkWhen.Move) | (_now - _watch.Squads[m.Squad].RestedAt < 2 ? Bit(TalkWhen.WereResting) : 0), k, began: _orderFrom); break;
            }
        }
    }

    /// <summary>Whether the building he is in is still to be cleared: the bugs' own until it is secured, one of ours only while our side sees a bug in it.</summary>
    private bool ToClear(PlayContext c, in SeenMan m)
    {
        if (!c.War!.Building(m.Within, out var b)) return false; if (b.Side == Side.Bugs) return b.Secured < 0; var bodies = c.Battle.Bodies;
        for (var i = 0; i < _watch.BugsN; i++) { ref readonly var bug = ref bodies[_watch.BugPlace[i]]; if (bug.Where == WhereIs.Room && bug.Within == m.Within) return true; } return false;
    }

    /// <summary>A gun's crew at work, by what each man does (Battle/BattleSim.GunCrew.cs). Its commander is the one who points out the target.</summary>
    private void Crews(PlayContext c, in SeenMan m, in SeenMan w, BattleData.CommentsLook k)
    {
        if (Numbered(c, m.Group) is not { Kind: GroupKind.Howitzers or GroupKind.Mortars } g) return; UInt128 says;
        switch (m.Act)
        {
            case Act.AtPost when w.Act == Act.Load: says = Bit(TalkWhen.Loader); break;
            case Act.Pull: says = Bit(TalkWhen.AboutToFire) | (w.Act == Act.Lay ? Bit(TalkWhen.Layer) : 0); break;
            case Act.Ears when w.Act != Act.Pull: says = Bit(TalkWhen.AboutToFire); break;
            case Act.Spot: says = g.Ammo <= k.LowShells ? Bit(TalkWhen.ShellsLow) : Bit(TalkWhen.ShellsByGun); if (w.Act == Act.Ears && c.Battle.Firing(g.Number) is { Busy: true, Mode: 0, Left: not 0 }) says |= Bit(TalkWhen.SameTarget); break;
            default: return;
        }
        Thinks(Talk.GunCrew, m.Born, m.Squad, m.X, m.Z, says, k);
    }

    /// <summary>A squad and the bugs near it: the first ones seen after a while without, and the fight that is over.</summary>
    private void Fights(PlayContext c, int s, BattleData.CommentsLook k)
    {
        ref var q = ref _watch.Squads[s]; var able = Group(c, s) is { } g ? g.Able : 0; if (q.New) { q.Able = able; return; }
        if (q.Bug >= 0)
        {
            if (_now - q.BugAt >= k.FreshAfter) { q.FightFrom = _now; q.Lost = 0; q.Able = able; q.Whole = true; q.Fought = false; Thinks(Talk.BugsSeen, 0, s, _watch.BugX[q.Bug], _watch.BugZ[q.Bug], 0, k, near: 0.01f); }
            q.BugAt = _now; if (_night >= k.Dark) _foughtAtNight = true; return;
        }
        if (q.Fought && _now - q.BugAt >= k.OverAfter) { q.Fought = false; Thinks(Talk.FightOver, 0, s, q.X, q.Z, 0, k, near: 0.01f, lasts: StillTrue, began: q.FightFrom); }
    }

    /// <summary>Night falls, it is dark, day breaks: once each, for everybody in view, and it stays true for a while.</summary>
    private void Day(PlayContext c, BattleData.CommentsLook k)
    {
        var night = c.War!.Night; var was = _night; _night = night; if (was < 0) return; UInt128 says = 0; if (was < k.Dusk && night >= k.Dusk) { says = Bit(TalkWhen.Dusk); _foughtAtNight = false; } else if (was < k.Dark && night >= k.Dark) says = Bit(TalkWhen.Dark);
        else if (was >= k.Dusk && night < k.Dusk) says = Bit(TalkWhen.Dawn) | (_foughtAtNight ? Bit(TalkWhen.FoughtAtNight) : 0); if (says != 0) Thinks(Talk.DayOrBar, 0, -1, _at.X, _at.Y, says, k, near: 1000, lasts: k.ViewQuiet / 2);
    }

    /// <summary>The group a squad in view is, null for labourers and guns' crews.</summary>
    private GroupInfo? Group(PlayContext c, int squad) { if ((uint)squad >= CommentWatch.Groups) return null; var i = _watch.Squads[squad].Index; var all = c.Sight!.Groups; return (uint)i < (uint)all.Length && all[i].Number == squad ? all[i] : null; }
    private static GroupInfo? Numbered(PlayContext c, int number) { foreach (ref readonly var g in c.Sight!.Groups) if (g.Number == number) return g; return null; }
}
