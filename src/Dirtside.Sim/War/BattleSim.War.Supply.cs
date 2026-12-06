using System.Numerics;

namespace Dirtside.Sim.Battle;

// Digging, making, sharing out. TRACK "works" OWNS THIS FILE AND .Haul.cs.
// Every building keeps its own store. Mines and farms dig into theirs, works make from what is brought to theirs and into it, trucks carry ore and goods between stores (.Haul.cs);
// v0.1.1 (A2) ammunition goes on foot or by belt (.Haul.cs PlanCarries), squads draw from ammo crates, supply depots and the ship, guns from the stack of shells their crew carries.
// Humans burn: a mine or works at work scorches a little more of its ground now and then. The Hive's digs and gardens still put what they get straight into the Hive (its track's).
public sealed partial class BattleSim
{
    /// <summary>The most of a kind of goods a building has room for (0: it doesn't keep that). A depot's room is shared: ammunition first, ore and food in what is left over.
    /// For ammunition it is the room for that one kind: half the depot each for rounds and shells (a third each with rockets).</summary>
    private int MostOf(Structure s, Good g)
    {
        var d = KindOf(s); if (g == Good.Rockets && !RocketsOpen()) return 0; /* Build 5: nobody keeps rockets before Rocketry */ return d.Does switch
        {
            Purpose.Headquarters => d.Holds, Purpose.RepairDepot => g == Good.Rockets ? Math.Max(0, _d.RepairDepot.RocketsRoom) : 0, Purpose.Depot => Ammo(g) ? d.Holds / AmmoKinds() : Math.Max(0, OreRoom(s) + s.Has[(int)g] + s.Coming[(int)g]), Purpose.Mine => s.Patch >= 0 && DugAt(s) == g ? d.Holds : 0, Purpose.Farm => g == Good.Food ? d.Holds : 0,
            Purpose.Works => s.Recipe >= 0 && (_d.Recipes[s.Recipe].Makes == g || _d.Recipes[s.Recipe].Cost[g] > 0) ? d.Holds : 0, Purpose.HandFurnace => g is Good.IronOre or Good.Coal or Good.Iron ? d.Holds : 0, Purpose.Boiler => g == Good.Coal ? d.Holds : 0,
            Purpose.ElectricMine => s.Patch >= 0 && DugAt(s) == g ? d.Holds : 0, Purpose.ElectricFurnace => g is Good.IronOre or Good.Iron ? d.Holds : 0, Purpose.AdvancedFurnace => g is Good.Iron or Good.Coal or Good.Steel ? d.Holds : 0, // v0.1.1 (A5): iron and coal in, steel out
            Purpose.Crate => CrateRoom(g), Purpose.Gun => g == Good.Shells ? GunStack() : 0, _ => 0, // v0.1.1 (A2): an ammo crate holds every kind of ammunition; a gun its stack of shells
        };
    }
    /// <summary>v0.1.1 (A2): what an ammo crate holds of each kind (war.json supply.crateRounds, crateShells, crateRockets).</summary>
    private int CrateRoom(Good g) { var su = _d.Supply; return Math.Max(0, g switch { Good.Rounds => su.CrateRounds, Good.Shells => su.CrateShells, Good.Rockets => su.CrateRockets, _ => 0 }); }
    /// <summary>v0.1.1 (A2, the owner): the most shells stacked by one gun (supply.gunStack, 10). A number research may raise later ("supply.gunStack").</summary>
    private int GunStack() => Math.Max(0, (int)(_d.Supply.GunStack * Raised("supply.gunStack")));
    private static bool Ammo(Good g) => g is Good.Rounds or Good.Shells or Good.Rockets;
    /// <summary>Build 5 (item 20, owner: "Rockets are their own supply good"): the ammunition a supply depot keeps, in its order: rounds, shells, rockets.</summary>
    private static readonly Good[] AmmoGoods = [Good.Rounds, Good.Shells, Good.Rockets];
    private static int AmmoIx(Good g) => g == Good.Rounds ? 0 : g == Good.Shells ? 1 : 2;
    /// <summary>Rockets can be made: the recipe that makes them is open (war.json: the ammunition works' "rockets", needs Rocketry).</summary>
    private bool RocketsOpen() { foreach (var r in _d.Recipes) if (r.Makes == Good.Rockets && Unlocked(r.Needs)) return true; return false; }
    /// <summary>How many kinds of ammunition share a supply depot's room: rounds and shells half each; after Rocketry, a third each with rockets (AE "Rockets as their own good").</summary>
    private int AmmoKinds() => RocketsOpen() ? 3 : 2;
    /// <summary>Ore and food: what mines and farms dig, depots take in the room ammunition leaves, and goes home (Build 4: iron ore too, at the end of the goods; v0.1.1: steel).</summary>
    private static readonly Good[] Bulk = [Good.Iron, Good.Copper, Good.Coal, Good.Food, Good.IronOre, Good.Steel];
    /// <summary>What a mine of ours digs: its field's <see cref="Patch.Dug"/> (iron fields give iron ore); the Hive's digs take the field's own good.</summary>
    private Good DugAt(Structure s) { var p = _w!.Planet.Patches[s.Patch]; return s.Side == Side.Humans ? p.Dug : p.Good; }

