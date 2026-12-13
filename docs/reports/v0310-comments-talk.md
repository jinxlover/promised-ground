# v0.3.10 comments, talk (issue 88, C3)

Our men speak: situations 1 to 36, and every limit in one place. Plan: `docs/v0310/21-comments-plan.md` sections 2, 5 and 8. **Only zoomed in, only what our side sees, never for the bug player.**

## What is in
| File | What |
|---|---|
| `Play/CommentPart.cs` (new) | When, how often, who first, which line. **All limits are here and nowhere else:** `Allows`, `May`, `Pick`, `Say` |
| `Play/CommentPart.Happens.cs` (new) | What just happened: the rules' list of happenings, and what changed on each man and squad since the last look |
| `Play/CommentPart.Says.cs` (new) | Who could say something true about it, and whether a line's own conditions hold |
| `Play/CommentWatch.cs` (new) | Who is in view, his squad, and the bugs we see, sorted into 4 m squares |
| `look.comments`, 16 more numbers | What the lines' conditions mean: near, many, far, badly hurt, dark... Each with its settings line |

- **Zoomed out** (140 m across or more): one comparison a frame. Also nothing on the map, above 2x, with the interface hidden, after the war is over, or when you play the bugs.
- **Zoomed in:** four looks a second. Up to eight who have something true to say are offered for room; the first that fits speaks. What finds no room in half a second is dropped.
- **Nothing hidden is given away.** Bugs are counted from the list of bodies only. Every happening the bugs had a part in is asked `IWar.Hides` first. A pod is called only where `WatchedAt` is true for the place it flies over now. A bug a man only hears is never named.
- **Online** nothing is sent. One man at a look is asked what he has in mind (two questions, so 8 a second at most), and only the answer of the next look is believed.

## Choices the plan left open
- **Falling back** is read from the squad's own word ("Falling back", "Breaking away"). The job `PullingBack`, named in the plan, means pulling a wounded man along.
- **The line last said** for a situation is used again only when no other fits, and after twice the wait. Barred for good, "Charge is set. Back!" could have been said once in a war.
- **An order** to hold or to shoot gets no words: every line there is about going or digging. Orders within 3 s of each other count as one.
- **A bar earned and nightfall** stay sayable for a while, as they stay true. Held to half a second, the quiet after a fight would always have swallowed them.
- **A squad's memory of limits** is let go when its number is used again, or after 8 s zoomed out. The man's own wait, the same words, and the limits of the whole screen always stay.
- "I'm stuck in this." needs a man in glue who hardly moves: the rules have no "slowed by glue" to read.
- Gun crews: howitzers and mortars. Sky guns and Gun nests have no such round of work to read, so they are silent.

## For air comments (C4)
A new file, `partial class CommentPart`, with the `Air...` hooks at the end of `CommentPart.cs`. It only adds cues: `About(talk, k)`, fill in `True` (and `X`, `Z`), then `Want` (a man in view) or `Want(q, k)` (a craft: `Who` below 0, `Man` -1, and `Squad`, `Head`, `Is`). `Near` finds
the nearest men. Things that happen: `Thinks`, with a case in `FromThings`. The class Ask is already in the limits: only the half second between two holds it, and it may take the place of a Fight or Quiet bubble. Lines use conditions by `True` or `AirHolds`.
**Not done here, as it needs `AskNow`:** saying a request once more after 12 s, and never a third time.

## Report lines (shared files)
- `PlayApp.cs`: one entry in `Watching`. `PlanetLook.Comments.cs`, `planet.json`, `settings.json`: the 16 numbers, at the end of C1's.
- `Labels.cs`, `Overhead.cs`, `View.cs`, `WarView.cs`, `Orders.cs`, `Wire.cs`: not touched. Nothing is saved or sent. The protocol stays 9.

**Checked:** Release build, 0 errors, 18 warnings, as on main. The number check names the same 266 old faults, none about comments, and reads the new numbers. The save check names its one old fault (`s_postsFull`).
**Not run:** tests and the game. Nobody has seen a man speak yet. Only play shows whether twelve a minute is too many, and whether the words fit the moment.
**Cost, by reading:** one walk over the bodies four times a second; each man looks only at the squares round him; fixed lists (512 men, 4,096 bugs, 64 happenings, 32 who could speak). Nothing is made each frame.

## Every new array, and the line that clears it
All belong to the window's part, made anew with each battle or loaded save. A man is kept by `Born`, which is never used again.

| What | Kept by | Cleared by |
|---|---|---|
| `Men`, `Was` (512) | this look and the last, names a man by `Born` | `Add` writes the place whole (`m = default`); what is kept is copied by `Born` in `Take`. Gone from view: not copied. `Clear` |
| `_byBorn`, `_wasBorn`, `_byId` | tables over those | `Take`, each look; `Clear` |
| `Squads` (530) | squad number; labourers; gun; the rest | `Listed`: the number is new, gone, or another kind or team now. `Crews`: a gun's place used again. `Kept`: nobody of it was in view at the last look. `Clear` |
| `_guns` (16) | gun building's Number | `Crews`: not there at the last look; `Clear` |
| `_cell`, `_next`, `Bug...`, `Big`, `_dead`, `_bigHad`, `Gone` | this look | `Take`, each look |
| `_things` (64) | a happening, names a man by `Born` | `Late`: half a second old; `Spend`: said; `Stop` |
| `_cues`, `_offers` (32) | this look, this frame | end of `Look`; next `Draw`; `Stop` |
| `_live` (16) | who speaks, by `Born` | `Speaking`, each frame; `Stop` |
| `_said` (256) | a ring: who, squad, what, when | the oldest goes; `Forget(squad)` takes a used-again squad out |
| `_deaths` (32) | a ring: where and when | the oldest goes; too old counts for nothing |
| `_talkAt`, `_lastLine`, `_lineAt` | situation, line | never: no slot of anything |
| `_manSaid`, `_squadSaid` | this look's men and squads | `Limits`, each look before use |
| `_asked`, `_mind` | one man, by `Born` | `FromAnswer`, `Forget`; the next man asked; `Stop` |
| `_rounds`, `_lights` | a copy | written whole before use |

## For DEV_NOTES
- **`BodyJob.PullingBack` is a man pulling a wounded mate, not a squad falling back.** That is `GroupInfo.Doing` "Falling back" or "Breaking away". The window reads some of those words (`HoverLabel`, `CommentPart`): who renames one must look for it there.
- **`Act.Throw` is a grenade, a smoke tin and a charge alike.** Only his thought (`Choice.Drop` or `Grenade`) tells them apart.
- **A man's `PartsLost` bit 0 is his rifle,** bits 1 to 4 his arms and legs. A Hit's What on a man may be 1 to 5, not only 255.
- **In direct control `c.At` stays where the commander looked.** Take the driven man's own place.
- **A death names nobody; the Hit just before it in the list does.** Ask `Hides` about the death too, or a shell that kills in the dark tells.
