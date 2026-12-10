# mp-lobby (v0.3 online, Wave 1): the lobby client and the menu

Branch `track/mp-lobby`, cut from `c05e4d22`. Plan section 4 "mp-lobby"; contract.md section 3. **Done.** Builds: `dotnet build Dirtside.sln -c Release`, 0 errors, no new warnings in my files. No tests run, the game never run, nothing signed in to.

## What it does
- **Main menu:** Play Online under New Game, with a dim "12 online" beside it (lobby + 2 a war; blank when the server can't be reached). `GET /count` once when the menu shows, then every `menu.countPollSeconds`, only while the main menu shows.
- **Play Online page:** name box and Go online (a single-player war behind gets "Your war here ends. Save it first if you want it."). In the lobby: a header ("12 in the lobby. Queue: 2 Humans, 3 Bugs, 0 Either. 4 wars on."), then You (name change, Humans/Bugs/Either, Join/Leave the queue, time waited, queue counts, the match found with its countdown and Cancel, your challenge, cards with Accept/Decline and time left, trouble words, Leave the lobby), Players (a row each: name, side, where, Challenge, Hide/Show, Resume when you have a note of a war with them; the challenge panel with side, planet + Surprise me, size), and Chat (stays at the newest line; chat box where Enter sends and stays open).
- **Countdown end:** `OnlineStart.From`, the note file, lobby closed, `app.BeginOnline(start)`; the page says "Starting the war with Rook." until the war is made.
- **Online war menu:** Continue, Leave the war, Graphics, Sound, Keys, Field book, Quit. Leave and Quit ask "Leaving counts as a loss." first, then `app.Link?.Leave()` (Leave then opens the lobby; Quit quits).
- **Lobby life:** the link lives while the menu is open, on any page (a challenge shows a "Rook challenges you." box under the buttons with See). Closing the menu (Continue, or any war being made) leaves the lobby. A match found turns to the page.
- **Safety:** hello after every connection from the link's own task (a minimised window is never refused for no hello); everything a stranger sends is cleaned (names, chat, planet, handles and match ids that become file names); lists capped; client-side chat and message rate guards so the server's strikes aren't hit.

## Files (mine)
- New: `src/Dirtside/Net/LobbyLink.cs`, `Net/OnlineId.cs`, `Net/CountPoll.cs`, `Play/OnlinePage.cs`.
- Changed: `Play/Ui.cs` (public `ChatBox`, `IdButton`, `StickToEnd`; Enter told apart from Tab), `Play/PlayMenu.cs`, `Play/PlaySettings.cs` (`OnlineName`, `Hidden`).
- No numbers added to `data/online.json`. No View/WarView/SideView change. No new icons or sounds.

## Outside my list
None.

## Choices the contract left open (say if wrong)
1. "N online" on the menu counts lobby sockets plus two per war on (players at war have closed their lobby socket).
2. Hidden players are kept by name in play.json (handles change each connection). The private id is `%APPDATA%\Promised Ground\online\id.txt`.
3. Notes: written at the countdown's end (contract) and also when the menu closes on a new online war whose note isn't written yet, so Again and Resume wars get theirs without mp-warwin.
4. A Resume challenge to the would-be host without the war's save is declined by itself; the Resume button is grey with "The war's save is gone." on such a PC.
5. No challenge sound (PlaySound belongs to mp-netwar; no new sounds).

## For the joiner and the lead
- WsPipe must hand lobby messages over as `Text = true` (binary ones are ignored) and should close with 1000 on `Close("bye")`/`Close("war")`.
- The menu's in-war buttons depend on `app.Link.State` turning `Over` or `Closed` after End; after Leave the menu treats that war as over at once.
- Back to the lobby (end panel) calls `app.Menu.OpenLobby()`: it shows the page and connects with the last name. The finished war stays behind the menu; ending it is PlayApp's (mp-warwin).
- **SavesApp.CanSave has no online check** (not my file). The menu now hides Save for online wars, but the Settings.Autosave timer and the save on leaving a war (SavesApp.cs:37, :67) still write an online war into the player's own saves. The war track (or the joiner) should add `Setup.Online is null` there unless the host's own automatic save goes through that path.
- Small gap: pressing New Game's Begin while in the lobby leaves the lobby only when the new war is made; a match found in those seconds would replace it.

## Review fixes (all 9 findings confirmed and fixed)
1. "Starting the war with X." now has Back, which clears it, so a war that couldn't be made doesn't leave a dead page.
2. Online wars: no Save button or Save page, over or not; no Continue back into a war you left.
3. Joining the queue clears your own open challenge (the lobby takes it back and only tells the other player).
4. A broken server address in online.json says "No connection." instead of crashing (logged).
5. Chat keeps a margin under the lobby's limit: one line fewer, in a window a second longer.
6. The count poll refuses answers over 4096 bytes before reading them whole.
7. Players rows (ids, hidden, Resume note, save check) are made when the lobby, notes or hidden list change, not every frame.
8. One unreadable lobby message is dropped and logged (first 3); the link goes on.
9. Leaving the lobby no longer waits on the window thread; the pipe is let go when the link's task ends.
Build after fixes: 0 errors, no new warnings in my files.
