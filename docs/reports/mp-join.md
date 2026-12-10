# v0.3 online: the join

All five tracks made commits and were joined into main-dirtside with --no-ff, in order: mp-sim, mp-netwar, mp-warwin,
mp-lobby, mp-server. The game was built after each join: 0 errors every time. After mp-server, `npm install`,
`npx tsc --noEmit` and `npx wrangler deploy --dry-run` in `server/` were all clean (bindings LOBBY, MATCH, CONNECTS 10/60s,
GAME_BUILDS).

**Conflicts:** one, in docs/ONLINE.md section 10. Kept the server's newer section 10 text and mp-sim's section 11 after it.
data/online.json and OnlineData.cs merged by themselves.

**Fixes at the join:**
- OnlineData's fallback `framesPerSecondMost` is now 240, as in data/online.json.
- WsPipe: closing the pipe first sends what was already queued (at most 2 s, on its own task). Before this, Leave and End
  could be lost, because the window tears the war down the frame after Leave.

**Left for the lead:**
- `server/wrangler.jsonc` `vars.GAME_BUILDS` still says `"0.3.0+REPLACE"`; data/online.json `server` is still the
  REPLACE address. Both wait for the version bump and the owner's Cloudflare steps (server/README.md).
- docs/CONTROLS.md needs the chat key (F2, online war only).
- The one crash check (see the tracks' reports: the host's MayStep loop on another thread while `RemoteWar.Make` blocks).

No tests were written or run, the game was not run, nothing was deployed or pushed.
