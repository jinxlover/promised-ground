# v0.3.10 comments, air (issue 91, C4)

What men say about aircraft: situations A1 to A7, and the sergeant who asks for one. Plan: `docs/v0310/21-comments-plan.md` 2.1, 4, 7. The words are `docs/v0310/soldier-lines.md`, untouched; the [LINE SLOT]s stay silent.
**Built and read, never run:** no test and no game run, as the rules say. First numbers only.

**The same look, limits and bubble as every other comment.** `Play/CommentAir.cs` (new) holds situations and no limit. It reads what the window is told and changes nothing.

## Who says what, and when
| | When it is said | Who |
|---|---|---|
| **A1** | From the smoke on, until the first burst. Once each for a strike: the sergeant near the line, somebody inside it, and somebody as it comes in (the last 5 s, or a Sparrow low in its run within 400 m of the line; if both are so, chance picks) | Men inside it (as far round it as ours run clear) or within 40 m of that, never the one who pointed it out |
| **A2** | Below | The sergeant in `AskNow`, then a man within 12 m |
| **A3** | 3 s after the last burst, by what our side saw: who died of it, how many were there before and are there now. One of ours died: "Some of ours were there." and nothing else | Men within 80 m of the line, along all of it |
| **A4** | It reaches its circle (or the place you moved it to), comes back to it, fires, goes home with its gun empty, is hit | A Billygoat's crew, over men of ours |
| **A5** | Doors open with men to let out, or medics to fetch the wounded; bugs near while ours still run in; wounded aboard; off the ground again; men on its ropes | A Lifter Mach 1's crew, the medics' too |
| **A6** | It falls: until it strikes. Somebody stands where it will come down: 3 s before. 2 s after it struck | Its crew, then only men on the ground |
| **A7** | A load hung, a Sparrow rolling out, bombs being hung, mending begun, three of four home | Labourers at the hangar who aren't under its roof. "Four out, three back.": any old hand standing there |

**Every state of `AskNow`:**
| State | What is said |
|---|---|
| None, Over | Nothing |
| Asking | The words for what he asks, as soon as he is in view and there is room. 12 s after that once more, by him or by a steady man ("Ask them for aircraft."). Never a third time, also not after zooming out and in |
| Sent, Answered | "They're sending one.", within 2 s of the player's click, if we were looking. What he is saying then gives way to it, unless it is urgent; that, or a mate's urgent words, it waits for (up to 3.2 s more). Then one more at most while it is on its way, also if you sent it from far out and zoomed in later: "Right there. All of it." only if bombs were sent |
| Any, with him dead, down, out of the squad or out of view | Nothing |

**What else our men see**
- **A Rocket bug** close by is a big bug like the others ("Rocket bug! Close!"). One our side sees further off, up to 150 m, gets only the line that says where it is, once for each bug.
- **A missile** that comes down among them: "Incoming!", as for a shell, and only where somebody of ours watches the place it is.
- **Bombs about to fall near them:** A1 from the smoke, then "Incoming!" 1 to 3 s before, as it was.
- **An aircraft hit:** its crew, or A6.
- **A lifter coming for them:** "Hurry up, hurry up." when they asked for it, and its crew's "Get in! Get in!". Men you sent it for unasked say nothing while they wait: **there is no line for it,** and lines are the owner's.

## Kept quiet on purpose
- **Nobody speaks from a wreck.** When the aircraft leaves the list its words go in that same frame. "Nobody got out." is said only of one that was in the air; of one lost while it stood, only "Stay clear. It's burning.", as those aboard got out.
- **A Sparrow's crew never speak,** not in the pass, not falling. The other two only below 20 m/s, or falling.
- **Smoke bombs** get no A1 and no A3: they harm nobody, and nobody runs from them.
- **"Empty. Going home."** only with no rounds left. A Billygoat also goes home when its time is up.
- **A strike not watched from the start** gets no A3, nor one whose ground was out of the part that is looked over.
- **In the view through an aircraft's gun** its own crew are silent, and the men near that aircraft are the ones heard (before, those where the commander last looked).
- **For the bug player** nothing, as for all comments.

## With the others
- **Requests (84) are merged in here, so A2 speaks.** Read against its code: `Who` is his Born, `Squad` the first of squads joined as one, as `GroupOf` gives it; Sent comes at the click, Answered within a second of a line of your own there. Nothing had to change.
- **Bugs and minds (85)** are merged in too. Nothing is needed of them.
- **Medics' lifter (83), not merged yet:** Task Wounded is read already: doors, wounded, bugs near, off again. Until then nothing has that task, and nothing is said.
- **Picture (89):** nothing is needed of it.

## Report lines (files of others)
| File | What |
|---|---|
| `Play/CommentPart.Happens.cs` | One call, `AirStep`, before a step's happenings |
| `Play/CommentPart.cs` | Three hooks more (`AirSee` at each look, `AirMine`, `AirStep`), the window given to `AirLook`; `Cue.Far` and its one test in `Pick` |
| `Play/CommentPart.Says.cs` | `Sees` also takes a place that is no man's |
| `Play/CommentLines.cs` | The Rocket bug among the big ones; three more conditions: `strikeSoon`, `seesBugs`, `nobodyOut` |
| `data/comments.json` | Those three on "Here it comes.", "I see them. Firing.", "Nobody got out.", so that none is said when it isn't so. No word changed |
| `PlanetLook.Comments.cs`, `planet.json`, `settings.json` | 13 numbers at the end of `look.comments`, each with its settings line; none can switch anything off |

