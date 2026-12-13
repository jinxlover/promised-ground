# v0.3.9 contract two (issue 36)

The shared ground for the second half of v0.3.9 (think, households, medics, motions, signs, temper), so that online changes once. Plan: `docs/v039/40-owner-notes.md` N2.
**Nothing is filled: every hook is an empty partial method, and no rule sets or reads a new field. The game plays as before it.**

## What each track gets
| Track | What is there for it |
|---|---|
| think (N3) | `ThoughtNow` and `ICommanded.CopyThought` (hook `ThoughtOf`); `Because`, a `Why` code, on `Body`, `Squad` and `Household`. The choice words are the ones the game has (`Choice`, `Why`): append to them |
| households (N4) | `Household.Because` |
| medics (N5) | `GroupKind.Medics`, `Trade.Medics`, `Made.MedicTeam`; order `Tend` (hook `TendOrder`); `BodyMarks` (limping, bandaged, calls a medic, dragged, on a stretcher, arm up) with `Helper`, `Helper2`; `StretcherView` and `CopyStretchers` (hook `StretchersOut`); acts Bandage to CallMedic; four job words |
| motions (N6) | acts DropIn and Vault, and every act above for its clips. Turning, backing, limping and low throws need no act: the picture has the facing, the speed, the marks and the pose |
| signs (N7) | `GroupInfo.Status` (`SquadStatus`, hook `SquadWord`); acts Signal to LeanRight. The job marker needs no field: `BodyView.Role` says it |
| temper (N8) | `Rank` and `Temper` on `Body`; rank in `BodyView`, both on the card (`ManInfo`); job word Flanking |

The hooks are in `Battle/BattleSim.V039b.cs`. A track never edits that file.

## Report lines (View, WarView, Orders)
- `View.cs`: `Act` Bandage to LeanRight (18), `BodyJob` Bandaging to Flanking (5), `BodyMarks`; `BodyView.Marks`, `Helper`, `Helper2`, `Rank`.
- `Orders.cs`: `OrderKind.Tend`, `GroupKind.Medics`, `SquadStatus`, `GroupInfo.Status`, `ManInfo.Rank`, `Temper`, `Marks`, `ThoughtNow`, `ICommanded.CopyThought`.
- `WarView.cs`: `Made.MedicTeam`, `StretcherView`, `IWar.CopyStretchers`.

## Online
Protocol 7 to 8 in the game (`Wire.Protocol`) and the lobby (`server/src/common.ts`); `docs/ONLINE.md` section 15, written first. Its headline number had stayed at 6 and is right again.
**The lobby was not deployed: that belongs to the release.** Nobody raises the number again for v0.3.9.
- A thought is sent only when somebody looks at that body (ask 25), and only about the guest's own.
- A bug guest never gets our squads' status word, and gets a stretcher only where it watches.

## Choices made
- No war.json row makes a Medic team: a row would show a button that does nothing. The medics track adds it with its icon; that needs no protocol change.
- A limp is a mark, not an act, so a man can limp while he walks, carries or backs away.
- An act with no clip plays the nearest one there is (`CrowdKind.cs`), so a track can set one before its clip comes.
- `Household.Because` is not set back when a household is raised again: the think track writes it with each choice.

**Saves:** wars saved in v0.3.8 or older can't be opened: the Medic team took a new place in the list of things the ship makes, so the game says the save is from another version. (Corrected at the release; this line said older ones load. The fields added here would only have started empty.)
**Checked:** Release build, 0 errors, 18 warnings, as on main. No tests and no game runs (the one crash check comes at issue 43). The server's change is one number; it was not type checked.
**Cost a tick:** four plain copies a body shown; nothing allocated.
