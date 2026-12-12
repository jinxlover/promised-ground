# ART DIRECTION

**The user's direction (4 December 2026)** ✔
- **The artistic core: humans are destructive and evil natured, and believe they are righteous.** Shown, never said. Section 0 is how it is drawn.
- The whole game: **Defilade and Warhammer combined.**
- The bugs: **Tyranids and Helldivers' bugs combined,** heavily. High quality, unmistakably bugs, and believable owners of a planet. **Their weapons are fused into their bodies;** look to Tyranids for how.
- Soldiers: **`art/concept/73_infantry.jpg`** (*"looks good"*). *"Think more astra militarum."* Ordinary people, thick plate, long coats. **No breathing pipe, no filters, nothing that resists gas.**
- **Black, white and orange,** and **players can change it.**
- **Every design has a practical reason,** in the register, [GAME_BIBLE.md section 8](design/GAME_BIBLE.md). No line there, no model.
- Effects better than [the Defilade demo](https://youtu.be/YfwYuUn_Xjs). High blood and gore.

Other things here are proposals unless they carry a ✔.

**Where the user wants things to trend:** `art/concept/60_approved_wide.jpg`, a real engine picture (4 December 2026). The user: *"amazing... very close to what I saw in my head when I pitched this idea."*
This is general information about their taste, **not a rule or a limit.** Nothing in it is locked; experiment and improve freely.

**Anchors, look at these before making anything**

| Picture | Look at it for |
|---|---|
| `art/concept/60_approved_wide.jpg` | Light, distance, crowd, how a battle reads |
| **`73_infantry.jpg`** ✔ | **The soldier.** Every human body starts here |
| `50_bug_fighters.jpg`, `51_bug_workers.jpg` | **How bugs look.** Newest, they win |
| `52_bug_assault.jpg` | Bugs in the game's view |
| `42_grim_battle_target.jpg` | Explosions, weight, foundry fortress |
| `41_grim_bug_industry.jpg` | Mood and trades of bug industry only |
| `E:\Dirtside-data\refs\sheet_def.jpg`, `d_*.png` | Stills of the demo to beat |

**`STYLE_ANCHOR.png` is no longer an anchor. The user rejected it** ✔: brown plate, brimmed helmet, shovel, coffin wall. Never feed it, or anything made from it, into new art. The full list of rejected pictures is in GAME_BIBLE.md 16.

**Read the pictures with these corrections**
- **73:** **everybody** has the orange shoulder (it forgot the gunner and the flame trooper), and it goes on the soldier's own **left.** No small print above the number, no badge on the buckle.
- **Soldiers** in every other picture are out of date: round helmets and shoulders, brown coats. The sealed soldiers with a chimney (`70`, `71`) are out ✔.
- **Coffin walls and upright coffins** are in 42, 52 and 60. They are out ✔. Think them away.
- **Spades** on gates, gables and towers: out. Plain until the new emblem is chosen.
- **60:** the ground is as alive beside our fortress as on their side (it shows green grass; this planet has fungus, not grass). Ours should be trodden, grey ash and fenced (section 0).
- **42 and 52:** light should be cleaner. Stained glass becomes plain amber horn. In 42 and 40 the bugs are the old design.
- **41:** iron arches, rivets, chains, pipes, barrels and candles are *ours,* not theirs. Bug works are grown, packed and resin-set, with no metal parts but what is in a body.
- **51:** the Crucible and all others: six small eyes, no more. **50:** the Bier's pipes breathe pale mist. They don't smoke.

**Icons and pictures (v0.1.1):** everything the player can make, build, fit, hold or order has an icon or a card picture on the one sheet (`tools/icons/make_icons.py`; pictures from `tools/blender/render_cards.py` and `build_war.py card`). Add it in the same change: the tool and `V011IconTests` stop on anything missing.

---

## 0. Whose ground is it?
**The whole theme in one picture: from the highest camera, with no markers on, you can tell who has held each field.** If a wide still doesn't show it, the still has failed.

| | Human ground | Bug ground |
|---|---|---|
| **Colour** | Fungus dies to grey ash. Pale dug tephra, cinders, wet black tracks | Living fungus: mauve-grey mats, fleshy undersides, pale lilac caps, in many shades (no green on this planet by day; our green bolts are the only bright green, and they move. At night the bugs' dots are a faint pale yellow-green, never neon) |
| **Line** | Straight. Cut across the land: fence, rail, ditch, belt, road | Curved. Follows slope and water: terraces, trails, channels |
| **Edge** | Hard. A fence, and then nothing | Soft. You can't say where it starts |
| **Trees** | Broken spire stumps | Tall organic spires in groves, left, tended, or planted |
| **Water** | Black glass in a pipe or a ditch | Black glass in steps, mirroring the ember sky |
| **Holes** | Stay holes | Become pools, pits, gardens, doors |
| **Leftovers** | Heaps: slag, spent laser cartridges, crates, burned shell | None. A wreck is half taken apart and has a trail to it |
| **The dead** | White posts in rows on grey earth. Theirs in a black patch | A planted spiral. Ours beside theirs |
| **Small life** | Embers over what burnt | Pale spores drifting, flies in the light, moving fungus |

**On the day we land all of it is theirs or wild,** and the only bare ground is the ring the ship burned.
**How it changes.** It is slow, and it is in the ground, **never in a colour filter over a region.** First the feet, then the tracks, then the fungus. Under fire living ground turns to grey ash in a minute and stays. About half the planet is alive when we land: fungus in valleys, wet ground and woods; ash and basalt on high, dry ground. Nothing grows back in Build 5: the planet starts alive and humans kill it.
**How the game draws it (Build 5, look-wire).** Every colour lives in `data/battle/planet.json` "look", never in shaders; the amounts in its "ground" block.
- Living or dead comes from the land only (wet, low, near water: alive), the same sum for the near ground, the far map, the motes and the volcanic districts. It gives nothing away about the Hive.
- Living ground is the grass slots over a fungal mat texture, with fleshy patches and pale caps; dead ground is that times ash over fungus, with pale drifts; bare dead rock on steep or high ground is basalt. Trodden ground goes grey paste, then dead ash-grey. Dug ground, foxholes and spoil banks are pale tephra. Burnt ground is char, and where war burnt it through it cracks (dark cracks only, never glowing).
- **Char stays** under lasting fires, under a cleared wreck and under a faded ruin. Nothing grows back.
- **Glowing cracks:** thin, sparse lines of dull deep red, only in a few remote volcanic districts on dead ground, **never within 1.5 km of a start and never inside our influence** (the district map is worked out again whenever the influence changes). **Tunnel cracks and heaves never glow:** a breach must never be mistaken for scenery. Never orange (orange is our shoulder and the interface), never neon.
- Tufts are short, fat, curled fungal fronds; on ash only a few. Field stones on dead ground are basalt, pale lumps pumice. Spires (and broken spire stumps) stand in the woods where dead trees stood.
- Near the camera only: pale spores over living ground, dull red embers over burnt ground and cracks, and a smoke column over the nearest vents. None in the wide view; battle effects always win.
- (v0.3.8) Up close the bare earth has real depth: clods, crusts and tephra hide each other and throw small shadows (only within `look.soil.nearDepth` of the eye, faded out before it). Soaked ground darkens the way porous soil does (pale ash most) and shines only where thin water lies in its low parts. From far off, living and dead ground are calmer (`look.soil.farCalm`); up close the full contrast stays. Their edges never follow the land's grid.
- Until the owner approves the new look, the data holds today's colours (each new colour equal to the one it is measured against), so the game looks as before; the new textures and spires wait on the art branch.

**First colour guesses** (linear; they live in `data/battle/planet.json` "look", never in shaders): fungal mat 0.16, 0.11, 0.15 · fleshy undersides 0.22, 0.14, 0.13 (duller and browner than blood: human blood never passes for fungus flesh) · young caps 0.32, 0.28, 0.34 · wild ash 0.085, 0.080, 0.078 (charcoal, not black: our soldiers are black) · basalt 0.05, 0.048, 0.05 · dead ash-grey 0.17, 0.165, 0.16 · dug tephra 0.30, 0.29, 0.27.

**Human works.** Tall, upright, symmetrical, repeated. Iron, black tar, poured grey, one orange panel. You can always see the join. Fire shows through narrow amber windows. They stand **on** the land, on a flat pad, with a bare ring round them. **They must be beautiful.** The viewer should want to live in there.
**Bug works.** Low, round, ribbed, each one different. Turf, packed earth, resin, shell, copper-green ribs. You can't find the join. They are **in** the land, and roots go up the walls. **They must be alive:** breathing, dripping, crowded, warm. Frightening from outside, busy and calm within.

**How the light treats them**
- **One sun and one ember-red sky, the same for both.** Nobody gets villain light: the red sky is over everyone, us included, and no gold halo over us. The light is honest, and that is why it hurts.
- **We fight the light.** Our smoke greys our own sun and lays a moving shadow on our own fields. We answer with fire, 1,900 K, and it is splendid: at dusk the furnace halls are the loveliest thing in sight, **and everything they shine on is dead.**
- **They let it through.** Low sun goes *through* them: a Cask's amber belly, thin shell edges, wet leaves, a Stoup's skin of water in the air. Inside a mound: shafts of day, warm reflected light, and the Hearth.
- **At night** we are hard bright lamps with black between (v0.1.2: there are no alarms, so nothing goes dark at one). They are nearly dark: slow breathing glow from a vent, a pale garden. **v0.1.2 (the owner, board q15):** the bugs give off a faint pale yellow-green light at night, small dots like glow-in-the-dark ceiling stars, and the living plants glow a soft blue-lilac. Both are faint and cast no light. **Still never neon.** Our lasers' green (the marksman's and the short gun's bolts) is ours: bright, white-cored, and it moves.
- **After a barrage** hold the shot. The dust thins, the same clean sun comes back, and it shows everything.

**Never:** a sad soldier looking at a flower. A lone green sprout in the ash. Any shot that tells the viewer what to feel. **Show two fields side by side and move on.**

---

## 1. What we take from each

| From Defilade | From the grim gothic tradition |
|---|---|
| **The camera.** High, long lens, near-isometric. You read a whole front like a model table | **The scale.** Buildings that make people small |
| **Real ground.** Every crater, rut, trench and scorch stays | **Machines as monuments.** Furnaces like chapels, trains like processions |
| **Honest light.** Low sun, long crisp shadows, clean air between the smoke | **Iron, soot, brass, lamp and furnace light** against cold day |
| **Weapons that behave like weapons** | **Bodies that behave like meat** |
| **Small people doing sensible things** | **An enemy that is everywhere and has a reason** |

**The mix in one line:** *a believable, sunlit battlefield model, on which something enormous, proud and horrible is happening.*
Not murky. If a still looks like brown fog, it has failed. **Dirty things in clean light.**

## 2. Light and colour
- Sun 18 to 30 degrees up, warm, under one ember-red sky (dark maroon overhead, an ember haze band at the horizon); the shadow fill is rust, not cool blue. Shadows long enough to read what stands. Far land turns rust-grey; near land stays clean (no red fog over everything).
- **Close up (v0.3.8):** plate, iron, shell and wet mud catch the low sun; soil, cloth and paste never glare. Small things (caps, stones, boots) cast small shadows. Thin things glow with the sun behind them. Living shells glint; the dead are dull. Shade is lighter on the sun's side and takes the colour of the land under it; burnt ground throws almost no light back. The eye adapts a little by day, never at night. Numbers: planet.json look.light.
- Ground: burnt and volcanic (grey ash, black basalt, a few thin cracks of dull deep-red glow, sparse and never near a base, never orange) plus alien living ground (fungus, purple-grey spores, tall organic spires). Water is black glass mirroring the ember sky. Changed by whoever holds it (section 0). **Saturation is kept for what matters.**
- **Humans:** dull black, soot grey, gun iron, a worn white chest, one orange shoulder. That is the default paint, and it must read on grey ash. Furnace light 1,900 K. **No brown plate.**
- **Bugs:** shell colour says **what they are made of** (BUG_INDUSTRY.md). Flesh between plates: raw wine red (flesh, not fluid). **Every bug fluid is purple and metallic** (wounds, drops, spatter, pools): it shimmers violet, blue and green-gold as it moves, and dulls as it sets. Acid and gas keep their own looks (acid clear to straw-yellow and smoking, gas a low pale haze). Resin amber to black. **Never neon, never glowing green.**
- **Human blood is red** and there is less of it. It never passes for fungus flesh: brighter, wetter and redder than the mauve ground, and it dries dark.

## 3. Humans
**Details and every reason:** [ARMS_AND_ARMOUR.md](design/ARMS_AND_ARMOUR.md), GAME_BIBLE.md 8.2 to 8.8. ✔ is the user's.

- **Soldiers** ✔ `73_infantry.jpg`. An open, tired, ordinary face in a blocky black helmet, with a small flat top and a white brow band. Thick flat plates, stacked and riveted. White upper chest with a black number. **Orange left shoulder on everybody.** Dark quilted coat to the knee. Square knees, tall flat shins. Boxy guns with a holed sleeve round the barrel.
- **How much of each:** black half, soot-grey coat a third, white a tenth and never clean. Bare shell in chips, under 5%.
- **From above,** the army is a black mass, a spark of orange on every man, and a white flash when they turn to face you. **One working object tells each job.**
- **They move like weight.** Wide stance, rolling step. Getting up is a job. They look at each other.
- **Players repaint the army** ✔. Models are grey under paint masks from the first one ([BODIES.md](BODIES.md)). Zones, ready-made schemes and limits: [PAINT.md](design/PAINT.md). Pictures and the film use the default.
- **Buildings:** poured concrete and riveted iron, tall narrow arches, buttresses that carry real loads, chimneys in ranks, bells, lamps in niches. **A foundry that came out looking like a cathedral, for four practical reasons** (GAME_BIBLE.md 8.6). **Every building shows its job from outside:** what goes in, what comes out, where it burns. *Proposed changes to what is built: a sloped roof over the wall-walk, shutters on the firing slits, a water tower under the bell (8.12).*
- **Vehicles:** flat bolted plates, overhanging roofs, disc wheels, one orange plate on top. Black, not brown *(proposal)*. They follow the army's paint.
- **The train:** an armoured engine as tall as a house, with slab sides, lamps and a plough. Wagons show their load.
- **Symbols:** bell, door, number, and the new emblem when chosen (the Plumb is recommended). **No spades.** No skulls, wings, eagles, crosses.

**Must be in every picture of a soldier:** the flat-topped box helmet with an open face, slabs with thick edges, the quilted coat. Lose one, and he is somebody else's army. Throw it away.

**Banned on soldiers**
- **anything for breathing** ✔: chimney, pipe, hose, filter, mask, sealed helmet, goggles;
- a round, brimmed, crested, spiked or flared helmet, or a badge on the brow;
- **any Warhammer regiment's helmet or badge** (Cadia and Krieg above all), or any real army's;
- a smooth muscled breastplate; large round shoulders;
- a buttoned greatcoat with lapels or epaulettes; black leather; fur hats; capes;
- brown plate ✔; any pointed white head, or long white cloth on anybody.

## 3b. Artillery, both sides
**Owner: [ARTILLERY.md](design/ARTILLERY.md),** section 6 for how it looks and sounds second by second, section 9 for shapes. ✔ It must be as fun to use as Defilade's.

| | Humans | Bugs |
|---|---|---|
| **The gun** | A machine with small replaceable people round it. Hoops to count, earth boxes, a hood like an eave, one orange plate, **a fan of dead black ground in front** | Somebody. The weapon *is* the waist, the snout, the back or the belly. Muscle swells between plates, stops dead for one second, then lets go |
| **The hit** | The whole first salvo inside a third of a second. A shape you drew stands up out of the ground | All skins together, one slap, a wave along the trench. Glitter that turns into a hedge. Pale rings that pour over the edge |
| **What stays** | Holes, stumps, pale tephra. **A grey block of ash in a living field** | Thorns, an amber floor, a pond. **The fungus is still alive** |

- **Outlines at 60 pixels.** Ours: the dish and pipe (Pestle), the fat drum (Drum), the wide rake (Sower), the sunk bell (Stamp). Theirs: the rake (Paling), bowl and paddle (Stoup), the staircase of lids (Vigil), the quill (Engraver), the smoking oven (Crucible).
- Sunlight goes through what bugs throw. Nothing they throw glows by itself except hot slag. (Their bodies' faint night dots are their own, not something thrown; v0.1.2.)

## 4. Bugs
**Real insect first, nightmare second.** Start from a real animal (mole cricket, burying beetle, mantis, weevil, soldier termite, whip scorpion), then push.
- **From Helldivers' side:** dirty, natural, swarming. Earth on the shell. Legs that skitter. Plates that crack off one by one under fire.
- **From the Tyranid side** ✔ *(the user: "Look to tyrannids for these designs")*:

| Principle | Why it works on the eye | Do this |
|---|---|---|
| **The weapon is fused to the body** | You look for the join and can't find it | It is the limb, the snout, the back or the belly. **Never a second creature, never something held** |
| **Flesh swells between hard plates** | Hard against soft shows force held back | Wet red muscle pushes pale-rimmed plates apart before every blow or throw |
| **Sacs, vents, tubes** | You read the danger first | From above you see how full it is, and with what |
| **One body, one purpose** | One big shape, even far away | Everything that doesn't serve the trade gets smaller |
| **One family at every size** | A few fixed marks, all else varies | The five marks below |

- **Family marks, on every kind:** (1) four walking legs and two working limbs, (2) five overlapping back plates with a pale worn rim, (3) a low wedge head with **six small dark eyes** and insect mouthparts, with **toothed cutting jaws** where its trade needs them; never a dinosaur or human mouth, no tongue, (4) breathing slits that pulse along the flank, (5) the tool of its trade is its largest shape. *Why each: GAME_BIBLE.md 8.9.*
- **Never:** upright human posture, a human face, dinosaur jaws, glowing eyes, six-limbed centaur warriors, horned round-headed chargers. **Never their models, names or weapon names.**
- **The silhouette test:** filled in black, at 60 pixels tall, you can say what its job is.
- Movement: alternating legs that plant and don't slide. Small ones in bursts with stops. Big ones slow, weight dropping on each step. Feelers never still.
- **Linked and wild** ✔ look different from the highest camera. **Linked:** they flow in lanes, turn together, breathe in time, step over each other. **Wild:** ragged, jerking, every direction, fighting among themselves. Same models. Only movement and spacing change.
- **The Comb (psy tower)** and the **Beadle (Psybug)** share one mark: thin upright ribs with green-edged copper. Nothing glows (beyond every bug's faint night dots, v0.1.2) and no beams join them. In the interface, circles show on the ground.

## 5. Gore: a system, not a decal
1. **Crack:** a hit plate splits, lifts, and fluid wells from the seam.
2. **Break:** limbs and plates come off at real joints and tumble with weight.
3. **Burst:** explosions open the body: shell shards, wet strings, dark lumps, a mist that hangs for a second.
4. **Spill:** fluid runs downhill, pools in craters and trench floors, and stays.
5. **Stain:** soldiers, walls, tracks and other bugs near it are marked.
6. **Remain:** wrecks of bodies stay, and are cover, food, and something the bugs come for. **Where humans burn them, a black patch stays instead.**

Strong by default, with a slider and an off switch. Human deaths are brief and serious.
**Everything falls at 8.83 m/s2** ✔, pieces, clods and shells alike: about 5% slower than on Earth. Don't exaggerate it.

## 6. Effects to beat
Tall black fireballs with fire glowing inside; dirt fountains with separate clods and streaks; sunlit cotton smoke that casts shadow on the ground; laser bolts (blue rifles, red machine guns, green marksman's and short gun) that light the ground, the men and the smoke they pass, and rocket trails that hang and shear in the wind;
the emitter's coloured light on nearby faces; heat shimmer; embers; burning that spreads. **Plus what it doesn't have:** thousands of bodies, and blood.

## 7. How a picture is judged
Side by side with the reference stills, at the same size, by someone who did not make it. Each gets 1 to 10:
explosion shape, smoke light and shadow, ground detail, crowd, gore, readability, style. **Pass = no score under 7, and better than the reference on at least five of seven.** The user has the final word.

**Three more questions, yes or no.** Any no goes back.
1. Whose ground is it? *(asked of someone who hasn't read this)*
2. Pick anything in it. Can they guess what it is for?
3. Could it be mistaken for somebody else's army or creature?
