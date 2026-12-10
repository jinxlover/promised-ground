# mp-netwar (v0.3 online: the war's traffic, both ends)

Branch `track/mp-netwar`, worktree `E:/Dirtside-data/wt/mp-netwar`, cut from `c05e4d22`.
Status: **in progress** (report written early; updated as work lands).

## Plan
1. WsPipe: ClientWebSocket, keep-alive, read always waiting, capped send queue, reconnect, pieces.
2. Frame writer/reader and a packer for the war's records (built-in .NET only).
3. NetHost: guest orders/steer/asks at the order door, frames from FarShown, panels through ViewFrom, ground stream, pause, chat, drop/rejoin, end, Again.
4. RemoteWar: every war interface the window asks, from the frames; jitter buffer; asks cache.
5. The window places that assumed a BattleSim.
6. docs/ONLINE.md 7.1 and 7.2.

## Done so far
- (nothing yet)
