# mp-server (v0.3 online, Wave 1): report

The Cloudflare Worker for online play, in `server/`. Plan: `E:/Dirtside-data/mp-prep/00-plan.md` section 4; contract:
`E:/Dirtside-data/mp-prep/contract.md`; protocol: `docs/ONLINE.md`. Branch `track/mp-server`, cut from `c05e4d22`.

## Status: done
- [x] package.json, package-lock.json, tsconfig.json, wrangler.jsonc; `npm install` (wrangler 4.172.1, typescript 7.0.2, @cloudflare/workers-types)
- [x] src/index.ts: /lobby, /count, /match/<id>, /admin/ban; build and protocol check (refused + 4006, `need`); the speed bump; tokens; location hint
- [x] src/lobby.ts: hibernating Lobby: hello, names, chat, queue with Either, challenges (Resume too), pairing, tokens, bans, wars count, Again
- [x] src/match.ts: Match relay: seats, Gone/Back, rejoin hold, Leave/End/Again/Matched, caps, state in SQLite, forgetting
- [x] src/common.ts: the shared bindings, numbers (`../../data/online.json`), words, token code
- [x] README.md: the owner's steps C to G, plus notes for Claude
- [x] builds: `npx tsc --noEmit` clean (checked that it catches a planted error); `npx wrangler deploy --dry-run` clean

No tests, no wrangler dev, no deploy, no sign-in. Only `server/**` and this report were touched.

## Changes from the contract (small)
1. **No speed bump on match sockets.** A refused socket never reconnects, so a bump on a rejoin (two players behind one address,
   or a Cloudflare restart cutting both links) would end a war. Match sockets need a signed token instead. Lobby sockets keep it.
2. **Welcome is split** when the list is long: as many players as fit under `lobby.messageMostBytes`, then one `joined` each for the rest.
3. **A challenge whose target becomes busy or leaves** sends `expired {from, to}` to the challenger.
4. **Private ids are lowercased** at hello and in the ban route (a game may send upper-case hex).
5. **Resume reuses the saved war's match id** (so `OnlineStart.SaveFile` is found). A token made later than the match's own
   (higher expiry) starts that match afresh; older tokens get 4005. A forgotten match keeps a marker until its tokens expire.
6. **Again** is made by the lobby of that build (`Lobby.again`, called by the Match): it keeps each war's record (players, names,
   handles, planet, size). The `Matched` frame's opponent has state `"war"`, `seconds` 0.
7. Server RPC, server-only: `begun(match)`, `ended(match)`, `forget(match)`, `again(match)`, `counts()`, `idOfName`, `setBan`, `banList`.
8. Bans: kept by every accepted build's lobby and by one `"bans"` object that a new build's lobby copies when it first opens.

## Contract change wanted (not done: online.json is not mine)
- Server-only numbers sit in `server/src/common.ts`: most sockets 1,000; 5 s frame-rate window; 30 s grace for a matched lobby
  socket that never left; war records kept 30 days; a never-begun match closed after 2 x `match.readySeconds`; the match's 60 s sweep.
  They could move to `data/online.json` if the lead wants.
- `lobby.connectsPerMinute` (10) is repeated in `server/wrangler.jsonc` (the rate limit binding can't read the data file). Keep them equal.

## For the joiner and lead
- After deploy: replace `"0.3.0+REPLACE"` in `server/wrangler.jsonc` `vars.GAME_BUILDS` with the real build, newest first.
- Until the owner sets `TOKEN_KEY`, socket routes answer 503 (the game shows no connection). `ADMIN_KEY` only for bans.
- mp-lobby: expect `joined` right after `welcome`; `expired` for a busy or vanished target; a lobby close code 4002 for `replaced`,
  4003 for a too-big message, 4006 for every other refusal.
- mp-netwar: a match socket may get 4005 at connect (war over, or an older token after a Resume); Gone/Back are sent on every change
  and to a newcomer when the other is away (Gone final 0 or 1).
- `server/node_modules/` and `server/.wrangler/` are git-ignored and never go in the zip.
