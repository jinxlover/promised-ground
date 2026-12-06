# Build 5 (v0.1): what to try

One short line per thing to try, by the number of your Build 5 list. **Start a new war: Build 4 saves won't open.** The game says **v0.1** in the main menu. Keys: `docs/CONTROLS.md` 1d. No agent has played this build: every line is something only the real game can show.

**Waiting on your yes (art):** the planet look, the truck, the Sower, the Plough, the gothic buildings and their ruins, the first-person arms and legs, and the new sounds. Until the lead merges each one after your yes, the game shows stand-ins: in first person, the man's own body stands in for the new arms and legs. Lines marked *(after the art)* need that. The first-person code (no streaks, no grey boxes, sights, recoil, slide, legs), the Engineers' new back kit in plain boxes, the short folding shovel and your kept sounds are in the game now.

**Not in yet (still owed):** men in a formation stop beside a bunker but don't go in by themselves (right-click its door still puts a squad in); first-person arms and legs exist for the rifleman only, and the launcher's tube isn't in your hands; the far volcano smoke isn't a standing column; the Sower fires silently until its new sounds get your yes.

## 1. Blood and bug juice
1. A big fight on open ground: red and purple pools form, run downhill, stop, and leave a dark soaked patch and a stain that dries over the next minutes.
2. Look close at bug juice: purple, metallic, shimmering, running and still. Where red and purple meet: streaks, not mud.
3. A fight in front of a trench: it fills from where they fall, along the floor to the low end, then up. At 0.5 m the trench reads as flooded, and men there lose its cover.
4. Kill a Truck bug on a slope: a stream.
5. Fight beside a river: a short red or purple plume where it runs in.
6. Walk men through bug juice and then through blood: juice slows them more.
7. Fight where none of your men can see, then walk there: the stains show once you look, and stay as you last saw them.
8. Frame rate in the biggest fight you can make, close to the ground.

## 2. Poses
9. Order a squad into open ground and watch a minute: each man stands, kneels or lies, and stays that way. A new order: some change.
10. In a trench they stand at the parapet as before. Lying men are harder to hit and aim a little better (tactics.json "poses").

## 3 and 34. Engineers' reach and far jobs
11. Park Engineers, then place a building far across the map with nothing selected: the nearest idle team walks there. Parked teams never wander off to far jobs by themselves.
12. Select Engineers and hover an outline or a hurt building: a hammer. Right-click: they go, however far.
13. Move a team into an area: once there and idle, it builds what is near.

## 4. The command panel
14. Click Engineers: the panel bottom right, header only the name ("Engineers #2"), Move, Attack move, Stop, Hold, Build. No Back button: click off to close it.
15. Press Build: the menu opens **above** the panel. A Plough: only trench line and earth bank. A worker: trench line, bank and Deconstruct.
16. A rifle squad: Trench (or B) puts a trench line in hand; their engineer digs it with his mates.

## 5. First person *(works now with his own body standing in; the new arms and legs after the art)*
17. Blow up a squad with bugs near, then look at the bodies from first person and from above: no long dark streaks.
18. T into a man: no grey boxes; the side panels, map and build bar are gone. T back to commanding brings them back.
19. Hip fire; hold right to aim down the sights; walk, sprint (Shift), slide (C while sprinting), reload (R). Tight? Does the aim climb and come back? Too much bob?
20. Look down: his legs and body move with walking, running, crouching, lying and sliding.
21. Press against a trench wall: the rifle never cuts into it. Kill a bug: a red mark and a click.

## 6. Diggers spread out
22. Draw a 40-60 m trench near three or four Engineer teams: each takes its own 10 m stretch, men about 2 m apart, and the trench ends up whole about 4 times as fast.
23. Give a long trench to the workers: two gangs of four on two stretches.

## 7. The truck *(the model after the art)*
24. Order a squad into a truck: they walk round to the back, climb in one by one and sit on the benches facing each other.
25. Hurt a truck below half: the damaged model (the stand-in only darkens). Let it die: a burnt wreck stays, the riders are thrown out, and a new truck can be made at once.
26. The tarp takes your colour scheme's coat colour (dark grey in the standard scheme).

