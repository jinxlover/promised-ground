# v0.3.10 plan: the soldiers' comments

> **The owner has answered everything (12 December 2026).** The lines as written: **yes**. The [LINE SLOT]s stay silent. Section 4 is now the same as `soldier-lines.md`; should they ever differ, `soldier-lines.md` wins.
> Squads never call a strike. Their sergeant **asks** you, with a bubble and a radio line (plan 20, 5.2): that is situation A2, read from `AskNow`, and a class of its own, **Ask** (2.1). Crews of aircraft shot down die, and all they carry.

12 December 2026. Planning only: nothing in the repo was changed, built, run or measured. Read on `main` at `5fa35370` (v0.3.9, released). Re-check every file and line before editing.
Built on `14-comments-study.md` (how others do it) and `15-comments-map.md` (our code). Where they disagree, this file decides. Goes into the same version as `20-aircraft-plan.md`.
The owner: *"Also in the next update running comments from the soldiers about their situation when zoomed in when zoomed out they dont appear, dont overspam it look to defilade"*.
**(critic)** Checked against the repo on 12 December; every change is marked "(critic)" and listed in section 11. Track numbers of plan 20 are those of its third version.
**Every number is a first number, in `data/`, and belongs to the owner.** Other games are named only in notes like this, never in anything a player sees.

---

## 1. For the owner: what you will see

1. Zoom in on your men and now and then one of them says a few words, in a small dark bubble over his head. Zoom out and the bubbles fade away.
2. They say what is happening to them: hit, pinned, out of rounds, bugs to the north, the medic is here. It comes from what that man is really doing, so it can tell you why he isn't doing what you expected.
3. At most three at once, one to a squad (two when one answers another), and twelve a minute in the worst fight. In a quiet base, about one a minute. A sergeant asking you for aircraft is always heard.
4. A green man, an old hand, a nervous man and a sergeant don't talk alike. Frightened men sound frightened.
5. A bubble never covers a ring, a label, a medic sign or a panel. If there is no room, nobody speaks. Text only, no sound.

---

## 2. When a man says something

### 2.1 Three classes, and one of its own
Each situation has an importance, 1 (first) to 7 (last). The limits go by class, so there are few numbers to tune.

| Class | Importance | Same man again | Same squad, same situation | Same situation anywhere in view | Chance he says it |
|---|---|---|---|---|---|
| **Urgent** | 1 to 3 | 10 s | 10 s | 4 s | always |
| **Fight** | 4 to 6 | 25 s | 15 s | 8 s | one in two |
| **Quiet** | 7 | 5 min | 3 min | **40 s for all Quiet ones together** (critic) | one in two |
| **Ask** (A2) | before 1 | with each new request | the same | the radio line's own rules: one request at a time, 30 s of quiet between two (plan 20, 5.2) | **always** |

**Ask, in full.** The rules keep one request, `AskNow` (plan 20, 5.2): who, what, where, since when, and its state. This side only reads it.
- **Asking:** the sergeant named in it says the line for what he asks (A2), as soon as he is in view and there is room. Still Asking 12 s later: once more, by him or by a steady man within 12 m ("Ask them for aircraft."). Never a third time.
- **Sent or Answered** (you drew your own line): "They're sending one.", within 2 s of your click. Then, while it is on its way, one more at most from a man within 12 m. "Right there. All of it." only for bombs.
- **Over,** or he is dead, down or out of the squad (looked up by `Born`): nothing.
- It is one of the three on screen and takes the place of a Quiet or Fight one if all three are taken. It counts among the 4 in 20 s but is never refused by it, nor by the squad's 8 s of rest or the words' 3 minutes.
- It keeps every rule of place (3.3): no room, no bubble. The radio line over the small map is there at every zoom, so the request is never lost.
- Nothing above 2x, as for all bubbles; the radio line goes on up to 8x.

On top of that, for the whole screen:
- **At most 3 showing.** One for each squad, two only when the second answers the first. All labourers in view count as one squad, and so does each gun's crew.
- **1.5 s between two new ones,** 0.5 s if the new one is Urgent.
- **(critic)** **At most 4 in any 20 seconds,** so 12 a minute. Of those 4, at most 2 are Fight or Quiet, and the last is kept for importance 1. (The draft had 12 in any minute. A big fight would have used them all in about 9 seconds and then been silent for 50, deaths too.)
- **(critic)** **The same squad rests 8 s** after it has spoken, except for importance 1 and answers.
- **(critic)** **Once for a thing that everybody shares:** an order given to several squads, the fight being over, nightfall and dawn are said by one man in view, then not again for that order, fight or day.
- **(critic)** **The chance is thrown once for each thing that happens,** not at every look. Thrown four times a second, "one in two" would mean always. For things that last (pinned, digging, quiet) it is thrown when they begin, then again after that squad's wait.
- **The same words:** **(critic)** not again for 3 minutes (the draft: 90 s), and not the line last said for that situation. Marked lines (`*` in section 4), and every line the owner writes into a slot: not again for 5 minutes. (The draft also barred the last three said. Where only two or three lines fit, that would have silenced the situation for good.)
- An answer counts as one of the 4. With none left, nobody answers.
- If every line that fits was said lately, he says nothing. Silence is better than a repeat.

**(critic) Worked out on paper, one minute each, zoomed in:**
| Scene | The draft | Now |
|---|---|---|
| 60 men in a hard fight, seven squads | 12, nearly all in the first 10 s | **12 at most,** four at a time, then a lull. About 30 s of bubbles in 60, so often none is showing. With no deaths, at most 9; with only shooting and reloading, at most 6 |
| Six squads side by side, in that fight | 12, and one squad could have said them all | 12 at most, about two from each squad |
| The same six, sent off by one order | up to six sergeants, one after another | 1 for the order, then 1 or 2 |
| The same six, waiting | up to 4, with answers up to 8 | 1, sometimes 2, each perhaps answered |
| A quiet base: diggers, haulers, builders, idle squads | up to 6, with answers up to 12 | **about 1.** Never over 2, and 4 bubbles with answers |

