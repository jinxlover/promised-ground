# v0.3.10 comments, air (issue 91, C4)

What men say about aircraft: situations A1 to A7, and the sergeant who asks for one. Plan: `docs/v0310/21-comments-plan.md` 2.1, 4, 7. The words are `docs/v0310/soldier-lines.md`, untouched; the [LINE SLOT]s stay silent.
**Built and read, never run:** no test and no game run, as the rules say. First numbers only.

**The same look, limits and bubble as every other comment.** `Play/CommentAir.cs` (new) holds situations and no limit. It reads what the window is told and changes nothing.

## Who says what, and when
| | When it is said | Who |
|---|---|---|
| **A1** | From the smoke on, until the first burst. Once each for a strike: the sergeant near the line, somebody inside it, and somebody as it comes in (the last 5 s, or the Sparrow in its run) | Men inside it (as far round it as ours run clear) or within 40 m of that, never the one who pointed it out |
| **A2** | Below | The sergeant in `AskNow`, then a man within 12 m |
| **A3** | 3 s after the last burst, by what our side saw: who died of it, how many were there before and are there now. One of ours died: "Some of ours were there." and nothing else | Men within 80 m |
| **A4** | It reaches its circle, comes back to it, fires, goes home with its gun empty, is hit | A Billygoat's crew, over men of ours |
| **A5** | Doors open with men to let out, or medics to fetch the wounded; bugs near while ours still run in; wounded aboard; off the ground again; men on its ropes | A Lifter Mach 1's crew, the medics' too |
| **A6** | It falls: until it strikes. Somebody stands where it will come down: 3 s before. 2 s after it struck | Its crew, then only men on the ground |
| **A7** | A load hung, a Sparrow rolling out, bombs being hung, mending begun, three of four home | Labourers at the hangar who aren't under its roof. "Four out, three back.": any old hand standing there |

**Every state of `AskNow`:**
| State | What is said |
|---|---|
| None, Over | Nothing |
| Asking | The words for what he asks, as soon as he is in view and there is room. 12 s after that once more, by him or by a steady man ("Ask them for aircraft."). Never a third time, also not after zooming out and in |
| Sent, Answered | "They're sending one.", within 2 s of the player's click, if we were looking. Still asking when you click: those words give way to it. Then one more at most while it is on its way: "Right there. All of it." only if bombs were sent |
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

## Before the others are merged
- **Requests (84):** `CopyAsks` gives none, so A2 is silent. It needs `Who`, `Squad`, `What`, the line, and `State` going from Asking to Sent or Answered at the click.
- **Medics' lifter (83):** Task Wounded is read already: doors, wounded, bugs near, off again.
- **Bugs and minds (85), picture (89):** nothing is needed of them.

## Report lines (files of others)
| File | What |
|---|---|
| `Play/CommentPart.cs` | Two hooks more (`AirSee` at each look, `AirMine`), the window given to `AirLook`; `Cue.Far` and its one test in `Pick` |
| `Play/CommentPart.Says.cs` | `Sees` also takes a place that is no man's |
| `Play/CommentLines.cs` | The Rocket bug among the big ones; three more conditions: `strikeSoon`, `seesBugs`, `nobodyOut` |
| `data/comments.json` | Those three on "Here it comes.", "I see them. Firing.", "Nobody got out.", so that none is said when it isn't so. No word changed |
| `PlanetLook.Comments.cs`, `planet.json`, `settings.json` | 13 numbers at the end of `look.comments`, each with its settings line; none can switch anything off |

`View.cs`, `WarView.cs`, `Orders.cs`, `Wire.cs`, `Labels.cs`, `Overhead.cs`: not touched. Nothing is sent online or saved. The protocol stays 9.

## Every new array, and the line that clears it
All belong to the window's part, made anew with each battle or loaded save.

| What | Kept by | Cleared by |
|---|---|---|
| `_fliers` (64) | an aircraft's Number, never used again | `AirSee`: `f = default` at the first look without it. `AirClear` (zoomed out or in, the view jumped): all that would be news |
| `_strikes` (16) | a call's Serial, never used again | `Strikes`: `s = default` when it is spoken of, called off, or wasn't watched from the start; `AirClear` |
| `_sorties` (8), `_sortieMen` (8 x 4) | a call's Serial, aircraft Numbers | `Scatter`: all home, one lost, one flies another line; the oldest is written over |
| `_named` (8), `_farBorn` | a Rocket bug's `Born`, never used again | the oldest is written over |
| `_ask` and what was said of it | the request's Number, which grows | `Asks`: another Number. Not by zooming, or he would be heard a third time |
| `_callsNow`, `_wrecksNow`, `_askOne` | a copy | written before each use |
| `_things`, `_cues`, `_said` | C3's, as its report says | the same lines; an aircraft is in them as its Number below nought |

## Cost, by reading
Zoomed out: nothing. Zoomed in, four times a second: the aircraft (64), calls (16) and bays once; for each strike under way the bugs in the list (4,096 at most). Each happening: one `switch`; a burst of an aircraft's looks at 16 strikes. Nothing is made each tick or frame.

## Checked
Release build: 0 errors, the 18 old warnings. The number check names the same 266 old faults, none about comments, and reads the new numbers. The save check names its one old fault (`s_postsFull`). A script compared the words with `soldier-lines.md`:
255 of 255 the same, and every condition in the file is one the code knows. **Not run:** tests and the game. Nobody has seen any of this.

## For DEV_NOTES
Four lines, in this pull request: what `CommentAir.cs` reads, how to tell a burst's dead, wrecks online, and the view through an aircraft's gun.
