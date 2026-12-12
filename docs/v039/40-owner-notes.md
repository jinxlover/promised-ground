# v0.3.9, second half: the owner's notes from watching v0.3.8 (11 December 2026)

Each track gives the owner's words, what is known, what to build, and when it is done. These are not file-level plans: map the code first, write your plan at the top of your report (`docs/reports/v039-<track>.md`), then build. The owner named these themselves, or they are bugs, so "fixes only" does not block them.

## The answers (do not ask again)
1. **All 17 of G1-G17 go in** (`infantry-gap-options.md`; build the recommended option of each, except where a line below says otherwise; its "leave" and "later" verdicts for G16 and G17 are overruled).
2. Crawl: *"find a faster crawl if it doesn work, or crank it up."*
3. Speed: *"Men should move realistically for the game."*
4. Squad status icons always on? *"No, only if selected."*
5. Temper and rank per man: yes.
6. A ring at each man's feet, only while his squad is selected: yes.
7. *"make sure no elements overlap or crowd eachother."*
8. Crawl to cover, and limp until bandaged: *"Both they should try to crawl but can be attacked by bugs again."*

## N1. Small fixes (branch `basement/v039-small`)
- **Shots through unfinished buildings.** *"units shoot through buildings that are in construction and they shouldnt do that."* Find every place that asks "does this stop a shot or a look" (line of sight, bullets, bolts, shells) and why a building with Built below 1 is skipped. It must block as the finished building does. An outline nobody has begun blocks nothing. Men must not be trapped by it: check what builders standing inside the outline do.
- **Flares shelved.** *"Flares look kinda bad right now, shelve em for next patch."* The sergeant's kit carries none (`data/battle/items.json`, `item_flare:2` to 0) and nothing else hands them out (the dead, depots, the Fitting hall, the bug player's side of things). Code and data stay. No on/off setting. Night sight itself is unchanged (0.4); the spotlight still lights the ground. Say in the report that nights are darker for our men until flares come back.
- Done when: both hold for our side, the computer player and online.

## N2. Contract two (branch `basement/v039-contract2`)
One pull request that adds, empty and unused, every view field, order kind, unit kind and record N3-N8 need, so online changes once.
- List first what each track needs: a man's thought (short code plus target), his job marker, limping, bandaged, calling for a medic, being dragged or on a stretcher (by whom), rank, temper; a squad's status code; the Medic team as something that can be made; the stretcher.
- `Wire.Protocol` 7 to 8 (`src/Dirtside/Net/Wire.cs:15`) **and** the same number in `server/src` (`grep -rn PROTOCOL server/src`), with `docs/ONLINE.md` written first. Do **not** deploy the server. Upstairs does that at the release.
- Thoughts are for the developer panel. Do not send them online every frame: fill them only for the unit being asked about.
- Plays the same as before it.

## N3. F12 and "what is it thinking" (branch `basement/v039-think`)
- *"I need that dev menu back on f12. When I press it I want an option there to hover mouse over unit in Spectate mode or otherwise and then be able to see what it is thinking."*
- **It exists:** `src/Dirtside/Play/DevPart.cs` takes F12 at :43, is in `PlayApp.OfflineOnly`, and its constructor returns early when the battle is not a `BattleSim`. Find out why the owner sees nothing in Spectate (and in a normal war), and restore it. Don't rebuild it.
- **Add a "Thoughts" tool:** hover any man, squad, bug, household or vehicle and read: what it is doing, the order it has and who gave it, why it chose that, its target, nerve, who it follows, and for a bug whether a nest or a Psybug reaches it. If it is idle, the reason it is idle.
- The rules say why; the picture only prints it. The reason is stored where the choice is made, as a code, not guessed afterwards.
- Short plain words. The readout never covers the unit, and one shows at a time.
- Offline and Spectate only, as the panel is today.

## N4. Idle and confused bugs (branch `basement/v039-households`; after hive and N3)
- *"observe stagnating bugs who appear to be confused or doining nothing during the middle of combats"*, and *"unintended behavior of some households idling and not rejoining others, or blindly attacking eachother/nearest enemy if they are out of range of a psybug. They just idle and sit there. Weird."*
- Seen in Spectate: about a dozen households of 1 to 17 spread over open ground at night, none moving.
- **What the owner expects:** a household no Psybug or nest reaches joins other households, or attacks the nearest enemy. It never just sits.
- Find the cause in the code first (`mattpocock-skills:diagnosing-bugs` fits): the remnant of a broken attack, a link lost, a path that fails, a target gone, or a rule with no fallback. Write the cause in the report, then fix that.
- Fallback when nothing else claims it: join the nearest household of its own side within reach that has room; else go for the nearest enemy it knows of; else walk home to the nearest living nest. Bugs of one Hive never attack each other. Rival Hives do.
- The bugs do nothing until attacked: a peaceful household at its place, resting, carrying or on watch is not "idle". Do not start wars with this.
- If the cause turns out to be the computer player's orders and not the bugs' own minds, do not rework the commander: write it on the issue.

