# v0.3.10 soldiers' comments: what we have to build on

Read on 12 December 2026 from the repo at `5fa35370` (v0.3.9, released). Read only: nothing was built, run, tested or measured.
Short paths: **Sim/** = `src/Dirtside.Sim/`, **Win/** = `src/Dirtside/`. Costs are reasoned from the code, not timed. Re-check line numbers before editing.

The owner, 12 December 2026: *"Also in the next update running comments from the soldiers about their situation when zoomed in when zoomed out they dont appear, dont overspam it look to defilade"*.

---

## 1. The short answer

1. **The rules need no change.** Every situation in section 5 can be read by the picture today: from what each man shows, from what just happened, and from his thought (asked for one man at a time).
2. **So online needs no new message and no new protocol number.** A guest gets almost the same per man, and already may ask for a thought.
3. **It is one new part of the window** (an `IPlayPart`, found by itself), one small change in `Labels`, one line in the Spectate list, one data block with its settings lines, and the lines themselves.
4. **This was designed on day one.** `docs/design/DESIGN.md:177`: *"Talking: sightings, reloads, wounds, fear, and which side to go round. Shown as small text up close ... All written in advance, all can be hidden. [LINE SLOTS]"*.
5. **The real work is restraint:** who speaks, how seldom, and giving way to every other label. The game has no such limiter now.
6. **Seven traps** are in section 9. The worst: the close-up share is always 0 on Low quality, so comments must not read it.

---

## 2. What is already decided

| Ruling | Where |
|---|---|
| Small text up close, written in advance, can be hidden | `docs/design/DESIGN.md:177` |
| "Let soldiers sound like tired professionals who like each other". Not: "a soldier quip while someone dies", nor comedy scripted into a fight | `docs/design/GAME_BIBLE.md:102-110` |
| Comedy belongs in loading screens, broadcasts and paperwork. Every joke or slogan is a `[LINE SLOT]` | `GAME_BIBLE.md:36`, `:112`; drafts wait in section 15, `:1431` |
| The theme is never said: "No speech, no sermon" | `docs/design/DOCTRINE.md:31` |
| Text first, voices later or never | `DESIGN.md:857`; the owner's no-sound rule |
| Nothing overlaps or crowds | `docs/PLAN.md:9` |
| Squad status icons only while selected (the owner, 11 Dec). Comments are a new, separate wish, so this doesn't block them; it does say how little he wants on screen | memory note next-update-notes |

The second half of `DESIGN.md:177`, a one-line report feed at any zoom, isn't built and **isn't asked for**: he wants nothing when zoomed out.

---

## 3. Where a man's mind can be read

### 3.1 Thought codes
- **`Choice`** (what he chose, 57 codes): `Sim/Battle/State.cs:8-15`. **`Why`** (the reason): `State.cs:18-26`.
- Kept on the man: `Because`, `Did`, `DidAt` (`State.cs:65`). Written by `Log` (`Sim/Battle/BattleSim.cs:227-230`) through `Chose` (`Sim/Battle/BattleSim.Think.cs:14-20`).
- **`ICommanded.CopyThought(id, out ThoughtNow)`**: `Sim/Orders.cs:368`; the record is `Orders.cs:313-318`; answered at `Sim/Battle/BattleSim.V039b.cs:15`, filled by `ThoughtOf`, `BattleSim.Think.cs:47-73`. It only reads.
- It gives: his group, the order and who gave it, What, Because, where he goes, **Target** (a body), who he follows, Nerve 0..1.
- **His own choice lasts 3 seconds** (`Think.cs:51`). After that the answer is what his squad is doing. So ask at once when something happens.

**Choices really recorded for single men**

| What | Where in Sim/ |
|---|---|
| Ran, afraid; steady again | `Battle/BattleSim.Men.cs:23`, `:26` |
| Reload: empty, or a quiet moment | `Men.cs:65`, `:353` (also `Rooms.cs:428`, `War/...Garrison.cs:379`, `Nest.cs:30`) |
| Head down, pinned | `Men.cs:66`, `FootBase.cs:62` |
| Out of rounds, uses the blade | `Men.cs:97` |
| New target: a leader, its open side, in his arc, the nearest | `Men.cs:118` (at most every 3 s a man) |
| Friends in the way | `Men.cs:168`, `:172`, `:256` |
| Rocket; grenade; charge on a hole | `Men.cs:259`; `:278`, `War/...Kit.cs:89-100`; `Kit.cs:106`, `Clear.cs:389-402` |
| Goes to a wounded man; gets up again | `Squads.cs:198`, `Rescue.cs:164`, `:176`; `Men.cs:285`, `Rescue.cs:291` |
| Fetches or hands out ammunition | `Squads.cs:187`; `Men.cs:309`, `Supply.cs:244` |
| Round the side; flare | `Flanks.cs:55`; `Flares.cs:58` |

**Never recorded for a man:** `Drag`, `Treat`, `Observe`, and taking over as sergeant (written for the squad and skipped, `Think.cs:17`). `SignWords` has words for them that can't come up this way. Read those from his act instead (3.2).

### 3.2 What every man shows each tick, without asking
`BodyView`, `Sim/View.cs:91-167`, filled at `Sim/Battle/BattleSim.cs:180-213`. Useful here:

| Field | Says | Line in View.cs |
|---|---|---|
| `Act`, `ActTime` | Reload, TakeCover, BlindFire, Throw, Strike, Flare, Signal, Dig, Haul, DragMan, Tend, Compress, BearFront, CallMedic, Dragged, OnStretcher, EnterRoom, Stack, CheckWeapon, Crew acts (Lay, Load, Spot) | `:12-61` |
| `Job`, `JobOf` | 40 jobs, and the good or building it is about | `:65-77`, `:141` |
| `Broken` | running in panic | `:134` |
| `Marks`, `Downed` | limping, bandaged, calls for a medic, dragged, on a stretcher | `:82`, `:162-164` |
| `Charge` | how full the magazine is (0 = empty) | `:148` |
| `Role`, `Slot`, `Officer`, `Rank`, `Level` | who he is | `:123-127`, `:148`, `:166` |
| `Where`, `Within` | trench, bunker, truck, room | `:117-119` |
| `PartsLost`, `Health`, `Load`, `Asleep` | hurt, what he carries, gassed | `:108-125` |
| `Killer`, `Move` | a bug has hold of him | `:143` |
| `Born` | **the one number that stays his when he changes squad** | `:153` |

**Not shown per man:** how hard he is pressed (near misses), his rounds and magazines, his temper. Pinned is seen from his thought (`Why.Pinned`). Rounds, Nerve and temper come from `CopyMan` (`Orders.cs:309-311`).

### 3.3 His squad
`GroupInfo` (`Orders.cs:207-213`): what they do (`Doing`), Ammo, Nerve, HoldsFire, Officer, and **`SquadStatus`** (`Orders.cs:198`: UnderFire, Wounded, Pinned, Broken, Routed; worked out in `Sim/Battle/BattleSim.Signs.cs:8-22`). `c.Battle.GroupOf(id)` gives the group; `c.Sight.Groups` already holds the list in the window (used at `Win/Play/HoverLabel.cs:112`).

### 3.4 The running list of choices: there, but don't build on it
`BattleSim.CopyDecisions` (`BattleSim.cs:77`) gives every choice of the last tick. It is how the F12 panel's history works (`Win/Play/DevFeed.cs:26`). It looks made for this, but it isn't on `ICommanded`, a guest never gets it, and at 2x and 4x it holds only the last tick of the batch (`BattleSim.cs:81`).

---

## 4. What just happened (`Happenings`)
List: `View.cs:204-251`; the record `:275`. Valid **only inside `OnTick`** (`Win/Live/LivePart.cs:20`). The window's parts already use it that way: `Win/Play/DirectPart.cs:294-313`.

| Event | What it tells | Made at (Sim/) |
|---|---|---|
| **Hit** | Body hit, Other = who did it (-1: a burst or fire), From = direction, Size = share of health, What 255 for a man | `Battle/BattleSim.Fight.cs:70`, `:78`, `:108`, `:298` |
| **Death** | Body, Size 1 = torn apart, What 1 = a laser bolt. **It doesn't name the killer**; the Hit before it does | `Fight.cs:198` |
| **PartOff** | which limb | `Fight.cs:91`, `Kills.cs:228` |
| **Blast** | What = munition (`BattleSim.cs:30`: 0 howitzer, 1 mortar, 2 grenade, 3 rocket, 4 fuel fire, 5 resin), Body = who fired | `Fight.cs:309` |
| **Shot, Bolt, Cannon** | who fired, at whom | `Fight.cs:17`, `Bolts.cs:38`, `War/...Tank.cs:156` |
| **Thrown** | a man flung by a burst | `Thrown.cs:101` |
| **Heave, Burrowed** | ground breaking open, a Tunnel bug going under or up | `HiveDig.cs:192`, `:261-271`, `Lych.cs:225-232` |
| **Fire, Gas, Smoke, Spray** | fire, gas, smoke, glue landing there | `Fires.cs:158`, `:210` |
| **Breach, Secured, Built, Wrecked** | a wall blown, a building cleared, finished or lost | `Rooms.cs:333`, `Clear.cs:269`, `War.cs:288`, `:299` |
| **Marker, Dropped** | orange smoke; a crate from orbit down | `Overhead.cs:305`, `:379` |

- **Kills:** proven twice in the window. `DirectPart.Struck` and the loop after it (`DirectPart.cs:287-310`) for one man; `Win/Play/SettingsCounts.cs:24-39` for everybody, by cause.
- **No event for:** reload, going down, calling for a medic, breaking, pinned, out of ammunition, promotion. The picture sees each as a **change** in the man's own fields.
- **Shells coming:** `CopyRounds` (`View.cs:305`) lists rounds in the air with where and when they land; a bug's pod is on it only where we watch. That is enough for a warning before the burst.

---

## 5. Situations and where each is read

Names of situations only; the words are for the plan and the owner. **P** = the picture alone. **T** = the picture, plus one thought asked for that man.

| Situation | How | |
|---|---|---|
| Reloading; magazine empty | `Act` becomes Reload; `Charge` 0 | P |
| Out of ammunition; low | Act Strike with Why.Empty; group Ammo, `CopyMan` | T |
| Pinned, under fire | Act becomes TakeCover or BlindFire, Why.Pinned | T |
| Hit and still up | Hit on him, he lives | P |
| Down, calls for a medic | `Marks` gains CallsMedic | P |
| Being treated, dragged, carried | his `Act` or the helper's | P |
| A mate goes down or dies near him | `Marks` or Death of one in his group | P |
| Sergeant gone; somebody takes over | Death of Role 1; another's `Role` becomes 1 | P |
| He runs; he steadies | `Broken` changes | P |
| Killed one; a big one down | Hit with Other = him, then Death | P |
| First bugs seen; a Shield, Tunnel, Glue, Flame or Bomber bug close | `Target`, or a bug body within so many metres; kind and health bar from `Kinds` | P or T |
| Which side they come from | bearing from the man to the bug, against his facing | P |
| Bugs all over them | Why.Crowded | T |
| Shell or pod coming; own shells too close | `CopyRounds`, then Blast near him | P |
| Ground shaking, bugs breaking out | Heave near him, if we may see it (trap 3) | P |
| Fire, gas, glue here | the event near him | P |
| Friends in the way; holding fire | Why.FriendsTooNear, Why.HoldingFire | T |
| Grenade, rocket, flare, charge on a hole | Act Throw or Flare, Shot What 2, Choice.Drop | P or T |
| Round the side; moving up in turns; falling back | Job Flanking; Choice.Bound, FallBack | P or T |
| New order, the sergeant passes it on | Act Signal | P |
| Told to hold; waiting; nothing to do | Why.Waiting, NoOrders; group Idle | T |
| Digging in, carrying a crate, hauling, building, clearing a room, riding | `Job` | P |
| A bar earned | `Rank` goes up | P |
| Night falls, dawn | the war's clock (`Win/Play/DayDial.cs`) | P |
| Crew work | Act Spot, Load, Pull | P |

**Already worded plainly:** `SignWords.Thought` (`Win/Play/SignWords.cs:17-42`) turns thought codes into about 45 short lines ("Pinned down, head low", "They're all over us"). They describe him to the player. Spoken lines need their own set, but its **order** is worth copying: what presses him, then what he chose, then his orders (`:19`).

---

## 6. Who is speaking
- **Men have no names.** Nothing in `src/` or `data/` holds one. Names are designed only (`docs/design/PEOPLE.md:19`, `DESIGN.md` 5.4).
- **Squads** are "Squad 3" (`Win/Play/CommandsDraw.cs:107`). **Jobs** are words at `Win/Play/CommandPanel.cs:365` (Rifleman, Sergeant, Medic, Machine gunner...), by `Role`.
- **Rank** 0..4: bars, no titles (`CommandPanel.cs:425`; earned at `Sim/War/BattleSim.War.Temper.cs:38-44`). **Level**: green, seasoned, veteran, hardened (`CommandPanel.cs:436`).
- **Temper** (`BattleSim.War.Temper.cs:12-22`): steady or nervous, patient or hasty, fixed for life by his number. Read through `CopyMan` (`ManInfo.Temper`); words at `CommandPanel.cs:427-431`.
- So a nervous man, a steady man, a green one and a sergeant can be given different lines with no new rule. `BodyView.Level` and `Role` are free; temper costs one `CopyMan` for the man about to speak.
- Same man, same way of talking: pick by `Born`, as the picture already does for small habits (`Win/Crowd/CrowdLife.cs:29-41`).

---

## 7. Drawing it

### 7.1 The zoom
- View width runs from **12 m to 1600 m** (`Win/Scene/OrbitCamera.cs:37-38`). `c.Camera.ViewWidthMetres` is read everywhere.
- The close-up share: `Win/Render/HeroShare.cs`. Full under 40 m, gone past 80 m (`data/battle/planet.json:60`).
- **Use the formula, `HeroShare.ZoomShare` (`:22-27`), with the comments' own two numbers. Never `HeroShare.Last`:** it is multiplied to 0 on Low quality (`:33-34`, `FrameRenderer.cs:28`), so those players would never see a comment.
- For scale: the Medic call shows up to 220 m (`data/interface.json` hover.callsTo). At 80 m wide on a 1920 screen a man is about 43 pixels tall. At 220 m he is 16.
- The share can be passed as `fade`, which `Labels.Say` already takes, so comments fade out with the zoom.

### 7.2 Labels, the shared layout (`Win/Play/Labels.cs`)
- Everybody says what they want written; it is placed once a frame after all parts (`:71-97`, called at `Win/Play/PlayApp.cs:430`).
- **Order of importance** (`:33`): Reading 500 (F12), Chosen 400, Trouble 300, Mission 200, Plain 100, Debug 50. Ties: nearer the mouse wins (`:74`). No room: the least important isn't drawn (`:83`).
- Who uses what now: squads in hand 400, hover 410, bug card 405, **Medic call 300**, building trouble 300, buildings and ore 100.
- **Comments should come under Plain (say 75),** so they never push anything away.
- Two things are missing for comments, both small:
  1. **A leash.** A crowded label may be moved up to three of its own sizes away and tied on with a line (`:63-64`, `:88`). Only squad tags have a limit (`TooFar`, `:101`, keys starting "group "). A comment far from its man reads as somebody else's. It should stay by his head or not show.
  2. **A keep-off for men's faces**, if wanted. The F12 readout does it for one body with `Labels.Keep` (`DevThink.cs:26`).
- Every label gets a dark plate (`:93`). Bare text with a shadow would be a new look here: a choice for the plan.
- **Where his head is:** `c.Live.Blend` gives the place between two steps. `CommandsDraw.Where` and `Head` do it right (`CommandsDraw.cs:37`, `:88`). `HoverLabel.Where` (`:128`) uses the raw step place, which would make a comment over a running man jerk.
- The Medic call stands at 1.1 m (`HoverLabel.cs:84`), the hover words at 2.3 m (`:62`).
- An icon may go before the words (`LabelLine.Icon`, `:8`).

### 7.3 A part of the window
- Any class with `IPlayPart` is found by itself (`Win/Play/PlayPart.cs:12-23`, `PlayApp.cs:251`). `OnTick` reads what happened, `Draw` says the labels.
- The nearest model is the Medic call: `HoverLabel.Calls` (`:76-88`): the side, the zoom, the map, off the window, men too close together share one plate, a kept key per man.

---

## 8. Every way of playing

| Way | What happens now | What comments need |
|---|---|---|
| **Our war, one PC** | everything above works | nothing |
| **Online, playing the humans as guest** | Gets per man: kind, role, rank, level, act, job, marks, broken, charge, health, load, place (`Win/Net/FrameWriter.cs:231-303`), his group, and the happenings he may see (`Win/Net/NetHost.cs:428`). Ten frames a second | Works. A thought is a **question over the line** (`Win/Net/RemoteWar.War.cs:214-218`), host answers only about the guest's own men (`Win/Net/AskCache.cs:148`). At most **30 questions a second for everything** (`data/online.json:23`), the first answer comes one round trip later. Ask only for the man about to speak |
| **Online host, or the bug player** | His window also holds our men that bugs can see, with their job, marks and fear. The hover says nothing about them: *"what a man is doing is read only by his own side"* (`HoverLabel.cs:60`); the Medic call too (`:81`) | Same rule: **stop when `c.Me` isn't Humans.** On the host's PC nothing else stops it (`CopyThought` there has no side check). Enemy men's lines would also tell the bug player who is empty or afraid |
| **Spectate battle** | Only the parts in `PlayApp.Watching` run (`PlayApp.cs:246`): no hover, no Medic call | Add the new part to that list. The side there is Humans. Thoughts work (F12 uses them there) |
| **Direct control (T)** | Commander's labels stand down (`CommandsDraw.cs:14`, `HoverLabel.cs:48`), but `Labels` is still drawn. First person counts as full close-up (`HeroShare.cs:24`) | Works, and may be where it feels best. But the HUD at the bottom left (`Win/Play/DirectHud.cs:59`, `:79`, `:158`) **doesn't reserve its place**: a comment could lie over it. It needs a `Labels.Keep`. The man driven is hidden and shouldn't speak over himself (`c.DirectBody`) |
| **Bugs** | | Never speak. `DOCTRINE.md:31` |
| **F10, interface hidden** | all labels dropped (`PlayApp.cs:430`, `Labels.Skip`) | comments go too: that is the "can be hidden" of DESIGN 5.2, with no new setting |
| **Map open, menu open** | hover stands down on the map; parts aren't drawn behind the menu | stop when `c.MapOpen` |
| **Pause** | speed 0, frames go on | a shown line should stay. Count its time only while the battle runs |
| **2x, 4x, 16x, 64x** | several ticks come as one `OnTick`, with all their happenings (`PlayApp.cs:465-471`, `Sim/War/BattleSim.War.Quiet.cs:112-116`) | count limits in **real seconds**, or 4x gives four times the talk. At 16x and 64x say nothing: nobody can read it |

---

## 9. Traps
1. **`HeroShare.Last` is 0 on Low quality** (7.1).
2. **Key by `Born`, not `Id`.** A man who joins another squad gets a new Id (`View.cs:151-153`). And don't call `TakeMoved`: the picture of the men uses it up (`Win/Crowd/MovedNow.cs:23`).
3. **Ask `war.Hides(h)` before using an event.** On this PC the list also holds what our side can't see. Only the guest's list is filtered already. A comment on a hidden Heave would give a tunnel away (`Sim/War/BattleSim.War.Sight.cs:127-143`; `Win/Gore/GorePart.cs:90` does it right).
4. **Death doesn't name the killer** (section 4), and a burst's hits name nobody: they follow the Blast that does.
5. **A thought lasts 3 seconds,** then the squad's reason shows instead.
6. **Not through walls and earth.** Labels don't know what hides a man. Men in bunkers, trucks and rooms have `Where` 3, 4, 6. A room is cut away only close in (`data/interface.json` cutaway).
7. **A quip over a dying man** is barred by the bible. A death near by should also quiet the light lines for a while.

Small thing seen on the way, not part of this job: `Sim/War/BattleSim.War.Inventory.cs:355` writes a man's place in the list to the log where every other line writes his Id. For a man raised into a used place, a Give order's reason is then not kept. It looks harmless to play.

---

## 10. Where the lines would live, and how text is kept plain
- **Today player text is in two places.** Words fixed in code, each in a small file (`SignWords.cs`, `CommandsDraw.cs`, `CommandPanel.cs`). Words in `data/interface.json`: `jobs` (line 31) and `app.fieldBook` (line 5), read once by `Win/Play/InterfaceData.cs:42-55`; a missing key keeps the default.
- **The lines belong in data:** the owner must be able to write, change and strike them without a build. A file of its own (say `data/comments.json`), read as `InterfaceData` is. A new file must also go on `tools/release_needs.txt` (`docs/PLAN.md:30`), or the released game won't have it.
- **A line still marked `[LINE SLOT]` must never reach the screen.** Nothing guards that now: the reader has to skip it.
- **The numbers need a settings line,** and F1 only knows files in `data/battle/`. `interface.json` has none there. So the numbers (near, far, seconds shown, gaps, most at once) go in `data/battle/planet.json` `look`, as `hero` does: record `Sim/War/PlanetLook.Hero.cs`, hooked in at `Sim/War/PlanetLook.cs:55-74`, settings line at `data/battle/settings.json:2463`. A guest's PC reads its own copy (`BattleData.GameLook`, used at `Win/Effects/FxRounds.cs:47`).
- **Kept plain by people, not by code:** the project rules (`CLAUDE.md`, the owner's note "in-game text plain") and the review on GitHub, which checks for *"short plain labels, no explaining paragraphs"*, no other game's name, and work that costs the same zoomed out (`.github/scripts/claude_review.py:33-41`).
- Letters: plain strings, drawn and measured by `Ui` (`Win/Play/Ui.cs:558`). Fixed strings only: a line built while drawing makes garbage every frame.

---

## 11. Who does what

**The rules must add: nothing.**

Optional, only if the plan wants it. Each costs a protocol change and the lobby's number:
- How hard a man is pressed, on `BodyView`. Saves asking for a thought to know "pinned".
- Putting `CopyDecisions` on `ICommanded` and sending it. Not worth it: the same is seen from the men themselves.
- Names for men. Saved, shown on cards, wanted by the design. A feature of its own that the owner hasn't asked for here.

**The picture works out alone:** who is near enough and in view; what changed on him since last look; what happened near him; who says it; how seldom; the line; where it stands.

**The limiter is all new.** Handles the code gives it: the share by zoom; distance to the mouse or the view's middle (`c.At`); the group (one voice a squad); the squad in hand (`c.Chosen`); `Role`; `Born`. It needs a rest for each man, each squad, each situation and the whole screen, no line twice running, and an order of importance (a wound beats a reload). One event that strikes ten men must give one line.

---

## 12. Cost
- **Zoomed out: one comparison a frame.** Return first, as `HoverLabel.Calls` does. A short memory of "what he was doing" must be refilled on zooming in, without speaking about it.
- **Zoomed in:** one walk over the bodies, on a tick and not on every frame, keeping only men of ours within the view. `Calls` already walks them every frame up to 220 m wide; four walks a second would be far less. A few hundred remembered men at most, in fixed arrays.
- **Happenings:** one walk a tick, only while zoomed in. A big fight can make hundreds; the test is kind and distance.
- **A thought:** a handful of reads for one man. Ask for the one about to speak.
- **Labels:** three or four more, among dozens.
- **No graphics work, no shader, no memory on the card.** Nothing made each frame: kept keys, fixed strings.
- I expect it not to show in the frame time. Nobody has measured it.

---

## 13. Open choices for the plan and the owner
1. **How close?** Between the close-up look (40 to 80 m) and the Medic call (220 m). The man should be big enough to see whose words they are.
2. **Plate or bare text?** The other labels have a plate.
3. **All our men in view, or first the squad in hand?** He asked for squad icons only when selected, but this wish says only "when zoomed in".
4. **In first person too?** The code allows it.
5. **Who writes the lines?** Plain ones ("Reloading") can be drafted and shown to him as a list. Anything with a joke, a boast or a belief is a `[LINE SLOT]`.
6. **Righteous, shown not said:** calm, courteous lines about terrible things are in the bible's spirit (`GAME_BIBLE.md:104`). Each one is his to clear.
