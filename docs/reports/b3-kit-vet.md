# b3-kit-vet: squad kit and veterancy (item 23)

Track kit-vet, Build 3 wave 3. Worktree `E:/Dirtside-data/wt/b3-kit-vet`, branch `track/b3-kit-vet`, cut from build3 at 832e01d.
Plan: `build3-prep/K-upgrades.md`, EXEC 7.1. Status: **done, ready to join**. Solution builds, no new warnings. B3KitTests (4, each broken once and seen failing), SaveTests, ChangeTests, WarHandsTests pass.

## Done
- **Fitting hall works** (`War/BattleSim.War.Kit.cs`). Make at a hall: What = kit, X = squad + 1 (a band: the first of its squads that can take it). One kit at a time. It waits, unpaid, with "Squad 3 must come to the fitting hall" until the squad's middle is within the hall's reach. Then it is paid once and fitted over the kit's seconds. Taking it back pays back. Refused, with a line in the alerts: not soldiers, has it already, no free slot (`kit.slots`, 2), too few riflemen, no engineer for charges. `field_kit` research is unlocked again (integrate had locked it).
- **Kit lives on the man:** `Body.Kit` is now a bit for each kit (was one kit + 1). Swap kits turn riflemen (last places first, never the engineer) into Gunner, Launcher, Medic, Flamer, Shortgun or Marksman, each with a full weapon of its own (`WeaponFor`). Squad-wide kits (plate, baskets, smoke tins) sit on every place, so a new man has them too. Charges go to the squad engineer.
- **Refill** (Fill a squad) puts the new man in the dead man's place with his job and kit, but **green** (Xp 0).
- **Effects:** baskets: 4 grenades, +4 m throw, depot refills up to 4. Plate and the veteran's slabs: a hit from the front or side is divided by 1 + armour. Plate walk ×0.93. Stretcher pair: a second medic; the squad's medics treat 25% faster; the medics track's carrying works for both. Marksman: twice the range and picks Psybugs first. Short gun: weapons.json `shortgun`. Smoke tins: when the squad is ordered back (T), every third man throws one 12 m towards the bugs (one grenade fewer). Charges: the squad engineer blows a bug burrow he comes within 6 m of (3 charges).
- **Burner (flamer)** (`Battle/BattleSim.Flame.cs`): a gout at his target within 25 m, fuel from his magazine. It hurts bugs within `flame.wide` and never our men. A bug it kills is burnt to nothing: no body is left to carry home.
- **Veterancy, only from battle:** each able man +0.5 XP a second while his squad is in contact (bugs within its opening range, or it just opened fire) or he is pinned. A kill gives +3 (Shield bug 6, Truck bug 15); +0.5 to each squad mate; +2 for a wound he lives through (not one within a second of the last). Counted in squad thinking, every 5 ticks, no allocation. Levels Blooded 30, Seasoned 90, Veteran 200 give nerve, reload, armour and walk from war.json. Nothing bought raises XP.
- **Squad.Sure** = able men's mean level / 3. OpensFrom, Aims and the officer blend are unchanged. **`steady.kills` is retired** (key, settings line, record field). `Squad.Kills` still counts, for the hover.
- **Hall panel** (`WarPanels.cs`): for each of our squads within reach, a button for every kit (grey: "First research: X" or "Has it"). A chosen squad further off gets a "Come here" button. Below: kit prices, and the waiting line (click one to take it back).
- `IWar.CopyKits` is in. `CopyQueue` on a hall gives kits, with "for squad N" or the wait reason. GroupInfo Level, ToNext and Kits read the men (now bits).

## Not done
- Charges don't wreck our own trench when it is given up. Only burrows.
- No "Squad 3: seasoned" alert line. Levels are counted on many threads, where alerts can't be written. The card's bars show it.
- The flamer doesn't burn bodies already lying dead, only bugs it kills.
- Right-clicking the hall to send a squad there belongs to the hands code. The panel's "Come here" button does it instead.

