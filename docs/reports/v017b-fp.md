# v017b-fp: first-person and spectate fixes from the lead's test

Built clean (Release). No tests were run and the game was not started. The lead checks it in game.

1. **The launcher at the hip** (round15 l1_hip). The tube was held 5 cm under the eye and 23 cm to the right, so it filled the right third of the screen. Now: steer.json `held.tubeHip` = 0.28 right, -0.17 down, 0.05 ahead. The tube sits on the shoulder, lower down, with its warhead in the lower right. The sights (l2) and the crowd's carry are unchanged.
2. **The flamer's mate** (round15 f1_hip). The room rule worked: the kneeling man was on the edge of the 1.6 m circle. But a man kneeling 1.6 m in front sits below the eye, which puts him in the lower corner of a 70-degree view. Kneeling, trench posts and the near plane were not the cause. Fix: in front of where the driven man looks (within `steer.roomCone` 55 degrees), mates keep `steer.roomAhead` 3.2 m. The room widens gradually toward the middle of that cone, so turning doesn't throw men aside. Both numbers have lines in settings.json.
3. **The opening of the spectate battle** (a_0030). At a width of 260 m the game's camera looks 52 degrees down through its narrow 18-degree lens, which looks almost like a map. Now spectate.json `look` has `pitch` 24, `back` -80 (in front of the line) and `width` 300. The battle opens low behind our line, with the trench across the lower part of the window and the waves coming toward it above. Home returns to this view. Reset view and middle-drag work as before. View.cs is unchanged; BattleSim.Watching also returns the pitch now.

Commits: 54489371 (spectate), 6e06e779 (room), 0e252010 (launcher).

## After review

Built clean (Release). Still nothing run.

- **Launcher (review 1, fixed).** The tube runs along the look, so only its distance ahead sets its size on screen. The last change moved it aside but not away. Now `held.tubeHip` = 0.25 right, -0.21 down, 0.25 ahead. The grip is 20 cm further out, on top of the shoulder. The warhead sits about 1 m off in the lower right and looks about a fifth smaller.
- **Spectate pitch (review 2 and 3, fixed).** The opening pitch is no longer kept as the player's tilt. It is a separate offset that holds only at the opening view. The wheel eases it back to the usual pitch for each width, so zooming in never goes flat. Middle-drag takes it over as the player's own tilt. Reset view clears it, and Home eases it in with the place instead of snapping.
- **Room turning (review 4, fixed).** The room ahead no longer faces his look at once. It turns after it at `steer.roomTurn` 120 degrees a second (new number, line in settings.json). A flick of the view no longer throws the mates beside him.
- **Trench posts ahead (review 5, kept).** Pushing posted mates out of the room ahead is the fix itself: a kneeling mate at a post in front is exactly the f1_hip case. The lead should look along a crowded trench in first person and say if the 3.2 m is too much there.
