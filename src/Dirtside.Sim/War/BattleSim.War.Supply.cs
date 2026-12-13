using System.Numerics;

namespace Dirtside.Sim.Battle;

// Digging, making, sharing out. TRACK "economy" (v0.1.2 W1) OWNS THIS FILE AND .Haul.cs.
// Every building keeps its own store. Mines and farms dig into theirs, works make from what is brought to theirs and into it; labourers carry everything on foot between stores (.Haul.cs).
// v0.1.2 (the owner): the ship only gives, never takes; a works or mine stands down while our side holds works.enough of what it makes (3-hour run issue 6), and a building that can't
// work (full, nothing to make, enough, waiting for goods nobody brings) frees its crew after crews.freeAfter seconds (issue 1). Squads draw from ammo crates, supply depots and the ship.
// Humans burn: a mine or works at work scorches a little more of its ground now and then. The Hive's digs and gardens still put what they get straight into the Hive (its track's).
public sealed partial class BattleSim
{
    /// <summary>The most of a kind of goods a building has room for (0: it doesn't keep that). v0.1.4 (note 9): for pooled goods the ship and a linked depot give the network's room.
    /// For ammunition it is the room for that one kind: half the depot each for rounds and shells (a third each with rockets).</summary>
    private int MostOf(Structure s, Good g)
    {
        var d = KindOf(s); if (g == Good.Rockets && !RocketsOpen()) return 0; /* Build 5: nobody keeps rockets before Rocketry */ return d.Does switch
        {
            Purpose.Headquarters => s.Side == Side.Humans && Pooled(g) ? NetCap(g) : d.Holds, Purpose.RepairDepot => g == Good.Rockets ? Math.Max(0, _d.RepairDepot.RocketsRoom) : 0, Purpose.Depot => Ammo(g) ? d.Holds / AmmoKinds() : !Pooled(g) ? 0 : NetOn(s) ? NetCap(g) : RoomOf(s, g), /* v0.1.4 (note 9): the network's room, or its own when not linked; v0.3.4 (v034-stores, B13): its own row's (a Goods yard more) */ Purpose.Magazine => MagazineRoom(g), Purpose.Hangar => HangarRoom(g), /* v0310-hangar */ /* v0.3.4 (v034-stores, B13): ammunition only, its own room of each kind */ Purpose.Mine => s.Patch >= 0 && DugAt(s) == g ? d.Holds : 0, Purpose.Farm => g == Good.Food ? d.Holds : 0,
            Purpose.Works => s.Recipe >= 0 && (_d.Recipes[s.Recipe].Makes == g || _d.Recipes[s.Recipe].Cost[g] > 0) ? d.Holds : 0, Purpose.HandFurnace => g is Good.IronOre or Good.Coal or Good.Iron ? d.Holds : 0,
            Purpose.AdvancedFurnace => g is Good.Iron or Good.Coal or Good.Steel ? d.Holds : 0, // v0.1.1 (A5): iron and coal in, steel out
            Purpose.Crate => Ammo(g) && (s.Takes & Bit(g)) != 0 ? CrateRoom(g) : 0, Purpose.Gun => g == Good.Shells ? GunStack() : 0, Purpose.SkyGun or Purpose.GunNest => PostRoom(s, g) /* v0.3.4 (contract; v034-sky) */, _ => 0, // v0.1.1 (A2): an ammo crate holds every kind of ammunition; v0.1.2 (crates W2): only the kinds switched on; a gun its stack of shells
        };
    }
    /// <summary>v0.1.1 (A2): what an ammo crate holds of each kind (war.json supply.crateCartridges, crateShells, crateRockets; v0.1.2: ten times as much, in the same box).</summary>
    private int CrateRoom(Good g) { var su = _d.Supply; return Math.Max(0, g switch { Good.Cartridges => su.CrateCartridges, Good.Shells => su.CrateShells, Good.Rockets => su.CrateRockets, _ => 0 }); }
    /// <summary>v0.1.1 (A2, the owner): the most shells stacked by one gun (supply.gunStack, 10). A number research may raise later ("supply.gunStack").</summary>
    private int GunStack() => Math.Max(0, (int)(_d.Supply.GunStack * Raised("supply.gunStack")));
    private static bool Ammo(Good g) => g is Good.Cartridges or Good.Shells or Good.Rockets;
    /// <summary>Build 5 (item 20, owner: "Rockets are their own supply good"): the ammunition a supply depot keeps, in its order: rounds, shells, rockets.</summary>
    private static readonly Good[] AmmoGoods = [Good.Cartridges, Good.Shells, Good.Rockets];
    private static int AmmoIx(Good g) => g == Good.Cartridges ? 0 : g == Good.Shells ? 1 : 2;
    /// <summary>Rockets can be made: the recipe that makes them is open (war.json: the ammunition works' "rockets", needs Rocketry).</summary>
    private bool RocketsOpen() { foreach (var r in _d.Recipes) if (r.Makes == Good.Rockets && Unlocked(r.Needs)) return true; return false; }
    /// <summary>How many kinds of ammunition share a supply depot's room: rounds and shells half each; after Rocketry, a third each with rockets (AE "Rockets as their own good").</summary>
    private int AmmoKinds() => RocketsOpen() ? 3 : 2;
    /// <summary>What a mine of ours digs: its field's <see cref="Patch.Dug"/> (iron fields give iron ore); the Hive's digs take the field's own good.</summary>
    private Good DugAt(Structure s) { var p = _w!.Planet.Patches[s.Patch]; return s.Side == Side.Humans ? p.Dug : p.Good; }

