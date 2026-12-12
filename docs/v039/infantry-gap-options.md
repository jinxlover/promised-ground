# Defilade vs Promised Ground infantry: differences and options (study, 11 Dec 2026)

**The owner answered (11 Dec 2026): all 17 go in. The answers are at the top of `40-owner-notes.md` and win over the recommendations and the questions here.**

DEFILADE vs PROMISED GROUND INFANTRY: differences and options for the next update
(Nothing was run and no file was changed. "Inferred" means it was worked out from the numbers and nobody has seen it in the game yet. Under the current fixes-only rule, anything marked NEW needs your go.)

== 1. SIDE BY SIDE ==

LOOK
| # | Them | Us now | Gap |
|---|---|---|---|
| L1 | You can tell each man's job and rank by his gear. Promoted men carry extra kit (sights, lights). | The medic, assistant and squad engineer look exactly like riflemen. The medic poles, ammo boxes and wire coil were designed but never built. | Big |
| L2 | Each man shows what he is doing: tags (Pinned, In cover, To casualty, Down) and speech bubbles. Players still say "not clear what a unit is doing". | Hovering shows a man's job, and squad cards show role pictures. Nothing shows pinned, broken, wounded or why he is not obeying. | Big (we need this most, because our troops think for themselves) |
| L3 | Wounds show: a red mist when hit, and the bandage stays on the leg. | No bandage. No hit reaction from bullets. | Medium |
| L4 | Zoomed in, men give each other hand signals. | Nobody looks at anyone. Idle men only turn their gaze. ART.md asks for "they look at each other". | Medium |
| L5 | Hand-made models and real motion capture. | Our own models with 3 levels of detail, and Mixamo clips, which are also motion capture. | Small. The gap is the missing poses, not quality. |
| L6 | Ragdolls; the dead stay on the field. | Live ragdolls near the camera, pre-made falls further away. | Small |
| L7 | About 25 fps on a top graphics card, and their AI is heavy on the processor. | Kept fast. | Our advantage. Keep it. |

MOVEMENT
| # | Them | Us now | Gap |
|---|---|---|---|
| M1 | Behind a low wall a man pops up to fire; at a corner he leans out; he blind-fires. | "Cover" is the same kneeling aim used everywhere. | Big |
| M2 | Wounded are dragged backwards and bent over; also ropes and 2-man stretchers. | The rescuer walks upright in a carry pose, the wounded man overlaps him, and there is no stretcher. | Big (you have already flagged this) |
| M3 | Men hit by a bullet react, and blasts leave men dazed and staggering. | Bullet hits never make a man flinch, though flinch clips exist. Knockdown and get-up are fine. | Medium (cheap to fix) |
| M4 | Men dive away from grenades and incoming fire. | Men dive only from a big bug's charge. Against shells they just kneel or change pose. | Medium (cheap) |
| M5 | A man hit in the leg limps until bandaged. | No limp. | Medium |
| M6 | Crawl. | The crawl clip is far slower than the speeds the rules ask for, so men likely skate (inferred). See the numbers below. | Medium (a visible flaw) |
| M7 | Bandaging and medic treatment. | The man kneels and "inspects", the same clip used for looting. Self-bandage has no clip. | Medium |
| M8 | Not covered in the sources. | No turning on the spot, sidestepping or walking backwards. Bodies just spin. | Medium (seen constantly) |
| M9 | Not covered. | One standing grenade toss; a man stands up in a trench to throw. | Small-medium |
| M10 | Men vault walls and slide into cover. | No vault clip. Mounting walls is a planned v0.3.9 order (T06). | Medium |
| M11 | Players complain about men hopping in and out of trenches. | Climb-out clip exists; no drop-in clip. | Small |
| M12 | Praised as weighty. | Walk and run clips play about 1.4-1.5x fast, so the step looks hurried (inferred). ART.md says "move like weight". | Medium |
| M13 | Not covered. | No fidgets, weapon checks or talking at idle. | Small-medium |

