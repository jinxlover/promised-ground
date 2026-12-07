# v0.1.1b track: foxholes (tutorial notes 33 and 9)

## Status
Done. Branch track/v011b-foxholes. Builds with no new warnings. No View.cs change.

## Note 33: men standing round the rim of the Engineers' foxhole by the ship
Why it happened (two causes):
- A squad or team that stopped within selfCare.reach (8 m) of any trench never dug in ("a trench this near: step into it"), even when that
  trench was full. The Engineers' 3 m foxholes by the ship are full with their own men, so the next team or squad sent near the ship got one
  place or none; the rest went to "the nearest free ground off the lip" (the trenches track's rule) and stayed there for good.
- The places in a trench were counted out from where the squad met it, 1.6 m apart, and the ones past an end were lost: a 3 m foxhole
  often gave one place, not two; a 6 m one three, not four.

Fix:
- A trench's places are now its own: as many as fit 1.6 m apart, centred on it (3 m: 2, 12.5 m: 8, 17 m: 11), taken nearest first (`TrenchPlaces`).
- A settled squad (holding where sent, digIn.after seconds, not forced, no bugs near) with men whose posts are off a dry trench floor but
  within selfCare.reach of one of our dug lines: each takes a free place in a dug line near him if one is free; the rest dig new pits end to
  end on from the line's nearer end (then the other end), along the line, two men to a pit, facing the squad's front. If both ends are blocked
  or too far off, they dig a row of their own across the front, joined to the line. So the foxhole or trench grows by as much as they need
  (`Lengthen`, `FreePlace`, `Beside` in BattleSim.War.DigIn.cs). Pits dug on from two ends are never merged into one wrong line.
- Unchanged: a squad in the open with no trench near digs its own row as before; men told alone, forced moves and Engineers at work never dig.

## Note 9: Engineers can't be seen in their foxholes
A trench floor is 1.7 m down, so a man standing in it showed only the top of his helmet. The picture now draws a living man the rules put in
a trench or foxhole (Where 1) on a step: his feet war.json `digIn.step` (1.25 m) below the highest ground round him (rim or heap), so head
and shoulders show over it from the tutorial camera. Eased in and out, looked for every fourth tick. Picture only (src/Dirtside/Crowd/CrowdPart.cs `FireStep`).
Settings line: War > Digging in > "Men in a trench stand below its rim by (m)" (0: on the floor).

## Files outside sim trench/foxhole/cover
- src/Dirtside/Crowd/CrowdPart.cs: the step (one method, two slot fields, one number read per frame).
- src/Dirtside.Sim/War/Build5Data.cs: `DigInData.Step`. data/battle/war.json digIn `step`; data/battle/settings.json its line.

## Checks (tests/Dirtside.Sim.Tests/V011bFoxholeTests.cs, about 10 s)
1. A 3 m foxhole has two places (17 m: 11, 12.5 m: 8). Broken on purpose (one place a line): failed.
2. Eleven sent beside a dug 3 m foxhole: all 11 end on a dug floor. Broken on purpose (no lengthening): 2 in, failed.
3. A second squad sent beside the first squad's dug-in foxholes: every man in a dug place. Broken on purpose: 7 of 11 in, 2 on the rim, failed.
4. digIn.step is read from war.json and the settings can change it. Broken on purpose (key renamed): failed.
Also passing: V011TrenchTests (4), B5BuildersTests, the text and settings contract tests.

## Please try this in the game
- The tutorial: the Engineers in their foxholes by the ship show head and shoulders.
- Send a rifle squad next to the Engineers' foxholes: within about a minute the men are in pits dug on from the foxholes' end, none stand round the rim.

## Review (6 Dec 2026)
Both notes are fixed as described (note 9's click and panel half belongs to the tutorial track). Found and fixed:
- **Direct control in a trench:** the man was drawn on the step, but the eye stayed on the trench floor, so the camera sat inside his own raised chest. The eye now rises with him, eased
  (`Stepped` in src/Dirtside/Play/DirectPart.cs). The rim sum is one shared helper, `CrowdPart.StepUp`. This also fits the rules: a man in a trench already shoots from rim height.
- **Lying men floated:** a man asleep from gas, crawling, wounded or carried in a trench was raised onto the step too. They stay on the floor now.
- A misplaced doc comment on the crowd slot (Step had taken Climb's summary) moved back.
- Tried and dropped: limiting the lengthening to men in the open. The spoil heap counts as low cover, so the men round the rim are "in cover", and the fix broke (check 2 failed).
- Check added: tests/Dirtside.Tests/V011bStepTests.cs (the step sum; failed when broken on purpose). Passing: V011bFoxholeTests, V011TrenchTests, DirectTests, HeldViewTests.
- No View.cs change. Build: no new warnings.
- For the owner, too: if the men round the rim turn out to be grey workers, not Engineers or riflemen, tell us: this fix moves only squads and Engineer teams.
- Also try: take a man in a trench under direct control (first person): the view should sit at the rim, his body below it.
