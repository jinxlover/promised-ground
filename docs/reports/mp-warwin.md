# mp-warwin (v0.3 online: the online war's window)

Branch `track/mp-warwin`, cut from `c05e4d22`. Plan section 4 "mp-warwin"; contract.md section 3.

## Status
In progress. Started 9 Dec 2026.

## Plan
1. Retype PlayApp from BattleSim to the war interfaces (guest has no BattleSim, no tape).
2. BeginOnline / Link; Make picks host (NewWar or the Resume save, then NetHost) or guest (RemoteWar.Make).
3. Host steps on its own clock: a keeper thread steps the war while the window is away (minimised, dragged).
4. Online war: 1x only, shared pause, menu doesn't pause, F1/F12/save/load/Spectate off, host's automatic save for Resume.
5. OnlineWarPart: start, waiting, pause, gone, lost, back lines; chat strip with its own key.
6. End panel: Keep watching / Numbers / Back to the lobby / Again.

## Not run
No tests, no game runs (testing rule). Build only.
