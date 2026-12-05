using System.Numerics;

namespace Dirtside.Sim.Battle;

// Digging, making, carrying, sharing out. TRACK "supply" OWNS THIS FILE AND MAY SPLIT IT.
// STAND-IN so far: mines, farms and works put what they make straight into the ship; depots and guns fill by themselves; trucks drive to and fro empty.
// Real already: paying, what a runner takes and hands out, what is wanted where.
public sealed partial class BattleSim
{
    /// <summary>The most of a kind of goods a building has room for (0: it doesn't keep that).</summary>
    private int MostOf(Structure s, Good g)
    {
        var d = KindOf(s); return d.Does switch
        {
            Purpose.Headquarters => d.Holds, Purpose.Depot => g is Good.Rounds or Good.Shells ? d.Holds : 0, Purpose.Mine => s.Patch >= 0 && _w!.Planet.Patches[s.Patch].Good == g ? d.Holds : 0, Purpose.Farm => g == Good.Food ? d.Holds : 0,
            Purpose.Works => s.Recipe >= 0 && (_d.Recipes[s.Recipe].Makes == g || _d.Recipes[s.Recipe].Cost[g] > 0) ? d.Holds : 0, _ => 0,
        };
    }

    /// <summary>What carriers try to keep there.</summary>
    private int WantOf(Structure s, Good g)
    {
        var d = KindOf(s); if (!s.Stands) return 0; if (d.Does == Purpose.Depot) return (int)(MostOf(s, g) * (s.Keep >= 0 ? s.Keep : _d.Supply.LowDepot)); return d.Does == Purpose.Works && s.Recipe >= 0 ? Math.Min(d.Holds, _d.Recipes[s.Recipe].Cost[g] * 10) : 0;
    }

    private bool CanPay(Side side, in Cost c) { for (var g = 1; g < WarState.Goods; g++) if (c[(Good)g] > 0 && Stored(side, (Good)g) < c[(Good)g]) return false; return true; }

    /// <summary>What a side has in its headquarters and depots and nobody has been promised.</summary>
    private int Stored(Side side, Good g) { var n = 0; foreach (var s in _w!.Buildings) if (s.Side == side && s.Stands && KindOf(s).Does is Purpose.Headquarters or Purpose.Depot) n += s.Has[(int)g] - s.Going[(int)g]; return n; }

    /// <summary>Takes a price out of a side's stores, its headquarters first. False, and nothing is taken: there isn't enough.</summary>
    private bool Pay(Side side, in Cost c)
    {
        if (!CanPay(side, c)) return false; for (var g = 1; g < WarState.Goods; g++)
        {
            var left = c[(Good)g]; if (left <= 0) continue; _w!.Out[(int)side, g] += left; for (var pass = 0; pass < 2 && left > 0; pass++) foreach (var s in _w.Buildings)
            {
                if (s.Side != side || !s.Stands || KindOf(s).Does != (pass == 0 ? Purpose.Headquarters : Purpose.Depot)) continue; var take = Math.Clamp(s.Has[g] - s.Going[g], 0, left); s.Has[g] -= take; left -= take;
            }
        }
        return true;
    }

    private void PayBack(Side side, in Cost c, float share = 1) { var home = side == Side.Bugs ? _w!.Hive : _w!.Ship; for (var g = 1; g < WarState.Goods; g++) { var n = (int)(c[(Good)g] * share); home.Has[g] += n; _w.Out[(int)side, g] -= n; } }

