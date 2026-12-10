# v0.3: what to try (online)

Nobody has played an online war yet. The code builds; your match is the first real test.

## Before you start
- **Two PCs** (yours and a friend's, or two of yours), each with internet.
- **The same v0.3 copy on both.** Copy the whole game folder across, or download the same zip on each. Two different builds never meet online.
- **Not two copies on one PC.** Both copies would share one online id, so the second pushes the first out ("You went online from another window."). If you want a one-PC way, ask me and I'll make one.
- **The server is already live.** It runs on your Cloudflare account (free plan) and its address is in this copy. You don't need to do anything for it.
- **ADMIN_KEY** is only needed to ban someone, so it can wait. When you want it (server/README.md, step D5):
  1. In File Explorer, open `Desktop\AI STUFF\Games\Dirtside\server`. Click the address bar, type `cmd` and press Enter.
  2. Type `npx wrangler secret put ADMIN_KEY` and press Enter.
  3. Paste a long random password from your password manager and press Enter. Keep it.

## What to try
1. **Main menu.** Is there a number beside Play Online, such as "0 online"? It can take a minute to change. No number at all means the game can't reach the server.
2. **The lobby.** Press Play Online on both PCs, type a different name on each, press Go online.
   - Do both players show in the Players list?
   - Chat a line each way.
   - Hide the other player, then Show them again.
3. **The queue.** On PC 1 pick Humans and press Join the queue. Does PC 2's lobby show 1 waiting as Humans? Then on PC 2 pick Bugs and press Join the queue. Let the 5 second countdown run and the war start.
4. **The war, about ten minutes.**
   - Give orders on both sides. How long do the Bugs PC's orders take to land?
   - Pause once from each side. Does the other side see it and the count go down? Press Space to go on.
   - Press F2 and chat in the war.
   - Open the menu: the war should keep going.
   - Minimise the Humans PC's window for a moment: the war should keep going.
   - On the Bugs PC: can you see anything the bugs haven't found?
5. **A drop.** On the Bugs PC, turn off Wi-Fi or pull the cable for about a minute, then reconnect. Does the Bugs PC come back into the war? Did the Humans PC say the other player had left, and did the computer look after the Hive meanwhile? (A short drop may not show on the Humans PC at all; then the Bugs PC just catches up.)
6. **Resume.** Close the game on the Humans PC (the window's X, not Quit: Quit counts as a loss).
   - On the Bugs PC, wait until it says the other game has closed (up to 5 minutes), then press Back to the lobby.
   - Start the game again on the Humans PC and open the lobby.
   - Press Resume next to the other player's name. Does the war reopen where it was?
7. **Leaving.** Leave the war from one side (Menu > Leave the war, then Leave). Does that side go straight to the lobby, and does the other side get "You have won"? Press Back to the lobby there.
8. **Challenges.** In the lobby, send a challenge with a planet and size you pick. Decline it. Send it again and accept it.
9. **Again.** Again works only when a war ends with both players still in it, so a headquarters has to fall. If you get there, both press Again: does a new war start with the sides swapped?

## Tell me
- Any crash or freeze, and on which PC.
- Stutters, and how big the fight was.
- The delay on the Bugs PC's orders.
- Anything that felt wrong or unclear.
- Your upload speed on the Humans PC, if you can find it (a speed test site shows it). How much the war sends is still a guess.