    // ---- Makers: works with a recipe, and the hand furnace (works.json handFurnace: ore and coal in, iron out). Trucks feed them and take what they made (.Haul.cs).
    /// <summary>A works with something chosen, a hand furnace, or a boiler (Build 4 power: trucks keep it in coal; it burns it in StepPower, BattleSim.War.Power.cs).</summary>
    private bool Maker(Structure s) { var p = KindOf(s).Does; return p is Purpose.HandFurnace or Purpose.Boiler or Purpose.ElectricFurnace or Purpose.AdvancedFurnace || p == Purpose.Works && s.Recipe >= 0; }
    /// <summary>What a maker makes (None: nothing it gives out, as a boiler).</summary>
    private Good MadeBy(Structure s) { var p = KindOf(s).Does; return p is Purpose.HandFurnace or Purpose.ElectricFurnace ? Good.Iron : p == Purpose.AdvancedFurnace ? Good.Steel : p == Purpose.Works && s.Recipe >= 0 && _d.Recipes[s.Recipe].Raises is null ? _d.Recipes[s.Recipe].Makes : Good.None; }
    /// <summary>Trucks fetch from these (Build 4 yards: electric mines and furnaces too; Build 5: the yard box is gone, belts end at a supply depot).</summary>
    private static bool Source(Purpose p) => p is Purpose.Mine or Purpose.Farm or Purpose.Depot or Purpose.Headquarters or Purpose.HandFurnace or Purpose.ElectricMine or Purpose.ElectricFurnace or Purpose.AdvancedFurnace;
    /// <summary>Ore and food go home from these (Build 4 yards: electric mines too, which trucks empty).</summary>
    private static bool Homeward(Purpose p) => p is Purpose.Mine or Purpose.Farm or Purpose.Depot or Purpose.ElectricMine;
    /// <summary>A furnace gives out only what it made (<see cref="MadeBy"/>): iron, or the advanced furnace's steel; never the ore, iron or coal brought to it.</summary>
    private static bool GivesOnlyMade(Purpose p) => p is Purpose.HandFurnace or Purpose.ElectricFurnace or Purpose.AdvancedFurnace;
    /// <summary>How many of a good a maker uses each time (0: it doesn't).</summary>
    private int InEach(Structure s, Good g)
    {
        var p = KindOf(s).Does; if (p == Purpose.Boiler) return g == Good.Coal ? 1 : 0; if (p == Purpose.HandFurnace) { var f = _d.Works.HandFurnace; return g == Good.IronOre ? f.Ore : g == Good.Coal ? f.Coal : 0; }
        if (p == Purpose.ElectricFurnace) return g == Good.IronOre ? Math.Max(1, _d.Works.ElectricFurnace.Ore) : 0;
        if (p == Purpose.AdvancedFurnace) { var f = _d.Works.AdvancedFurnace; return f is null ? 0 : g == Good.Iron ? Math.Max(1, f.Ore) : g == Good.Coal ? Math.Max(0, f.Coal) : 0; } return p == Purpose.Works && s.Recipe >= 0 ? _d.Recipes[s.Recipe].Cost[g] : 0;
    }
    /// <summary>How many come out each time.</summary>
    private int OutEach(Structure s) => KindOf(s).Does switch { Purpose.HandFurnace => Math.Max(1, _d.Works.HandFurnace.Makes), Purpose.ElectricFurnace => Math.Max(1, _d.Works.ElectricFurnace.Makes), Purpose.AdvancedFurnace => Math.Max(1, _d.Works.AdvancedFurnace?.Makes ?? 1), _ => s.Recipe >= 0 ? _d.Recipes[s.Recipe].Many : 1 };

