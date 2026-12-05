# Saving: what a builder has to do

**Almost nothing.** Every field of the war is found and saved by itself: numbers, enums, structs, classes, arrays, `List`, `Dictionary`, `HashSet`, `Queue`, `Stack`, text. Write your part as you like, hang it into `BattleSim` or `WarState`, done.

Then run one test, 1 second: `dotnet test tests/Dirtside.Sim.Tests --filter EverythingIsSavedOrMarked`. If something can't be saved it says which field and what to do.

## The five rules
1. **What remembers what happened is a field of the war.** Never `static`, never inside a lambda, never in the window.
2. **Scratch and things made again get a mark** with the reason: `[Made("made from the seed")] private float[] _heights;`. Delegates, threads and locks need it, large caches should have it.
   **The trap:** a cache may only be `[Made]` if making it again gives exactly the same, whenever that happens. A map of ways worked out before a wall fell is history, not a cache: leave it unmarked and it is saved.
   If it must be made again after loading, not just when needed: `class X : ILoaded { void ILoaded.Loaded() {...} }`.
3. **Don't walk a `Dictionary` or `HashSet` where the order matters.** After loading it may be another.
4. **Thousands of large pieces** (ground pages): `class Page : SlowPage`, and call `page.Touch()` before you change one. They are then not copied at the moment of saving but written a little later. Forget `Touch` and `AWarThatGoesOnWhileItIsWrittenIsSavedAsItWas` fails. Pages hold only numbers and arrays of numbers, and are changed by one thread.
5. **A large array that is mostly like another one** that is `[Made]`: `[Against("_base")]` saves only the differences.

## So that older saves still open (once the user has a build)
Until 1.0 the owner lets saves break (5 Dec 2026): Build 3 renamed Nitre to Coal, so Build 2 saves are refused. New state must still be saved or marked.

| You | Then |
|---|---|
| Add a field, class or part | Nothing. In old saves it starts as your constructor leaves it |
| Add a number to a struct whose start isn't 0 | `[Starts(-1)]` |
| Add a kind of goods, a choice | At the **end** of the enum. Arrays with a place for each: `[Grows]` |
| Add a building, body, recipe, research, ore to the data files | At the **end** of its list |
| No longer need a plain number | `[Dropped("OldName")]` on its class |
| Rename, change the type, move a word of an enum, remove a class | Old saves are refused, in plain words. Fine before a release, think twice after |
| Change how the planet is made, or how many places for bodies there are | The same |

Numbers of the data files aren't in the save, only what the player changed on F1. So a better balance reaches old wars too. Those marked `"acts": "new"` stay as they were when the war began; **every number that sets the size of an array must be one of those.**

## The window
A field of an `IPlayPart` that belongs to the war (groups on number keys, saved views): `[Kept]`. It goes in as JSON; what doesn't fit is ignored.

## Where things are
| | |
|---|---|
| `src/Dirtside.Sim/Save/Marks.cs` | The marks, and a list of those for code from before saving. A line there for something that is gone fails the test: delete the line |
| `Shapes.cs`, `Streams.cs`, `SavedState.cs` | How any object graph is written, read, compared |
| `WarSave.cs` | The file: head (name, picture, seed, setup, changed numbers), shapes of everything, everything |
| `src/Dirtside/Play/Saves*.cs` | Files, names, the ring of five, the pages of the menu |

**Hunting:** `a.DiffersFrom(b)` names the first fields in which two wars differ (`._b[812].Nerve: 3 / 4`). Good for every "same on all threads" bug, not only for saves. `Dirtside.Tool save --bench` measures everything; `--look FILE` says what a save is and whether this game opens it.
