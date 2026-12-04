# ENGINE

**Decided by the user, 4 December 2026:** BRUTAL (C#, .NET 10, Vulkan 1.3), starting from WinterLine's renderer. This replaces the earlier advice of Unreal with Rust.

**Why it is right now:** the argument against BRUTAL was that it has no renderer. WinterLine is one: marched smoke and fire that cast shadows, shadows, anti-flicker, craters, trenches, ragdolls, sound, and headless pictures.

**The rules are C# too, in the same program.** Measured on this PC, same test, 20 steps a second (50 ms available):

| | C# | Rust |
|---|---|---|
| 10,000 bodies + 400 thinkers | 8.2 ms | 8 ms |
| 50,000 bodies + 800 thinkers | **14.1 ms** | 15 ms |

No difference worth a second language. The price: the simulation must not allocate in its steps, or the collector will make it stutter.

**Shape**
- `src/Dirtside.Sim`: rules, no packages. `src/Dirtside`: picture and sound. They meet in `View.cs`.
- Everything seen comes from `ISimView`, so the film, a test and a game are the same thing.
- `Dirtside.exe --live ...` runs any simulation offscreen (`Live/LiveRun.cs`). Parts of the picture are `ILivePart` classes, found by themselves.

**First number (4 December):** 4,700 stand-in bodies simulated in 0.7 ms a step, and the ground alone drawn at 123 fps. Bodies are not drawn yet.

**Before any release:** BRUTAL's licence wants its logo before play and its notices included.