## Joint additions
- `Battle/State.cs`: `Body.Kit` byte → **ushort bit mask** (bit k = KitInfo.Number k). `BattleSim.Orders.cs` AddMen now ORs it. It is saved as before.
- `War/BattleSim.War.View.cs`: `CopyQueue` sends a fitting hall to `CopyKitQueue`.
- `data/battle/war.json`: `steady.kills` removed. `field_kit` no longer `"needs": "Not in this build"`. `settings.json`: the kills line removed. `WarData.cs`: `SteadyData.Kills` removed.
- `tests/WarHandsTests.cs`: veterans are now made by giving each man 1000 Xp, not with `Squad.Kills`.

## Doc lines
- GAME_BIBLE 8.6, Fitting hall row: drop "planned, Build 3 locked it". The price stands.
- GAME_BIBLE 8.3 add: `| **Short gunner** | A short fat three-barrelled gun on a sling, nothing on his back | Something climbs out of a hole at three metres | Useless past thirty metres |`
- GAME_BIBLE 8.4 add: `| **Stretcher** | Two poles rolled in canvas across the second medic's back | Gassed men sleep until carried | Two men of the squad no longer fire |` and `| **Shell plate (kit)** | Extra plates strapped over the recruit's thin iron, front and sides only | Blades and splinters come from the front | Heavier and slower; nothing behind |`
- HOW TO PLAY: "Kit: research Field kit at the ship, build a Fitting hall, research a kit, and bring a squad within reach of the hall. Click the hall and press the kit. Each squad takes two kits, each once. The men keep their kit, and a new man takes a dead man's. Veterans can't be bought: men become Blooded, Seasoned and Veteran only by fighting. The amber bars on a squad's card show it."
- BUILD3_TRY: remove "Kit and veterancy (23)" from "Not in this build".

## Owner's play list
1. Research Field kit at the ship, then Second machine gun. Build a Fitting hall away from the front.
2. Click the hall with a squad far off. Order the kit for it: does it say "Squad N must come to the fitting hall", and is nothing paid? Press Come here. When it arrives, is it fitted and paid once? Is there a second gunner?
3. Try a third kit on the same squad: it should be refused with a line in the alerts.
4. Fit a Burner. Does the flamer burn bugs close in, and do the bugs it kills leave no body?
5. Fight for a few minutes. Do the card's amber bars climb to one, then two? A squad that never fought should stay at none.
6. Let a kitted man die, then Fill the squad: is the new man the same job, with no bars?
7. Join a kitted veteran squad with a fresh one (J), then split it (K). Do kits and bars stay with the men?

## Questions for the owner
1. A kit ordered for a joined band goes to the first squad in the band with room. Ordering again fits the next. Should one order fit every squad in the band?
2. Armour (plate, veteran) divides a hit from the front or side by 1 + armour. Hits from behind get nothing. Is that the feel you want?
3. Gun crews, truck crews and Engineers earn experience by the same rules, but take no kit. OK?

## Review (wave 3 reviewer)
Read the whole diff against build3. The owner's decisions hold: kit and XP on the man, XP only from battle (contact, kills, mates' kills, wounds), two slots, field_kit gates the hall, "Squad N must come to the fitting hall", no gas mask, Burner shipped, steady.kills retired, Sure = mean level / 3, no per-tick allocation.
Fixed:
- **Refill could hand a new man an old squad's kit.** Fill a squad copied the kit of whatever dead body lay in the place, even past `Filled` (places this squad never used, where an older squad's dead lie). Now a place past `Filled` gives only the squad-wide kits (plate, baskets, smoke tins) and a rifleman, so he also gets the squad's plate.
- **The card and the hall panel disagreed with the hall.** `GroupInfo.Kits` counted only living men, while the hall counts dead men's places too (they keep the kit for the refill). A squad whose Flamer had died showed Burner as free; pressing it was refused. `AddMen` (Orders.cs, a joint file) now reads `KitsOf`, the same count.
Left as is (noted, not defects): gun crews under Order.Guns skip squad thinking, so they earn XP from kills only, not contact. Build: 0 errors. B3KitTests: 4 pass (run once after the fix).
