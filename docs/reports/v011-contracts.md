# v0.1.1 contracts (C0): done

Branch `v011` (worktree `E:/Dirtside-data/wt/v011`), cut from `main-dirtside` f1a2d2d. One commit per part; the waves start from the last commit.

## Done
- **A Removals and words.** Alerts box, its button, heading and Keys line gone. Home = Headquarters (the ship) in both layouts; "Last alarm" gone; Backspace free. Keys-page options hold/drag/hints and the whole attack hold gone (HoldSeconds kept for Hand.Sure); `PlaySettings.Load` drops them and `alarm`. Red warnings near sleeping bugs stay ("Red: here they open fire by themselves"). The aide's hold-fire rule gone (its state too); its Sowers still shell only once the Hive is at war. "brings them back" lines gone. Sower, CV, Ox and howitzer tank become wrecks when their crew is gone, no "lost" news. "guns" step deleted; the "read" step only asks for a click on the depot (tutorial W3 rewrites it). Depot slider, `OrderKind.Want`, `Structure.Keep`, `StoreNow.Want`, First on depots/crates, minutes of fighting, `FightLeft`, `supply.lowDepot`, `supply.cratesPerMinute`, `commander.fightGo` gone; stale checks deleted. "Waiting for X" in the rules (several goods: "Waiting for iron and copper"). Plough -> Construction Vehicle in every player word (code names stay `plough`). The Company of Heroes line deleted.
- **B Version** 0.1.1 ("v0.1.1" in the menu).
- **C, D, E, F, G** as listed in `docs/CONTRACTS.md` (v0.1.1 section): joint members, data keys, `KeyMap.Direct`, the command panel table; PLAN.md section 1; GAME_BIBLE 8.15.

## Joint files changed (one line each)
- `WarView.cs`: Good.Steel, Cost.Steel, Purpose.Crate/AdvancedFurnace, IWar.RoundsNear (for FightLeft), StoreNow without Want, BuildingInfo.By("plough"), HeardDot, WarNow.Heard.
- `View.cs`: ISimView.CopyHeard (default 0; stub in War/BattleSim.War.Listen.cs).
- `Orders.cs`: OrderKind.Want removed; Order.Man (-1 whole group; rules ignore it until select W2).
- `PlayPart.cs`: PlayContext.Jump, SlowDown (wired in PlayApp); IUi.Icon/Price/Tile/Card with word fallbacks (`Fallback`).
- Also: State.cs Role.Mason; HiveState Watching = 5; WarData/BattleData/Build4/5Data/PlanetData records; new War/V011Data.cs; InterfaceData Camera/Tutorial/SmallMap/Cards; BattleSim.War.cs (Keep out, ShortAll in, Goods 12).

## Checks and how each was broken (run once, --max 3)
`V011ContractsTests` (Sim and window): enum ends (broken: Goods 11), RoundsNear counts a crate (broken: crate left out of RoundsNear), version (broken: props 0.1.0), no Plough in player words (broken: "For a Plough: steel"), no other game in src/Dirtside strings (broken: "(Factorio)" in WarBar), old key file (broken: option.hold left in; first version checked the Gone list and passed, so it now names the keys itself and failed). `ChangeTests` failed once for real (16 repeated mound names; fixed) and passes. Also passed: SaveTests, B3HudTests, B5SupplyTests, KeyMapTests, SettingsTests, B5ContractsTests, B5TutorialTests, SavesTests. No new build warnings.

## For the tracks
- **icons W1:** `B4ResearchTreeTests` fails until the sheet has a `steelmaking` research icon (war.json names it, as the brief says).
- **supply W1:** `WantOf` stays (works use it); a depot now wants all its room. RoundsNear uses the depot kind's reach (250 m). `Bulk` has no Steel yet (steel W2).
- **keys W1:** `KeyMap.Direct` is a separate list so its keys may share keys with commander deeds; `TakenBy(key, direct)`.

## Questions for the owner
1. Crates: ammo crates may never be put First, as supply depots (read from "First refuses them").
2. The Ox's "Battle tank lost: its crew got out" (bailing out) is kept; only the "crew is gone" lines went. Say if it should go too.
3. A rifle squad's runner fills its crate; the AI commander only counts crates' rounds (it places none: commander work is on hold).
