# Medics in Defilade: what they do and how it looks (study, 11 Dec 2026)

The owner asked for this to shape our own medics. Defilade is used for **feel only**: we copy no move, name or model of theirs. Our animations come from Mixamo first.

## How I looked
I watched each YouTube clip in the built-in browser and drew frames from the video onto a page at set times (every 0.4 s to 11 s). I downloaded nothing.

## What I saw (frame by frame)

1. **Stretcher carry** ("Medics | Defilade", caracal, 1:52-1:57)
   - Two medics carry a rigid red stretcher held **low, at hip or knee height**. Their arms hang almost straight down.
   - The front man faces forward and has the stretcher behind him. The back man faces the same way, leaning in a little.
   - They walk in step at a calm pace. The stretcher stays level and does not bob.
   - The wounded man lies **flat on his back**, arms on his chest, and moves as one piece with the stretcher (fixed to it, no flopping).
   - They go to a "Medic tent" building whose label reads "Medevac 3/3" and "Being treated 0". A medic stands at the tent door.
2. **Drag to cover** ("Saving wounded" short, 0:21-0:25)
   - One rescuer walks **backwards, bent at the waist**. He grips the wounded man by the **collar or shoulder straps with both hands**, his rifle slung.
   - The wounded man is **half sitting up**, torso raised about 30-45 degrees, legs sliding on the ground, and still holding his weapon.
   - The drag is short, a few metres along a wall into cover. Then the rescuer stops and turns to treat him.
   - Their debug labels over each man read "Dragging 100%", "Conscious", "Down 0%". That is the kind of "what is it thinking" readout the owner wants on our F12 menu.
3. **CPR or treating in a hole** (devlog "200K Wishlists", 3:04-3:09)
   - The medic **kneels beside** a man lying on his back at the bottom of a foxhole, upper body bent over him, hands on his chest, in a steady repeating motion for several seconds.
   - The patient lies still.
4. **What the developer and press say** (from the source list, with links in the workflow result wf_441d6af6-2d2)
   - Medics work in **pairs** with a stretcher. If one bearer is killed, the other puts the stretcher down and **drags** the man instead.
   - If a rescuer is hit, another man may **throw a rope from cover** and haul the wounded in.
   - The wounded **crawl to cover** by themselves and call for a medic.
   - A man shot in the leg **limps** until he bandages himself, and the bandage stays visible.
   - Revived men get up and limp for a while.
   - About 99% of the moves are motion capture, mixed with physics ragdolls (the drag is done on a ragdoll).

## What it means for us (for the next patch's medic and haul items)
- **The haul looks wrong today because:** our dragger stands upright with an arm out, and the dragged body clips.
- **Use two poses:**
  - **Drag:** walk backwards bent over, both hands at the collar. The hauled man is half sitting with his legs trailing. Use it for short distances into cover, under fire.
  - **Stretcher:** two medics with a level stretcher held low and the man lying flat and fixed to it. Use it for long carries to the hospital or medic tent.
- **Treat:** kneel beside him, hands busy at the chest or limb, on a loop, for the treat time. Then the bandage stays visible on the man.
- **One job, the right number of men:** a drag takes 1 man and a stretcher takes 2. A job reserves its men, which fixes the crowding the owner saw.
- **Two ideas worth asking the owner about** (they are new features, so they need the owner's word): the wounded crawl to cover by themselves, and a leg wound makes a man limp until he is bandaged.
- **Mixamo search words:** "drag body", "injured carry", "stretcher" (likely missing, so it may be two "carry" clips posed at the arms), "CPR", "kneeling first aid", "injured walk" or "limp".

## Their soldiers in general (frames from "Basic Infantry Controls | Defilade", caracal, 2:00-3:30)
- **Each man has his own ring at his feet, but only while his squad is selected** (the owner's correction, 11 Dec 2026). It is a thin orange oval, so a selected squad can be counted and each man's spot seen at a glance. An unselected squad shows no rings. A squad shows **one badge** over it (a small icon for its type), not a label per man.
- **Stacking on a wall:** going into a building, the men line up close along the wall beside the door, crouched, weapons up, then go in one after another. Each man's spot is shown as a ring before he gets there.
- **Buildings open up:** when men go inside, the roof is cut away so you see them at the windows. Each window or firing spot is marked with a small yellow octagon. The chosen building is tinted green with its spots shown.
- Their men are small from the usual camera but have clear silhouettes: helmet, pack and rifle. They move in short runs, crouch when they stop, and kneel to fire.