## 8. Gothic buildings and ruins *(after the art)*
27. Build one of each: each rises inside its scaffold. Zoom from highest to closest: no bad popping.
28. Shell one to a ruin: its own ruin crumbles and sinks over about two minutes, and the ground stays burnt. Deconstruct one: it goes with no ruin.
29. Zoom in on a bunker: the roof lifts off and the men show; from afar orange pips.
30. Does anything read as a church, or as somebody else's army?

## 9. Placing like Factorio
31. Pick a supply depot and sweep it over open ground, ore, the water's edge, steep ground and other buildings. Is the ghost beautiful, the reason clear, the blocker outlined in red?
32. R and Shift+R turn it. Hold left and drag: a row of supply depots; the red ones are skipped.
33. With too little iron, place a building: an amber ghost with a flashing "!". Hover: what is short. Bring iron: Engineers go, and only then is it paid.
34. A locked building shows grey with "Needs research: ...".
35. Draw a trench: its ghost shows the spoil on the base side.

## 10 and 16. Words
36. Everywhere you read "inserter", "Deconstruct" and "Supply depot", never "arm" or bare "Depot".

## 11. Smart Deconstruct
37. Press U, drag from a belt over belts and a pole: only belts get red crosses. Drag from empty ground: everything of ours (never the ship). Click a marked thing: unmarked. Workers come and take it down; part of the price comes back.
38. Deconstruct a wreck: workers clear it and some iron comes back.

## 12. The Engineers' kit *(plain boxes now)*
39. Zoom in on an Engineer team from the side and behind: a folding shovel, a pick, sandbags, cutters; nothing above the head. Anyone digging uses the short folding shovel, on bent knees.

## 13. Icons on their units
40. Zoom far out and drive a truck fast: its sign stays on it. A loaded truck shows one sign, its squad's.

## 14. Fog of war
41. Send a squad toward the Hive: burrows and bug buildings appear only once your men are near. Pull back: they stay as you saw them.
42. At the edge of your sight: no blood, flashes, dragged corpses or new paths where nobody of yours is.

## 15. The commander's base line
43. In a war, select all squads and Engineers at the ship, Ctrl+U, Defend: outlines all round the base, the threatened side first. Then support lines, communication trenches, a reserve trench.
44. After an attack from one side: more squads there? If it breaks, the men drop back and the reserve hits back a few seconds later.
45. Build near the edge: a new base line is planned further out, the old one kept behind.
46. Ctrl+U Advance with 8 squads: 2 stay home on the base line. Check iron: nothing is spent.

## 17. The tutorial teaches ammunition
47. Play the tutorial: does it explain the supply depot near the troops, how ammunition moves, that guns are never a supply item, and how to read "minutes of fighting left" and "Keep it filled"? Plain enough?

## 18. Sounds *(your kept takes now; the new sounds after the listening board)*
48. Fire, blasts, bug deaths, digging, the alarm, trucks and the Ox: each is one of the takes you kept.
49. A pump, an electric mine and a belt make no sound.
50. On the listening board: the new Sower, Plough, tunnel heave and bug-building sounds. Until you say yes they are silent in the game.

## 19. Influence
51. Sweep a supply depot away from the ship: past about 200 m it turns red with "This area is outside your influence, build more buildings nearby to expand influence", and the edge line shows. A trench, bunker or pole there is allowed.
52. Build a supply depot near the edge: once finished, the edge on that side is much further out.

## 20. The Sower
53. Research Artillery, then Rocketry. Make a Sower at the gun works (3 idle workers). Send it near a big crowd: it turns to face them, puts its legs down, ripples 16 rockets, then drives off.
54. Select it, press G and drag a line along a column of bugs: the salvo walks down the line.
55. T into it: put the oval on a crowd, Space for the legs, hold left, drag the cursor while it fires. T again for the chase view. Is it fun? Louder, slower, more rockets, wider?
56. Stand a squad close behind it, and fire near your own trench: is the danger clear (red oval, red wedge)? Fires burn our men too.
57. Fire it empty and park it at a supply depot or repair depot with rockets: it reloads. The ship gives none.
58. Set an ammunition works to "Rockets": rockets on the top strip, then in the ship, then in your supply depots.
59. Hand a Sower to the commander (Ctrl+U, Defend): it parks behind the reserve and fires only at bugs your men have seen well beyond the base line, never near our own.