BEHAVIOUR
| # | Them | Us now | Gap |
|---|---|---|---|
| B1 | Rescue chain: covering fire, smoke, drag, rope; stretcher teams; a carrier that collects wounded by itself. | Nearest man drags; up to a quarter of the squad helps; no retry for 20 s unless smoke is down; medics carry men to hospital. Rescue jobs are claimed only inside a squad, which is the likely cause of crowding. | Medium-big (overlaps v0.3.9 notes items 3 and 5) |
| B2 | Wounded men crawl to cover, call for a medic, can patch themselves, and bleed out. | Wounded men lie still or crawl to their post, not to cover. | Medium |
| B3 | Each man has his own temper (aggression, patience) and rank; veterans shoot better. | Every man starts with the same nerve, and there is no rank per man. | Medium (NEW, a gameplay call) |
| B4 | Cover is read from any shape around the man. | Posts on a grid, cover within 8 m, trench within 12 m. | Medium. Theirs is a big processor cost. |
| B5 | Fire teams cover each other, flank, and reposition when flanked. | Two-team bounding, sergeant spreads targets, reload cap. No flanking. | Small-medium |
| B6 | Suppression and pinning; men break and run or surrender. | Suppression, pinning, nerve, broken men run to a rally point. Routs are planned (T04). | Small. Surrender doesn't fit a bug war; leave it out. |
| B7 | Men drop orders under stress with NO visible reason, and players hate it. | T10 (return to last order once calm) will make ours do the same. | Medium risk: fixed by L2 |
| B8 | Orders are slow and pathing gets stuck (fences, stairs, trenches); players complain. | Intent orders T05-T08 are planned. | Keep ours snappy. No action. |
| B9 | Rifles jam; men take weapons and ammo from the dead. | The sergeant scavenges within 25 m. No jams. | Small. Your call; leave for now. |

== 2. OPTIONS PER GAP ==
Work: S / M / L. FPS: none / low / medium. "Overlap" means v0.3.9 work that already covers it.

G1 Show why men act (L2, B7)
- A: One small icon over each squad, always on, with plain words (Pinned, Broken, Wounded, Ignoring order: under fire, Routing). Hovering a man shows his current thought in one short line.
- B: Per-man tags on the squad card only.
- C: Leave it to the F12 thinking menu.
- Recommend A, with B's card tags as a cheap extra. Work M, FPS low (one icon per squad). No show/hide setting, so there is no behaviour toggle.
- Overlap: F12 thinking menu (same data; A puts the headline on the battlefield) and T10.

G2 Bullet-hit flinch (M3)
- A: Play the existing flinch clip, or a quick upper-body twitch, when a bullet or spit hits a man who survives.
- B: Also a short dazed stagger after a near blast.
- C: Leave.
- Recommend A now, B if cheap. Work S, FPS none. No overlap.

G3 Hit the dirt (M4)
- A: When self-care drops a man in a shell's splinter ring, play the existing dive clips into prone instead of a pose swap.
- B: A, plus a stumble while running from the shell's near ring.
- C: Leave.
- Recommend A. Work S, FPS none. No overlap.

G4 Crawl skating (M6). The wrong number: the crawl clip covers 0.13 m/s and tops out about 0.31 m/s at the 2.4x cap. The rules ask 0.35 (pinned or wounded), 0.83 (prone stance) and about 1.38 (pressed men moving low).
- A: Men moving at 0.83 or 1.38 use the crouch-walk or low-run clip instead of the crawl; only true crawls use the crawl clip. Then either you lower the 0.35 crawl to about 0.3, or we find a quicker Mixamo crawl.
- B: Slow every crawl speed to fit the clip (a gameplay change; your numbers).
- C: Only find a faster crawl clip.
- Recommend A. Work S-M, FPS none. You pick the 0.35 number. No overlap.

G5 Drag and stretcher (M2, B1)
- A: Mixamo-first backward, bent-over collar drag, with the wounded man attached to the rescuer's hands. Each rescue or haul job is claimed by one man (stretcher: 2) across ALL squads and medics.
- B: A, plus a real stretcher model and a 2-man carry for the medic team. If one bearer dies, the other drags.
- C: A, plus a fireman's carry instead of the stretcher.
- Recommend A + B. Work M (A), L (B). FPS low.
- Overlap: fully the owner's next-patch notes item 3 (drag + single claim) and item 5 (medic team). The medic study already plans it. Do not schedule separately.

G6 Job markers on the models (L1)
- A: Build the designed markers as real models: medic poles with the white square and orange hand, ammo bearer boxes front and back, engineer wire coil.
- B: Only a medic marker, since every squad gets a medic.
- C: Leave.
- Recommend A. Work M (models plus kit code), FPS none. Overlap: item 5 (medic in every squad) needs the medic told apart, so bundle it there.

G7 Turning and backing (M8)
- A: Mixamo turn-in-place left/right, plus walking backwards and sidesteps, picked by how the man's facing differs from his heading.
- B: Turn-in-place only.
- C: Leave.
- Recommend A. Work M, FPS low. No overlap. Backing up also helps the drag in G5.

G8 Cover that looks like cover (M1)
- A: Behind low cover, a man waits ducked and rises to fire in bursts, using existing kneel and stand-aim clips timed to his firing.
- B: A, plus a corner lean and blind fire over the top. Needs new clips and knowing how tall the cover is.
- C: Leave.
- Recommend A now and B later. Work M (A), L (B). FPS low. Overlap: T06 (mounting walls) touches the same wall data.

