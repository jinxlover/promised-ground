# Promised Ground online: the server

This folder is the online lobby and the relay between two players' games. It runs on Cloudflare (a Worker with two kinds of
Durable Object). No PC of yours stays on. It never goes into the game's zip.

- `src/index.ts`: the front door. It checks the game's build, slows down floods of new connections, checks match tokens, and has the ban route.
- `src/lobby.ts`: the lobby, one per game build. It handles who is online, chat, the queue, challenges and pairing.
- `src/match.ts`: one per war. It passes the two games' messages to each other and handles drops, rejoins, the end and "Again".
- `wrangler.jsonc`: the setup Cloudflare reads.
- The numbers (chat length, timers, limits) come from `../data/online.json` and are built in when you deploy.
- The protocol is in `../docs/ONLINE.md`.

Two secrets are never written in any file. You type them in once (step D5 and D6):
- `ADMIN_KEY`: for banning.
- `TOKEN_KEY`: signs the match passes.

---

## C. Cloudflare account (once)

1. Go to **dash.cloudflare.com**. Sign in, or sign up.
2. On the left, click **Workers & Pages**. If it asks you to pick a `workers.dev` subdomain, type a neutral name such as
   `pg-online`, not your name or handle. It becomes part of the address every player's game connects to.
3. Plan: stay on **Free** while testing with friends. Before a public release, go to **Workers & Pages > Plans** and pick
   **Workers Paid ($5/month)**.

## D. First deploy

Do this when Claude says the build is ready.

1. In File Explorer, open `Desktop\AI STUFF\Games\Dirtside\server`. Click the address bar, type `cmd` and press Enter.
   A black window opens in this folder.
2. Type `npm install` and press Enter. Wait for the prompt to come back.
3. Type `npx wrangler login` and press Enter. A browser page opens. Click **Allow**, then go back to the black window.
4. Type `npx wrangler deploy` and press Enter. At the end it prints an address ending in `.workers.dev`. Copy that line
   and send it to Claude. It goes into `data/online.json` before the zip is made.
5. Type `npx wrangler secret put ADMIN_KEY` and press Enter. Paste a long random password from your password manager and
   press Enter. Keep it. You only need it to ban someone.
6. Type `npx wrangler secret put TOKEN_KEY` and press Enter. Paste a second, different long random password. You never
   need this one again.

Until step 6 is done, the lobby answers "The server isn't set up yet" and no game can connect.

## E. Every later release

A deploy can cut wars that are on. Most carry on, and a cut one reconnects by itself.

1. Claude adds the new build to `GAME_BUILDS` in `wrangler.jsonc`, newest first, and keeps the previous one. Old copies
   keep working until a later deploy drops their build from the list.
2. Deploy when the lobby shows "0 wars on" if you can. Open the black window in this folder as in D1, then type
   `npx wrangler deploy` and press Enter. A busy war keeps the old server code for up to 6 hours before it switches.
3. Then the new zip goes on GitHub.

## F. Banning someone

A ban stops casual nuisances only. A player can become someone new by deleting one file.

1. Open PowerShell: press the Windows key, type `powershell` and press Enter.
2. Paste this line. Before pressing Enter, change the address to yours from D4, and `Rook` to the player's name as it shows
   in the lobby right now:

   ```
   Invoke-RestMethod -Method Post -Uri "https://promised-ground-online.YOUR-SUBDOMAIN.workers.dev/admin/ban" -Headers @{ Authorization = "Bearer " + (Read-Host "Admin key") } -ContentType "application/json" -Body '{"name":"Rook","ban":true}'
   ```

3. When it asks for the admin key, paste the `ADMIN_KEY` from D5 and press Enter. `done : True` means it worked. The player
   is closed out of the lobby at once.
- To lift a ban, run the same line with `"ban":false` and the `id` it printed, like this: `-Body '{"id":"<the id>","ban":false}'`.
- If it says `404`, nobody with that name is online right now. Ask Claude.

## G. Watching the cost

1. On **dash.cloudflare.com**, go to **Workers & Pages** and open the **promised-ground-online** Worker. Its usage is shown there.
2. On the Free plan, once a day's 100,000 requests are used up, online stops until midnight UTC (Error 1027).
   A war uses most of them: every 20 messages the two games send count as one request, and a busy war sends dozens a second.
   Expect roughly 5 to 15 hours of war a day in all, shared by everyone.
3. The Free plan also gives each day 13,000 GB-s of object time. A war's relay stays awake the whole war (about 29 hours of war
   a day in all). Whichever runs out first stops online until midnight UTC. Paid ($5 a month) lifts both.
4. On the Paid plan, no spending cap was found. If Cloudflare offers a usage alert, set one up (this was not checked).

---

## For Claude (technical notes)

- Builds here, never runs: `npx tsc --noEmit` and `npx wrangler deploy --dry-run`. No `wrangler dev`, no deploy, no login by agents.
- `vars.GAME_BUILDS`: a JSON array of `GameVersion.Build` strings (`0.3.0+<commit>`), newest first. `"0.3.0+REPLACE"` is a
  placeholder the lead replaces at the join. A refusal's `need` is the newest one as a player reads it (`v0.3`).
- The rate limit binding `CONNECTS` has its own number (10 a minute): keep it equal to `lobby.connectsPerMinute` in
  `data/online.json`. Cloudflare only allows periods of 10 or 60 seconds. `namespace_id` 3001 must be unique in the account.
- `code_update_strategy`: deferred, `max_delay` 21600 seconds (6 hours; the most is 86400).
- Objects: `LOBBY.getByName("lobby-" + build)` per build; `LOBBY.getByName("bans")` keeps only the ban list, which a build's lobby
  copies the first time it opens. `MATCH.getByName(<match id>)`, made by the host's connection with a `locationHint` from its
  `request.cf` (continent, and longitude for wnam/enam and weur/eeur).
- The Worker checks the token and passes the seat to the Match in its own headers (`X-PG-Seat`, `X-PG-Side`, `X-PG-Pid`,
  `X-PG-Stamp` = the token's expiry, `X-PG-Match`); anything a game sends under those names is replaced.
- Resume reuses the saved war's match id. A token made later than the match's own (a higher expiry) starts that match afresh;
  an older one is closed with 4005. A forgotten match keeps a marker until its tokens expire, so old tokens can't reopen it.
- Lobby records of wars (players, planet, size) are kept for Resume and Again: forgotten when an ended war's match is forgotten,
  or after 30 days.
- Server-only numbers are in `src/common.ts` (most sockets 1,000, the 5 s frame-rate window, the 30 s matched grace, 30 days, and so on).
- `/count` shares the `CONNECTS` binding under the key `count:<address>`. A spread-out flood from many addresses can still use up
  the Free plan's requests; nothing on the Free plan stops that.
- Free plan figures (checked against Cloudflare's Durable Objects pricing page, December 2026): 100,000 requests a day (incoming
  WebSocket messages billed 20 to 1; outgoing free) and 13,000 GB-s a day (an awake object is billed at 128 MB).
