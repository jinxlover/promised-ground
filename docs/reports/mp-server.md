# mp-server (v0.3 online, Wave 1): report

The Cloudflare Worker for online play, in `server/`. Plan: `E:/Dirtside-data/mp-prep/00-plan.md` section 4; contract:
`E:/Dirtside-data/mp-prep/contract.md`; protocol: `docs/ONLINE.md`. Branch `track/mp-server`, cut from `c05e4d22`.

## Status
- [ ] package.json, tsconfig.json, wrangler.jsonc, npm install (approved)
- [ ] src/index.ts: routes, build/proto check, rate limit, tokens, admin ban
- [ ] src/lobby.ts: Lobby object
- [ ] src/match.ts: Match object
- [ ] README.md: the owner's steps
- [ ] builds: npx tsc --noEmit, npx wrangler deploy --dry-run

No tests, no wrangler dev, no deploy, no sign-in.