    private void StepSupply()
    {
        var w = _w!; if (_tick % 20 != 0) return; foreach (var s in w.Buildings)
        {
            if (!s.Stands) continue; var d = KindOf(s); var home = s.Side == Side.Bugs ? w.Hive : w.Ship; s.Crew = d.Crew; switch (d.Does)
            {
                case Purpose.Mine or Purpose.Farm:
                {
                    var patch = s.Patch >= 0 ? w.Planet.Patches[s.Patch] : null; if (d.Does == Purpose.Mine && patch is not { Left: > 0 }) { s.Busy = 0; s.Why = "The ore is gone"; break; }
                    s.Busy = 1; s.Why = ""; s.Work += d.Rate / 60; var n = (int)s.Work; s.Work -= n; if (n == 0) break; var g = (int)(patch?.Good ?? Good.Food); if (patch is not null) patch.Left = Math.Max(0, patch.Left - n); home.Has[g] += n; w.In[(int)s.Side, g] += n; break;
                }
                case Purpose.Works:
                {
                    if (s.Recipe < 0) { s.Busy = 0; s.Why = "Nothing to make is chosen"; break; } var r = _d.Recipes[s.Recipe]; if (r.Raises is not null && s.Work <= 0 && ArmedWhyNot() is { Length: > 0 } full) { s.Busy = 0; s.Why = full; break; }
                    if (s.Work <= 0) { if (!Pay(s.Side, r.Cost)) { s.Busy = 0; s.Why = Waits(s.Side, r.Cost); break; } s.Work = 0.001f; }
                    s.Busy = 1; s.Why = ""; s.Work += 1 / MathF.Max(0.1f, r.Seconds); if (s.Work < 1) break; s.Work = 0; if (r.Raises is not null) { RaiseArmed(s); break; } home.Has[(int)r.Makes] += r.Many; w.In[(int)s.Side, (int)r.Makes] += r.Many; break;
                }
                case Purpose.Depot: foreach (var g in (ReadOnlySpan<int>)[(int)Good.Rounds, (int)Good.Shells]) if (s.Has[g] < WantOf(s, (Good)g) && w.Ship.Has[g] > 0) { w.Ship.Has[g]--; s.Has[g]++; } break;
                case Purpose.Gun when s.Tube >= 0:
                {
                    var t = _tubes[s.Tube]; var one = t.Mortar ? _d.Supply.BombsPerShell : 1; if (t.Rounds + one > (t.Mortar ? _d.Mortar.Rounds : _d.Howitzer.Rounds) || Draw(s.X, s.Z, _d.Supply.Fetch, Good.Shells) is not { } from) break; from.Has[(int)Good.Shells]--; w.Out[1, (int)Good.Shells]++; t.Rounds += one; break;
                }
            }
        }
    }

    private string Waits(Side side, in Cost c) { for (var g = 1; g < WarState.Goods; g++) if (c[(Good)g] > Stored(side, (Good)g)) return "Waiting for " + NameOf((Good)g).ToLowerInvariant(); return ""; }

    // ---- Squads