    // ---- Makers: works with a recipe, and the furnaces (works.json handFurnace, advancedFurnace). Labourers feed them and take what they made (.Haul.cs).
    /// <summary>A works with something chosen, a hand furnace, or a boiler (Build 4 power: trucks keep it in coal; it burns it in StepPower, BattleSim.War.Power.cs).</summary>
    private bool Maker(Structure s) { var p = KindOf(s).Does; return p is Purpose.HandFurnace or Purpose.AdvancedFurnace || p == Purpose.Works && s.Recipe >= 0; }
    /// <summary>What a maker makes (None: nothing it gives out, as a boiler).</summary>
    private Good MadeBy(Structure s) { var p = KindOf(s).Does; return p is Purpose.HandFurnace ? Good.Iron : p == Purpose.AdvancedFurnace ? Good.Steel : p == Purpose.Works && s.Recipe >= 0 && _d.Recipes[s.Recipe].Raises is null ? _d.Recipes[s.Recipe].Makes : Good.None; }
    /// <summary>Carriers fetch from these (the ship too: it gives; v0.1.2 it never takes).</summary>
    private static bool Source(Purpose p) => p is Purpose.Mine or Purpose.Farm or Purpose.Depot or Purpose.Headquarters or Purpose.HandFurnace or Purpose.AdvancedFurnace or Purpose.Pile;
    /// <summary>A furnace gives out only what it made (<see cref="MadeBy"/>): iron, or the advanced furnace's steel; never the ore, iron or coal brought to it.</summary>
    private static bool GivesOnlyMade(Purpose p) => p is Purpose.HandFurnace or Purpose.AdvancedFurnace;
    /// <summary>How many of a good a maker uses each time (0: it doesn't).</summary>
    private int InEach(Structure s, Good g)
    {
        var p = KindOf(s).Does; if (p == Purpose.HandFurnace) { var f = _d.Works.HandFurnace; return g == Good.IronOre ? f.Ore : g == Good.Coal ? f.Coal : 0; }
        if (p == Purpose.AdvancedFurnace) { var f = _d.Works.AdvancedFurnace; return f is null ? 0 : g == Good.Iron ? Math.Max(1, f.Ore) : g == Good.Coal ? Math.Max(0, f.Coal) : 0; } return p == Purpose.Works && s.Recipe >= 0 ? _d.Recipes[s.Recipe].Cost[g] : 0;
    }
    /// <summary>How many come out each time.</summary>
    private int OutEach(Structure s) => KindOf(s).Does switch { Purpose.HandFurnace => Math.Max(1, _d.Works.HandFurnace.Makes), Purpose.AdvancedFurnace => Math.Max(1, _d.Works.AdvancedFurnace?.Makes ?? 1), _ => s.Recipe >= 0 ? _d.Recipes[s.Recipe].Many : 1 };

    /// <summary>What carriers try to keep there: a depot all the room of its share of ammunition (half of it rounds, half shells; v0.1.1: no slider, it fills), a works what it needs for its recipe.</summary>
    private int WantOf(Structure s, Good g)
    {
        var d = KindOf(s); if (!s.Stands) return 0; if (g == Good.Rockets && !RocketsOpen()) return 0;
        if (d.Does == Purpose.Depot) return Ammo(g) ? d.Holds / AmmoKinds() : 0;
        if (d.Does == Purpose.Magazine) return MagazineRoom(g); // v0.3.4 (v034-stores, B13): it fills
        if (d.Does == Purpose.RepairDepot) return g == Good.Rockets ? Math.Max(0, _d.RepairDepot.RocketsRoom) : 0; // Build 5: the repair depot keeps rockets for the Sower
        if (!Maker(s)) return 0; var each = InEach(s, g); if (each <= 0) return 0; var inputs = 0; for (var k = 1; k < WarState.Goods; k++) if (InEach(s, (Good)k) > 0) inputs++; return Math.Max(each, d.Holds / Math.Max(1, inputs));
    }


    private bool CanPay(Side side, in Cost c) { for (var g = 1; g < WarState.Goods; g++) if (c[(Good)g] > 0 && Stored(side, (Good)g) < c[(Good)g]) return false; return true; }

