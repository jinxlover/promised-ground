# v0.3.10 comments, lines (issue 86, C1)

What the soldiers say, and every number for it. **Nothing speaks yet:** nobody reads these until **bubble** (C2) and **talk** (C3). The game plays and looks as before.
Plan: `docs/v0310/21-comments-plan.md` sections 4 and 6. The words: `docs/v0310/soldier-lines.md`.

## What is in
| File | What |
|---|---|
| `data/comments.json` (new) | 43 situations, 255 lines word for word, 18 empty slots, 14 lines marked rare. The four NEW ones are in |
| `src/Dirtside/Play/CommentLines.cs` (new) | Reads it once. Fills in directions and bug names then, so no text is made while playing |
| `src/Dirtside.Sim/War/PlanetLook.Comments.cs` (new) | The 64 numbers of `planet.json` `look.comments`, each checked against its range when read |
| `data/battle/settings.json` | Planet page, group "Comments": a line for each of the 64 |

- **A missing or broken file:** nobody speaks, one note in the log. A line that can't be read, is over five words or asks for something the game doesn't know is left out and noted. The others stay.
- **An empty slot** (or any text with `[LINE SLOT` in it) is left out without a note. To fill one, write its `say`.
- **No number is an off switch.** The lowest ends: `most`, `mostDirect`, `inWindow`, `windowFight` and `offers` 1, `near` 30 m, chances 10 % (a small kill 1 %). `near` ends at 120 and `far` begins at 130, so `far` is always above.
- The ends in the code and the ends of the sliders are the same. Change both, or a slider could stop the next load.

## For the next tracks
- `CommentLines.Now.Of(Talk.Reload).Lines`; `line.Fits(man)`, `line.When`, `line.Text(way, bug)`, `line.Words`, `line.Answers`. **Ask for `Now` once when the part is made,** so the file isn't read in a fight.
- The numbers: the war's own data, `Look.Comments`. `Shows(words)` is how long a bubble stays, `Share(width)` how much is faded in, `Kept` how many are held for importance 1 (never all of them, also when a slider says so). Use `Kept`, not `KeepFirst`.
- `TalkWhen` holds the 108 things a line can ask for. **One the code can't answer counts as not true,** so the line stays unsaid.
- `HasWay`, `HasBug`: only for a bug our side sees. `BugOf(kind name)` is -1 for every bug not named in situation 12; ask once for each kind and keep it.
- `line.Id` runs from 0 to `Count` - 1: an array by it is enough for "when was this last said".
- Importance is 0 for A2 (class Ask) and for answers, which take that of the line they answer.
- `line.AfterDeath` is set for one slot only, the badly hurt man's message. Other slots keep quiet near a death.

## Report lines (shared files)
- `War/PlanetLook.cs`: the hook at the end of the record, and `comments` in the check that each block is there.
- `planet.json`, `settings.json`: one line each, beside "hero" and "Close-up look".
- `tools/release_needs.txt`: `data/comments.json`.
- `tools/publish_itch.py`: `comments.json` in the list of data files it copies. Not in the plan, but without it the packing would stop: the file is needed and never copied.
- `View.cs`, `WarView.cs`, `Orders.cs`, `Wire.cs`, `Labels.cs`: not touched. Nothing is sent online.

**Saves:** nothing new is saved. An older save takes these numbers from today's `planet.json`.

**Checked:** Release build, 0 errors, 18 warnings, as on main. The number check names the same count, 266 old faults, none of them about comments. The save check names its one old fault (`s_postsFull`).
A script compared the words with `soldier-lines.md`: 255 of 255 the same, in order; every key is one the code knows.
**Not run:** tests and the game, as the rules say. So nobody has yet seen the file read by the game, nor the missing file doing no harm: that is by reading the code. The one crash check has the missing file on its list.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `CommentLines._talks`, each line's `Texts`, `When`, `Answers` | situation and line, read once from the file | never: no slot of a body, squad or building is in them, and nothing changes them after reading |

## For DEV_NOTES
- **A new data file outside `data/battle`** needs two lines: `tools/release_needs.txt`, and the `DATA` list in `tools/publish_itch.py`, or it is never copied into the release.
- **A range checked when a file is read must hold the slider's ends** (`settings.json`): a war is loaded with the player's changed numbers, so a slider that goes further would stop the load.
- `JsonElement.TryGetProperty("name")` gives a new build warning; write `"name"u8`.
