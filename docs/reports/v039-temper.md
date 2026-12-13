# v0.3.9 report: v039-temper (issue 42: temper and rank per man, cover from wrecks, flanking)

Plan: `docs/v039/40-owner-notes.md` N8 (the owner's G16 and G17). **Nothing here has been seen in play.** Release build only: 0 errors, 18 warnings, as on main. No tests and no game runs, as the rules say.

## What it does now
- **Temper (G16).** Every man has a steadiness and a patience of his own. The steadiest starts with 8 more courage and loses it 15% slower; the shakiest the other way round. The most patient man pauses 12% longer between bursts and shoots 10% truer; the hastiest the other way round. Most men are near the middle. It never changes, and men in an older save get theirs on load. The card's tip says it when it stands out: steady, nervous, patient, hasty.
- **Rank (G16).** A fight is at least 8 seconds in contact, over after 20 quiet seconds. It counts for each man on his feet then. 2, 5, 10 and 18 fights give one to four bars, with 2 to 8 more courage and shots 2% to 10% truer. A steered man gets the aim of his rank, not of his patience.
- **The mark.** The metal bars on the orange shoulder (GAME_BIBLE, "Rank bars": one to four) and the bars on his card now show rank.
- **Who takes over.** When a sergeant falls, the man with the highest rank stands in; then experience decides, as before.
- **Wrecks as cover (G17).** A wrecked vehicle is now a block 0.9 m high: it stops shots and sight below that, and men shoot over it. Men, bugs and wheels still pass through, as the owner ruled for wrecks. Nobody picks a place inside one.
- **Rubble and carcasses** already stood as blocks. Men now go to them on purpose, as to wrecks: on a bound, when halted, and when idle (a single squad, not a band). Those are taller than a man's eyes, so the places are at the corners and he leans out to shoot.
- **Flanking (G17).** A rifle squad of 6 or more that stands and shoots at a few bugs 25 to 80 m off may send one team round the side, at most 30 m, for up to 25 seconds. The sergeant, the machine gunner, his mate and the medic stay. They come back when a bug gets within 15 m, the order changes or the bugs are gone.
- **Never** when told Hold, holding fire, told to fire at a place, dug in, in a building, on a truck, manning a defence, following, routed, with orders waiting, or out of the area they were sent to.

All numbers are in `tactics.json` ("temper", "ranks", "shelter", "flanking") and in the settings window under Soldiers.

## Worth knowing
- **The bars meant experience before** (blooded, seasoned, veteran). Experience still works as it did and is still a word on the card and the bars on a squad's plate; only the man's own bars changed meaning.
- The computer player's squads do all this too, since all infantry act the same.
- Leaning out now also works behind a bank or low cover, not only at a building's corner.
- Bug husks are cover as before, but have no kept places: they aren't in the wreck list.

## Cost, worst case
Worked out from the code, not measured.
- **Temper and rank:** a few compares a man, four times a second, in thinking the squad already does.
- **Kept places:** once a second, one thread. 256 wrecks (the most there can be) are checked for change, and each squad compares its distance with each: 256 x the number of squads. With no wrecks: only the 256 checks. The 8 places round a wreck are worked out once, when it comes, moves or goes.
- A ruin without a block (there are few such kinds) is looked up in the building list each second.
- **A man looking for cover** weighs at most 32 more kept places, and only in searches he made already. No search of shapes round anybody.
- **Any cover score** reads one more ground cell.
- **Flanking:** each squad runs through the bugs it sees (64 at most) four times a second. Every 6 seconds at most it weighs 4 spots, with one line of sight each. A man sent picks his place once.
- **Leaning behind low cover:** up to 4 lines of sight for a man who sees none of his three best targets, when he looks (about four times a second).
- Nothing is allocated per tick.

## Saves
New and saved: each man's fights and the fight he is in, the flank a squad is on, the wrecks' blocks. Kept places are made again within a second. An older save gives everybody a temper and no rank, and its wrecks become cover within a second.

## Files outside this track
`Footing.Pages.cs`, `Footing.Ways.cs`, `BattleField.cs` (a block one can walk through), `BattleSim.Score.cs`, `BattleSim.Squads.cs`, `BattleSim.Men.cs`, `BattleSim.Signs.cs`, `BattleSim.SelfCare.cs` (one call), `Rooms.cs`, `BattleSim.Steer.cs`, `BattleSim.War.HandGuns.cs`, `.Cover.cs`, `.Steady.cs`, `.Sergeant.cs`. `View.cs` is untouched: the contract had the rank and the job word already.

## For the crash check at the join
A rank earned; a sergeant killed in a squad with ranks; a truck wrecked, used as cover and then cleared; a man inside a wreck's block; a flank cut short by an order, by a close bug and by its men dying; save and load with a flank out and with a wreck standing; an older save with wrecks in it.