    /// <summary>What carriers try to keep there: a depot all the room of its share of ammunition (half of it rounds, half shells; v0.1.1: no slider, it fills), a works what it needs for its recipe.</summary>
    private int WantOf(Structure s, Good g)
    {
        var d = KindOf(s); if (!s.Stands) return 0; if (g == Good.Rockets && !RocketsOpen()) return 0;
        if (d.Does == Purpose.Depot) return Ammo(g) ? d.Holds / AmmoKinds() : 0;
        if (d.Does == Purpose.RepairDepot) return g == Good.Rockets ? Math.Max(0, _d.RepairDepot.RocketsRoom) : 0; // Build 5: the repair depot keeps rockets for the Sower
        if (!Maker(s)) return 0; var each = InEach(s, g); if (each <= 0) return 0; var inputs = 0; for (var k = 1; k < WarState.Goods; k++) if (InEach(s, (Good)k) > 0) inputs++; return Math.Max(each, d.Holds / Math.Max(1, inputs));
    }

    /// <summary>Ammunition in a depot and on its way there.</summary>
    private static int AmmoIn(Structure s) => s.Has[(int)Good.Rounds] + s.Coming[(int)Good.Rounds] + s.Has[(int)Good.Shells] + s.Coming[(int)Good.Shells] + s.Has[(int)Good.Rockets] + s.Coming[(int)Good.Rockets];
    private static int OreIn(Structure s) { var n = 0; foreach (var g in Bulk) n += s.Has[(int)g] + s.Coming[(int)g]; return n; }
    /// <summary>Room left for factory goods. Build 5 (item 23): a supply depot with goodsRoom keeps that much apart from its ammunition (belts end at it); else the room ammunition leaves.</summary>
    private int OreRoom(Structure s) { var d = KindOf(s); if (d.GoodsRoom > 0) return d.GoodsRoom - OreIn(s); var keep = WantOf(s, Good.Rounds) + WantOf(s, Good.Shells) + WantOf(s, Good.Rockets); return d.Holds - Math.Max(AmmoIn(s), keep) - OreIn(s); }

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