### 2.2 How long
| Words | Shows for |
|---|---|
| 1 or 2 | 2.0 s |
| 3 | 2.4 s |
| 4 | 2.8 s |
| 5 | 3.2 s |

Comes in over 0.1 s, goes out over 0.3 s, both inside those times. Counted by the clock on the wall, so 2x doesn't shorten it. Pause holds what is showing and starts nothing new.

### 2.3 At what zoom
| View, metres across | What |
|---|---|
| Under 90 | All there |
| 90 to 140 | Fading with the zoom. A new one starts only under about 110, so none is born half gone |
| Over 140 | None. Nothing is worked out either: one comparison a frame |

- **(critic)** On a 1920 wide screen a man is about 27 pixels tall at 90 m, 21 at 110 and 16 at 140 (worked out with the camera's tilt, not seen; the draft forgot the tilt and said 31 and 25). The close-up look ends at 80 m and the medic sign at 220 m, so this lies between them.
- The bubble is the same size on screen at every zoom.
- Nobody speaks in the first second after you zoom in. **(critic)** The same after the view jumps (the small map, Home, a number key), and a man who has just come into view is first only looked at: else everybody would "just have begun" reloading. What already happened is not told late. What still holds (pinned, out of rounds) may be said.
- **Above 2x, nobody speaks.** At 4x and faster nobody could read it.

### 2.4 How the most important wins
1. Four times a second, list who has something true to say. **(critic)** What happens between two looks waits for the next one, a quarter of a second at most.
2. Lowest importance number first. Within the same number: a man of a squad in hand, then the nearest to the middle of the view (or to the mouse if it is over the land).
3. **(critic)** Offer the first **eight** on the list for room (section 3.3), all in one go. The first that fits speaks. Nobody fits: nobody speaks. (With three, a squad in hand would hardly ever have spoken: section 3.3.)
4. **Nothing waits in a queue.** What can't be said within half a second is dropped.
5. With three showing, an Urgent one may take the place of a Quiet or importance 6 one that has shown for 1 s. Importance 1 to 4 is never cut short for another.
6. A bubble goes at once if its man dies, goes where you can't see him, or leaves the screen.
7. **(critic)** **No Quiet line at all while there is a fight in view, nor for 60 s after it:** nobody grumbles about his boots next to a dying man. **After a man dies,** no line from a slot is said within 60 m of him for 60 s, except the "badly hurt man's message" slot.

### 2.5 The situations
**P**: read from what the men show and what just happened. **T**: also asks that one man's thought, once, as he is about to speak. **(critic)** Something free must point to him first, because nobody can ask every man online: 17, he ducks or fires blind; 18, his magazine is empty and he isn't reloading, or his squad's ammunition is low; 22, he has aimed for a second without firing; 23, his squad holds fire; 25, his squad moves with bugs in view. No answer yet: he doesn't say a T line.

| # | Situation | Imp. | Who speaks | Read from | |
|---|---|---|---|---|---|
| 1 | A man of his squad goes down, alive | 1 | The nearest on his feet, within 12 m | `Marks` gains CallsMedic, or `Downed` | P |
| 2 | A man of his squad is killed | 1 | The same | `Death` | P |
| 3 | The sergeant goes down or is killed | 1 | The same | The same, `Role` 1 | P |
| 4 | Another man takes the squad | 1 | He does, 2 to 4 s later | his `Role` becomes 1 | P |
| 5 | Shells, pods, stones about to land | 1 | A man within 15 m, 1 to 3 s before | `CopyRounds`, (critic) a bug's only where we watch it fly | P |
| 6 | Our own fire lands close | 1 | A man within the blast's reach plus 8 m | our `Blast` near him | P |
| 7 | Hit, still up | 2 | He does | `Hit`, he lives | P |
| 8 | He breaks and runs | 2 | He does | `Broken` | P |
| 9 | A bug has hold of a man | 2 | The nearest mate | `Move`, `Killer` | P |
| 10 | Fire, gas or glue here | 2 | A man inside it or at its edge | `Fire`, `Gas`, `Spray` | P |
| 11 | The ground moves | 3 | A man within 15 m | `Heave`, only if our side may see it | P |
| 12 | A big bug close (Shield, Tunnel, Hill, Glue, Flame, Pit bug, Hive guard) | 3 | A man within 35 m, the bug on our side's list | the bug's body and kind | P |
| 13 | Bugs all over them | 3 | Any of them | four or more bugs within 4 m | P |
| 14 | The medic reaches a man | 4 | The medic | `Act` Tend, Compress, DragMan | P |
| 15 | A wounded man treated or carried | 4 | He does, if he isn't gassed | `Marks`, `Act` | P |
| 16 | Bugs seen first | 5 | The man nearest them | first bug in view of the squad after 30 s without | P |
| 17 | Pinned | 5 | He does | `Act` TakeCover or BlindFire, reason Pinned | T |
| 18 | Out of rounds, or nearly | 5 | He does | `CopyMan` rounds and magazines | T |
| 26 | Falling back | 5 | Sergeant, else any | the squad's order, `Job` PullingBack | P |
| 29 | Clearing a building | 5 | The men at the door or inside | `Act` Stack, EnterRoom; `Secured` | P |
| 19 | Reloading | 6 | He does | `Act` Reload | P |
| 20 | Grenade, rocket, charge | 6 | He does | `Act` Throw; a rocket's `Shot`; the job | P |
| 21 | He brings one down | 6 | He does. A small bug: one chance in ten. A big one: always | `Hit` by him, then `Death` | P |
| 22 | A mate in his line of fire | 6 | He does | reason FriendsTooNear | T |
| 23 | Holding fire with bugs in view | 6 | Sergeant, else any | `HoldsFire`, (critic) a target we can see: his thought may name one heard but not seen | T |
| 24 | An order passed on | 6 | The sergeant | `Act` Signal | P |
| 25 | Round the side, up in turns | 6 | Sergeant, else any | `Job` Flanking, choice Bound | T |
| 27 | He pulls himself together | 6 | He does | `Broken` ends | P |
| 28 | A bug building or hole is gone | 6 | A man within 40 m | `Wrecked`, theirs | P |
| 30 | A gun crew at work | 6 | That crew | `Act` Lay, Load, Pull, Spot | P |
| 34 | The fight is over | 6 | Sergeant or medic first | 15 s after the last bug near the squad | P |
| 31 | Digging in | 7 | The diggers | `Job` Digging, Entrenching | P |
| 32 | Hauling and building | 7 | Labourers, Engineers | `Job` | P |
| 33 | Quiet, nothing to do | 7 | Any. Only with no fight in view for 60 s | squad `Idle` or holding | P |
| 35 | Nightfall, dawn, a bar earned | 7 | Any | the war's clock; `Rank` | P |
| 36 | Answers | as the first | A second man within 15 m, 0.8 to 1.5 s later | see the line | P |
| A1, A3 to A7 | Aircraft | 1 to 7 | see section 7 | | P |
| A2 | A sergeant asks you for aircraft | Ask, before 1 | The sergeant in `AskNow`, then a man within 12 m | `AskNow`, its state | P |

**(critic)** The distances, waits and counts in this table are in `planet.json` with the other numbers, each with its settings line (section 6). `data/comments.json` holds only words, who may say them, when, and each situation's place in the order.

**Not in the list on purpose**
- **Calling for a medic, by the wounded man himself.** The medic sign over him already says it.
- **Flares.** Shelved by the owner.
- Anything the game wants to tell the player. Men talk to each other, never to him.
- Bugs never speak.

---

## 3. The look

### 3.1 The bubble
- One line. Never two, never wrapped. White letters, sentence case, **14 points** (the interface's reading size, so about 14 pixels at 1080p and following the interface size).
- A pill with round ends in the same dark glass as our labels, and a small tail pointing at the speaker (**(critic)** two short strokes: the interface has boxes and strokes, no triangle). No icon, no colour bar, no thin edge. So it can't be taken for a label: labels are square-cornered, with an edge.
- About 22 points high, 60 to 190 wide.
- No colour for meaning. The words do that.
- The mouse goes through it.

### 3.2 Where it sits
- Its tail ends just over his head, where the man is **drawn**, between two steps (`CommandsDraw.Head` and `Where` do this right; `HoverLabel.Where` would make it jerk). Standing 2.1 m, lower when he kneels, lies or is carried.
- **It stays by its man:** at most 26 points from his head. No long leader line.
- It picks its place once (over him; else up and left; else up and right) and keeps it, so it never hops about. **(critic)** Nothing is drawn until the labels have been placed, so its time starts when it has found room, not when it was asked for. It only moves with the man.

### 3.3 Nothing overlaps: what gives way
**The comment always gives way. Nothing ever moves for a comment.** Labels place everything else first, then the comments in what is left.

| On screen | The comment |
|---|---|
| Panels, strips, small map, compass, top bar, words written on the land | Never over them |
| (critic) The online chat and its lines, "PAUSED" and other notices under the top bar, the small speed lines | Never over them. They are drawn after the labels and keep no place today: C2 makes them say where they are |
| A squad's name and status word (squad in hand) | Finds a place beside or above, or isn't said |
| Rings and health bars of men in hand | Never over one. New: the drawing of rings tells the labels where each ring is, and only comments look at that |
| Medic sign | Never over one. The man under the sign doesn't speak until a medic has him |
| Another man's head, near the speaker | (critic) A place clear of heads first. If there is none, it may hide a mate's head for its 2 or 3 seconds. Never a man who is down, or a medic at work |
| Rank marks | On his arm, in the model. Nothing to clash with |
| Hover words over a man | His own comment goes at once: the hover says more. Others find room or fade |
| Thoughts (F12) | The same. The readout is above everything |
| Building labels, ore, order numbers, fire seconds | Finds room or isn't said |
| Order lines on the ground | May run behind the bubble, as they run behind every label today |
| Another comment | Never |
| Under the mouse | Fades to a third, so you can see what is behind it |

**(critic)** **Will a squad in hand ever find room?** Nine men 4 m apart, seen at 110 m: about 70 points across and 50 down for each man, and the bubble is about 120 by 22. One and a half rings lie under the average place, so one place in five is free, two in five with all three places tried. So: offer eight men and not three, and within the same importance a man at the far edge of his squad goes first, since no ring lies above his head. Then there is nearly always one. What only one man can say ("I'm hit!") will sometimes be lost while his squad is in hand at the far end of the zoom. That is the rule working.

- If something more important comes to stand where a bubble is, the bubble fades in 0.15 s. It isn't moved.
- The status words (**Under fire, Wounded, Pinned, Broken, Routed**) are in none of the lines, so a man never reads out his squad's sign.
- F10 hides comments with the rest of the interface. There is no other switch. (`DESIGN.md:177` says "can be hidden"; F10 is that.)

---

## 4. All the lines

**Passed by the owner, 12 December 2026** (four plain lines in A2 were added since: for smoke, a Billygoat, wounded and rounds). Plain lines only. Every joke, boast, slogan or belief is an empty `[LINE SLOT]`, and a slot stays silent in the game until he fills it. **(critic)** `GAME_BIBLE.md` keeps comedy out of the fighting ("The fighting is not a joke"), so the slots in 6, 12, 21, 28, 30, A3 and A4 may well stay empty.
- In brackets: who says it, and when it fits. Nothing in brackets: anyone, any time in that situation.
- **`*` marks 14 lines that carry the theme** by being calm about something ugly. Look at those first. Each is also kept rare.
- `{way}`: north, south, east or west, as the compass shows it. `{Bug}`: the name the game already uses ("Shield bug").
- 255 lines, 43 situations, 18 slots. Counted by a script: none over five words, no line twice.

**How the man picks his line**
| What | How it changes the line |
|---|---|
| **Role** | Sergeants and medics have their own lines and take those first |
| **Old hand** | Two bars or more, or veteran. **Green**: no bar and green |
| **Shaken** | His nerve is under 45 in 100. A nervous man is shaken already under 60, a steady man only under 36 (critic: at 30 he would never be, because men break at about 28) |
| **Steady** | Not shaken |
| **Hasty or patient** | A hasty man takes the shortest line that fits, a patient man any |
| **The rest** | Lines that fit who he is count double. Then chance |
| **(critic) Not known** | Online, his nerve and temper may not have arrived: then only lines with nothing about nerve in brackets |

**1. A man of his squad goes down, alive** (importance 1)
- Man down!
- Medic! Over here!
- He's hit! He's hit!  (shaken)
- Somebody help him!  (green)
- Get a medic up here.  (sergeant)
- Stay down. Keep still.  (old hand)

**2. A man of his squad is killed** (importance 1)
- He's gone.  (steady)
- They got him.
- We lost one.  (sergeant)
- He's dead. He's dead.  (shaken)
- No. Get up. Get up.  (green)
- Another one gone.  (old hand; not the squad's first)
- Leave him. Keep firing. *  (sergeant; bugs near)

**3. The sergeant goes down or is killed** (importance 1)
- Sergeant's down!
- We lost the sergeant!  (killed)
- Sergeant? Sergeant!  (shaken)
- Who's in charge?  (green)
- Sergeant's hit. Keep firing.  (old hand; bugs near)

**4. Another man takes the squad** (importance 1)
- On me now.  (sergeant)
- I've got the squad.  (sergeant)
- Listen to me now.  (sergeant)
- Nothing changes. With me.  (sergeant, old hand)
- All right. It's me now.  (sergeant, green)

**5. Shells, pods or stones about to land here** (importance 1)
- Incoming!
- Get down!
- Into cover! Now!  (sergeant)
- Down, down, down!  (shaken)
- It's coming right here!  (green)
- Stones! Heads down!  (a Bomber bug's stone)

**6. Our own fire lands close** (importance 1)
- That's ours! Too close!
- Those are our guns!
- Stop! We're here!  (shaken)
- Get clear of it!  (sergeant)
- Close. Carry on. *  (old hand; nobody hit)
- [LINE SLOT: a dry remark about the gunners, nobody hurt]

**7. Hit, still up** (importance 2)
- I'm hit!
- I'm hit. Still here.  (steady)
- My leg! My leg!  (shaken; he limps now)
- It cut me!  (a bug beside him did it)
- I'm bleeding!  (green)
- Just a cut.  (old hand; a small hit)
- I can still shoot.  (steady)

**8. He breaks and runs** (importance 2)
- I can't! I can't!
- We have to go!
- Too many of them!  (many bugs near)
- I'm not staying here.
- Run!
- Let me out!  (in a trench or a room)

**9. A bug has hold of a man (a mate speaks)** (importance 2)
- It's got him!
- Shoot it! Shoot it!
- Get it off him!
- Let go of him!  (shaken)
- Hit it, not him.  (sergeant)

**10. Fire, gas or glue where he stands** (importance 2)
- Gas! Get out!  (gas)
- Can't breathe in this.  (shaken; gas)
- Fire! Get back!  (fire)
- It's burning! Move!  (sergeant; fire)
- I'm stuck in this.  (glue, and he is slowed)
- Glue! Don't step there.  (glue beside him)

**11. The ground moves** (importance 3)
- The ground's moving!
- They're under us!
- Something's digging.  (steady)
- Feel that?  (green)
- Get off that spot!  (sergeant)
- Under us. Wait for it.  (old hand)

**12. A big bug close** (importance 3)
- {Bug}! Close!
- {Bug}, coming at us!  (it comes this way)
- {Bug} to the {way}!  (steady)
- Go round its side.  (sergeant; a Shield bug, and men of his are going round it)
- It's huge. It's huge.  (green)
- Let it come. Wait.  (old hand)
- [LINE SLOT: a green man's first sight of one]

**13. Bugs all over them** (importance 3)
- They're all over us!
- Watch your backs!  (sergeant; bugs on two sides)
- Keep them off me!  (shaken)
- They're in the trench!  (he is in a trench)
- Use the blade!  (old hand)
- Stand still and shoot.  (sergeant, old hand)

**14. The medic reaches a man (the medic speaks)** (importance 4)
- I've got you.  (medic)
- Let me see it.  (medic)
- Hold still.  (medic)
- Look at me.  (medic)
- Press here. Hard.  (medic; treating, not dragging)
- Don't look at it.  (medic; a limb gone)
- I'm taking you back.  (medic; dragging)

**15. A wounded man being treated or carried** (importance 4)
- Is it bad?
- I'm cold.  (badly hurt)
- Don't leave me here.  (shaken)
- Thank you.  (steady)
- Where's my rifle?  (old hand; on a stretcher)
- I can walk. I can.  (green; on a stretcher)
- [LINE SLOT: a badly hurt man's message home (rare, serious)]

**16. Bugs seen first** (importance 5)
- Bugs to the {way}.
- Here they come.  (they come this way)
- Movement, {way}.  (steady; few, far)
- I see them. {Way}.
- So many of them.  (green; many)
- Let them come closer.  (sergeant; out of range)

**17. Pinned** (importance 5)
- Can't move!
- Can't get my head up!
- Stay down. Stay down.  (sergeant)
- I'm stuck here!  (green)
- Somebody shoot back!  (shaken)
- Wait. It'll ease off.  (old hand)

**18. Out of rounds, or nearly** (importance 5)
- I'm out!  (none left)
- Last magazine.  (one left)
- I need rounds here!
- Anyone got rounds?  (green)
- Slow down. Save rounds.  (sergeant; the squad is low)
- Nothing left. Blades.  (old hand; none left)

**19. Reloading** (importance 6)
- Reloading.
- Empty. Cover me.  (empty, bugs near)
- Changing over.  (steady)
- Come on, come on.  (shaken)
- One second.
- Watch my side.  (old hand; bugs near)

**20. Grenade, rocket or charge** (importance 6)
- Grenade out!  (grenade)
- Throwing!  (grenade)
- Down the hole with it. *  (grenade into a bug hole)
- Clear behind me!  (rocket)
- Rocket going out!  (rocket)
- Charge is set. Back!  (charge)

**21. He brings one down** (importance 6)
- Got it.
- Got one! I got one!  (green)
- That one's done.  (steady)
- Next. *  (old hand)
- Big one's down!  (a big bug)
- Is it dead? Is it?  (shaken; a big bug)
- [LINE SLOT: a boast]

**22. A mate in his line of fire** (importance 6)
- Move! I can't shoot!
- Down in front!
- Ours in front. Waiting.  (steady)
- Get out of the way!  (shaken)
- Shift over, will you?  (old hand; no bugs close)

**23. Holding fire with bugs in view** (importance 6)
- Not yet.  (sergeant)
- Wait for it.  (sergeant)
- Nobody shoots yet.  (sergeant)
- I've got one lined up.  (green)
- Say when.  (steady)
- They're right there.  (shaken; close)

**24. An order passed on** (importance 6)
- On your feet.  (sergeant; they were resting)
- Moving. With me.  (sergeant)
- Pack up. We're going.  (sergeant)
- {Way} side. Keep together.  (sergeant; a move)
- You heard. Move.  (sergeant, old hand)
- Dig in here.  (sergeant; told to dig)

**25. Going round the side, or moving up in turns** (importance 6)
- Going round. Cover us.  (sergeant; round the side)
- Stay close behind.  (sergeant; round the side)
- Go. I'm covering.  (his half shoots)
- Your turn. Go.  (steady; his half shoots)
- Wait for me!  (green; his half moves)

**26. Falling back** (importance 5)
- Pull back!
- Back, back, back!  (shaken)
- Slowly. Keep shooting.  (sergeant)
- We can't stay here.
- Leave it. Come on.  (sergeant, old hand)

**27. He pulls himself together** (importance 6)
- I'm all right.
- Give me a second.
- I'm still shaking.  (green)
- Sorry. I'm back.  (green)
- Where do you want me?  (old hand)

**28. A bug building or hole is gone** (importance 6)
- It's down.
- Good. Next one. *  (sergeant; another stands near)
- Burn what's left. *  (sergeant; a flamer with them)
- Nothing moving in there. *  (steady)
- Look at it burn. *  (green; it burns)
- Fill it in. *  (sergeant; a hole, Engineers there)
- [LINE SLOT: why it was right to do (what he believes)]

**29. Clearing a building** (importance 5)
- On the door.  (sergeant; at the door)
- Go. Go.  (sergeant; at the door)
- Watch that corner!  (inside)
- Room's clear.  (inside 3 s, no bug seen in it)
- Stay off the windows.  (old hand; inside)

**30. A gun crew at work** (importance 6)
- Loaded!  (the loader)
- On target.  (the layer)
- Ears!  (about to fire)
- Same place again. *  (sergeant; the same target)
- Keep them coming.  (sergeant; shells by the gun)
- Last few shells.  (shells low)
- [LINE SLOT: a gun's nickname, or what they shout as it fires]

**31. Digging in** (importance 7)
- Deeper here.  (sergeant)
- This is hard digging.
- Mind your feet.
- That'll do.  (sergeant, old hand; just finished)
- Not deep enough yet.  (steady; not done yet)
- My hands are raw.  (green)
- [LINE SLOT: a joke about digging]

**32. Hauling and building** (importance 7)
- This one's heavy.  (carrying)
- Coming through.  (carrying, men near)
- Hold that end.  (two men on it)
- Put it down here.  (just set down)
- Where's this going?  (green; carrying)
- Nearly up.  (steady; almost built)
- [LINE SLOT: a labourer's remark about soldiers]

**33. Quiet, nothing to do** (importance 7)
- See anything?  (answered: 36)
- Still there?  (answered: 36)
- Anyone got water?
- My boots are finished.
- Get some rest.  (sergeant)
- Quiet out there.  (steady)
- I don't like this.  (green)
- [LINE SLOT: a joke between two men who have waited too long]
- [LINE SLOT: a man talks about home]
- [LINE SLOT: a grumble about the ship or the Registry]
- [LINE SLOT: what one man thinks the bugs are]

**34. The fight is over** (importance 6)
- Is everyone all right?  (sergeant; answered: 36)
- Who's hurt?  (medic)
- Check your rounds.  (sergeant)
- Is it over?  (green)
- I need to sit down.  (shaken)
- I can't see any more.  (steady; none in view)
- Make sure they're dead. *  (sergeant; dead bugs near)
- [LINE SLOT: relief, the line that breaks the silence]

**35. Night falls, day breaks, a bar earned** (importance 7)
- Getting dark.  (dusk)
- Can't see a thing.  (night, no lamp near)
- Eyes open tonight.  (sergeant; dusk)
- Sun's coming up.  (dawn)
- That's the night done.  (dawn, fought that night)
- You've earned that one.  (sergeant; a man near got a bar)
- Thank you, Sergeant.  (green; he got a bar)
- [LINE SLOT: first light on ground we burned]
- [LINE SLOT: his mates tease him]

**36. Answers (the second man)** (as important as the line it answers)
- On my way.  (medic; to 1, a medic has set off)
- I've got your side.  (to 19, he is shooting)
- Here. Take these.  (to 18, he is handing out)
- Nothing.  (to "See anything?", no bug in view)
- Still here.  (to "Still there?")
- All here.  (to "Is everyone all right?", none lost)
- Not all of us.  (to the same, a man lost)

**A1. A strike is coming, our men near the line** (importance 1)
- Smoke's out. Stay back!  (sergeant)
- Clear the line! Run!  (sergeant; he is inside it)
- It's going to hit us!  (shaken; he is inside it)
- Here it comes.  (steady)
- They're coming in low.  (the aircraft is in view)

**A2. A squad asks you for a strike** (class Ask: always said)
- We need a strike here!  (sergeant; asking for bombs)
- We need smoke here!  (sergeant; asking for smoke)
- We need a Billygoat here!  (sergeant; asking for one)
- Fly our wounded out!  (sergeant; asking for a Lifter Mach 1)
- Fly us some rounds!  (sergeant; asking for a Lifter Mach 1)
- Ask them for aircraft.  (steady; asking)
- They're sending one.  (sergeant; you sent it)
- Right there. All of it. *  (old hand; you sent bombs)
- Hurry up, hurry up.  (shaken; it is on its way)

**A3. After a strike** (importance 6)
- Good hit.  (steady; bugs died)
- Nothing left of them. *  (none left on the line)
- My ears.
- Again. Same place. *  (sergeant; some left)
- Some of ours were there.  (one of ours died by it)
- It missed.  (old hand; none died)
- [LINE SLOT: the cheer]

**A4. Gunship crew, over the men** (importance 6)
- We're above you.  (just arrived)
- I see them. Firing.
- Keep low down there.
- Empty. Going home.  (going to reload)
- Back again.  (back from it)
- We're hit. Still flying.  (hit, not down)
- [LINE SLOT: a gunner pleased with his work]

**A5. Lifter crew, loading and unloading** (importance 4)
- Get in! Get in!  (bugs near)
- Doors open. Go!  (set down)
- Mind the stretchers.  (wounded aboard)
- That's all. Going up.  (leaving)
- One at a time.  (on the ropes)
- [LINE SLOT: the crew chief's welcome aboard]

**A6. An aircraft comes down** (importance 1)
- Hold on!  (still falling)
- We're going down!  (still falling)
- Watch it! Coming down!  (a man under it)
- Nobody got out.  (steady; a man near the wreck)
- Stay clear. It's burning.  (sergeant; near the wreck)

**A7. Ground crew at the airstrip** (importance 7)
- That one's loaded.  (a load just hung)
- Clear the runway!  (an aircraft leaving)
- Careful with that.  (hanging bombs)
- Patch that hole first.  (it came home hit)
- Four out, three back.  (old hand; four flew, one was lost)

**What no line may do:** explain the game, tell the player what to do, name another game, say the theme, joke over a death, or say something that isn't so. (There are no names for men in the game yet. If they come, situations 1 and 2 gain a line with his name in it.)

---

## 5. Who sees what

| Playing as | Sees |
|---|---|
| **Our side, alone** | Comments of all our men in view, whoever commands the squad |
| **Our side, online** | The same. Each PC works out its own, so **nothing is sent and no protocol number changes for this** |
| **Allies online** | There are none today: an online war is one of us against one of them. If two people ever share a side, both see the comments of every man of that side, and not always the same words |
| **The bug player, alone or online** | None. Bugs don't talk, and our men's words would tell him who is empty or afraid. The hover words and the medic sign keep the same rule. The host's PC knows our men's minds, so this must be asked for outright: no comments unless `c.Me` is Humans |
| **Spectate** | All our men, as above. It opens wide, so you zoom in first |
| **Direct control (T)** | Men within 40 m whom you can see from there ((critic) nothing tells the window that today: for the one man about to speak, check a few ground heights and the buildings between; not for every man). At most 2 at once. Never the man you are, never over the round counter, the squad boxes, the hint or the middle of the screen (240 by 160 points round the sight) |
| **Map, menu, end screen** | None |

**Men you can't see don't speak:** in trucks never; in a bunker or a room only while it is drawn cut open.
**Nothing hidden is given away:** every happening is asked `war.Hides` first. A direction is said only for a bug our side sees. **(critic)** More, after reading the code:
- The list of bodies already leaves out bugs our side can't see (`BattleSim.cs` ShowBodies), so counting bugs from it is safe. Count from nothing else.
- **The list of rounds in the air does not.** On your own PC `CopyRounds` gives every pod and stone, seen or not (`BattleSim.Rounds.cs:55`; only the online guest's list is filtered, `NetHost.cs:435`). Study 15 was wrong here. "Incoming!" for a bug's round is said only where `WatchedAt` is true for the place it is now, as the round's own picture does (`FxRounds.cs:23`). Else a man would warn of a pod nobody can see.
- A man's thought may name a bug he only hears. It is used only if that bug is on the list of bodies.
- **The men are judged by what our side sees, never by the truth.** "Nothing.", "I can't see any more." and "Room's clear." may be wrong when a bug hides, and a hidden bug near never makes the men go quiet: that silence would give it away.

---

## 6. Numbers

In `data/battle/planet.json` `look.comments`, with lines in `data/battle/settings.json` (Planet page, group "Comments"), as the close-up look has. The words are in `data/comments.json`.

| Key | Number | Says |
|---|---|---|
| `near`, `far` | 90, 140 | View in metres: all there below, gone above |
| `startShare` | 0.6 | How much must be faded in before a new one starts (about 110 m) |
| `afterZoom` | 1.0 s | Quiet after zooming in |
| `most`, `mostDirect` | 3, 2 | On screen at once; in direct control |
| `gap`, `gapUrgent` | 1.5, 0.5 s | Between two new ones |
| `window`, `inWindow` | 20 s, 4 | (critic) At most so many in so long |
| `windowFight`, `keepFirst` | 2, 1 | (critic) Of those, at most so many Fight or Quiet; kept for importance 1 |
| `squadRest` | 8 s | (critic) The same squad's rest after speaking |
| `manUrgent`, `manFight`, `manQuiet` | 10, 25, 300 s | Same man again |
| `squadUrgent`, `squadFight`, `squadQuiet` | 10, 15, 180 s | Same squad, same situation |
| `viewUrgent`, `viewFight` | 4, 8 s | Same situation in view |
| `viewQuiet` | 40 s | (critic) Between any two Quiet ones in view |
| `chanceFight`, `chanceQuiet`, `chanceSmallKill` | 0.5, 0.5, 0.1 | Chance he says it |
| `sameWords`, `rareWords` | 180, 300 s | The same line again; marked lines and slots |
| `showShort`, `showWord`, `fadeIn`, `fadeOut` | 2.0, 0.4, 0.1, 0.3 s | Two words; each word more; fades |
| `drop` | 0.5 s | Too late to say it |
| `answerFrom`, `answerTo` | 0.8, 1.5 s | When the second man answers |
| `shaken`, `shakenNervous`, `shakenSteady` | 0.45, 0.6, 0.36 | Nerve under which he sounds afraid |
| `afterDeath`, `deathNear` | 60 s, 60 m | No lines from slots so long, so near |
| `quietAfter`, `freshAfter`, `overAfter` | 60, 30, 15 s | No fight in view (critic: a living bug we see, or a man of ours hit) before Quiet talk; no bugs before "seen first"; no bugs before "over" |
| `fastest` | 2 | Highest game speed with comments |
| `askAgain`, `askNear`, `askSent` | 12 s, 12 m, 2 s | A request said once more; who else may say it; "They're sending one." this soon after your click |
| `directMetres` | 40 | How far off a man may speak in direct control |
| `size`, `reach` | 14, 26 points | Letters; furthest from his head |
| `look` | 4 a second | How often the men are looked over |
| `offers` | 8 | (critic) How many men are offered for room at once |
| `mate`, `round`, `ownFire`, `heave` | 12, 15, 8, 15 m | (critic) How near a man must be: a mate down, a round landing, beyond our own burst, moving ground |
| `bigBug`, `crowdMetres`, `crowdBugs` | 35 m, 4 m, 4 | (critic) A big bug close; bugs all over them |
| `wrecked`, `answerNear` | 40, 15 m | (critic) A bug building gone; who may answer |
| `roundFrom`, `roundTo` | 3, 1 s | (critic) Warns of a round this long before it lands |
| `leadFrom`, `leadTo` | 2, 4 s | (critic) When the new man in charge speaks |

**(critic)** No setting may work as an off switch: the lowest `most`, `inWindow` and `near` a settings line allows are 1, 1 and 30 m, and `far` is always above `near`.

A line in `data/comments.json`:
```json
{ "reload": { "importance": 6, "lines": [
  { "say": "Reloading." },
  { "say": "Come on, come on.", "who": "shaken" },
  { "say": "Watch my side.", "who": "old", "when": "bugsNear" } ],
  "answer": { "say": "I've got your side.", "when": "shooting" } },
  "quiet": { "importance": 7, "lines": [ { "slot": "a joke between two men who have waited too long", "say": "" } ] } }
```
- **An empty slot, or any text with `[LINE SLOT` in it, is skipped by the reader.** Nothing guards that today.
- A line over five words is skipped and noted in the log. A missing or broken file means no comments, never a crash.
- The file lies outside `data/battle`, so a player who edits the words can still play online (the files check covers `data/battle`, `data/paint` and `bug_names.json`).

---

## 7. Aircraft (with plan 20)

Situations A1 to A7 in section 4. They use the same limits and the same three places on screen.
- **Men under a strike:** from the smoke (A1), after it (A3). The man who points says nothing of his own.
- **A sergeant who wants one:** A2, by `AskNow` (2.1).
- **The rest of it:** A1 goes with the "run clear" rule of plan 20, 3.4, so a man says "Clear the line! Run!" while he does it.
- **Our own bombs on our own men** give situations 1, 2 and 6 too, and afterwards "Some of ours were there." Nobody in the game says more about it.
- **Crews speak only when the craft is slow or still:** a gunship over the men, a lifter landing or on the ropes, either of them coming down, the ground crew. **(critic)** **Nobody speaks from a wreck: the crew die, and so does anyone aboard** (the owner). Only men on the ground near it speak after. A strike craft falls too fast to read. **A strike craft in its pass says nothing:** at 70 m/s no one could read it. The tail points at the craft, where it is drawn.
- These are text in a bubble. No voice, and no radio click either: the click belongs to the radio line alone (plan 20, 8.6).
- **The medics' Lifter Mach 1** (plan 20, 5.7) uses the same A5 lines: "Mind the stretchers.", "That's all. Going up.". The Medic team's own men say the medics' lines (14) while they load.

---

## 8. Tracks

Same way as plan 20, section 10: one pull request a track, merged on `REVIEW: CLEAN`, one report each. No behaviour tests.

| # | Track | Files | Needs | Done when |
|---|---|---|---|---|
| **C0** | **docs** | With plan 20's track 0: `docs/v0310-contract.md` names this plan and the owner's answers; `docs/PLAN.md` section 1 gets his words (the review bot reads it); `DESIGN.md:177` brought up to date; (critic) the 18 slots listed in `GAME_BIBLE.md` section 15, where drafts of jokes wait | Nothing: he has answered | Merged first |
| **C1** | **lines** | New `data/comments.json`, new `Play/CommentLines.cs` (reads it once, fills in the directions and bug names once, so no text is made while playing), new `War/PlanetLook.Comments.cs` with its hook in `PlanetLook.cs`, `planet.json`, `settings.json` (with lowest and highest values that can't switch it off), a line in `tools/release_needs.txt` | Plan 20 track 1 (it also edits `settings.json`) | Every cleared line is in, every slot is empty and skipped, every number has its settings line, a missing file does no harm |
| **C2** | **bubble** | `Play/Labels.cs` (a list of its own for speech, placed after all labels; its pill and tail; rings and heads only speech looks at; it answers "placed" or "no room"), `Play/CommandsDraw.cs` (says where rings are), `Play/DirectHud.cs`, `DirectHud.Sky.cs`, the two small speed lines in `PlayApp.App.cs`, (critic) the notices in `PlayApp.cs` `TopLine` and the chat and lines of `OnlineWarPart.cs` (keep their places; the last four are drawn after the labels, so their places must be told before) | C1 | By reading the code: speech is placed last, has the 26-point leash, never moves another label, and a bubble that loses its place fades |
| **C3** | **talk** | New `Play/CommentWatch.cs` (what changed on each man, what happened near him, kept by `Born`), new `Play/CommentPart.cs` (the limits, who speaks, which line), one entry in `PlayApp.Watching`. (critic) All limits live here once; C4 only adds situations | C2 | Situations 1 to 36 each have their code and their truth check; every limit of section 2 is there; returns at once when zoomed out, on the map, above 2x, or when `c.Me` isn't Humans |
| **C4** | **air** | New `Play/CommentAir.cs` | C3, plan 20 tracks 5 to 10 and 13 | A1 to A7 read the craft list, the calls, the strip and `AskNow`, and change nothing there. Every state of `AskNow` has its line or its silence |

**Beside plan 20**
- **C1 to C3 can go in as soon as plan 20's track 1 is merged.** Only C2 edits `Labels.cs`; plan 20's tracks 12 (picture) and 13 (hand) then just call it. C4 comes last, before Spectate (15) and the join (16).
- Plan 20's track 13 adds a screen for guns by hand (`DirectPart.Air.cs`). It must keep its places with `Labels.Keep`, as C2 does for the others.
- Nothing for the online contract, no icon (the player can't make or hold a comment), no key, no new model, no sound.
- One line in the patch notes.
- The basement PC builds it (`docs/v0310-contract.md`). It needs no model, picture, clip or sound.
- **The lesson of v0.3.9:** what C3 remembers of a man (last line, when he spoke, what he did last look) is kept by `Born` and cleared when that place in the list gets another man; what it remembers of a squad is cleared when the squad number is used again.

**The one crash check of the version** (plan 20, track 16) also does this: a request shown while its sergeant dies; a fight in view at 60 m with men dying, joining other squads and reloading; zoom out and in; T and back; a save loaded in the middle; the lines file missing once. It stays one check.

**Cost, worked out and not measured:** zoomed out, one comparison a frame. Zoomed in, the men in view are looked over four times a second, one thought is asked for a man about to speak, and at most three bubbles are drawn. Fixed lists (512 men; past that, the nearest to the middle). Nothing made each frame.
- **(critic)** **Never every man against every bug:** 512 men and 3,000 bugs would be 1.5 million distances a look, a hitch you would feel. One walk over the bodies counts the bugs into a coarse grid of 4 m squares over the view, and each man reads his own square and its neighbours.
- **(critic)** **Happenings:** a barrage makes hundreds in a tick. Keep at most 64 that are near the view and of a kind that counts, and look for who speaks at the next look, not for each one.
- **(critic)** **While the limits say nobody may speak, nothing is looked for** beyond keeping note of what changed.
- **(critic)** **The rings** are noted only while comments can show, as one box each, in a list that is kept.
- **(critic)** **Online,** thoughts share 30 questions a second with the ghosts of orders. This asks about one man a look at most: two questions, so never over 8 a second, and only when a comment may be said.

**Traps for the builder** (all from the map, section 9): never read `HeroShare.Last`, it is 0 on Low quality; (critic) `CopyRounds` holds what we can't see; keep men by `Born`, not `Id`; don't call `TakeMoved`; a `Death` doesn't name the killer; at 2x several steps come at once, so count in real seconds, and (critic) never more than a tenth of a second for one frame, so a hitch or an open menu doesn't use up a bubble's time; `HappeningKind.Wrecked` is sent for both sides.

---

## 9. Built by default, not asked
Bubbles are a dark pill, not bare text. All our men speak, also squads the computer's commander holds. Compass directions, not clock bearings. No comments above 2x. No switch; F10 hides them. Men have no names yet, so none is used. (critic) When there is no clear place, a bubble may hide a mate's head for 2 or 3 seconds. Wounded men call nobody themselves: the medic sign does. The crew of an aircraft may speak while it falls, and never after. Say so if any is wrong.

**Not known yet:** whether 90 and 140 m feel right, whether twelve a minute is too many, and how often a big squad in hand, with a ring on every man, leaves no room for a bubble. Those show only in play. The first two are numbers, the third is one rule.

---

## 10. Questions for the owner
None open. **The lines: yes, as written** (12 December 2026); the 18 [LINE SLOT]s stay silent until he writes them. These three are built by default, as he has not said otherwise. Two are numbers, the third is one rule:
- Comments start to show when the view is 140 m across and are all there at 90 m.
- Any of your men in view may speak, not only the squad you picked: at most three at once and twelve a minute.
- The bug player sees none of it. Spectate and direct control (T) do show it.

---

## 11. Critic
12 December 2026. Read against the repo at `5fa35370`. Nothing was built, run or changed there. Counted again by a script: (then) 251 lines, 43 situations, 18 slots, 14 marked `*`, none over five words, none twice, no status word in any.

**Would have gone wrong**
1. Twelve a minute could all come in the first 9 seconds. Now 4 in any 20 s (2.1).
2. "One in two" thrown at every look means always. Now once for each thing that happens.
3. Four Quiet situations of 40 s each made a quiet base chatter six times a minute, twelve with answers. Now one of any kind in 40 s, and none beside a fight.
4. One squad could have said everything. Now it rests 8 s.
5. "Never the last three said" would have silenced for good any situation where three lines or fewer fit.
6. **A leak:** the list of rounds in the air holds pods and stones nobody has seen (5). And a man's thought may name a bug he only hears.
7. Counting every bug for every man would have been a hitch (8).
8. Online, "out of rounds", "pinned" and "a mate in his way" would have needed a question about every man. Now something free points to him first (2.5).
9. Too strict to speak: with a ring on every man and only three men tried, the squad in hand would hardly ever have had room (3.3).
10. The online chat, "PAUSED" and the speed lines keep no place of their own, so a bubble could have lain under them (3.3, C2).
11. Distances kept in `comments.json` would have had no settings line. Moved to `planet.json` (6). No setting can go low enough to be an off switch.

**The owner's newest ruling:** crews of aircraft shot down die. Three lines by men alive at the wreck are gone; two by men on the ground are in their place (A6, 7).

**Lines changed:** Sounded like a film: "I'm not dying here", "You're coming with me", "Breathe. Just breathe", "I'll take it from here", "We made it to morning". A joke just after a sergeant's death: "I'm in charge? Right." Said something that might not be so: "Back to back!", "Ground's like stone", "Half a metre more", "Go round its side" (now only when they do). Clumsy: "Well done. Earned it." Added "They got him.": an ordinary man had only one thing to say when a mate was killed.

**Looked at and left:** 90 and 140 m, the bubble's look, who sees what, no protocol change, no new sound, the words file outside `data/battle`, the four questions. They hold. The lines were judged by ear, not searched for on the web.

**After the owner's answers, the same evening:** A2 was still "the man who points" in section 4; it is now the sergeant's request, joined to the rules through `AskNow`, always said. "Clear the rail!", "Wash that off first." and "one clot" are gone. Four lines added to A2. Track numbers and the aircraft crews brought into line with plan 20.