    /// <summary>What a side has in its headquarters and depots and nobody has been promised. v0.1.4 (note 9): ours of a pooled good is the network's one number (linked stores only).</summary>
    private int Stored(Side side, Good g) { if (side == Side.Humans && Pooled(g)) { if (_formedNet < 0) FormNet(); return NetStock(g); } var n = 0; foreach (var s in _w!.Buildings) if (s.Side == side && s.Stands && KindOf(s).Does is Purpose.Headquarters or Purpose.Depot) n += s.Has[(int)g] - s.Going[(int)g]; return n; }

    /// <summary>Takes a price out of a side's stores, its headquarters first. False, and nothing is taken: there isn't enough.</summary>
    private bool Pay(Side side, in Cost c)
    {
        if (side == Side.Humans) FormNet(); if (!CanPay(side, c)) return false; for (var g = 1; g < WarState.Goods; g++)
        {
            var left = c[(Good)g]; if (left <= 0) continue; _w!.Out[(int)side, g] += left; if (side == Side.Humans && Pooled((Good)g)) { TakeNet((Good)g, left); continue; } /* v0.1.4 (note 9): out of the network */ for (var pass = 0; pass < 2 && left > 0; pass++) foreach (var s in _w.Buildings)
            {
                if (s.Side != side || !s.Stands || KindOf(s).Does != (pass == 0 ? Purpose.Headquarters : Purpose.Depot)) continue; var take = Math.Clamp(s.Has[g] - s.Going[g], 0, left); s.Has[g] -= take; left -= take;
            }
        }
        return true;
    }

    /// <summary>A price (or a share of it) comes back. The Hive's into the Hive. Ours into the stores nearest <paramref name="near"/> (the ship when none is given) with room for it.
    /// v0.1.4 (note 9): pooled goods into the network (the ship too); what finds no room goes into it anyway and stays until spent (nothing is lost).
    /// Ammunition as before: what finds no room is lost. One thread.</summary>
    private void PayBack(Side side, in Cost c, float share = 1, Structure? near = null)
    {
        var w = _w!; if (side == Side.Bugs) { for (var g = 1; g < WarState.Goods; g++) { var n = (int)(c[(Good)g] * share); w.Hive.Has[g] += n; w.Out[(int)side, g] -= n; } return; }
        var from = near ?? w.Ship; for (var g = 1; g < WarState.Goods; g++)
        {
            var left = (int)(c[(Good)g] * share); while (left > 0 && HomeFor(from, (Good)g, false) is { } to) { var put = Math.Min(left, RoomFor(to, (Good)g)); if (put <= 0) break; to.Has[g] += put; to.Version++; w.Out[(int)side, g] -= put; left -= put; }
            if (left > 0 && Pooled((Good)g)) { if (NetOn(w.Ship)) PutNet(from, (Good)g, left); else SetDown(from.X, from.Z, (Good)g, left); w.Out[(int)side, g] -= left; } // review: over the room it stays in the stock until spent (never a pile inside the ship)
        }
    }