G9 Treatment and bandages (M7, L3)
- A: A kneeling hands-at-the-wound clip for treating and self-bandaging (Mixamo first), plus a visible bandage on the man afterwards.
- B: A, plus a CPR loop for downed men.
- C: Leave.
- Recommend A. Work M, FPS none. Overlap: medic study and item 5 (only medics treat).

G10 Limp (M5), NEW
- A: A leg wound gives a limping walk (Mixamo injured walk) until bandaged, and for a while after being revived.
- B: A only after revives.
- C: Leave.
- Recommend A, bundled with G9. Work M (needs a wound spot per man in the rules), FPS none. Overlap: medic study.

G11 Wounded who fight to live (B2), NEW
- A: A downed man crawls to the nearest cover, not his post, and raises an arm with a "Medic" icon. No new sound.
- B: A, plus self-bandage if no one comes in time.
- C: Leave.
- Recommend A, then B with G9. Work S-M, FPS none. Overlap: medic study.

G12 Weighty step (M12)
- A: Swap in heavier, slower Mixamo walk and run clips whose own pace is nearer the rules (1.7 / 4.6 m/s), so they play close to 1x.
- B: Lower the rules' speeds (a balance change; your call).
- C: Leave.
- Recommend A. Work S-M, FPS none. Needs your eye, since this is a look judgement.

G13 Grenade and trench poses (M9, M11)
- A: Kneeling and prone grenade throws (no standing up in trenches) and a drop-into-trench clip.
- B: Throws only.
- C: Leave.
- Recommend A. Work S-M, FPS none. No overlap.

G14 Vault (M10)
- A: A vault or climb-over clip used when men cross low walls.
- B: Leave until T06 shows the need.
- Recommend A inside T06. Work M, FPS none. Overlap: T06.

G15 Squads that look alive (L4, M13)
- A: Idle fidgets and weapon checks, and men glance at their sergeant now and then.
- B: A, plus sergeant hand signals when an order is given (shows orders spreading down the sergeant chain).
- C: Leave.
- Recommend B. Work M, FPS low (head turning). Overlap: the sergeant chain (T01/T02) gives a natural moment for signals.

G16 Temper and rank per man (B3), NEW and a gameplay call
- A: Each man gets a small random temper (steadiness, patience); survivors earn a rank with a visible mark and a little better nerve or aim. You set all numbers.
- B: Rank only.
- C: Leave for a later update.
- Recommend C for now. Work L. FPS none, but it is a balance-heavy feature. Overlap: the sergeant chain (a veteran becoming sergeant).

G17 Smarter cover and flanking (B4, B5)
- A: Count wrecks, rubble and bug carcasses as cover.
- B: Flanking teams.
- C: Leave.
- Recommend C. Work L. FPS medium: this is exactly what slows Defilade. Overlap: T07 (fight through).

Leave out: surrender (there are no prisoners in a bug war; we already have Take alive for bugs), weapon jams, and picking up weapons from the dead. Ask the owner only if they want them.

== 3. ORDER: MOST FEEL FOR LEAST WORK ==
1. G2 bullet flinch (S)
2. G3 hit-the-dirt dive (S)
3. G4 crawl fix (S-M; your number)
4. G1 squad status icons (M; biggest readability win; pairs with F12)
5. G5-A drag + one claim per job (M; already planned item 3)
6. G6 job markers (M; part of item 5)
7. G7 turning and backing (M)
8. G11-A wounded crawl to cover + Medic icon (S-M, NEW)
9. G12 weighty step (S-M)
10. G8-A pop-up from cover (M)
11. G9-A treat clip + visible bandage, with G10 limp (M, limp NEW)
12. G13 grenade and trench poses (S-M)
13. G5-B stretcher and medic team (L; already planned item 5)
14. G15-B idle life + hand signals (M)
15. G14 vault (M, inside T06)
16. G8-B corner lean and blind fire (L)
17. G16 temper and rank (L, NEW; later)
18. G17 cover and flanking (L; leave)

Questions for the owner when the next update starts:
- Which of G1-G17 go in?
- Is the 0.35 m/s crawl the wrong number (G4)?
- Are G10, G11 and G16 wanted as new features?
- Should G12 change the clips or your speeds?
- Should squad icons be always on, with no setting?

Rules kept: no copying of their designs, names, animations or files (Mixamo first, our own models); no new sounds (the "medic" call is an icon); no old/new switches; you set all numbers.

Sources: the THEIRS and OURS catalogues in the brief. Repo: this one. Medic study: docs/v039/medic-study.md. Lineup: docs/v039/20-lineup.md.
