# v017b-fp: first-person and spectate fixes from the lead's test

Built clean (Release). No tests were run and the game was not started. The lead checks it in game.

1. **The launcher at the hip** (round15 l1_hip). The tube was held 5 cm under the eye and 23 cm to the right, so it filled the right third of the screen. Now: steer.json `held.tubeHip` = 0.28 right, -0.17 down, 0.05 ahead. The tube sits on the shoulder, lower down, with its warhead in the lower right. The sights (l2) and the crowd's carry are unchanged.
2. **The flamer's mate** (round15 f1_hip). The room rule worked: the kneeling man was on the edge of the 1.6 m circle. But a man kneeling 1.6 m in front sits below the eye, which puts him in the lower corner of a 70-degree view. Kneeling, trench posts and the near plane were not the cause. Fix: in front of where the driven man looks (within `steer.roomCone` 55 degrees), mates keep `steer.roomAhead` 3.2 m. The room widens gradually toward the middle of that cone, so turning doesn't throw men aside. Both numbers have lines in settings.json.
3. **The opening of the spectate battle** (a_0030). At a width of 260 m the game's camera looks 52 degrees down through its narrow 18-degree lens, which looks almost like a map. Now spectate.json `look` has `pitch` 24, `back` -80 (in front of the line) and `width` 300. The battle opens low behind our line, with the trench across the lower part of the window and the waves coming toward it above. Home returns to this view. Reset view and middle-drag work as before. View.cs is unchanged; BattleSim.Watching also returns the pitch now.

Commits: 54489371 (spectate), 6e06e779 (room), 0e252010 (launcher).
