# mp-warwin (v0.3 online: the online war's window)

Branch `track/mp-warwin`, cut from `c05e4d22`. Plan section 4 "mp-warwin"; contract.md section 3.

## Status
Done. Builds: `dotnet build Dirtside.sln -c Release`, 0 errors, no new warnings in my files. No tests, no game runs (testing rule).

## What it does
- **PlayApp on the war interfaces.** `_sim` is an `ISim` (a BattleSim, or the guest's RemoteWar); `Real` is the BattleSim or null. The guest has no tape. `Make` stays for
  offline wars; `MakeOnline` makes the host's war (new, or `WarSave.Load(start.SaveFile)` for Resume) or `RemoteWar.Make` (guest), off the window thread.
- **BeginOnline / Link** (PlayApp.Online.cs). The host's `NetHost` is made in Show, before the first step. `Link` is a `WarLink` that passes everything to the real link and notes
  Leave, so the window goes back to the lobby (`ToLobby`: the menu's own battle behind, `PlayMenu.OpenLobby()` on top).
- **The war's own clock.** An online war steps by real seconds (`_due`), not the frames' pace, within the frame budget; at most `war.behindSeconds` ahead, then it slows.
  A **keeper thread** steps it (and calls the link's Frame) once the window has drawn nothing for `war.awayMs` (minimised, dragged by its title bar), at most `war.catchUpTicks`
  at once. `_warLock` keeps the window and the keeper apart; the keeper also waits for the step beside the card. A crash in the keeper is rethrown on the window thread.
- **Online rules of the window:** 1x only (no speed buttons, +/- do nothing); Pause, Space, direct control's P and the bar's Pause ask `Link.WishPause` (greyed "No pauses
  left"); the menu doesn't pause; no Ctrl+S/F9, `CanSave` false, `Open` refused, `Spectate` refused; `SettingsPart` (F1, F2) and `DevPart` (F12) are not made
  (`PlayApp.OfflineOnly`). Ctrl+F12 problem report stays (guest: a state line from the link).
- **Host's save for Resume:** every `war.saveSeconds` to `start.SaveFile` (silent), and when the game closes or another war begins while this one is on (waits for the write).
  When the war is Over, or the player left: the save and the note are deleted. The guest's "host's game closed" (Closed) keeps the note, for Resume.
- **OnlineWarPart.cs:** start line ("You play the Humans. Rook plays the Bugs." and whose PC runs it), Waiting / Catching up / Connection lost / "Rook has left. Waiting 4:12." /
  "Paused by Rook. 0:42" with pauses left, "Rook is back.", "Connected again."; chat strip (last `chat.warLines`, fading after `chat.warFadeSeconds`) and its own box.
- **End panel (online):** who won and why (left, not back, closed, Hive/ship fell, nobody), Keep watching, Numbers (host only), Back to the lobby, Again (both press; the window
  begins `Link.Next`).
- **Chat key:** new deed `chat`, "Chat (online war)", default **F2** in both layouts (every letter is taken in W A S D; F2's balance compare is off in an online war). On the Keys page;
  F2 is a game key, so only the chat deed may take it back (`KeyMap.MayTakeOwn`, checked in `KeysPage.Refused`).
- **Numbers added** (`war` section of data/online.json and `OnlineData.WarData`): `awayMs` 150, `catchUpTicks` 40, `behindSeconds` 2.

## Files
Mine: Play/PlayApp.cs, Play/KeysPage.cs (one line, review 4), PlayApp.App.cs, SavesApp.cs, HudStrip.cs (optional `pauseOff`), KeyMap.cs (chat deed); new Play/PlayApp.Online.cs, Play/OnlineWarPart.cs;
data/online.json and Net/OnlineData.cs (war section only). Not touched: DevPart.cs, SettingsPart.cs, PlayPart.cs (no change needed), any Sim file, View/WarView/SideView.

## For the joiner and lead
- Offline wars (as humans or as bugs) take the same paths as v0.2.1: every online branch checks `_link`/`Setup.Online`, which are null outside an online war.
- netwar: `NetHost.Dispose` / `WsPipe.Dispose` should send what is queued (Leave) before closing: the window tears the war down the frame after Leave. The window also disposes
  `start.Pipe` itself after the link; Dispose must be safe twice. RemoteWar's Step may leave Tick unchanged when it has no tick (the window then waits).
- netwar: the guest needs RemoteWar to be `ICommanded`/`IWar` for the war interface (else a StandInOrders and no war panels); the window only pattern-matches.
- `NetHost.Frame` and `RemoteWar.Frame` are also called by the keeper thread (under the window's lock, never beside the window) while the window is minimised.
- The ready timeout's end (no winner) shows "The war did not begin. It doesn't count."
- lead: docs/CONTROLS.md needs the chat key (F2, online war only).

## Review fixes (second pass)
- **1 Guest's Resume note kept** when the host's game closes: files go only when the war is Over with a winner, or when the player left a war that wasn't Closed (`KeepFiles`).
- **2 Ready timeout of a resumed war** keeps the host's save and both notes; both games go back to the lobby by themselves with "The war did not begin. It doesn't count."
  The end words for a war without a winner always say it doesn't count. A new war that times out deletes its notes (nothing to resume).
- **3 Again writes its note** (`NoteAgain`, same JSON as the lobby page's `WarNote`) before `BeginOnline(Link.Next)`.
- **4 Chat key**: F2 stays the default and can now be given back to chat on the Keys page (touches `KeysPage.cs`, one line).
- **5 Host's save counted in war ticks** (`war.saveSeconds` of ticks; pauses don't count), and the keeper also makes it while the window draws nothing (under the war lock).
- Nits: chat lines hidden with the interface (F10; the line of where the war stands still shows) and the chat box shut then; an empty-after-cleaning line just shuts the box
  instead of "Too fast"; `PlayApp.Begin` refuses a non-online war over an online war still on ("Leave the online war first").
- Rejected nit: the 20 ms keeper sleep, 50 ms/10 s minimums, 0.5 s clamp and chat strip widths are guard rails and layout, not game numbers; they stay in code.

## Contract deviations
- None to frozen files. `IUi.ChatBox` is not used: the chat box in the war is OnlineWarPart's own (it must open with a key and take focus, which IUi can't do).