`View.cs`, `WarView.cs`, `Orders.cs`, `Wire.cs`, `Labels.cs`, `Overhead.cs`: not touched. Nothing is sent online or saved. The protocol stays 9.

## After the review of the whole release
- **"It missed."** is never said of fire bombs (who stands in the fire isn't dead yet) nor when a bug building fell on the strike's ground.
- **Nobody claims a bug that the sky killed:** a burst of an aircraft's or the ship's names only who pointed, or whoever holds the list's first place. The same goes for a mine and for our own Magazine going up. A man's own burst counts only within its reach.

## Every new array, and the line that clears it
All belong to the window's part, made anew with each battle or loaded save.

| What | Kept by | Cleared by |
|---|---|---|
| `_fliers` (64) | an aircraft's Number, never used again | `AirSee`: `f = default` at the first look without it. `AirClear` (zoomed out or in, the view jumped): all that would be news |
| `_strikes` (16) | a call's Serial, never used again | `Strikes`: `s = default` when what it did is said or too late to say, when it is called off, or wasn't watched from the start; `AirClear` |
| `_burst`, `_burstHit`, `_burstAt`, `_burstFar` | a place in `_strikes` | `AirStep`, each step; the next burst; `AirClear` |
| `_sorties` (8), `_sortieMen` (8 x 4) | a call's Serial, aircraft Numbers | `Scatter`: all home, one lost, one flies another line; nobody looked for a while and none of them is on that line any more (`_missed`, set by `AirClear`); the oldest is written over |
| `_named` (8) | a Rocket bug's `Born`, never used again | the oldest is written over |
| `_farBorn`, `_farFrom`, `_farLook` | the same | another bug, a look at which it wasn't offered, `AirClear` |
| `_ask`, `_sentAt`, `_sentTo` and what was said of it | the request's Number, which grows | `Asks`: another Number. Not by zooming, or he would be heard a third time |
| `_callsNow`, `_wrecksNow`, `_askOne` | a copy | written before each use |
| `_things`, `_cues`, `_said` | C3's, as its report says | the same lines; an aircraft is in them as its Number below nought |

## Cost, by reading
Zoomed out: nothing. Zoomed in, four times a second: the aircraft (64), calls (16) and bays once; for each strike under way the bugs in the list (4,096 at most). Each happening: one `switch`; a burst of an aircraft's looks at 16 strikes. Nothing is made each tick or frame.

## Checked
Release build, whole, with origin/main (requests, bugs and minds, sound) merged in: 0 errors, the 18 old warnings. The number check names the same 266 old faults, none about comments, and reads the new numbers. The save check names its one old fault (`s_postsFull`). A script compared the words with `soldier-lines.md`:
255 of 255 the same, and every condition in the file is one the code knows. **Not run:** tests and the game. Nobody has seen any of this.

## The second review, put right
All ten findings were real.
| Found | Now |
|---|---|
| A death anywhere, steps later, could count as the strike's | Only in the burst's own step, of a body it struck, within its reach. Also: only a burst of the strike's own load counts, so a Billygoat firing over a line of bombs adds nothing; and one of ours killed by a bug on burning ground is no longer called the fire's |
| A rocket strike could be over between two looks, and was taken for called off | Its first burst says it has begun. Online it is kept 3 s after its call is gone, as the bursts are shown a little later |
| "Rocket bug to the north!" could be lost for good though offered once | Only seconds in which it was offered at every look count |
| After a long strike only men near its middle spoke | Men within 80 m of any part of the line |
| "They're coming in low." almost never came | Any Sparrow of that strike in its run: along the line, at its low height, within `craftSeen` |
| Nothing was said of help on its way if you sent it from far out | It is, once. "They're sending one." stays tied to the click |
| "They're sending one." was lost while he or a mate spoke | His light words give way; urgent ones are waited for |
| Men 8 to 16 m from the ship's bombs spoke as if outside | The reach is worked out as the rules do, with `overhead.clear` for every load |
| "Four out, three back." could be said when all four came back | After you looked away, only while one of them is still on that line |
| A Billygoat moved to other men arrived without a word | It arrives anew, if the new place is further off than its circle is wide |

## Left
- **Men you send a lifter for without their asking say nothing while they wait.** There is no line for it, and the lines are the owner's to write. One line in `soldier-lines.md` and one situation would do.
- **The medics' lifter** speaks once issue 83 is merged.
- A Billygoat's cannon on the very ground of a cannon strike, in its last 2 s or while it lands, counts as that strike's: a shell's burst doesn't name its aircraft.

## For DEV_NOTES
Four lines, in this pull request: what `CommentAir.cs` reads, how to tell a burst's dead, wrecks online, and the view through an aircraft's gun.
