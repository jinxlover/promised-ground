# v0.3.10 soldiers' comments: how other games do it (study, 12 December 2026)

The owner, 12 December 2026: *"Also in the next update running comments from the soldiers about their situation when zoomed in when zoomed out they dont appear, dont overspam it look to defilade"*.

Partner file: `15-comments-map.md` (what our own code already offers). This one is the outside world plus first numbers.
**Seen** = I watched it in video frames. **Said** = someone wrote it, link given. **Guess** = my reading.
Other games' names are for us only. No line of theirs is written here, only the kind of thing said. Ours are written fresh.

---

## 1. The short answer

1. **Defilade does it as text:** a tiny dark pill with a small tail over the man who speaks, 1 to 5 words, about 2 to 3 seconds, then a quick fade. Usually 1 or 2 on screen in a fight, 3 at a busy moment. Nothing when zoomed far out.
2. **Players like it.** One calls it an exceptional way to show why a man isn't obeying. The liking is tied to zooming in on a small drama.
3. **What they dislike is noise and crowding:** constant chatter burying useful news, and interface lying on top of the fight. Both are avoidable.
4. **The rule every good system shares:** few talkers, the most urgent wins, nobody repeats himself, and a line that is late is thrown away, never queued.
5. **We should be stricter than Defilade in three places:** no overlap, fewer repeats, bigger text. Those are its visible faults.

---

## 2. Defilade, close up