## N5. Medics (branch `basement/v039-medics`; after posts)
- *"Make sure there is a medic in each squad in the next patch, and a medic team you can deploy and tell to go places that is basically an engineer team but just medics. Medics are the ones who heal/grab people/etc."*
- *"The hauling troop animation is terrible and needs work too many people are trying to take jobs that are taken. If a job is available it should call for someone to take it once every so often."*
- **Today:** a mustered squad has a medic at slot 4 (`Battle/BattleSim.Muster.cs`); any man may treat (8 s, a medic 4 s) and drag; rescue jobs are claimed only inside one squad; medics carry to the hospital (`War/BattleSim.War.Medics.cs`, `MedicDuty` in `Battle/BattleSim.Men.cs`).
- **Build:**
  1. **A medic in every squad**, however it was made (barracks, ship, joined, split, healed men forming up). If he dies, the nearest able man takes his kit and becomes the medic, as the sergeant's lead passes on.
  2. **Only medics** treat, drag and carry. Every man may still bandage **himself** if nobody comes in time (G11-B).
  3. **Medic team:** made and ordered like the Engineers team (four men, own row in the squad list, own icon on the sheet, own line in the GAME_BIBLE register). Left alone, it finds the wounded within its reach, treats them and carries the bad ones to the nearest hospital, else the ship. Sent somewhere, it goes there and works there.
  4. **Stretcher (G5-B):** a real model. Two bearers for the long carry, level and low, the man flat on it. If one bearer falls, the other drags.
  5. **One job, the right number of men, across ALL squads and teams:** a drag takes one man, a stretcher two. A taken job is reserved until done, dropped, or its taker is down. An open job asks for a taker only every so often (a number in data), the nearest free medic, never everyone. First find who sends the crowd today, and write it in the report.
  6. **Crawl to cover (G11):** a downed man who still can crawls to the nearest cover and raises an arm. Bugs may attack him on the way. Crawling is no safe state. A "Medic" icon shows over him (N7 draws it).
  7. **Leg wounds limp (G10)** until bandaged, and for a while after being revived. The bandage stays visible (G9).
- The yards, reserves and healed men of the chain track must keep working: read `docs/reports/v039-chain.md`.

## N6. Motions (branch `basement/v039-motions`)
- Covers G2 flinch, G3 dive, G4 crawl, G5 and G9 clips, G7 turning and backing, G10 limp, G12 weighty step, G13 throws and dropping into a trench, G14 vault.
- **Drag pose:** walks backwards, bent at the waist, both hands on the collar; the hauled man half sitting, legs trailing, fixed to the hands. The two bodies never overlap.
- **Crawl:** a faster Mixamo crawl first. If none fits the rules' speed, play the clip faster until it does. No skating. Men at a low walk or run use the crouch or low-run clips, not the crawl.
- **Walk and run:** pick real human paces for loaded soldiers on this planet (gravity 0.9 of Earth's), put them in `data/`, and choose clips whose own pace matches, so they play at about 1x. List every speed you changed, old and new, in the report: the owner sets the final numbers.
- **Clips:** Mixamo first (`tools/mixamo/clips.json`, `tools/blender/mixamo_clips.py`). Mixamo needs a signed-in Adobe account in the browser: the owner signs in themselves, agents never type a password. If they aren't there, do everything that needs no new clip first. Every clip has a walk-over check for skating by its numbers, not by eye alone.
- Never lift or shift a man to hide a fault: fix the number or the clip, and say which was wrong.

## N7. Signs and squads that look alive (branch `basement/v039-signs`)
- **G1 status icon:** one small icon over a squad with a plain word (Pinned, Broken, Routed, Wounded, Under fire), **only while it is selected**. Hovering a man shows his thought in one short line.
- **Rings:** one thin ring at each man's feet, only while his squad is selected.
- **G6 job markers as real models:** medic poles with the white square and orange hand, ammo bearer's boxes, engineer's wire coil (they are designed in `docs/ART.md` and the bible; build those).
- **G8 cover:** behind low cover a man waits ducked and rises to fire in bursts; leaning at a corner and firing over the top blind (both A and B).
- **G15 life:** idle fidgets, weapon checks, glances at the sergeant, and the sergeant's hand signals when an order is passed on.
- **Rank marks** (N8) and the **Medic call** (N5) are drawn here.
- **Rule 7, over all of it:** icons, badges, rings, labels, the Medic call, rank marks and the F12 readout never overlap or crowd each other. One layout pass places them all: a fixed order of importance, stacked, merged when close together, faded with distance. Use one shared place for this, not a rule per icon. Look at it on paper for a 60-man group and for six squads side by side.
- Every new icon is on the sheet (`tools/icons/make_icons.py`).

## N8. Temper, rank, cover and flanking (branch `basement/v039-temper`; last)
- **G16:** each man gets a small random temper (steadiness, patience) and earns a rank by surviving fights, with a visible mark and slightly better nerve and aim. Rank decides who is "most senior" when a sergeant falls (chain, T02). All numbers in data.
- **G17:** wrecks, rubble and carcasses count as cover; a squad in a firefight may send half round the side.
- **Cheap or not at all per tick:** cover points are kept per place and changed only when a wreck, ruin or carcass appears or goes. Never a search of shapes round each man. Flanking is decided once per squad per few seconds. Nothing allocates. State the worst-case cost in the report.
- Flanking happens only inside the squad's order and its leash. A squad told Hold never flanks.

## What the one crash check must also cover
A man shot beside an unfinished wall; a household cut off from every nest and Psybug; a squad whose medic dies; a joined, a split and a healed squad each with a medic; a Medic team made, ordered, left alone, one stretcher bearer killed mid-carry, the hospital destroyed mid-carry; a wounded man crawling and killed while crawling; a limp, a bandage, a rank earned; a wreck used as cover and then cleared; F12's thoughts read for a man, a bug and a vehicle that dies while hovered; save and load during each carry.
