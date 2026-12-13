# v0.3.9 fixes: the picture and the labels

Branch `upstairs/v039-fix-picture`. Built: 0 errors, the same 18 warnings. Traced by reading only; **nothing has been seen in the running game.**

## Fixed
- **The stretcher glides.** The rules' list now only says which stretchers are out. Each frame the stretcher stands midway between its two bearers as they are drawn, faces the front one, and has the height of the man on it. Offline and online alike, with no change to what is sent. If a bearer is out of sight, the list's place is used, eased from one to the next. Nothing is allocated per frame. (`StretcherDraw.cs`, `CarryNow` in `CrowdRiding.cs`)
- **Medic numbers are back under War.** "Medics and the hospital", "Medics at work" and "Lost limbs" have `"oneTab": true`. All other v0.3.9 groups were compared with v0.3.8: none moved.
- **Old saves:** the patch notes say wars from v0.3.8 or older can't be opened; `v039-contract2.md` is corrected.

## Overlaps found and fixed
All go through `Labels`, the one shared layout.
- **F12 thoughts** were drawn at once, so signs, the help line and health bars came on top. They are now a label, first in the order; the others make room. With no free place at all, they are not drawn.
- **Six squads:** with Alt, a squad's health bar could lie under the next squad's plate. Labels now keep off the bars.
- **60-man group:** callers for a medic who lie close together share one plate. The thin lines from moved labels are drawn before the plates, so none crosses another label's words.
- **Map signs:** the number key lay on the "!" of a squad low on ammunition. The key, the C, the "!", flags and stock lines now count as part of the sign, for other signs and for labels. A squad and a Medic team marching together no longer lie on each other.
- **Labels now also keep off:** the badge by the pointer and its words, a sign's hover words, words written on the land, the "!" over buildings, the calls bar, the Squads tab and the Following line.

## Looked at and left
- Status words are lines in the squad's own plate; rank marks are bars worn on the man. Neither can overlap by itself.
- Rings of men who stand nearer than 1.1 m still cross: they are at the men's feet, and moving them would lie about where a man stands.
- With no room near its men, a squad's plate is not drawn, as before.

## For whoever owns `BattleSim.War.Rescue.cs`
`BedLift` takes the man's height from the walking ground (`Walk`), but the picture adds it to the drawn ground, which has the trench cut in. Over an open trench the man, and now the stretcher with him, would dip by the trench's depth. `_g.Drawn` in place of `_g.Walk` for his own place would cure it.

`View.cs`, `WarView.cs`, the rules, the protocol and saves: not touched.