### How I looked
- The developer's own uncut match, "Official Demo Launch, Uncut RTS Gameplay" ([YouTube](https://www.youtube.com/watch?v=YfwYuUn_Xjs), 22 min, 1080p), played in the built-in browser. I stepped through it every 2 seconds (645 stills), picked out the small dark text boxes by their shape, and looked at them by eye. Some are missed, so counts are "about".
- Also a short on this exact feature ([YouTube](https://www.youtube.com/shorts/AiKpMe9sy8o)), two other players' videos, the developer's site and Steam page, and about 300 Steam forum threads searched for the subject.

### What it looks like (seen)
| Thing | What I saw |
|---|---|
| Shape | Rounded dark grey pill, nearly solid, white text, small tail pointing down at the man. One line of text, never two |
| Size at 1080p | About 17 to 20 pixels tall, 60 to 130 wide. Letters about 11 pixels: small |
| Size and zoom | **The same size on screen at every zoom.** It doesn't grow when you go in |
| Words | 1 to 5, mostly 2 to 4. Plain speech, often with an exclamation mark, sometimes trailing off for the badly hurt |
| Different from interface | Interface labels are capitals with a coloured bar. Speech is sentence case in a round pill. You never mix them up |
| Colour by meaning | None. A wounded man's pill looks like any other |

### How long (seen, 0.2 s steps)
- Three timed: about **3.2 s**, **2.4 s** and **1.8 s**, with the last 0.2 to 0.3 s a fade. Guess: longer lines stay longer, or a new line by the same man cuts the old one off.
- It pops in at full strength. A man shows one at a time. In one place the next pill came up where the last had just faded, about 0.2 s later.

### How many at once (seen)
- About 70 pills in about 55 of the 645 stills. So in an ordinary match **roughly nine tenths of the time there is none on screen**, because the player is zoomed out or looking elsewhere.
- In a fight at a working zoom: **1 or 2**, sometimes 3. I saw one still with 4 (a dig crew all talking).
- They come in **bursts**: several men speak within a few seconds of a shell or a contact, then it goes quiet.

### What sets them off (seen)
| Kind | How common |
|---|---|
| I'm hit, naming the body part; bleeding | Very common |
| Calling for a medic, asking to be fetched | Common |
| A friend's name when he falls | Rare, and the most moving |
| A helper talking to the man he is saving | Sometimes |
| Being shot at; can't tell from where; pinned; can't move | Very common |
| Enemy seen, with a direction or a clock bearing | Common |
| One down; I think we got them | Sometimes |
| Reloading and asking for cover; changing place; smoke out | Common |
| Holding here; stay in cover; squad, to me | Common |
| Work talk while digging | Only with a dig crew |

The developer lists three triggers: orders shouted, being hit, calling for a medic ([his site](https://defiladerts.com/), [Steam page](https://store.steampowered.com/app/5246700/Defilade/)). The video shows more.

### At what zoom (seen)
- Shown at the closest zoom and at the ordinary working zoom, where a man is small but you can make him out.
- At the widest zoom, none. At 18:06 the player pulled out from a trench fight that had three pills a few seconds before, and no pill showed for the next 6 seconds. (Guess: a cut by height, not chance.)
- Their voices do the same: the patch notes list battle voices as heard when you are zoomed in ([Steam news, 200K wishlists post](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/1847286114032316)).

### Status tags are a separate thing
- The site shows job words per man (in cover, pinned, going to a casualty, dragging, down) on the **squad card**, not as speech.
- A squad has one small badge over it on the field. Our v0.3.9 already covers both.

### Where it fails (seen)
1. **Pills lie on each other and on squad badges and place labels.** 11:20 and 15:00 to 15:03 of the same video are clear cases.
2. **The same line comes back.** The "holding" line turned up in at least four places in 22 minutes, "pinned" from several men inside 6 seconds.
3. **Small text.** At 1080p you have to look for it.

---

## 3. What Defilade's players say

There is little about the bubbles by name: the demo has been out 12 days. I found **no one complaining about the text bubbles**, and no one on the forum asking to switch them off.

| Said | Link |
|---|---|
| Bubbles are an exceptional way to show why a man doesn't fire or obey. He also wants a steady status bar, because a bubble is gone if you look late | [Close Combat ideas thread](https://steamcommunity.com/app/5246700/discussions/0/574934467727377718/) |
| Loves zooming in and hearing his men shout; the enemy side is silent up close and that breaks it for him | [Two things to add](https://steamcommunity.com/app/5246700/discussions/0/565927582465342891/) |
| The draw of the game is watching small dramas, and the pace leaves too little time to zoom in and see them | [Emergent drama](https://steamcommunity.com/app/5246700/discussions/0/565927582465425911/) |
| **Against:** constant radio chatter and breathing bury the useful news; small events reported like big ones. (About sound, but the lesson is the same.) A reply says he hears little and only when it matters | [Too much information](https://steamcommunity.com/app/5246700/discussions/0/574934148152674376/) |
| **Against:** the interface covers the only thing he came to see; lines and rings too thick; unit marks should show only when selected | [Covering your main attraction](https://steamcommunity.com/app/5246700/discussions/0/565927582465361238/) |
| Squad health isn't clear at a glance | [Squad status](https://steamcommunity.com/app/5246700/discussions/0/565927582465377119/) |
| Text too small to read | [UI scale](https://steamcommunity.com/app/5246700/discussions/0/565927582465301719/) |
| Under the launch video: lines should change with the squad's state, so men under heavy fire don't sound calm | [YouTube comments](https://www.youtube.com/watch?v=YfwYuUn_Xjs) |
| Preview: the men call out enemies to each other and it helps them feel real, yet it isn't always clear what a unit is doing | [gamefo.cz](https://gamefo.cz/en/2026/12/06/defilade-rts-preview/) |

A fan page says bubbles during prisoner questioning can be hidden in their settings ([defiladeguides.wiki](https://defiladeguides.wiki/updates/), second hand, not checked).

**What it tells us:** bubbles give charm and a hint. They are not the status display. Our squad icons and cards stay the status display.

---

## 4. Other games

### RimWorld: the Interaction Bubbles mod (text, the nearest match to ours)
Its numbers are in its open code ([settings](https://github.com/Jaxe-Dev/Bubbles/blob/HEAD/source/Settings.cs), [drawing](https://github.com/Jaxe-Dev/Bubbles/blob/HEAD/source/Core/Bubbler.cs)). As shipped:

| Rule | Number |
|---|---|
| Gone above a camera height | 40, where 11 is right down close |
| Size | Shrinks as you pull out, never more than 1.25 times |
| Stays | 500 ticks, about 8 s at normal speed, then about 1.7 s of fade. Follows game time, so a pause holds it |
| Per person | About 3, stacked, newest nearest the head |
| Strength | 90%. Drops to 20% under the mouse, and clicks go through it |
| Selected person | Drawn last, on top, pale yellow |
| **People called up to fight** | **No bubbles, by default** |
| Fast game speeds | Can be hidden above a chosen speed |
| Limit for the whole screen | None |

- **Liked:** much loved; people feel closer to their colonists ([comments](https://steamcommunity.com/sharedfiles/filedetails/comments/1516158345)).
- **Hated:** the cost in speed. It is the most repeated complaint there, and one man dropped it after years. Others: bubbles drawn over buttons, and long text re-wrapping and flickering as the camera moves.
- A later mod, [Simple Bubbles](https://steamcommunity.com/sharedfiles/filedetails/?id=3831735359), was made partly for speed and adds bubbles that push apart so they don't overlap (from a search summary; I couldn't open the page).
- **For us:** one line only, no wrapping, measured once, and a limit for the whole screen.

### Company of Heroes (voice)
- Company of Heroes 3 had to patch repetition **more than once**: the choice of line was changed so the *memorable* ones come back less, lines said twice in a row were fixed, and the announcer was told to repeat less about victory points ([Relic's patch notes](https://help.relic.com/hc/en-us/articles/39307744455571-Company-of-Heroes-3-Patch-Notes-Archive)).
- Patches also stopped one speaker talking over another, and added a useful warning: men inside a building that is about to fall now say so.
- Players remember the lines and accents for years and miss them when they are weaker ([voice lines thread](https://steamcommunity.com/app/1677280/discussions/0/4338735275598946942/)).
- **For us:** a striking line must be rarer than a plain one. A funny line heard five times is the worst line in the game.

### Men of War family: Gates of Hell (voice)
- Split opinion. One player calls the infantry chatter constant and terribly annoying, and is glad to find it can be switched off ([thread](https://steamcommunity.com/app/400750/discussions/0/5503948370862999832/)). Another misses the old talk that made him feel part of the battle ([thread](https://steamcommunity.com/app/400750/discussions/0/837250603130387836/)).
- Under a popular voice mod: good lines, but can they talk less? The maker says he had already cut it back ([comments](https://steamcommunity.com/sharedfiles/filedetails/comments/3120458938)).
- **For us:** the same lines are loved or hated by how often they come.

### XCOM 2 (voice)
- The anger is aimed at speakers who break in over the game to say the same taunt again, and at being told the same mission fact every time. The soldiers' own lines bother the same players far less ([thread](https://steamcommunity.com/app/268500/discussions/0/3211505894127871227/)).
- **For us:** comments are the men talking to each other, never telling the player what to do, and never stopping him.

### Half-Life 2 (Valve's public code)
- **One talker at a time per side.** A speaker takes a token for as long as his line lasts; everyone else on his side waits for it ([ai_speech.h](https://github.com/ValveSoftware/source-sdk-2013/blob/HEAD/src/game/server/ai_speech.h)).
- Each line can carry: a wait before it may be used again, use once only, and a chance of being said at all ([Valve's wiki](https://developer.valvesoftware.com/wiki/Response), read through a search summary).
- Their later talk: hold many lines, pick the one that fits the moment most exactly, and fall back to a plain one ([Elan Ruskin, 2012](https://gdcvault.com/play/1015528/AI-driven-Dynamic-Dialog-through); I read only summaries).

---

## 5. The rules that follow, with first numbers

First numbers only; the owner tunes. All go in data with a settings line each. No on/off switch.

### Zoom
- Full strength close in, faded out over a short band, **gone** at the height where a man is no longer made out as a man. Not drawn at all beyond it, so it costs nothing there.
- Use a fade band, not a hard line, so nothing flickers when the camera sits on the edge.
- Same size on screen at every zoom, as in Defilade, but **letters at least 14 pixels at 1080p** (theirs are about 11), following our interface size.

### How many
| Rule | First number | Why |
|---|---|---|
| On screen at once | 3 | What Defilade shows at a busy moment |
| Per squad at once | 1, or 2 when one answers the other | Men of one squad stand close; two is already a crowd |
| Per man | 1 | All of them do this |
| Between any two new comments on screen | 1.0 s | Turns a burst into a conversation |
| Same man again | 20 s | |
| Same squad, same kind | 12 s | Stops "pinned" from five men at once |
| Same words anywhere | 90 s, and never the last 3 of its kind | Repeats are the top complaint everywhere |
| A striking line (a friend's name, a last word) | 5 minutes | Company of Heroes 3's lesson |
| Quiet-time talk | One every 25 to 40 s in view, only when nobody is fighting there | |

### How long
- 2.0 s for one or two words, up to 3.2 s for five. Fade 0.3 s. Five words at most, one line, never wrapped.
- Game speed: hide above 2x. At 1x and 2x, time it by the clock on the wall so it can be read. In pause, hold what is showing.

### Who speaks first
1. He goes down, or his friend does
2. Hit, or afraid and running
3. Big bug charging, acid or shells coming in
4. A rescue: the one helping to the one hurt
5. Enemy seen, with the direction; pinned; out of ammunition
6. Reloading, moving, holding, one killed
7. Work, digging, waiting

- A higher one may take the place of a 6 or 7 already showing, after that has had 1 s. Nothing cuts off 1 to 4.
- **Never queue.** If it can't be said within about half a second, it is dropped. A late comment is a wrong comment.
- Not everyone who could speak should: about one chance in three for kinds 5 to 7, always for 1 and 2.
- Among equals, choose the man nearest the middle of the view.

### Where it goes (the owner's "no elements overlap")
- Over the head, small tail. Before it shows, test its box against every label, badge, medic plate, panel and other comment. If it doesn't fit, try a little to the left, then right, then up. If it still doesn't fit, **don't say it.**
- If something else moves onto it, it fades. The comment always gives way; nothing gives way to it.
- The mouse goes through it, and it dims under the mouse.
- It looks different from interface labels: sentence case, round, no icon, no colour bar.

### What it must not do
- **Not repeat what the screen says.** Our medic plate already shows a man calling for a medic, so the comment there is the answer of the man coming, not the call. Same for the squad's status word when the squad is selected.
- **Not give away the hidden.** Only men the player can see, and a bearing only for an enemy his side knows of.
- **Not lie.** A comment comes only from what that man is doing or feeling at that moment. Our men think for themselves, so a true comment is also the answer to "why isn't he obeying". This is the best use of it.
- **Not tell the theme.** `DOCTRINE.md:31`: never in words. Plain talk by tired men about the job in front of them does the showing.
- **Not joke over a death.** `GAME_BIBLE.md` tone: tired professionals who like each other. Anything funny stays a [LINE SLOT].

### How many lines to write
- 6 to 8 plain ones for each common kind (hit, under fire, seen, reloading, holding, moving), 3 to 4 for rare kinds. About 80 to 100 short lines.
- At least two moods per kind: steady and shaken, picked by the man's nerve. Players ask for this, and we already hold nerve and temper per man.
- Use his friend's real name and the real direction where they fit. One line then reads as many, and it stays true.

---

## 6. Where we can be better than Defilade

1. **No overlaps, ever.** Theirs overlap often.
2. **Steady or shaken.** A man near breaking sounds it.
3. **Answers.** One man calls, the one who comes replies a second later. A pair of lines reads as a conversation, for the price of one slot.
4. **Men against bugs.** Bugs never speak. The men talk, and the other side only clicks and works. That contrast says what the game is about without words.

---

## 7. For the owner

1. **Enemy humans:** when you watch two human sides in Spectate, or see the other side's men up close, should they speak too? One Defilade player missed exactly that. Recommend yes for any man you can see.
2. **Lines:** the plain ones can be drafted for you to clear in one list. Jokes stay [LINE SLOT]s. All right?
3. **An old line in `DESIGN.md:177` says comments "can be hidden".** Your later rule is no on/off settings. Recommend the later rule: no switch, and keep them rare enough that nobody wants one.

## 8. What I could not check
- The exact height where Defilade cuts its bubbles, and its real limits: these are from one match by its maker, not from its files. I did not play it.
- Reddit: searches found nothing on the bubbles.
- Whether our men are readable at the same zoom as theirs: that is for the plan, from our own camera numbers.
