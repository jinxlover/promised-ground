# Promised Ground online: the server

This folder is the online lobby and the relay between two players' games. It runs on Cloudflare (a Worker with two kinds of
Durable Object). No PC of yours stays on. It never goes into the game's zip.

- `src/index.ts`: the front door. It checks the game's build, slows down floods of new connections, checks match tokens, and has the ban route.
- `src/lobby.ts`: the lobby, one per game build. It handles who is online, chat, the queue, challenges and pairing.
- `src/match.ts`: one per war. It passes the two games' messages to each other and handles drops, rejoins, the end and "Again".
- `wrangler.jsonc`: the setup Cloudflare reads.
- The numbers (chat length, timers, limits) come from `../data/online.json` and are built in when you deploy.
- The protocol is in `../docs/ONLINE.md`.

Two secrets are never written in any file of the game or this folder: `TOKEN_KEY` (signs the match passes) and `ADMIN_KEY`
(for banning). Both are set on the server. The admin key is also kept on this PC in `%USERPROFILE%\.promised-ground\admin_key.txt`
so the ban tool can use it. Never share that file.

---

## Setup: done (Claude, 9 December 2026)

Everything is set up. You don't need to do anything here.
- The server runs on your Cloudflare account (free plan) at `https://promised-ground-online.promised-ground.workers.dev`.
  The account's workers.dev name was changed to `promised-ground` (your OK) so no personal name is in the download.
- Both secrets are set. The game's `data/online.json` carries the address.
- Claude deploys it, adds each new build to the server's list and redeploys at every release. Old copies keep working until a
  later deploy drops their build from the list.

The only choice left is yours: before a wide public release, think about **Workers Paid ($5/month)** on dash.cloudflare.com
under **Workers & Pages > Plans** (see "Watching the cost"). That is a purchase, so Claude won't do it for you.

## Banning someone

A ban stops casual nuisances only. A player can become someone new by deleting one file.

Easiest: tell Claude the name as the lobby shows it. Or do it yourself:
1. In File Explorer, open `Desktop\AI STUFF\Games\Dirtside\server`. Click the address bar, type `powershell` and press Enter.
2. Type `.\ban.ps1 Rook` (with the player's name instead of Rook) and press Enter. It prints an id: keep it.
3. To lift a ban: `.\ban.ps1 -Id <the id> -Lift`.
- "Nobody with that name is online right now" means they have to be in the lobby when you ban them.

## Watching the cost

1. On **dash.cloudflare.com**, go to **Workers & Pages** and open the **promised-ground-online** Worker. Its usage is shown there.
2. On the Free plan, once a day's 100,000 requests are used up, online stops until midnight UTC (Error 1027).
   A war uses most of them: every 20 messages the two games send count as one request, and a busy war sends dozens a second.
   Expect roughly 5 to 15 hours of war a day in all, shared by everyone.
3. The Free plan also gives each day 13,000 GB-s of object time. A war's relay stays awake the whole war (about 29 hours of war
   a day in all). Whichever runs out first stops online until midnight UTC. Paid ($5 a month) lifts both.
4. On the Paid plan, no spending cap was found. If Cloudflare offers a usage alert, set one up (this was not checked).

---

## For Claude (technical notes)

- Check before deploying: `npx tsc --noEmit` and `npx wrangler deploy --dry-run`. The lead deploys (`npx wrangler deploy`; wrangler is signed in on this PC) at each release, after adding the build. The owner wants Claude to do every deploy and setup step; never hand them to the owner.
- `vars.GAME_BUILDS`: a JSON array of `GameVersion.Build` strings (`0.3.0+<commit>`), newest first. Read it from the built exe (`ProductVersion`) after the release build and before the zip goes up. A refusal's `need` is the newest one as a player reads it (`v0.3`).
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