    /// <summary>The nearest standing store with something of these goods within reach, or null. Any thread.</summary>
    private Structure? Draw(float x, float z, float reach, Good g)
    {
        Structure? best = null; var bd = reach * reach; foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || !s.Stands || s.Has[(int)g] <= 0 || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters)) continue; float dx = s.X - x, dz = s.Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = s; } } return best;
    }
    private bool CanFetch(Squad q) => Draw(q.X, q.Z, _d.Supply.Fetch, Good.Rounds) is not null;

    /// <summary>The runner: to the store, and back with a crate.</summary>
    private void FetchWar(int i, ref Body b, Squad q, FxList fx)
    {
        b.Up = false; var run = _d.Kinds[b.Kind].Run * b.Pace; if (b.Load == 0)
        {
            if (Draw(q.X, q.Z, _d.Supply.Fetch, Good.Rounds) is not { } s) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; }
            var r = MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep) + 2.5f; if (GoTo(i, ref b, s.X, s.Z, -1, run, r)) { Do(ref b, Act.Lift); fx.Add(FxKind.Box, i); } else Do(ref b, Act.Run); return;
        }
        if (GoTo(i, ref b, q.PostX[b.Slot], q.PostZ[b.Slot], -1, run * 0.75f, 1.6f)) { fx.Add(FxKind.Deal, i); fx.Decide(i, false, Choice.HandOut, Why.LowAmmunition, b.X, b.Z); } else Do(ref b, Act.Carry);
    }

    private void TakeBox(int i) { ref var b = ref _b[i]; if (b.Load != 0 || Draw(b.X, b.Z, 45, Good.Rounds) is not { } s) return; s.Has[(int)Good.Rounds]--; _w!.Out[1, (int)Good.Rounds]++; b.Load = (byte)Good.Rounds; b.Many = 1; }

    /// <summary>One crate is a real amount: magazines go round, the emptiest man first, until it is used up or everybody has enough.</summary>
    private void DealOut(int i)
    {
        ref var c = ref _b[i]; if (c.Load != (byte)Good.Rounds) return; c.Load = 0; c.Many = 0; var q = _squads[c.Group]; var left = _d.Supply.RoundsPerCrate; q.Fetcher = -1; while (left > 0)
        {
            var best = -1; var least = 1f; for (var m = q.First; m < q.First + q.Count; m++) { ref var b = ref _b[m]; if (!b.Able) continue; var has = b.Mags / (float)Math.Max(1, WeaponOf(b).Magazines); if (has < least) { least = has; best = m; } }
            if (best < 0) break; ref var o = ref _b[best]; o.Mags++; left -= Math.Max(1, WeaponOf(o).Magazine);
        }
        for (var m = q.First; m < q.First + q.Count; m++) { ref var b = ref _b[m]; if (!b.Able) continue; b.Grenades = Math.Min(b.Grenades + 1, _d.Grenade.Each); if (b.Role == Role.Launcher) b.Mounds = Math.Min(b.Mounds + _d.Supply.RocketsPerCrate, _d.Launcher.Magazines); }
    }

    // ---- Those who carry and work. They are bodies like everybody: seen, hit, killed, with their load.

    /// <summary>A <see cref="FxKind.Goods"/> is carried out: goods change hands, if they are still there and there is still room. One thread.</summary>
    private void Handled(in Fx f) { }

    private bool IdleHand(int i) => _b[i].Load == 0 && _b[i].Act == Act.Idle && !(_b[i].Role == Role.Driver && _w!.Rides[i - FirstTruck].Armed); // a gun truck is never a free truck

    /// <summary>One worker or truck for one tick (many threads: writes only itself and its deeds).</summary>
    private void Hand(int i, ref Body b, Squad q, FxList fx)
    {
        if (b.Role == Role.Driver && Drives(i, ref b)) return; if (b.Role == Role.Driver) // stand-in: to and fro between the ship and the last depot
        {
            Structure? to = null; foreach (var s in _w!.Buildings) if (s.Stands && KindOf(s).Does == Purpose.Depot) to = s; if (b.State == 0 || to is null) to = _w.Ship;
            if (GoTo(i, ref b, to.X, to.Z, -1, Wheels(b), MathF.Max(KindOf(to).HalfWide, KindOf(to).HalfDeep) + 4)) { b.State ^= 1; Do(ref b, Act.Idle); } else Do(ref b, Act.Run); return;
        }
        Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle);
    }

    // ---- Shown

    public int CopyLines(Span<LineNow> into) { if (_w is not { } w) return 0; var n = 0; foreach (var s in w.Buildings) if (n < into.Length && s.Side == Side.Humans && s.Stands && KindOf(s).Does == Purpose.Depot) into[n++] = new LineNow(w.Ship.Number, s.Number, LineState.Moving, 1, s.X, s.Z, ""); return n; }
    public int CopyLineWay(in LineNow line, Span<Vector2> into) { if (_w is null || into.Length < 2 || Find(line.From) is not { } a || Find(line.To) is not { } b) return 0; into[0] = new(a.X, a.Z); into[1] = new(b.X, b.Z); return 2; }

    public string WhyShort(int group, out bool cut)
    {
        cut = false; if (_w is null || (uint)group >= (uint)Infantry || _squads[group].Ammo >= _d.Squads.LowAmmo || Standing(_squads[group]) == 0) return ""; if (CanFetch(_squads[group])) return "Somebody is fetching ammunition."; cut = true; return "No store with ammunition is near enough.";
    }

    public int DepotFor(float x, float z)
    {
        if (_w is null) return -1; Structure? best = null; var bd = 1e9f; foreach (var s in _w.Buildings) { var d = KindOf(s); if (s.Side != Side.Humans || !s.Stands || d.Does is not (Purpose.Depot or Purpose.Headquarters)) continue; var far = Vector2.Distance(new(s.X, s.Z), new(x, z)); if (far < d.Reach && far < bd) { bd = far; best = s; } } return best?.Number ?? -1;
    }
}
