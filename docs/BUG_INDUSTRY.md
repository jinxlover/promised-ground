# BUG INDUSTRY

**The user's direction** ✔: bugs must be believable rulers of a planet, with industry: bugs doing logical jobs, and bugs made of specific resources.
**The hive link** ✔ (the user, 4 December 2026): inside the circle of a Comb (psy tower) or a Beadle (Psybug), bugs share the hive. Being cut off is rare and a result of poor planning; then they go wild. `docs/design/DOCTRINE.md` 3b.
Builds on `docs/design/BUG_FACTORY.md` (the circle of matter, no queen) and `BUG_WORLD.md` (the peoples). Where they disagree, this wins.

## 1. The idea
**They have no machines because they are the machines.** Where we build a drill, they raise somebody whose jaws are a drill. Where we build a furnace, someone carries it in her belly, and others feed her.
A bug town looks like ours with the steel taken out: pits, roads, smelters, tanks, stores, nurseries, a cemetery. **A viewer should see each worker and know its trade.**

## 2. You are what you eat
**A bug's shell is made of what its household mines.** Hatchlings are pale. They are fed from a seam, moult, and the plates come in as that stuff. So **colour and surface tell you material, strength, and where it came from.**

| Fed on | Looks like | In a fight | Who gets it |
|---|---|---|---|
| **Barrow earth** (plain shell) | Horn brown, pale rims, matt | Ordinary | Most workers and Hurriers |
| **Iron** | Black-red, rust bloom in the grooves, bright scraped edges | Turns rifle fire. Heavy, slower | Shovellers, guards, miners' jaws |
| **Copper** | Dark brown with green in the seams, fine ribs | Feels signals further; quick together | Beadles and messengers |
| **Coal** | Sooty black, dry, ember-lit cracks when working | Hot inside. Bursts burning | Crucibles |
| **Stone** | Grey, crusted, lichen on the old | Very tough, very slow | Masons, gate-plugs |
| **Crude** | Swollen, translucent amber belly, dark liquid moving | **Burns and explodes** | Casks |
| **Heavy ore** | Blue-black, glassy, huge slabs | Only heavy guns hurt it | Vergers and the greatest |

**This matters to play.** Take the iron seam and the next Shovellers come in soft. Let them find crude and the fire-carriers appear. When one dies, the stuff is still in it: they carry bodies home to melt back, and we can scrap shells too.
The circle holds: nothing is made from nothing. What they mine is added once; after that it goes round.

## 3. The trades
| Name | Real animal behind it | Job at home | You know because | In war |
|---|---|---|---|---|
| **Biter** | Stag and longhorn beetle | Cuts ore from the face | Two chisel jaws worn bright, dust on the head | Cuts wire, gates, doors |
| **Porter** | Leafcutter ant, pill bug | Carries ore, stone, food, bodies | A basket of curved back-spines, **always showing its load** | Brings up supplies, takes back the dead |
| **Crucible** | Bombardier beetle, size of a bus | Melts ore in her belly, pours it from a spout | Chimney vents, glowing belly seams, a ring of workers feeding her | Pours fire down a slope |
| **Cask** | Honeypot ant, water beetle | Holds and moves crude, sap, water | A great see-through belly; level goes up and down | A living bomb; they hate to use them |
| **Mason** | Potter wasp, caddis | Builds walls, roads, vents with paste from the mouth | Trowel forelimbs, splashed grey | Seals breaches, buries trenches |
| **Weaver** | Weaver ant, spider | Ropes, nets, bridges, lifts | Long spinning tail, silk between the arms | Nets, trip lines |
| **Nurse** | Earwig, burying beetle | Carries eggs and pale young | Soft padded arms held as a cradle | Never fights, unless you are in the nursery |
| **Keeper** | Burying beetle | Opens the dead, sorts what they were | Pale mantle of hair, slow | Comes out only for bodies |
| **Beadle** | Mantis, whip scorpion | Carries agreements and alarm | Tall comb and long copper feelers, others turn to face it | Leads. Kill it and they hesitate |

**The fighters:** Hurrier (swarm; scythe forelimbs), Shoveller (moving iron shield), Censer (sprays hardening acid), Lych (ambusher; opens from the ground), Underminer (tunnels), Mourner (flies, drops stones and bodies), Bier (carries troops on its back), Verger (a moving hill).
**In quiet times fighters work,** and when the alarm goes workers leave their jobs. Both must be visible.

## 4. The works, above and below
| Place | Goes in | Comes out | What you see |
|---|---|---|---|
| **Seam** | Biters | Ore | A stepped pit spiralling down, Biters shoulder to shoulder on the face, Porters queuing |
| **The road** | | | Packed trails with **traffic on the right,** loaded one way, empty the other. Wider where busier |
| **Hearth** | Ore, coal or crude | Metal slabs, slag | A ring of Crucibles under a rib-vaulted chimney mound, pouring into moulds in the ground |
| **Cistern** | Crude, sap, water | The same | Casks hanging in rows from the roof or squatting round a pool, drinking and filling others |
| **Moulting hall** | Pale young, slabs, sap | Trades and fighters | Cocoons in ranks, **each rank a colour of material,** some splitting |
| **Nursery** | Sap, warmth | Young | Nurses, egg combs, warmth ducted from the Hearth |
| **Gardens** | Salt, light, water | Sap | Terraces of pale plants, tended, with channels |
| **Turning place** | The dead | Material, and what they knew | Quiet. Keepers. Bodies laid in rows, ours and theirs |
| **Name wall** | | | One mark for each who came home |
| **Gate** | | | Iron guards, a Mason's plug ready beside it |

**Everything is joined to something.** No chamber, pile or bug stands anywhere without a trail that explains it.

## 5. Rules for the simulation
- A trade is data: body cost, food, speed, carrying, what it works at, how much. `data/bug_industry.json`.
- Workers choose work by trail strength and need, not by central order. A trail used is a trail strengthened.
- Every body in an attack was raised from material that was dug, carried, melted and moulted. **No free waves.**
- Cutting a trail, killing Porters, flooding a Hearth: all have the obvious effect, a little later.
- The computer plays with exactly these rules, as a person will.
