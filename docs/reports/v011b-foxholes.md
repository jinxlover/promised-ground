# v0.1.1b track: foxholes (tutorial notes 33 and 9)

## Status
Started. Worktree E:/Dirtside-data/wt/v011b-foxholes, branch track/v011b-foxholes.

## Note 33: men standing round the rim of the Engineers' foxhole
Causes found (in progress):
- A squad that stops within selfCare.reach (8 m) of any trench never digs in ("a trench this near: step into it"), even when that trench is full.
  The Engineers' 3 m foxholes by the ship are full with their own men, so the next team or squad sent near the ship gets one or no place,
  the rest go to "the nearest free ground off the lip" and stay there for good.
- TrenchPosts walked out from where the squad met the line in 1.6 m steps and dropped steps past the ends, so a 3 m foxhole often gave one place, not two.

## Note 9: Engineers can't be seen in their foxholes
In progress.