    /// <summary>v0.1.1 (note 29): the goods in "Waiting for X", by <see cref="Good"/>.</summary>
    private static readonly string[] GoodWords = ["", "laser cartridges", "shells", "iron", "copper", "coal", "food", "howitzers", "mortars", "iron ore", "rockets", "steel", "stone"]; // v0.3.4 (v034-stores): Good.Stone
    /// <summary>v0.1.3 (playtest #16): "Enough coal", made once. v0.1.8 (ui, lead's note 3): "Stopped, enough coal in store": an idle mine or works says it stopped and why.</summary>
    private static readonly string[] EnoughWords = [.. GoodWords.Select(w => w == "" ? "" : "Stopped, enough " + w + " in store")];
    /// <summary>Words for every set of short goods, made once each (nothing made per tick after the first): "Waiting for iron", "Waiting for iron and copper", "Waiting for iron, copper and coal".</summary>
    private static readonly string?[] s_waitingWords = new string?[1 << WarState.Goods];
    internal static string WaitingWords(int goods)
    {
        goods &= (1 << WarState.Goods) - 2; if (goods == 0) return ""; if (s_waitingWords[goods] is { } made) return made;
        var names = new List<string>(); for (var g = 1; g < WarState.Goods; g++) if ((goods & 1 << g) != 0) names.Add(g < GoodWords.Length ? GoodWords[g] : ((Good)g).ToString().ToLowerInvariant());
        var s = "Waiting for " + (names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1]); return s_waitingWords[goods] = s;
    }

    /// <summary>Once a second: digging and making, each into its own store. Every tick: the carriers (.Haul.cs).</summary>
    private void StepSupply() { StepLifts(); /* v0.1.2 (crates W2): teams carrying ammo crates (BattleSim.War.Crates.cs) */ var was = GC.GetAllocatedBytesForCurrentThread(); _measuring = true; Supplies(); _measuring = false; _economyBytes += GC.GetAllocatedBytesForCurrentThread() - was; }
    /// <summary>Measuring only (v0.1.2 economy check 6): bytes the economy's own step and deeds made on the stepping thread since the war began; nothing reads it but the checks.</summary>
    [Save.Made("measuring only")] internal long _economyBytes; [Save.Made("measuring only")] private bool _measuring;
    private void Supplies()
    {
        var w = _w!; FormNet(); MagazineBlasts(); /* v0.3.4 (v034-stores, B13): a Magazine that fell full goes up a tick later (BattleSim.War.Stores.cs) */ StepCarries(); if (_tick % 20 == 7) { StepTies(); Workers(); PlanCarries(); StepShort(); /* v0.3.2 (contract): v032-workers' hand-set labourers, v032-field's running-short depots (BattleSim.V032.cs) */ } if (_tick % 20 != 0) return; var su = _d.Supply; var h = _haul; Held(); CarryBulk(); /* v0.3.4 (v034-stores, B24): Extra carry weight */ var cap = PopCap(); var lit = cap > 0 ? Math.Clamp(PopUsed() / (float)cap, 0, 1) : 0; for (var bi = 0; bi < w.Buildings.Count; bi++) /* v0.3.6 (contract, D01): by index, as RaiseVehicle > Muster gives an order */
        {
            var s = w.Buildings[bi]; if (!s.Stands) continue; var d = KindOf(s); if (s.Side == Side.Bugs || !Crewed(d.Does)) s.Crew = d.Crew; var share = d.Crew > 0 && s.Side == Side.Humans ? s.Crew / (float)d.Crew : 1; var ours = s.Side == Side.Humans && Crewed(d.Does);
            if (ours && (uint)s.Slot < (uint)h.StallNow.Length) h.StallNow[s.Slot] = false; switch (d.Does)
            {
                case Purpose.Mine or Purpose.Farm:
                {
                    var patch = s.Patch >= 0 ? w.Planet.Patches[s.Patch] : null; if (d.Does == Purpose.Mine && patch is not { Left: > 0 }) { s.Busy = 0; s.Why = "The ore is gone"; Stall(s); break; } var g = (int)(patch is null ? Good.Food : DugAt(s)); /* Build 4: our mines on iron dig iron ore */
                    if (s.Side == Side.Bugs) { if (s.Has[g] >= d.Holds) { s.Busy = 0; s.Why = "Waiting for carriers"; break; } s.Busy = 1; s.Why = ""; s.Work += d.Rate / 60; var b = Math.Min((int)s.Work, d.Holds - s.Has[g]); s.Work -= (int)s.Work; if (b <= 0) break; if (patch is not null) { b = Math.Min(b, patch.Left); patch.Left -= b; } s.Has[g] += b; w.In[(int)s.Side, g] += b; break; } // the Hive's: into its own store, and its carriers take it home (hive)
                    if (Enough(s, (Good)g)) break; // v0.1.2 (issue 6): it stands down while we hold enough
                    if (s.Has[g] >= d.Holds) { s.Busy = 0; s.Why = FullWhy(s, (Good)g); Stall(s); break; } if (share <= 0) { s.Busy = 0; s.Why = CrewWhy(s); break; }
                    var rich = patch is null ? 1 : Math.Clamp(patch.Left / MathF.Max(1, su.DigRich), 0.25f, MathF.Max(0.25f, su.DigMost)); s.Busy = share; s.Why = share < 1 ? CrewWhy(s) : ""; s.Work += d.Rate / 60 * share * rich * (d.Does == Purpose.Mine ? Raised("mines.rate") : 1); /* build: research "deeper mines" */ var n = Math.Min((int)s.Work, d.Holds - s.Has[g]); if (n <= 0) break; s.Work -= n;
                    if (patch is not null) { n = Math.Min(n, patch.Left); patch.Left -= n; } s.Has[g] += n; w.In[1, g] += n; if (d.Does == Purpose.Mine && g == (int)Good.Stone) Quarried(s, n); /* v0.3.4 (v034-stores, B11): its pit deepens (BattleSim.War.Stores.cs) */ if (d.Does == Purpose.Mine || d.Scorch > 0) Burns(s, share * MathF.Max(1, d.Scorch)); /* v0.3.4 (v034-stores, B24): a ploughed farm greys its ground, a deep shaft twice as fast */ break;
                }
                case Purpose.Works:
                {
                    Sweep(s); if (s.Recipe < 0) { s.Busy = 0; s.Why = "Nothing to make"; s.Enough = false; Stall(s); break; } var r = _d.Recipes[s.Recipe]; var raises = r.Raises is not null;
                    if (raises && s.Work <= 0 && VehicleWhyNot(r.Raises!) is { Length: > 0 } full) { s.Busy = 0; s.Why = full; Stall(s); break; }
                    if (raises && s.Work <= 0 && s.Side == Side.Humans && !PopRoom(r.Pop)) { s.Busy = 0; s.Why = NeedsHomes; Stall(s); break; } // v0.1.2: its crew needs room under the population cap
                    if (!raises && s.Work <= 0 && s.Side == Side.Humans && Enough(s, r.Makes)) break; // v0.1.2 (issue 6): stands down at works.enough
                    s.Enough = false;
                    if (s.Work <= 0)
                    {
                        if (s.Side == Side.Humans && !NetOn(s)) { s.Busy = 0; s.Why = NotConnected; Stall(s); break; } // v0.1.4 (note 9): outside the network it can't draw or give
                        if (!raises && !MakerRoom(s, r.Makes, r.Many)) { s.Busy = 0; s.Why = MakerFull(s, r.Makes); Stall(s); break; } var short_ = 0; for (var g = 1; g < WarState.Goods; g++) if (r.Cost[(Good)g] > MakerHas(s, (Good)g)) short_ |= 1 << g;
                        if (short_ != 0) { s.Busy = 0; s.Why = WaitingWords(short_); Stall(s); break; } if (s.Side == Side.Humans && share <= 0) { s.Busy = 0; s.Why = CrewWhy(s); break; } // v0.1.4: inputs come straight from the network; the crew on site is the price
                        for (var g = 1; g < WarState.Goods; g++) { if (r.Cost[(Good)g] <= 0) continue; MakerUses(s, (Good)g, r.Cost[(Good)g]); w.Out[(int)s.Side, g] += r.Cost[(Good)g]; } s.Work = 0.001f;
                    }
                    if (s.Side == Side.Humans && share <= 0) { s.Busy = 0; s.Why = CrewWhy(s); break; }
                    s.Busy = share; s.Why = share < 1 ? CrewWhy(s) : ""; s.Work += share / MathF.Max(0.1f, r.Seconds); Burns(s, share); if (s.Work < 1) break; s.Work = 0; if (raises) { RaiseVehicle(s); break; } MakerMade(s, r.Makes, r.Many); w.In[(int)s.Side, (int)r.Makes] += r.Many; break;
                }
                case Purpose.HandFurnace: Smelt(s, d, share, _d.Works.HandFurnace, Good.IronOre, Good.Coal, Good.Iron); break;
                case Purpose.AdvancedFurnace: if (_d.Works.AdvancedFurnace is { } af) Smelt(s, d, share, af, Good.Iron, Good.Coal, Good.Steel); else { s.Busy = 0; s.Why = ""; } break; // v0.1.2 (C0): coal-fired, crewed by labourers
                case Purpose.Depot: s.Why = s.Side == Side.Humans && !NetOn(s) ? NotConnected : ""; break; // v0.1.4 (note 9): a depot not linked keeps its own stock
                case Purpose.Home: s.Busy = lit; break; // v0.1.2 (economy W1): its windows glow with how full the side's beds are (an emissive value, PlacesPart)
                case Purpose.SkyGun or Purpose.GunNest: PostStack(s); break; // v0.3.4 (contract; v034-sky): a post's stack loads its gun
                case Purpose.Gun when s.Tube >= 0: // v0.1.1 (A2, the owner): the gun is loaded from the stack of shells beside it, which a man of its crew carries there (PlanRuns)
                {
                    var t = _tubes[s.Tube]; var one = t.Mortar ? _d.Supply.BombsPerShell : 1; if (t.Rounds + one > (t.Mortar ? _d.Mortar.Rounds : _d.Howitzer.Rounds)) { s.Why = ""; break; }
                    if (s.Has[(int)Good.Shells] - s.Going[(int)Good.Shells] <= 0) { s.Why = t.Rounds == 0 ? NoShells(s) : ""; break; } s.Why = ""; s.Has[(int)Good.Shells]--; w.Out[1, (int)Good.Shells]++; t.Rounds += one; break;
                }
            }
            if (ours && (uint)s.Slot < (uint)h.Stalled.Length) h.Stalled[s.Slot] = h.StallNow[s.Slot] ? h.Stalled[s.Slot] + 1 : 0;
        }
    }

    /// <summary>v0.1.2 (issue 1): it can't work now (full, nothing to make, enough, waiting for goods nobody brings): after crews.freeAfter seconds its labourers go.</summary>
    private void Stall(Structure s) { if (s.Side == Side.Humans && (uint)s.Slot < (uint)_haul.StallNow.Length) _haul.StallNow[s.Slot] = true; }

    /// <summary>By good: what our side holds in its standing stores, works, mines and farms (worked out once a second).</summary>
    [Save.Made("worked out once a second")] private readonly int[] _held = new int[WarState.Goods];
    private void Held() { Array.Clear(_held); foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || !s.Stands) continue; for (var g = 1; g < WarState.Goods; g++) _held[g] += s.Has[g]; } for (var g = 1; g < WarState.Goods; g++) if (Pooled((Good)g)) _held[g] = NetStock((Good)g); } // v0.1.4 (note 9): pooled goods: the network's one number

    /// <summary>works.enough of a good (0 or less: never enough).</summary>
    private int EnoughOf(Good g)
    {
        var e = _d.Works.Enough; if (e is null) return 0; return g switch
        {
            Good.Cartridges => e.Cartridges, Good.Shells => e.Shells, Good.Iron => e.Iron, Good.Copper => e.Copper, Good.Coal => e.Coal, Good.Food => e.Food, Good.Howitzer => e.Howitzer, Good.Mortar => e.Mortar,
            Good.IronOre => e.IronOre, Good.Rockets => e.Rockets, Good.Steel => e.Steel, Good.Stone => e.Stone /* v0.3.4 (v034-stores) */, _ => 0,
        };
    }

    /// <summary>v0.1.2 (3-hour run issue 6): a works or mine of ours stands down while our side holds works.enough of what it makes ("Enough howitzers"), and its crew
    /// is freed; it starts again below. True: it stood down this second. One thread; the words are made again only when the count changes.</summary>
    private bool Enough(Structure s, Good g)
    {
        var most = EnoughOf(g); var held = (uint)g < (uint)_held.Length ? _held[(int)g] : 0; if (most <= 0 || held < most) { s.Enough = false; return false; }
        s.Enough = true; s.Busy = 0; Stall(s); if ((uint)g < (uint)EnoughWords.Length) s.Why = EnoughWords[(int)g]; // v0.1.3 (playtest #16): no count here; the top bar's number is the one the player spends
        return true;
    }

    /// <summary>v0.1.2 (issue 9): words that say what a building lacks, kept apart: its crew ("No crew (0 of 6)"), carriers to take what it made, diggers for a line.</summary>
    private const string WaitingCarriers = "Waiting for carriers", WaitingDiggers = "Waiting for diggers", WaitingDepot = "Waiting for a supply depot";
    /// <summary>Review (B1 2.1): a full mine, farm, furnace or works says what it waits for: carriers, or (no supply depot of ours has room for the good) a supply depot.</summary>
    private string FullWhy(Structure s, Good g) => HomeFor(s, g, false) is null ? WaitingDepot : WaitingCarriers; // v0.1.4 (note 9): only when that good's room is full
    private static readonly string[] s_noCrew = new string[17 * 17];
    private static string NoCrew(int have, int of) { have = Math.Clamp(have, 0, 16); of = Math.Clamp(of, 0, 16); return s_noCrew[have * 17 + of] ??= have == 0 ? $"No crew (0 of {of})" : $"Crew {have} of {of}"; }

    /// <summary>A furnace crewed by labourers, once a second: f.Ore of <paramref name="input"/> and f.Coal of <paramref name="fuel"/> in, f.Makes of <paramref name="output"/> out after
    /// f.Seconds. The hand furnace: iron ore and coal into iron (works.json handFurnace); v0.1.2 (C0): the advanced furnace, coal-fired, iron and coal into steel (works.json advancedFurnace).
    /// Slower with fewer labourers; without labourers, nothing. It stands down at works.enough of what it makes. It burns its ground like a works.</summary>
    private void Smelt(Structure s, BattleData.BuildingData d, float share, BattleData.MachineData f, Good input, Good fuel, Good output)
    {
        var w = _w!; int ore = Math.Max(1, f.Ore), coal = Math.Max(0, f.Coal), makes = Math.Max(1, f.Makes), i = (int)input, c = (int)fuel, o = (int)output; Sweep(s); // v0.1.4 (note 9)
        if (s.Work <= 0)
        {
            if (Enough(s, output)) return; if (s.Side == Side.Humans && !NetOn(s)) { s.Busy = 0; s.Why = NotConnected; Stall(s); return; } // v0.1.4 (note 9)
            if (!MakerRoom(s, output, makes)) { s.Busy = 0; s.Why = MakerFull(s, output); Stall(s); return; }
            { var lack = (MakerHas(s, input) < ore ? 1 << i : 0) | (coal > 0 && MakerHas(s, fuel) < coal ? 1 << c : 0); if (lack != 0) { s.Busy = 0; s.Why = WaitingWords(lack); Stall(s); return; } }
            if (share <= 0) { s.Busy = 0; s.Why = CrewWhy(s); return; }
            MakerUses(s, input, ore); w.Out[1, i] += ore; if (coal > 0) { MakerUses(s, fuel, coal); w.Out[1, c] += coal; } s.Work = 0.001f;
        }
        s.Enough = false; if (share <= 0) { s.Busy = 0; s.Why = CrewWhy(s); return; }
        s.Busy = share; s.Why = share < 1 ? CrewWhy(s) : ""; s.Work += share * MathF.Max(1, d.Rate) / MathF.Max(0.1f, f.Seconds); /* v0.3.4 (contract; v034-garrison): a row's rate (the Foundry stack: 2) is so many furnaces; 0 is one */ Burns(s, share); if (s.Work < 1) return; s.Work = 0; MakerMade(s, output, makes); w.In[1, o] += makes;
    }

    /// <summary>Humans burn: every so many seconds of work a mine or works scorches and wears another patch of its yard, and that stays.</summary>
    private void Burns(Structure s, float share)
    {
        var h = _haul; if ((uint)s.Slot >= (uint)h.Burnt.Length) return; h.Burnt[s.Slot] += share; if (h.Burnt[s.Slot] < MathF.Max(1, _d.Supply.ScorchEvery)) return; h.Burnt[s.Slot] = 0; var n = ++h.Scorched[s.Slot]; var d = KindOf(s);
        var a = n * 2.39996f + s.Number; var r = MathF.Max(d.HalfWide, d.HalfDeep) + 3 + n % 6 * 2.5f; float x = s.X + r * MathF.Cos(a), z = s.Z + r * MathF.Sin(a); GroundScorch(_field.Land!, x, z, 2.4f, Side.Humans); GroundWear(_field.Land!, x, z, 3.5f, 0.6f, false, Side.Humans);
        Spoil(s, d, n); // v0.3.4 (v034-stores, B24): a Deep shaft's spoil heaps (BattleSim.War.Stores.cs)
    }

    // ---- Squads

    /// <summary>The nearest standing store with something of these goods within reach, or null: the ship, a supply depot or (v0.1.1) an ammo crate. Any thread.</summary>
    private Structure? Draw(float x, float z, float reach, Good g)
    {
        Structure? best = null; var bd = reach * reach; foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || !s.Stands || s.Has[(int)g] - s.Going[(int)g] <= 0 || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Crate or Purpose.Magazine /* v0.3.4 (v034-stores, B13) */) || Lifted(s)) continue; float dx = s.X - x, dz = s.Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = s; } } return best;
    }
    /// <summary>A howitzer tank beside a store takes up to so many shells from it (BattleSim.War.GunTank.cs). How many it took.</summary>
    private int TakeShells(Structure store, int most) { var n = Math.Clamp(store.Has[(int)Good.Shells] - store.Going[(int)Good.Shells], 0, Math.Max(0, most)); store.Has[(int)Good.Shells] -= n; _w!.Out[1, (int)Good.Shells] += n; return n; }
    private bool CanFetch(Squad q) => Draw(q.X, q.Z, _d.Supply.Fetch, Good.Cartridges) is not null;

    /// <summary>The runner: to the store, and back with a box. v0.1.1 (A2): or out to fill his squad's ammo crate (PlanRuns, RunWalk).</summary>
    private void FetchWar(int i, ref Body b, Squad q, FxList fx)
    {
        b.Up = false; var run = _d.Kinds[b.Kind].Run * b.Pace; if ((uint)q.I < (uint)_haul.Runs.Length && _haul.Runs[q.I] is { Stage: not 0 } on && on.Man == i) { RunWalk(i, ref b, on, run, fx); return; }
        if (b.Load == 0)
        {
            if (Draw(q.X, q.Z, _d.Supply.Fetch, Good.Cartridges) is not { } s) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; }
            var r = MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep) + 2.5f; if (GoTo(i, ref b, s.X, s.Z, -1, run, r)) { Do(ref b, Act.Lift); fx.Add(FxKind.Box, i); } else Do(ref b, Act.Run); return;
        }
        if (GoTo(i, ref b, q.PostX[b.Slot], q.PostZ[b.Slot], -1, run * 0.75f, 1.6f)) { fx.Add(FxKind.Deal, i); fx.Decide(i, false, Choice.HandOut, Why.LowAmmunition, b.X, b.Z); } else Do(ref b, Act.Carry);
    }

    private void TakeBox(int i) { ref var b = ref _b[i]; if (b.Load != 0 || Draw(b.X, b.Z, 45, Good.Cartridges) is not { } s) return; s.Has[(int)Good.Cartridges]--; _w!.Out[1, (int)Good.Cartridges]++; b.Load = (byte)Good.Cartridges; b.Many = 1; }

    /// <summary>One crate is a real amount: magazines go round, the emptiest man first, until it is used up or everybody has enough.</summary>
    private void DealOut(int i)
    {
        ref var c = ref _b[i]; if (c.Load != (byte)Good.Cartridges) return; c.Load = 0; c.Many = 0; var q = _squads[c.Group]; var left = _d.Supply.RoundsPerCrate; q.Fetcher = -1; while (left > 0)
        {
            var best = -1; var least = 1f; for (var m = q.First; m < q.First + q.Count; m++) { ref var b = ref _b[m]; if (!b.Able || Kitted(m) && RoomFor(m, AmmoItemOf(b)) <= b.Mags - _invMags[m]) continue; /* v0.1.2 (sergeant W5): a full pack takes no more */ var has = b.Mags / (float)Math.Max(1, WeaponOf(b).Magazines); if (has < least) { least = has; best = m; } }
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
        if (_w is null || b.Mags >= magazines || Draw(b.X, b.Z, _d.Supply.Fetch, Good.Cartridges) is not { } s) return false; var r = MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep) + 4;
        if (!GoTo(i, ref b, s.X, s.Z, -1, speed, r)) { Do(ref b, Act.Run); return true; } Do(ref b, Act.Lift); ref var f = ref fx.Add(FxKind.Goods, i, s.Slot); f.W = (ushort)Good.Cartridges; f.P = -1; f.Q = Math.Max(1, magazine); f.DX = magazines; return true;
    }

    /// <summary>A crate taken by one who fights with it: magazines until the crate's rounds are used or it has all it can carry. One thread.</summary>
    private void Rearmed(ref Body b, Structure s, in Fx f)
    {
        if (!b.Able || !s.Stands || s.Has[(int)Good.Cartridges] - s.Going[(int)Good.Cartridges] <= 0 || b.Mags >= (int)f.DX) return; s.Has[(int)Good.Cartridges]--; _w!.Out[1, (int)Good.Cartridges]++; var left = _d.Supply.RoundsPerCrate; while (left > 0 && b.Mags < (int)f.DX) { b.Mags++; left -= (int)f.Q; }
    }

    // ---- Shown

    /// <summary>v0.1.1 (A2): why a squad is short of ammunition, in a few words. Cut: nothing is on its way.</summary>
    public string WhyShort(int group, out bool cut)
    {
        cut = false; if (_w is not { } w || (uint)group >= (uint)Infantry || _squads[group].Ammo >= _d.Squads.LowAmmo || Standing(_squads[group]) == 0) return ""; var q = _squads[group]; if (q.Fetcher >= 0 || CanFetch(q)) return Fetching;
        Structure? near = null; var bd = float.MaxValue; foreach (var s in w.Buildings) { if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Crate or Purpose.Magazine /* v0.3.4 (v034-stores, B13) */) || Lifted(s)) continue; var d = Vector2.Distance(new(s.X, s.Z), new(q.X, q.Z)); if (d < bd) { bd = d; near = s; } }
        if (near is null || bd > _d.Supply.Fetch) { cut = true; return NoAmmoNear; }
        return WhyEmpty(near, out cut);
    }
    private const string Fetching = "Fetching ammo", NoAmmoNear = "No ammo near", CrateEmpty = "Ammo crate empty", DepotEmpty = "Supply depot empty", ShipEmpty = "No ammo in the ship", MagazineEmpty = "Magazine empty"; // v0.3.4 (v034-stores, B13)

    /// <summary>Why a store near somebody has no ammunition, in a few words.</summary>
    private string WhyEmpty(Structure s, out bool cut)
    {
        cut = s.Coming[(int)Good.Cartridges] <= 0; var p = KindOf(s).Does; return p == Purpose.Crate ? CrateEmpty : p == Purpose.Headquarters ? ShipEmpty : p == Purpose.Magazine ? MagazineEmpty : DepotEmpty;
    }

    /// <summary>The nearest store of ours whose reach holds x, z: the ship, a supply depot, or (v0.1.1) an ammo crate within supply.crateReach. -1: none.</summary>
    public int DepotFor(float x, float z)
    {
        if (_w is null) return -1; Structure? best = null; var bd = 1e9f; foreach (var s in _w.Buildings) { var d = KindOf(s); if (s.Side != Side.Humans || !s.Stands || d.Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Crate) || Lifted(s)) continue; var far = Vector2.Distance(new(s.X, s.Z), new(x, z)); if (far < (d.Does == Purpose.Crate ? _d.Supply.CrateReach : d.Reach) && far < bd) { bd = far; best = s; } } return best?.Number ?? -1;
    }

    /// <summary>v0.1.1 (A2): boxes of rounds in our standing stores within reach of X, Z: the ship, supply depots and ammo crates. It replaced FightLeft.</summary>
    public int RoundsNear(float x, float z, float reach)
    {
        if (_w is null) return 0; var n = 0; var r2 = reach * reach;
        foreach (var s in _w.Buildings) { if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Crate or Purpose.Magazine /* v0.3.4 (v034-stores, B13) */) || Lifted(s)) continue; float dx = s.X - x, dz = s.Z - z; if (dx * dx + dz * dz <= r2) n += s.Has[(int)Good.Cartridges]; }
        return n;
    }
}