    private static readonly string[] WaitingFor = ["", "Waiting for ammunition", "Waiting for shells", "Waiting for iron", "Waiting for copper", "Waiting for coal", "Waiting for food", "Waiting for howitzers", "Waiting for mortars", "Waiting for iron ore", "Waiting for rockets", "Waiting for steel"];
    /// <summary>v0.1.1 (note 29): the goods in "Waiting for X", by <see cref="Good"/>.</summary>
    private static readonly string[] GoodWords = ["", "ammunition", "shells", "iron", "copper", "coal", "food", "howitzers", "mortars", "iron ore", "rockets", "steel"];
    /// <summary>Words for every set of short goods, made once each (nothing made per tick after the first): "Waiting for iron", "Waiting for iron and copper", "Waiting for iron, copper and coal".</summary>
    private static readonly string?[] s_waitingWords = new string?[1 << WarState.Goods];
    internal static string WaitingWords(int goods)
    {
        goods &= (1 << WarState.Goods) - 2; if (goods == 0) return ""; if (s_waitingWords[goods] is { } made) return made;
        var names = new List<string>(); for (var g = 1; g < WarState.Goods; g++) if ((goods & 1 << g) != 0) names.Add(g < GoodWords.Length ? GoodWords[g] : ((Good)g).ToString().ToLowerInvariant());
        var s = "Waiting for " + (names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1]); return s_waitingWords[goods] = s;
    }

    /// <summary>Once a second: digging and making, each into its own store. Every tick: the trucks (.Haul.cs).</summary>
    private void StepSupply()
    {
        var w = _w!; StepTrucks(); StepCarries(); /* v0.1.1 (A2): men carrying ammunition */ StepYards(); if (_tick % 10 == 5) StepPower(); /* Build 4: the yards each tick, the power net each half second (their tracks fill them) */ if (_tick % 20 == 7) { Workers(); PlanHauls(); PlanCarries(); } if (_tick % 20 != 0) return; var su = _d.Supply; foreach (var s in w.Buildings)
        {
            if (!s.Stands) continue; var d = KindOf(s); var home = s.Side == Side.Bugs ? w.Hive : w.Ship; if (s.Side == Side.Bugs || !Crewed(d.Does)) s.Crew = d.Crew; var share = d.Crew > 0 && s.Side == Side.Humans ? s.Crew / (float)d.Crew : 1; switch (d.Does)
            {
                case Purpose.Mine or Purpose.Farm:
                {
                    var patch = s.Patch >= 0 ? w.Planet.Patches[s.Patch] : null; if (d.Does == Purpose.Mine && patch is not { Left: > 0 }) { s.Busy = 0; s.Why = "The ore is gone"; break; } var g = (int)(patch is null ? Good.Food : DugAt(s)); /* Build 4: our mines on iron dig iron ore */
                    if (s.Side == Side.Bugs) { if (s.Has[g] >= d.Holds) { s.Busy = 0; s.Why = "Waiting for carriers"; break; } s.Busy = 1; s.Why = ""; s.Work += d.Rate / 60; var b = Math.Min((int)s.Work, d.Holds - s.Has[g]); s.Work -= (int)s.Work; if (b <= 0) break; if (patch is not null) { b = Math.Min(b, patch.Left); patch.Left -= b; } s.Has[g] += b; w.In[(int)s.Side, g] += b; break; } // the Hive's: into its own store, and its carriers take it home (hive)
                    if (share <= 0) { s.Busy = 0; s.Why = "Waiting for workers"; break; } if (s.Has[g] >= d.Holds) { s.Busy = 0; s.Why = "Waiting for a truck"; break; }
                    var rich = patch is null ? 1 : Math.Clamp(patch.Left / MathF.Max(1, su.DigRich), 0.25f, MathF.Max(0.25f, su.DigMost)); s.Busy = share; s.Why = share < 1 ? "Not all its workers are here" : ""; s.Work += d.Rate / 60 * share * rich * (d.Does == Purpose.Mine ? Raised("mines.rate") : 1); /* build: research "deeper mines" */ var n = Math.Min((int)s.Work, d.Holds - s.Has[g]); if (n <= 0) break; s.Work -= n;
                    if (patch is not null) { n = Math.Min(n, patch.Left); patch.Left -= n; } s.Has[g] += n; w.In[1, g] += n; if (d.Does == Purpose.Mine) Burns(s, share); break;
                }
                case Purpose.Works:
                {
                    if (s.Recipe < 0) { s.Busy = 0; s.Why = "Nothing to make is chosen"; break; } var r = _d.Recipes[s.Recipe]; var raises = r.Raises is not null; if (raises && s.Work <= 0 && VehicleWhyNot(r.Raises!) is { Length: > 0 } full) { s.Busy = 0; s.Why = full; break; } if (s.Side == Side.Humans && share <= 0) { s.Busy = 0; s.Why = "Waiting for workers"; break; }
                    if (s.Work <= 0)
                    {
                        if (!raises && s.Has[(int)r.Makes] + r.Many > d.Holds) { s.Busy = 0; s.Why = Ammo(r.Makes) ? BeltTakes(s) ? "Waiting for a belt" : "Waiting for workers" : "Waiting for a truck"; break; } /* v0.1.1 (A2): ammunition goes by belt or by hand */ var short_ = 0; for (var g = 1; g < WarState.Goods; g++) if (r.Cost[(Good)g] > s.Has[g] - s.Going[g]) short_ |= 1 << g;
                        if (short_ != 0) { s.Busy = 0; s.Why = WaitingWords(short_); break; } for (var g = 1; g < WarState.Goods; g++) { s.Has[g] -= r.Cost[(Good)g]; w.Out[(int)s.Side, g] += r.Cost[(Good)g]; } s.Work = 0.001f;
                    }
                    s.Busy = share; s.Why = share < 1 ? "Not all its workers are here" : ""; s.Work += share / MathF.Max(0.1f, r.Seconds); Burns(s, share); if (s.Work < 1) break; s.Work = 0; if (raises) { RaiseVehicle(s); break; } s.Has[(int)r.Makes] += r.Many; w.In[(int)s.Side, (int)r.Makes] += r.Many; break;
                }
                case Purpose.HandFurnace: Smelt(s, d, share); break;
                case Purpose.ElectricMine: DigByPower(s, d); break;
                case Purpose.ElectricFurnace: SmeltByPower(s, d, _d.Works.ElectricFurnace, Good.IronOre, Good.None, Good.Iron); break;
                case Purpose.AdvancedFurnace: if (_d.Works.AdvancedFurnace is { } af) SmeltByPower(s, d, af, Good.Iron, Good.Coal, Good.Steel); else { s.Busy = 0; s.Why = ""; } break; // v0.1.1 (A5)
                case Purpose.Depot: s.Why = OreRoom(s) < 0 ? "Ore fills this supply depot" : ""; break;
                case Purpose.Gun when s.Tube >= 0: // v0.1.1 (A2, the owner): the gun is loaded from the stack of shells beside it, which a man of its crew carries there (PlanRuns)
                {
                    var t = _tubes[s.Tube]; var one = t.Mortar ? _d.Supply.BombsPerShell : 1; if (t.Rounds + one > (t.Mortar ? _d.Mortar.Rounds : _d.Howitzer.Rounds)) { s.Why = ""; break; }
                    if (s.Has[(int)Good.Shells] - s.Going[(int)Good.Shells] <= 0) { s.Why = t.Rounds == 0 ? NoShells(s) : ""; break; } s.Why = ""; s.Has[(int)Good.Shells]--; w.Out[1, (int)Good.Shells]++; t.Rounds += one; break;
                }
            }
        }
    }

    /// <summary>The hand furnace, once a second: its workers feed it iron ore and coal (works.json handFurnace: so much ore and coal each time), and so many iron come out after so many seconds.
    /// Slower with fewer workers; without workers, nothing (manual furnaces cost workers to run). It burns its ground like a works.</summary>
    private void Smelt(Structure s, BattleData.BuildingData d, float share)
    {
        var w = _w!; var f = _d.Works.HandFurnace; int ore = Math.Max(0, f.Ore), coal = Math.Max(0, f.Coal), makes = Math.Max(1, f.Makes); if (share <= 0) { s.Busy = 0; s.Why = "Waiting for workers"; return; }
        if (s.Work <= 0)
        {
            if (s.Has[(int)Good.Iron] + makes > d.Holds) { s.Busy = 0; s.Why = "Waiting for a truck"; return; }
            { var lack = (s.Has[(int)Good.IronOre] - s.Going[(int)Good.IronOre] < ore ? 1 << (int)Good.IronOre : 0) | (s.Has[(int)Good.Coal] - s.Going[(int)Good.Coal] < coal ? 1 << (int)Good.Coal : 0); if (lack != 0) { s.Busy = 0; s.Why = WaitingWords(lack); return; } }
            s.Has[(int)Good.IronOre] -= ore; s.Has[(int)Good.Coal] -= coal; w.Out[1, (int)Good.IronOre] += ore; w.Out[1, (int)Good.Coal] += coal; s.Work = 0.001f;
        }
        s.Busy = share; s.Why = share < 1 ? "Not all its workers are here" : ""; s.Work += share / MathF.Max(0.1f, f.Seconds); Burns(s, share); if (s.Work < 1) return; s.Work = 0; s.Has[(int)Good.Iron] += makes; w.In[1, (int)Good.Iron] += makes;
    }

    /// <summary>The electric mine (Build 4), once a second: digs the field under it as a mine does (its row's rate a minute), at the share of power its grid gives it; no workers.
    /// In a yard, what it dug goes onto the belt in front of it (StepYards); else trucks take it. Without power: nothing (the power step says why).</summary>
    private void DigByPower(Structure s, BattleData.BuildingData d)
    {
        var w = _w!; var patch = s.Patch >= 0 ? w.Planet.Patches[s.Patch] : null; if (patch is not { Left: > 0 }) { s.Busy = 0; s.Why = patch is null ? "There is no ore here" : "The ore is gone"; return; }
        var g = (int)DugAt(s); var power = PowerShare(s); if (power <= 0.001f) { s.Busy = 0; if (!PowerWords(s.Why)) s.Why = ""; return; }
        if (s.Has[g] >= d.Holds) { s.Busy = 0; s.Why = "Waiting for a truck or a belt"; return; } if (!PowerWords(s.Why)) s.Why = "";
        var rich = Math.Clamp(patch.Left / MathF.Max(1, _d.Supply.DigRich), 0.25f, MathF.Max(0.25f, _d.Supply.DigMost)); s.Busy = power; s.Work += d.Rate / 60 * power * rich * Raised("mines.rate");
        var n = Math.Min(Math.Min((int)s.Work, d.Holds - s.Has[g]), patch.Left); if (n <= 0) return; s.Work -= n; patch.Left -= n; s.Has[g] += n; w.In[1, g] += n; Burns(s, power);
    }

    /// <summary>A furnace on power, once a second (Build 4 electric furnace; v0.1.1 the advanced furnace): f.Ore of <paramref name="input"/> and f.Coal of <paramref name="fuel"/> (None: no fuel) in,
    /// f.Makes of <paramref name="output"/> out after f.Seconds, at the share of power its grid gives it; no workers. Trucks or arms bring what goes in and take what came out.
    /// The electric furnace: iron ore to iron (works.json electricFurnace); the advanced furnace: iron and a little coal to steel (works.json advancedFurnace).</summary>
    private void SmeltByPower(Structure s, BattleData.BuildingData d, BattleData.MachineData f, Good input, Good fuel, Good output)
    {
        var w = _w!; int ore = Math.Max(1, f.Ore), coal = fuel == Good.None ? 0 : Math.Max(0, f.Coal), makes = Math.Max(1, f.Makes); var power = PowerShare(s); int i = (int)input, c = (int)fuel, o = (int)output;
        if (s.Work <= 0)
        {
            if (s.Has[o] + makes > d.Holds) { s.Busy = 0; s.Why = "Waiting for a truck or an inserter"; return; }
            { var lack = (s.Has[i] - s.Going[i] < ore ? 1 << i : 0) | (coal > 0 && s.Has[c] - s.Going[c] < coal ? 1 << c : 0); if (lack != 0) { s.Busy = 0; s.Why = WaitingWords(lack); return; } }
            if (power <= 0.001f) { s.Busy = 0; if (!PowerWords(s.Why)) s.Why = ""; return; }
            s.Has[i] -= ore; w.Out[1, i] += ore; if (coal > 0) { s.Has[c] -= coal; w.Out[1, c] += coal; } s.Work = 0.001f;
        }
        if (power <= 0.001f) { s.Busy = 0; if (!PowerWords(s.Why)) s.Why = ""; return; }
        s.Busy = power; if (!PowerWords(s.Why)) s.Why = ""; s.Work += power / MathF.Max(0.1f, f.Seconds); Burns(s, power); if (s.Work < 1) return; s.Work = 0; s.Has[o] += makes; w.In[1, o] += makes;
    }

    /// <summary>Humans burn: every so many seconds of work a mine or works scorches and wears another patch of its yard, and that stays.</summary>
    private void Burns(Structure s, float share)
    {
        var h = _haul; if ((uint)s.Slot >= (uint)h.Burnt.Length) return; h.Burnt[s.Slot] += share; if (h.Burnt[s.Slot] < MathF.Max(1, _d.Supply.ScorchEvery)) return; h.Burnt[s.Slot] = 0; var n = ++h.Scorched[s.Slot]; var d = KindOf(s);
        var a = n * 2.39996f + s.Number; var r = MathF.Max(d.HalfWide, d.HalfDeep) + 3 + n % 6 * 2.5f; float x = s.X + r * MathF.Cos(a), z = s.Z + r * MathF.Sin(a); _field.Land!.Scorch(x, z, 2.4f); _field.Land.Wear(x, z, 3.5f, 0.6f);
    }

    // ---- Squads

    /// <summary>The nearest standing store with something of these goods within reach, or null: the ship, a supply depot or (v0.1.1) an ammo crate. Any thread.</summary>
    private Structure? Draw(float x, float z, float reach, Good g)
    {
        Structure? best = null; var bd = reach * reach; foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || !s.Stands || s.Has[(int)g] - s.Going[(int)g] <= 0 || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Crate)) continue; float dx = s.X - x, dz = s.Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = s; } } return best;
    }
    /// <summary>A howitzer tank beside a store takes up to so many shells from it (BattleSim.War.GunTank.cs). How many it took.</summary>
    private int TakeShells(Structure store, int most) { var n = Math.Clamp(store.Has[(int)Good.Shells] - store.Going[(int)Good.Shells], 0, Math.Max(0, most)); store.Has[(int)Good.Shells] -= n; _w!.Out[1, (int)Good.Shells] += n; return n; }
    private bool CanFetch(Squad q) => Draw(q.X, q.Z, _d.Supply.Fetch, Good.Rounds) is not null;

    /// <summary>The runner: to the store, and back with a box. v0.1.1 (A2): or out to fill his squad's ammo crate (PlanRuns, RunWalk).</summary>
    private void FetchWar(int i, ref Body b, Squad q, FxList fx)
    {
        b.Up = false; var run = _d.Kinds[b.Kind].Run * b.Pace; if ((uint)q.I < (uint)_haul.Runs.Length && _haul.Runs[q.I] is { Stage: not 0 } on && on.Man == i) { RunWalk(i, ref b, on, run, fx); return; }
        if (b.Load == 0)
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
        for (var m = q.First; m < q.First + q.Count; m++) { ref var b = ref _b[m]; if (!b.Able) continue; b.Grenades = Math.Min(b.Grenades + 1, GrenadesMost(b)); /* baskets: more (BattleSim.War.Kit.cs) */ if (b.Role == Role.Launcher) b.Mounds = Math.Min(b.Mounds + _d.Supply.RocketsPerCrate, _d.Launcher.Magazines); }
    }

    /// <summary>
    /// The armed vehicle (or anybody who isn't a squad and carries his own gun) takes ammunition like a squad: short of magazines, with a store of rounds within <c>supply.fetch</c>,
    /// it drives there and takes one crate, which fills its magazines as far as the crate goes. Call it from the vehicle's own tick; any thread, writes only the body and leaves a deed.
    /// Magazine, Magazines: its gun's. True: that was its tick (it drives or loads); false: it needs nothing, or nothing is near.
    /// </summary>
    private bool Rearms(int i, ref Body b, int magazine, int magazines, float speed, FxList fx)
    {
        if (_w is null || b.Mags >= magazines || Draw(b.X, b.Z, _d.Supply.Fetch, Good.Rounds) is not { } s) return false; var r = MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep) + 4;
        if (!GoTo(i, ref b, s.X, s.Z, -1, speed, r)) { Do(ref b, Act.Run); return true; } Do(ref b, Act.Lift); ref var f = ref fx.Add(FxKind.Goods, i, s.Slot); f.W = (ushort)Good.Rounds; f.P = -1; f.Q = Math.Max(1, magazine); f.DX = magazines; return true;
    }

    /// <summary>A crate taken by one who fights with it: magazines until the crate's rounds are used or it has all it can carry. One thread.</summary>
    private void Rearmed(ref Body b, Structure s, in Fx f)
    {
        if (!b.Able || !s.Stands || s.Has[(int)Good.Rounds] - s.Going[(int)Good.Rounds] <= 0 || b.Mags >= (int)f.DX) return; s.Has[(int)Good.Rounds]--; _w!.Out[1, (int)Good.Rounds]++; var left = _d.Supply.RoundsPerCrate; while (left > 0 && b.Mags < (int)f.DX) { b.Mags++; left -= (int)f.Q; }
    }

    // ---- Shown

    /// <summary>v0.1.1 (A2): why a squad is short of ammunition, in a few words. Cut: nothing is on its way.</summary>
    public string WhyShort(int group, out bool cut)
    {
        cut = false; if (_w is not { } w || (uint)group >= (uint)Infantry || _squads[group].Ammo >= _d.Squads.LowAmmo || Standing(_squads[group]) == 0) return ""; var q = _squads[group]; if (q.Fetcher >= 0 || CanFetch(q)) return Fetching;
        Structure? near = null; var bd = float.MaxValue; foreach (var s in w.Buildings) { if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Crate)) continue; var d = Vector2.Distance(new(s.X, s.Z), new(q.X, q.Z)); if (d < bd) { bd = d; near = s; } }
        if (near is null || bd > _d.Supply.Fetch) { cut = true; return NoAmmoNear; }
        return WhyEmpty(near, out cut);
    }
    private const string Fetching = "Fetching ammo", NoAmmoNear = "No ammo near", CrateEmpty = "Ammo crate empty", DepotEmpty = "Supply depot empty", ShipEmpty = "No ammo in the ship";

    /// <summary>Why a store near somebody has no ammunition, in a few words.</summary>
    private string WhyEmpty(Structure s, out bool cut)
    {
        cut = s.Coming[(int)Good.Rounds] <= 0; var p = KindOf(s).Does; return p == Purpose.Crate ? CrateEmpty : p == Purpose.Headquarters ? ShipEmpty : DepotEmpty;
    }

    /// <summary>The nearest store of ours whose reach holds x, z: the ship, a supply depot, or (v0.1.1) an ammo crate within supply.crateReach. -1: none.</summary>
    public int DepotFor(float x, float z)
    {
        if (_w is null) return -1; Structure? best = null; var bd = 1e9f; foreach (var s in _w.Buildings) { var d = KindOf(s); if (s.Side != Side.Humans || !s.Stands || d.Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Crate)) continue; var far = Vector2.Distance(new(s.X, s.Z), new(x, z)); if (far < (d.Does == Purpose.Crate ? _d.Supply.CrateReach : d.Reach) && far < bd) { bd = far; best = s; } } return best?.Number ?? -1;
    }

    /// <summary>v0.1.1 (A2): boxes of rounds in our standing stores within reach of X, Z: the ship, supply depots and ammo crates. It replaced FightLeft.</summary>
    public int RoundsNear(float x, float z, float reach)
    {
        if (_w is null) return 0; var n = 0; var r2 = reach * reach;
        foreach (var s in _w.Buildings) { if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Crate)) continue; float dx = s.X - x, dz = s.Z - z; if (dx * dx + dz * dz <= r2) n += s.Has[(int)Good.Rounds]; }
        return n;
    }
}