## 22. Research tree
60. Press I: the whole tree fits the screen. Type "inserter" in Find: Automation lights up. Enter jumps to it; Esc clears, Esc again closes.

## 23. No yard box
61. The build menu has no yard box. Inserters fill and empty a supply depot, the works or the ship.

## 24 and 31. Single men, Ctrl+number, follow
62. Click one rifleman: only he has a circle, and his card shows above the panel.
63. Box 3 men of one squad and 2 of another, press Ctrl+1: a new squad of 5. Press 1: it comes back.
64. Click a squad's card or map icon: the whole squad.
65. Pick 14 riflemen and 2 Engineers, Ctrl+2: a joined squad and an Engineers squad, both on 2. Men in a bunker: "Get them out first".
66. Double-click a man or a card: the camera follows. Pan or Esc: it stops. Ctrl+click a gunner: every gunner on screen.

## 21 and 25. Squads grow only through medics and hospitals
67. No "Fill a squad" anywhere. A new squad at the ship needs 11 idle workers (the button says how many are idle).
68. Fight until men fall: some get up after a bandage; others stay down. With no hospital the ship says "No hospital: N wounded bleeding"; about 10 minutes later they die.
69. Build a hospital: medics carry them in when it is quiet, and two minutes later they walk back to their squad.
70. Let a whole squad die while one of its men is in the hospital: he comes out as a worker.

## 26. Self-care
71. Drop our own mortar near your men: they step away. Press H first: they stay.
72. Put a squad in front of a firing machine gun of ours: they step aside.
73. Let a squad be overrun: it falls back with an alert and holds there.

## 27-29. Formations and dragging
74. Drag a Ring from a trench outwards: "Ring N m" follows the mouse (start is the middle), and men near the trench get into it.
75. Join three squads (J) and drag 80 m in Line and in Loose: one line, the whole length.
76. Double right-click a squad across a burning patch: orange ghosts, they run straight through, then take cover. Broken men still run, and have no white circle.

## 30. No jitter in direct control
77. Hand squads to the commander, then drive a man with T and fire a lot: the other squads stay put.

## 32. The planet *(after the look art)*
78. From the highest camera: fungus in the valleys, ash on high ground, an ember-red sky, black-glass water. Can you tell soldier and bug apart on both?
79. Shell a fungal field: char and ash that stays. Fly to a far volcanic district: thin dull-red cracks, never near a start.
80. Spores and embers near the camera; spires in the woods. Frame rate in the wide view against Build 4.

## 33. Digging in on arrival
81. Move a rifle squad to open ground and wait: after a few seconds the men scrape foxholes in pairs. Leave them three minutes: a trench joins them.

## 35. The Plough *(the model after the art)*
82. Make a Plough (2 idle workers) and draw a trench behind the base: the arm reaches, the scoop bites and a piece of trench appears; it swings and dumps, and a heap rises on the base side. Every few scoops it moves on.
83. A scoop about every 3 s: too frantic or fine? (Settings, Ploughs, "Seconds a scoop").
84. Put a squad by the finished trench on the base side: it takes the spoil bank as cover.
85. Give it Hold and let bugs come near: it stays and folds its arm. Without Hold it backs off.
86. T on the Plough: drive it with W A S D, arm stowed; T again for the chase camera.

## 36. Readable breaches
87. Wait for a bug tunnel near your lines: where your men can see, a bulge of earth runs over the ground with cracks and dust. The hole opens and bugs climb out one after another, walk out, then spread.

## Your answers
88. **Repair depot** (research Steam power, then the repair depot): park a damaged vehicle beside it; its health rises while iron drops. A truck below half with nothing to do drives there by itself, then goes back to hauling.
89. **Engineers repair vehicles** when no build job waits: hurt a truck near idle Engineers.
90. **Crews from workers:** cancel a paid squad: the workers walk out again.
91. **Wrecks stay** until you clear them (Deconstruct or the clear cursor).
92. **Ruins fade** (line 28).
