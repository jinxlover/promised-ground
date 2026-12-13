# Online play: the protocol (v0.3 to v0.3.10)

The one description of everything that travels between a game and the server, and between the two games of a war. The game
(`src/Dirtside/Net/Wire.cs`) and the server (`server/src`) both follow it. The design and its reasons are in
`E:/Dirtside-data/mp-prep/00-plan.md`; who builds what is in `E:/Dirtside-data/mp-prep/contract.md`.

**Protocol number: 9** from v0.3.10 (`Wire.Protocol`; the server's `PROTOCOL`); v0.3.9, the last release, is 8. Any change to a message, frame, field, limit or word below raises it, here first.

v0.3.1 raised it from 1 to 2, once, for everything below marked v0.3.1 (the contract, `E:/Dirtside-data/v031-prep/contract.md`): v0.3.0 and v0.3.1 never meet.

v0.3.2 raised it from 2 to 3, once, for everything below marked v0.3.2 (the contract, `E:/Dirtside-data/v032-prep/contract.md`): v0.3.1 and v0.3.2 never meet.

v0.3.3 raised it from 3 to 4, once, for everything below marked v0.3.3 (the contract, `E:/Dirtside-data/v033-prep/contract.md`): v0.3.2 and v0.3.3 never meet. A track that
finds it must send something more writes it here under v0.3.3 (nothing was released at 4) and says so in its report.

v0.3.4 raised it from 4 to 5, once, for everything in section 12 (the contract, `E:/Dirtside-data/v034-prep/contract.md`): v0.3.3 and v0.3.4 never meet. A track that finds it must
send something more writes it in section 12 (nothing was released at 5) and says so in its report. No track raises the number again.

v0.3.10 raised it from 8 to 9, once, for everything in section 16 (issue 74, `docs/reports/v0310-contract.md`): v0.3.9 and v0.3.10 never meet. A track that finds it must send
something more writes it in section 16 (nothing was released at 9) and says so in its report. No track raises the number again.

Every number of online play is in `data/online.json` (also built into the program, and built into the server: `server/src` imports
`../../data/online.json` with `resolveJsonModule`, so a deploy carries the numbers of the commit it was made from). Names below in
`code` like `match.rejoinSeconds` are its keys.

---

## 1. Builds

- A game's build is `GameVersion.Build`: the full informational version, number and commit (`0.3.0+<commit>`). Not
  `GameVersion.Full`, which adds a local file date.
- **Only exactly the same build plays together.** Each build has its own lobby. The server keeps a short list of builds it
  accepts (`vars.GAME_BUILDS` in `server/wrangler.jsonc`: a JSON array of build strings, newest first), so the old and the new
  release both work for a while after a release. `need` in a refusal is the newest's number as a player reads it (`v0.3`: the part
  before `+`, a trailing `.0` dropped, as `GameVersion.ShownOf`).
- A game also sends `Wire.DataHash()`: SHA-256 (lowercase hex) of `data/battle/**`, `data/paint/**` and `data/bug_names.json`,
  every file in ordinal order of its path (`/` between folders), each as its path in UTF-8, a 0 byte, its length (8 bytes,
  little-endian) and its bytes. Two games of one build with different hashes have changed files: the lobby never pairs them (a
  challenge between them gets `error {why:"files"}`), and the match's Hello check ends such a war at once with no loss.
- An online war uses the game's own numbers only: the setup is built fresh (`OnlineStart.Setup()`, `Data = null`), and both
  games check that no changed numbers were loaded (`BattleData.Changed` empty) before the war is made.
- Wrong build: the player reads "Online needs v0.x.y." (`need`, the newest accepted build as a player reads it).

## 2. Routes

The server is one Cloudflare Worker (`promised-ground-online`). Its address is `server` in `data/online.json` (https). Sockets
use the same address with `wss://`.

| Route | What |
|---|---|
| `GET /lobby` (WebSocket) | The lobby of the caller's build. Headers `X-PG-Build` (the build) and `X-PG-Proto` (the protocol number). |
| `GET /count` | `{"online":12,"humans":2,"bugs":3,"either":0,"wars":4}` for the caller's build (header `X-PG-Build`). An unknown build: all 0. Asked too often from one address: 429 (the game shows no count). |
| `GET /match/<id>` (WebSocket) | One war's relay. Headers `X-PG-Build`, `X-PG-Proto` and `X-PG-Token` (from `matched`). |
| `POST /admin/ban` | Body `{"name":"Rook","ban":true}` or `{"id":"<private id>","ban":false}`; header `Authorization: Bearer <ADMIN_KEY>`. A name bans the private id of whoever has that name online now. Applies to every build's lobby. 200 `{"done":true,"id":"..."}`, 401 without the key, 404 no such player. |

- The lobby object is `LOBBY.getByName("lobby-" + build)`. The match object is `MATCH.getByName(<match id>)`, created by the
  **host's** connection, with a `locationHint` from the host's `request.cf` (only the first `get()` honours it).
- A wrong build or protocol on a socket route: the Worker accepts the socket, sends one `refused` (section 3) and closes
  (code 4006). The game shows the words; it does not reconnect.
- New lobby sockets per address are rate limited (`lobby.connectsPerMinute`, the Rate Limiting binding, 60 s period). Over it:
  `refused {why:"fast"}`. `/count` has the same limit on its own count. Match sockets are not limited (a refused rejoin would end
  a war); they need a signed token instead. IP addresses are used for this only and never stored or logged.
- `/count` is asked by the main menu once when it opens and then every `menu.countPollSeconds`, only while the main menu shows.

## 3. Lobby messages

JSON text, one message per WebSocket message, at most `lobby.messageMostBytes` bytes. Every message has `t`. Names are
camelCase; fields not listed for a type are left out. In the game: `LobbyMsg` (`Wire.cs`), written and read with `Wire.Json`.

**A player** (`LobbyPlayer`): `{"id","name","side","state"}`. `id` is the lobby's **handle** for that connection, a random 16
hex letters made by the lobby. It is never the player's private id (a private id handed to others would let anyone take their
place). `side`: `humans`, `bugs`, `either` or `""`. `state`: `lobby`, `queue`, `matched` (counting down), `war` (kept for later: a
player at war has closed their lobby socket and is counted only in `wars`).

**Counts** (`LobbyCounts`): `{"online","humans","bugs","either","wars"}`. online: sockets in this lobby. humans, bugs, either:
waiting in the queue as each. wars: wars of this build begun and not ended.

### From the game

| t | Fields | Notes |
|---|---|---|
| `hello` | `proto`, `build`, `data`, `id`, `name` | First, within `lobby.helloSeconds`, and again after every reconnect. `id`: the private id, 32 hex letters, made on first launch and kept in `%APPDATA%\Promised Ground` (mp-lobby, `OnlineId`). A second socket with the same private id replaces the first (the first gets `refused {why:"replaced"}`). |
| `name` | `name` | Change the name. Only while not queued and with no challenge open (else `error {why:"queued"}`). |
| `chat` | `text` | To everyone. Cleaned by the sender and again by the lobby (section 6). |
| `queue` | `side` | `humans`, `bugs` or `either`. Takes back an open challenge. |
| `unqueue` | | |
| `challenge` | `to`, `side`, `planet`, `size`, `resume`? | `to`: a handle. `side`: the challenger's own side, `humans` or `bugs`. `planet`: the planet's name as typed (any text, at most 64 letters; Surprise me picks one on the challenger's PC). `size`: `small`, `standard` or `vast`. `resume`: a saved war's match id (then side, planet and size are that war's). One open challenge per player; it leaves the queue. |
| `cancel` | | Takes back my open challenge. |
| `accept` | `from` | `from`: the challenger's handle. Leaves the queue. |
| `decline` | `from` | |
| `unmatch` | `match` | Cancel pressed during the countdown. |

### From the lobby

| t | Fields | Notes |
|---|---|---|
| `welcome` | `you` (a player), `players` (others), `counts` | After `hello`. When the list is too long for one message, the rest follow at once as `joined`. |
| `counts` | `counts` | To everyone on every change. |
| `joined` | `player` | |
| `changed` | `player` | Side or state changed. |
| `left` | `id` | A handle. |
| `chat` | `from`, `name`, `text` | `from`: a handle. Not sent back to the sender (the sender shows its own line). |
| `challenged` | `from`, `name`, `side`, `planet`, `size`, `resume`?, `seconds` | To the challenged. `side` is the **challenger's** side. `seconds`: until it expires (`lobby.challengeSeconds`). |
| `sent` | `to`, `seconds` | To the challenger: it went. |
| `declined` | `by` | To the challenger. |
| `cancelled` | `by` | To the challenged: the challenger took it back, joined the queue, or left. |
| `expired` | `from`, `to` | To both: the challenge ran out, or its target became busy (matched) or left. |
| `matched` | `match`, `token`, `role`, `side`, `opponent`, `planet`, `size`, `resume`?, `seconds` | To both. A Resume's `match` is the saved war's own match id. `role`: `host` or `guest` (the Humans player hosts). `side`: this player's. `opponent`: a player. `seconds`: the countdown (`lobby.countdownSeconds`). Queue wars: size `standard`, planet a random number as text (up to 15 digits). |
| `unmatched` | `match`, `by` | The countdown was cancelled. A player who came from the queue is put back at their old place unless they cancelled. |
| `error` | `why` | The connection stays. |
| `refused` | `why`, `need`? | Then the lobby closes the socket (4006). The game does not reconnect after a refusal. |

### The countdown and the start

1. The lobby pairs two players (the two oldest who fit in the queue, Either filling whichever side waits; or an accepted
   challenge). It makes a match id (16 random hex letters) and a token for each seat (section 5), marks both `matched`, and sends
   each `matched`.
2. Each game counts down `seconds` with a Cancel button. Cancel sends `unmatch`; the lobby sends `unmatched` to both.
3. At zero each game closes its lobby socket (code 1000) and opens `/match/<id>`: the host first (it creates the match near
   itself), the guest when its countdown ends (the match holds the guest's seat until `match.readySeconds`).
4. "Back to the lobby" after a war opens a new lobby socket and says `hello` again.

### Queue and challenges

- Pairing order: oldest first, only players with the same data hash. A `humans` and a `bugs` pair; `either` pairs with whichever side is waiting, or with another
  `either` (the older of the two plays the Humans).
- A challenge expires after `lobby.challengeSeconds`. Sending one, or accepting one, leaves the queue. A player at war or
  matched can't be challenged (`error {why:"busy"}`).
- A **Resume** challenge carries `resume`. Accepting it pairs the same two players again with the same sides, under the same
  match id; the host's game finds its automatic save `OnlineStart.SaveFile` and goes on from it. A host without that save answers
  by declining. The new tokens are newer than the old run's: they start the match afresh, and the old run's tokens then get 4005.
  A war's record (for Resume) goes when the war ends with a result (End why 0 to 2, or Leave); a war that ended "closed" or never
  began keeps it if it was ever played.
- Private ids are read in either case and kept lowercase (`hello`, and the ban route).

## 4. Why words and close words

**`error`** (the connection stays): `busy` (they're at war, matched, or have a challenge open), `gone` (no such player),
`one` (one challenge at a time), `fast` (too many messages; a second time is `refused`), `name` (the name is in use),
`badname` (the name breaks the rules), `resume` (a Resume challenge to someone who isn't that war's other player), `queued`
(not while queued), `self` (yourself), `notyou` (an answer to a challenge that wasn't yours), `files` (their game files differ
from yours: another data hash).

**`refused`** (then closed): `update` (another build; `need` says which one to get), `proto`, `banned`, `fast`, `name`, `badname`, `full` (more than 1,000 sockets), `hello` (no hello in
time, or a first message that isn't one), `replaced` (the same private id connected again).

Player words (the game's, mp-lobby): `update` "Online needs v0.x.y.", `name` "That name is in use.", `badname` "Names are 3 to
16 letters, digits, spaces, - or _.", `files` "Your game files differ from theirs.", `banned` "You can't play online.",
`fast` "Too fast. Wait a moment.", no connection "No connection."

**Socket close codes** (lobby and match): 1000 normal; 4000 the war is over; 4001 bad or expired token; 4002 replaced (another
socket took this seat); 4003 message too big; 4004 too many messages; 4005 the match is over and gone; 4006 refused (build,
protocol, ban). A WsPipe stops reconnecting on 4001, 4002, 4005 and 4006; `IPipe.Why` is then `token`, `replaced`, `over` or
`refused`; a lost link is `lost`; an address or header the game can't use closes it at once as `address`. Connecting
gives up after `menu.timeoutSeconds` (then it is a lost link).

## 5. Tokens

`<payload>.<signature>`, both base64url without padding. Payload: UTF-8 JSON
`{"m":"<match id>","r":"host"|"guest","s":"humans"|"bugs","b":"<build>","p":"<private id>","e":<expiry, Unix seconds>}`.
Signature: HMAC-SHA256 of the payload's base64url text with the Worker secret `TOKEN_KEY`. Made by the lobby (and by the match
for Again); checked by the Worker on `/match/<id>` before the match object is reached: the signature, `m` equal to the path's
id, and `b` equal to `X-PG-Build`. A token is good for its seat of its match until `e` (`match.tokenHours`), so reconnects
reuse it; past `e` it still brings its player back to their seat of the war it was made for while that war is on (a war may
last longer than `match.tokenHours`), and nothing else (4001). The game treats it as an opaque string.

## 6. Names and chat

- Names: 3 to 16 (`names.least`, `names.most`) of `A-Z a-z 0-9`, space, `-`, `_`; trimmed, runs of spaces made one
  (`Wire.CleanName`). A name online in the same lobby is refused (`name`).
- Chat keeps printable ASCII (`0x20`-`0x7E`) and printable Latin-1 (`0xA1`-`0xFF`) only (`Wire.ChatChar`), trimmed, at most
  `chat.most` letters. An empty line isn't sent.
- Each player may send `chat.lines` lines in `chat.perSeconds` seconds; over it, `error {why:"fast"}`; `chat.strikes` times,
  `refused {why:"fast"}`. All lobby messages: at most `lobby.messagesPerTenSeconds` per ten seconds.
- No history: nothing said is kept on the server. A player can Hide another (kept on their own PC, at most `chat.hiddenMost`):
  their chat and challenges aren't shown (a challenge from a hidden player is declined by itself).
- In a war, chat goes only to the opponent (the `Chat` frame).

## 7. Match frames

Binary WebSocket messages, little-endian. Byte 0: the kind (`FrameKind`); byte 1: flags (`FrameFlags`, bit 0 = the body is
Brotli-compressed); the body from byte 2. A `str` is a u16 byte length and UTF-8 bytes, at most `Wire.MostString` bytes unless
said. Sides are bytes as `Side`: 0 Nobody, 1 Humans, 2 Bugs. Seats: 0 host, 1 guest.

The server passes every frame to the other seat unchanged, except as the table says. It closes a socket that sends a message over
`match.frameMostBytes` (4003) or more than `match.framesPerSecondMost` a second over any 5 seconds (4004).

| # | Kind | Way | Body |
|---|---|---|---|
| 1 | Hello | game to game | u16 proto, str build (at most 128), str data (64), u8 role, str name (at most 16), i64 lastTick (-1: a fresh start, else the newest tick it holds: a rejoin). First after every connect. A mismatch of proto, build or data ends the war for both with no loss ("files"). |
| 2 | Ready | guest to host | u64 whole height hash (`Earth.HeightHash()`), u32 n (at most `Wire.MostReadyPages`), n x (i32 x, i32 z, u64 `Earth.HeightHash(x, z)`). Brotli. Over the limit: n = 0 and the host sends every page it has. |
| 3 | Pages | host to guest | u8 last (1: the last piece of this catch-up), u16 n (at most `Wire.MostPagesPerMessage`), n x (i32 x, i32 z, 4096 x u32 heights, rows from the lowest z). Always Brotli; at most `match.pieceBytes` packed; at most `match.pagesPerSecond` a second. The guest sets them with `Earth.SetHeights`. |
| 4 | Frame | host to guest | i64 tick (the newest tick in it), u8 ticks (`match.ticksPerFrame`), u8 full (1: a full frame), i64 base (the tick of the acknowledged frame it differs from; -1 full), then the sections in 7.1. Always Brotli. |
| 5 | Ack | guest to host | i64 tick (the newest frame it holds), f32 cameraX, f32 cameraZ, f32 cameraWide (metres). At least twice a second. |
| 6 | Order | guest to host | u32 seq, u8 kind, i32 group, f32 x, f32 z, f32 toX, f32 toZ, i32 what, u8 shape, u8 then, u8 dir, u8 force, i32 man (the `Order` record's fields in order). v0.3.1: kind up to `Chrism` (the bugs' "Add a Medbug", refused for the ship's side); force on a nest's Move or Attack is a charge. v0.3.2: kind up to `Summon`. The ship's: `Labour` (group = a block of body slots, slot >> 5, 0..2047; man = a 32-bit mask of the slots in it, not a body; dir 0 what = a building of ours or -1, dir 1 what = a wreck, dir 2 the last outline, dir 3 walk to x, z, what = how many of those sent came before this block), `Crew` (group = our building, what 0..64), `FallFlag` (group = our building, what 0 or 1), `FireHold` and `FireWalk` (group = our battery or squad, what -1..64), `Shell` (group = our squad, what 0..3), `Call` (group -1, man -1, what = a call in war.json `calls`); `Mend` with dir 1 is a box (x, z to toX, toZ; what = k + 1000 x n). The bugs': `Summon` and a nest's `Patrol` (own nest, man -1). Each side's are refused for the other. v0.3.3: kind up to `Grow`. The bugs': `Lych` (own nest, man -1, what 0..`bugPlayer.lychsAtOnce`: grow Lychs), `Pit` (own nest, man -1, x, z on the map: a Lych lies in wait there), `Grow` (group -1, man -1, what = a bugs' building kind whose purpose is Growth: the Hive's next work); `Make` at a place of the Hive carries the nest kind in toX (0 mixed, 1 fire, 2 a Verger household with what = the make `verger`, 3 a flight of Mourners with what = the make `flight`); an order to a flight's group is checked by the host's rules (only Move, Attack, Hold, Stop, Back, Patrol take). The ship refuses `Lych`, `Pit`, `Grow`. v0.3.5 and v0.3.9 (kind up to `Tend`): sections 13 and 15. v0.3.10 (kind up to `AskSend`; the highest `dir` depends on the kind): section 16. |
| 7 | Steer | guest to host | u32 seq, i32 body, f32 moveX, f32 moveY, f32 yaw, f32 pitch, u16 keys, f32 aimX, f32 aimZ, u8 view; v0.3.10: i32 craft (the aircraft whose gun is in hand, by its Number, 0 none; `body` is then -1). Once a frame while driving. |
| 8 | Ask | guest to host | u32 seq, u8 side (the asker's; the host refuses one that isn't the guest's), u8 kind (`AskKind`), args (7.2). |
| 9 | AskReply | host to guest | u32 seq, u8 kind, answer (7.2). |
| 10 | Answer | host to guest | u32 seq (the order's), u8 passed, str bugWhy, str fetchWhy, str detachWhy, u16 n + n x i32 made, u16 n + n x i32 joined, u8 has + str joinRefused. |
| 11 | PauseWish | guest to host | u8 pause (1 pause, 0 go on). |
| 12 | Pause | host to guest | u8 paused, u8 by (side), f32 secondsLeft, u8 humansLeft, u8 bugsLeft. Sent on every change. |
| 13 | Chat | either | str text (cleaned as section 6). |
| 14 | Leave | either | No body. The sender leaves the war and loses. **The server reads it**: it marks that seat left and passes it on. |
| 15 | Gone | server to game | u8 seat, u8 final. **Made by the server** when a seat's socket closes (final 0: the rejoin time runs), and again with final 1 when `match.rejoinSeconds` pass with no return, or the seat sent Leave. |
| 16 | Back | server to game | u8 seat. **Made by the server** when a gone seat reconnects. |
| 17 | End | host to guest | u8 winner (side), u8 why (`EndWhy`: 0 won, 1 left, 2 not back, 3 closed), i64 tick. **The server reads it**: the war is over, it tells the lobby `ended`. |
| 18 | Resume | host to guest | i64 tick: the war goes on from the host's save at this tick; the guest catches up as on a rejoin (Ready, Pages, a full Frame). |
| 19 | Again | game to game | u8 wants. **The server reads it**: once both seats' last Again said 1 after End, it makes the next match (same planet and size, sides swapped, the new Humans player hosts), sends each seat a `Matched`, and closes both sockets with 4000. Only while both seats are connected; a seat whose socket closes after it said 1 is set back to 0 and the server sends the other seat an Again 0. |
| 20 | Matched | server to game | UTF-8 JSON: a lobby `matched` message for the next war (no countdown: `seconds` 0; the opponent's state `war`). No next war for a player banned meanwhile. |

Unknown kinds are dropped by the games and passed on by the server.

### 7.1 The Frame body (mp-netwar)

**How records are written ("the packer").** A record (a war view's `readonly record struct`, `PlaceView`, `Happening`, `KindInfo`...)
is written member by member in one fixed order both games of one build share: the widest public constructor's parameters (matched to
properties by name and type), then other properties with a public setter, then public writable fields, each in declaration order.
`int` is a zigzag varint (7-bit groups, low first), `uint` a varint, `byte`/`bool` 1 byte, `ushort`/`short` 2, `long`/`ulong` 8,
`float` 4, `double` 8; an enum by its underlying type; a `str` as below; a string or int list as a varint count + 1 (0: null) and its items; a nested record
in place. A list of records is a varint count and its records. **A `str` is a u16 byte length and UTF-8; 0xFFFF is null.**
Any host-to-guest small frame over 4 KB goes Brotli-packed (flag bit 0), so a reader always checks the flag.

**Head.** i64 tick (the newest tick in it), u8 ticks (how many ticks it covers: `match.ticksPerFrame`, more when frames were skipped
because `match.sendQueueFrames` still waited), u8 full (0 a difference, 1 full, 2 full and ground pages follow: the guest shows
"Catching up" until a Pages with last = 1), i64 base (the frame it differs from: the last one the host sent; -1 in a full frame). A
difference whose base isn't the newest frame the guest holds is dropped, and the guest's next Ack says tick -1: "send a full frame".

**Sections**, each u8 id, u32 byte length, payload; a reader skips ids it doesn't know. Ids (`Sec`):

| Id | Section | Payload |
|---|---|---|
| 1 | Bodies | varint gone, gone ids (each a zigzag varint from the one before, rising); varint changed, each: zigzag varint id from the one before (rising), varint mask (`BodyBits`), the mask's fields. Only bodies the guest's side sees (`FarShown`). A body neither gone nor named keeps what the guest holds, its `ActTime` run on by the frame's seconds. A new body has every bit. Bodies further than `match.farMetres` (plus half the camera's width) from the guest's camera, whose act and kind didn't change, are named only every `match.farEvery` frames. |
| 2 | Places | varint gone and their ids (as bodies); varint changed, each: zigzag id from the one before, u8 tag: 0 = the whole `PlaceView` by the packer (its `Version` changed, or it is new; Busy and Full as halves), 1 = f16 Busy, f16 Full (only those moved). |
| 3 | Happenings | varint n (at most `Wire.MostHappenings`), each: u8 tick within the frame (0 the first), the `Happening` by the packer. Already through the guest's fog. |
| 4 | Rounds | a packer list of `RoundView` at the frame's tick: the guest's side's own rounds, and the other side's whose muzzle or burst it watches now (the whole arc: a watched part of it gives the muzzle anyway). |
| 5 | Fog | u8 parts; part u8 0 (Seen): i32 version, u32 n (65,536), n bytes XOR the last Seen sent (a full frame: XOR nothing); part u8 1 (Watched): u16 side (at most 4,096), f32 square (metres), i32 version, u32 n (side x side), n bytes XOR the last sent (nothing in a full frame or when side changed). Only when the version changed. |
| 6 | Panels | repeated: u8 list id (`Panel`), u32 length, payload. A list goes only when its bytes changed (all of them in a full frame), at most `match.panelsPerSecond` a second. |
| 7 | Steer | `SteerNow` (the guest's driven body, `SteeringOf`) by the packer. |
| 8 | Ground | varint n (at most `Wire.MostGroundOps`), each: u8 kind, f32 x, z, a, b, c, d, e, f, u8 flags (`GroundOp`, section 11). The record from where the last frame stopped, in order. |
| 10 | Moved | v0.3.1: a packer list of `Moved` (i32 was, i32 now; zigzag varints): the bodies that moved to another place in the body list in the frame's ticks (`ISimView.CopyMoved`, a weak household's bugs joining another), oldest first. The guest's `CopyMoved` gives them on the frame's last tick (a catch-up step that shows two frames gives both frames' moves), so its picture moves each body's clip, slot and gore from the old id to the new. |
| 9 | Check | u16 n (at most `match.checkPages`), each: i32 x, i32 z, u64 `Earth.HeightHash(x, z)` after this frame's ground changes. Every `match.checksumSeconds`: pages the guest's side watches whole (the lately changed first, then all in turn). The guest compares after stepping this frame and answers with a Ready (whole hash 0) naming the pages that differ, with its hashes; the host resends those it still finds different and watched whole. |
| 11 | Craft | v0.3.10: a packer list of `CraftView`, whole, in every frame while there is an aircraft (section 16). |

**Panel lists** (`Panel`; each payload as below, records by the packer, lists as packer lists; all through the guest's eyes, `ViewFrom(far)`):
1 Head (`HeadNow`: AtWar, WarNow, WorkersGroup, BugNow, PsybugCost, Quiet and its why, End as a byte, PostHears, InfluenceVersion,
KindsSeen bits, FirstHousehold, PlayedByPerson of humans and bugs; v0.3.1: ChrismCost, a Medbug's price); 2 Names (packer list of `KindInfo`, the items' strs, varint n and
each Good's name); 3 BuildingKinds; 4 Recipes; 5 Makes; 6 Buildings (varint n, at most `IWar.MostBuildings` + 64); 7 Stores (u16 n,
each: varint building, list `StoreNow`, list `QueueNow`; the guest's own buildings that have any); 8 Stocks (the guest's side);
9 Lines; 10 Roads; 11 Links; 12 Patches; 13 KnownBugs; 14 AideLines; 15 Kits; 16 Tremors; 17 Research (varint n, zigzag ints);
18 Heaves; 19 Wrecks; 20 Influence (varint n, each f32 x, z, r); 21 Doomed; 22 Lifts; 23 Lights; 24 Pieces; 25 GroundItems;
26 Vehicles; 27 Heard; 28 Groups; 29 GroupMore (u16 n, each: varint group, `FireNow`, varint n and orders as in frame 6, list
`PostGuess` (going), varint n and zigzag ints (band); the guest's own groups that have any); 30 Nests; 31 BugPlaces; 32 Lessons;
33 NestShells; v0.3.2: 34 Calls (list `CallNow` through the guest's eyes: a bug guest only from the smoke on, Marker -1); 35 CallInfos (list `CallInfo`; empty for a bug guest);
36 CrateKits (u16 n, each: varint building, list `KitLeftNow`; the guest's own weapon drops); 37 Flares (list `FlareView`; no fog: everyone sees a flare); v0.3.3: 38 Cracks (list `TremorView` through the guest's eyes: the cracked rings over settled Lychs it sees in the world; a bug guest
all of its own; never on the map). v0.3.3: the records grow by the packer: `HeadNow` gains LychCost (one Lych's price) and Ages (`AgeNow` through the guest's eyes: a bug guest gets Age 0, Next -1, and only
a section already falling); `BugNow` (in Head) gains Grown, GrowNext, DeadHome, DeadNeed, Growing, GrowPart; `NestNow` gains Lychs, LychsBelow; `GroupInfo` (in Groups) gains Flight;
`QueueNow` (in Stores) gains Nest (the household asked for at a place of the Hive: 0 mixed, 1 fire, 2 Verger, 3 flight; Make is then that make's number); `MakeInfo` (in Makes) gains Age.
New values ride bytes already sent: `Act` Haul, Land, Fall; `BodyJob` Bombing; `RoundKind` Stone; `Purpose` Growth; `BugInfo.Doing` 13 digging in, 14 spent, 15 filling in, 16 bombing,
17 flying; `LessonNow.Why` 6 (the Hive has not grown enough; Short: the growth it needs). A hidden Lych is a body that is gone: never written. A flyer's height rides Lift. v0.3.2: the records grow by the packer:
`Cost` gains Cartridges, Shells (every record holding a Cost changes); `BuildingNow` gains CrewMost, CrewHand, FallBack, Stock, Supply (our own buildings only; the far side's keep the defaults);
`VehicleNow` gains ShellWant, Loaded; `FireNow` (in GroupMore) gains Mode, Laid, Waiting, TripX, TripZ, TripToX, TripToZ, Step, Steps, EndX, EndZ; `FireGuess` (ask 1) gains Steps, EndX, EndZ;
`SteerNow` (frame Steer section) gains Mode, Smoke, ArcMid, ArcHalf, EyeX, EyeY, EyeZ, ShellKind, Loaded. New values ride bytes already sent: `Act` Flare, Summon; `BodyJob` Salvaging;
`RoundKind` OrbitShell, FlightBomb, Marker, DropCrate, KitCrate; `HappeningKind` Marker, Dropped (Body and Other -1, never fogged); `Purpose` Mines (a mine belt's pieces in Pieces are left out
for a bug guest unless found), KitCrate; `NestNow.Doing` 8 patrolling, 9 answering; `BugInfo.Doing` 11 summoning, 12 patrolling. A summons' heave rides 18 Heaves (the host's `CopyHeaves`, fogged as a tunnel's) and its hole is a `bug_hole` building; nothing new is sent for it (v032-bugs). v0.3.1: the records grow by the packer: `BugNow` (in Head) gains Regroups, RegroupFrom, RegroupTo, RegroupX, RegroupZ; `NestNow`
gains Joining, Chrisms, ChrismsComing; `WreckView` gains Lies (0 wheels, 1 side, 2 roof; v031-melee: + 0x80 when it rolled to its left, so the guest turns it the same way). The Hive's thoughts (`CopyThoughts`) are never sent. Fog, past what `ViewFrom(far)` already hides: Groups holds the
guest's own groups only (`CopyGroups` drops the rest); when the guest
plays the bugs, AideLines, Research, Doomed and Vehicles are empty, Lifts only where it watches, Lights only known ones or where
the tower or its pool is watched, Influence only circles round a work it knows or watches. When a frame would be over
`match.frameMostBytes`, its panel lists go only as far as half of it unpacked, the rest in the next frames.

**Body fields by mask bit** (`BodyBits`, in this order): 0 Ident (u16 kind, u8 side, look, level, slot, role, u8 officer);
1 Act (u8); 2 Place (i32 x, i32 z, millimetres); 3 Lift (f32); 4 Yaw (f32 yaw, f32 aimYaw); 5 Velocity (f16 x, f16 y); 6 ActTime
(f32; sent when it is more than 0.05 s from what the guest's own count gives); 7 Health (f16); 8 Parts (u16); 9 Load (u16 item,
u16 amount); 10 Carrier (i32 carrier, i32 within); 11 Where (u8 where, i32 by); 12 Flags (u8: 1 asleep, 2 broken; u8 pose); 13 AimPitch
(f32; NaN allowed); 14 Rack (u8 rockets, u8 legs); 15 Job (u8 job, u16 jobOf; v0.3.1 v031-melee: job up to ReArming); 16 Move (u8 move, i32 killer); 17 Wheel (f16 steer,
f16 slip); 18 Charge (u8; v0.3.1: also a Medbug's sac); 19 Group (i32, `GroupOf`); v0.3.1: 20 Tip (f32, a vehicle's roll, radians); 21 Grow (u8 part + 1, u8
0..255: a lost part a Medbug grows back); v0.3.9: 22 Marks (u16 `BodyMarks`, i32 helper, i32 helper2). v0.3.9: Ident also carries u8 rank, last. v0.3.1: Ident also carries i32 born (`BodyView.Born`, the body's first id; the picture hashes its look by it).

**The guest checks** every count against section 8, every body's and place's kind against the war's kinds, side, act and pose,
every number for being finite (v0.3.1: acts up to Ready, Brace, Skid and Stumble included; happenings up to Salve); a frame that fails is dropped and counted broken, and the guest asks for a full one.

**Timing.** The guest steps one tick a step: the frame's earlier ticks show the bodies part way from the last frame (place and
facing), its last tick the frame's own; happenings at their tick; ground changes and checks at the last tick. It starts stepping once
`match.bufferMs` of ticks wait, holds the last tick when none wait, and steps two at once while more than `match.bufferMostMs` wait.
Ground pages are put down in the order they came between frames. Acks go every `match.ackSeconds`.

**Ground pages and the fog.** Pages are sent only where the guest's side watches the whole page, except at the start of a new war
(tick 0, before it begins). A rejoin goes on from the ground record where the guest's last stepped tick left it; only when the
record moved on too far (`GroundBook.Kept`) are pages sent instead, and the checks mend the rest as those places are watched.
A fresh start or a Resume sends the pages before the first full frame; a rejoin in a war that goes on sends the full frame first
(full = 2) and the pages after, each right after a frame, so a page always holds exactly what the frames so far made of it.

### 7.2 Asks (mp-netwar)

Ask: u32 seq, u8 side (the asker's; the host refuses another), u8 kind, args. AskReply: u32 seq, u8 kind, answer. An order inside
an ask is written as in frame 6 without seq; records by the packer (7.1); "list" is a packer list. The host answers through the
guest's eyes (the side overloads inside `ViewFrom(far)`), after checking every argument: numbers finite and inside the map, groups
the guest's own (its last Groups panel), bodies it sees now (its last frame), buildings it knows; orders' kind and shape defined,
their group the guest's own or -1, their man a body it sees or -1. A question that fails a check, or that the rules can't answer,
gets no reply. The guest keeps the last answer per identical question and shows it while asking again once it is older than
`match.askCacheMs`, at most `min(match.asksPerSecond, match.framesPerSecondMost - framesPerSecond - pagesPerSecond - ordersPerSecond - 6)`
questions a second (every one is answered by one host message). `GuessStrip` reads much ground, so it is asked and answered at most
`match.stripsPerSecond` times a second, inside that number. It answers `InNestRange`, `InInfluence`, `EdgeDepth` and
`InfluenceEdge` itself, from the Links and Influence panels, as the rules do.

| Kind | Args | Answer |
|---|---|---|
| 0 CanBuild | order | `BuildGuess` |
| 1 Guess | order | `FireGuess` |
| 2 Stakes | order | list `Vector2`, then `FireNow` |
| 3 Posts | varint n, n orders | list `PostGuess` |
| 4 CanEnter | i32 group, f32 x, f32 z | `EnterGuess` |
| 5 LineUp | varint n, n x i32 group, order | varint n, n orders |
| 6 CanEntrench | order | u8 can, str why |
| 7 Deconstruct | f32 x, z, toX, toZ | `DeconstructGuess`, list `Vector2` |
| 8 CrateStands | i32 squad, f32 x, f32 z | u8 |
| 9 DepotFor | f32 x, f32 z | zigzag varint |
| 10 WhyShort | i32 group | str why, u8 cut |
| 11 JoinRefused | varint n, n x i32 group | u8 has, str why |
| 12 InNestRange, 13 InInfluence | f32 x, f32 z | u8 (the guest answers these itself) |
| 14 EdgeDepth | f32 x, f32 z | f32 (the guest answers itself) |
| 15 Unlocks | i32 make | str |
| 16 Modules | i32 layout | list `ModuleInfo` |
| 17 InspectBug | i32 body (seen) | `BugInfo` |
| 18 Kit | i32 body (seen) | list `KitSlot` |
| 19 KitOf | i32 container (a body seen or a building known) | list `KitSlot` |
| 20 Man | i32 body (seen) | u8 has, then `ManInfo` if has |
| 21 HoldsFire | i32 body (seen) | u8 |
| 22 LineWay | `LineNow` (both ends known buildings) | list `Vector2` |
| 23 RoundsNear | f32 x, z, reach | zigzag varint |
| 24 GuessCall | order as in frame 6 (kind `Call`; v0.3.10: or `AskSend`, what Send would do with the request that stands, its Number in `group`: 16.1) | `CallGuess` (v0.3.2; the ship's guest only, a bug guest gets the default) |
| 25 Thought | i32 body (seen, of one of the guest's own groups) | u8 has, then `ThoughtNow` if has (v0.3.9) |
| 26 GuessStrip | order as in frame 6 (kind `StripDraw`) | `StripGuess` (v0.3.10; the ship's guest only, a bug guest gets the default) |

Kinds 15-26 are mp-netwar's and later (`AskMore`); `AskKind` names 0-14.

**Orders.** The guest sends its orders first, then its steering (at most `match.steerPerSecond`, the keys held between two Steers
kept), together at most `match.ordersPerSecond` on average (a bucket of a quarter second's worth; of them `match.stripsPerSecond` `StripDraw`, v0.3.10). The host takes orders in turn,
at most `match.ordersPerSecond` (a late burst waits, a flood past 256 waiting is dropped), and answers at most as many
questions a second as the guest may ask (more are dropped; the guest asks again). Each order is answered by an Answer frame (frame 10; `has` and
joinRefused are always 0: a join's refusal is asked first with JoinRefused). Until the answer comes, BugWhy, FetchWhy and DetachWhy
read "" and the made and joined lists are empty; `RemoteWar.AnswerVersion` grows when it comes.

## 8. Limits

Checked by the receiver before anything in a message is used (`Wire.cs`). Over a limit: the message is dropped and counted; three
broken messages in a minute end the war for the receiver with "Connection broken."

| What | Most |
|---|---|
| Bodies in a frame | `Wire.MostBodies` 65,536 |
| Places in a frame | `Wire.MostPlaces` (IWar.MostBuildings + 64) |
| Happenings in a frame | `Wire.MostHappenings` (2 x 16,384) |
| Aircraft in a frame (v0.3.10) | 64 from the host (the rules' list); the guest reads at most `Wire.MostListItems` |
| Ground changes in a frame | `Wire.MostGroundOps` 8,192 |
| Pages in one Pages; page hashes in one Ready | 64; 50,000 |
| Items in one list (panel list, ask, answer) | `Wire.MostListItems` 4,096 |
| One string | `Wire.MostString` 512 bytes |
| A message unpacked | `Wire.MostUnpacked` 32 MB (unpacked into buffers of a fixed size, never grown by what a message says) |
| A message on the wire | `match.frameMostBytes` (1 MB); a lobby message `lobby.messageMostBytes` |
| Every index | inside the receiver's own arrays; every float finite and inside the map |

## 9. How a war goes

- **Start.** Both connect (`X-PG-Token`), both send Hello. The guest builds the planet from the seed (`BattleSim.GroundOf`),
  sends Ready. The host sends the pages whose hashes differ, then a full Frame, and starts stepping at tick 0 when the guest's
  first Ack arrives. Both show "Waiting for Rook" until then. Not ready within `match.readySeconds`: both go back to the lobby,
  no loss (the host sends End with why 3 and winner Nobody).
- **Playing.** The host steps on its own clock at 1x, 20 ticks a second, and sends a Frame every `match.ticksPerFrame` ticks
  (`match.framesPerSecond`). The guest keeps `match.bufferMs` of frames, holds the last when it runs dry and steps twice when it
  holds more than `match.bufferMostMs`. The host's send queue holds at most `match.sendQueueFrames`; when full it drops what waits
  and sends a difference from the newest acknowledged frame, or a full frame.
- **Ground.** Every `match.checksumSeconds` the host sends the hashes of the pages changed lately as a Ready-shaped section of a
  Frame; the guest answers with the differing ones in its next Ready, and the host resends those pages. Heights only, never soil.
  The host takes a Ready only when one is due: the whole ground once after each Hello (hashed at most once a
  second), else one answer per check sent, at most `match.checkPages` pages, each once.
- **Pause.** 1x only. Each player has `pause.perPlayer` pauses a war of at most `pause.seconds` each; either player may go on;
  when the time is up the war goes on by itself. The host keeps the count (Pause frames).
- **Drops.** The server sends Gone. The host's war goes on: the computer looks after the guest's side at once
  (`BattleSim.PersonLeft`), and gives it back on Back (`PersonBack`). Not back within `match.rejoinSeconds` (Gone final): the host
  sends End, the guest's side lost (why 2). A host gone: the guest shows "Lost Rook's game. Waiting 4:59"; Gone final: "Rook's game
  has closed." The war stays in the host's automatic save for Resume.
- **The host's own link drops.** Its war holds (it does not step) until the link is back, as the guest can't give orders
  meanwhile; its screen says the link is lost. Every Hello the host sends (each time its link opens) is answered by the guest's
  Hello, so the start never waits on a Hello sent before the host's link was up. A war that ended meanwhile sends End again
  when the link is back, and to a guest that says Hello after the end.
- **Rejoin.** The same token. Hello with lastTick; Ready; the host sends the pages changed so far (paced), then a full Frame. The
  guest shows "Catching up" meanwhile; the war goes on.
- **Leave.** Leave frame; the leaver loses (End why 1 from the host; the server also counts it).
- **End.** Host sends End. Both show the end panel: Keep watching, Numbers, Back to the lobby, Again.
- **Again.** Both press Again (Again frames); the server makes the next match and sends Matched; both games begin it at once
  (same planet and size, sides swapped).
- **Saving.** No saving by hand online. The host keeps one automatic save, `OnlineStart.SaveFile`, for Resume; the guest never saves.

## 10. Lobby and match together

The match object calls the lobby object of its build (Durable Object RPC, server code only): `begun(match, stamp)` when both seats
have sent Hello the first time, `still(match, stamp)` every minute while it is on, `ended(match, stamp)` on End or Leave, or when
the host is gone for good, and `forget(match, whole)` when it is done (stamp: that run's token expiry, so a Resume's old run never
ends its new one). The lobby counts `wars` from them and puts both players' state back to `lobby` (if still connected) on `ended`.
Again is made by the lobby (`again(match)`), which keeps each war's record. Bans are kept by every accepted build's lobby and by
one object named `bans`, which a new build's lobby copies when it first opens.

## 11. Ground changes (mp-sim)

The host's rules record every change they make to the shared ground into `BattleSim.GroundBook` (a ring of 65536 changes, read by
number), at the rules' own callers (`Battle/BattleSim.Ground.cs`), never inside Earth. The guest replays each one on its own ground
with `GroundOps.Replay(earth, op)` (`TryReplay` says whether it was taken). One `GroundOp`: Kind, X, Z, A..F, Flags.

| Kind | 0-based | X, Z | A | B | C | D | E | F | Flags |
|---|---|---|---|---|---|---|---|---|---|
| Crater | 0 | middle | radius | age 0..1 | | | | | 1: its slump waited (a Settle op does it later) |
| Trench | 1 | one end | other end X | other end Z | | | | | v0.3.4: 1: bare, untimbered (a wall's ditch, v034-walls) |
| Scoop | 2 | one end | other end X | other end Z | share of the depth (-2..2; below 0 takes it back) | | | | |
| Mound | 3 | middle | radius | height | | | | | |
| Spiral | 4 | middle | yaw | radius | depth | turns | steps | under | |
| Fill | 5 | middle | radius | | | | | | v0.3.3: 1: laid back as untouched ground (a Hill bug's blade or trail: heights smoothed, the soil's marks cleared) |
| Rut | 6 | one end | other end X | other end Z | half width | | | | 1: it fades |
| Trample | 7 | middle | radius | amount | | | | | |
| Wear | 8 | middle | radius | amount | | | | | 1: it fades |
| Settle | 9 | middle | reach | | | | | | |
| Scorch | 10 | middle | radius | | | | | | |
| Level | 11 | one end | other end X | other end Z | half width | height here | height at the other end | sides slope over | v0.3.10 (v0310-strip). Heights above sea level |

- **Heights** change with Crater, Trench, Scoop, Mound, Spiral, Fill, Rut, Settle and Level; the liquid follows them as on the host.
  Trample, Wear and Scorch change only the soil, which no check compares; they may be merged or dropped.
- **Checks on the guest.** Unknown kind, a number that isn't finite, X or Z more than 64 m off the map, a radius over 64 m, a piece
  longer than 256 m, a reach over 160 m, a depth or height over 30 m: the op is dropped. Level: an end more than 30 m from the untouched
  land there, a half width over 64 m, or sides over 32 m.
- **Held back.** A change made where the guest's side doesn't watch (and not by its own bodies or works) waits on the host and goes
  out once that side watches the place, so the ground never shows what the fog hides. The guest's ground therefore differs there on
  purpose: before sending a page whose height number differs, the host asks `GroundBook.HoldsIn(box)` and doesn't send it while a
  held height change lies near. Held changes are looked at twice a second, right after the eyes (the only time what is watched
  changes), and go out in the order they were made; a slump that waited (Settle) stays held while the crater whose slump it is
  (a Crater with Flags 1) is still held nearby.
- **Page numbers.** `Earth.HeightHash(x, z)` is 0 for a page that isn't there or whose heights are all untouched (feet make pages that
  change no height). A page the host lacks is sent as `Earth.Untouched` for every cell. `Earth.TrySetHeights` refuses a page of the
  wrong size, off the map, or with a height that is no sane number.
- **Ground happenings** (`HappeningKind.Ground`) in `FarShown` are for sound and effects only, and only where the guest's side watches;
  the guest never applies them to its ground (the ops above do that).

## 12. v0.3.4 (protocol 5): the base building

Written by the contract before any track fills it. Everything travels by the packer as before (records grow at their ends; a list is a packer list); no new message kind, no new
frame section, no new order kind.

- **Goods.** `Good.Stone` (12) after Steel: `Cost` gains Stone (last), so every record carrying a `Cost` (`BuildingInfo`, `MakeInfo`, `RecipeInfo`, `KitInfo`, `CallInfo`) grows; every
  per-good list (stores, stocks) may name it. v034-stores.
- **Purposes.** `Purpose` gains Wall, Gate, GunNest, SkyGun, Muster, Magazine, Ridge, Feeler, Cistern (in that order, after Growth). `IsLine` now holds Wall and Ridge.
- **Round kinds.** `RoundKind.Sky` (after Stone): a 30 mm sky round in the Rounds frame (v034-sky, v034-thatch). Shot and Blast happenings: What 19 a sky round, 20 a Magazine going up.
- **Wreck kinds.** `WreckKind` gains Thatch, Ruin (a Ruin is the shadow of one of our fallen buildings; the picture never draws it as a wreck).
- **View fields** (each a record grown at its end):
  `PlaceView.Open` (a gate's leaves 0..1, v034-walls; it rides the Places frame as a float after `Closed`);
  `BuildingInfo` Eye, Page, Slot, SkyReach, Fire, FireLeast, Arc, OnWall, Digs (a list of goods), Fixed;
  `MakeInfo.Where` (a list of building names);
  `BuildGuess` Place, Key, Share, Snapped, SnapX, SnapZ, SnapYaw (the Ask answer);
  `BuildingNow.Housing`; `PlaceNow` Gardens, GardensMost, Warrens, WarrenRoom, Feeler, Cistern; `BugNow.TakeBack`;
  `SteerNow.Fuze`, and `SteerNow.Mode` 3: a sky mount by hand (a Sky gun, a Thatch).
- **Panels** (section 7.1's list): 39 Mounts (list `MountView`: the turning gun mounts, only on buildings in the guest's own Buildings list); 40 SkyRings (list `SkyRingNow`: the sky
  rings the bug side knows; the bug guest only, empty for the ship's guest).
- **Orders** (checked on the host as before): `Labour` takes Dir 4 (labourers in hand go back to sleep in the ship, v034-stores); `Rally` on the bugs' own Great Comb or Burrow (the
  existing check: own building) sets its meeting point (v034-hand). A Fire order to a Thatch is refused by the rules on the host as for the host (v034-thatch).
- **Defence pieces** (v034-walls; `PieceView` as before, new values only): Kind 4 a wall's crib (its Yaw turned so the model's +Z faces out), Kind 5 a Ridge's piece (its Yaw turned so
  the piece runs along its X); State 10 a charred Ridge piece. A crib under a gate or tower (the book's state 9, Gap) and a Ridge piece gone back to turf are never sent.
- **Ground ops.** Trench `Flags` bit 0: bare (a wall's ditch, no timber). A quarry's steps are Scoop ops; a Ridge is Mound ops and, when it falls, Fill ops (turf) as before.
- **Limits.** Unchanged. Mounts and SkyRings are packer lists (at most `Wire.MostListItems`).


## 13. v0.3.5 (protocol 6): the siege

Written by the contract before any track fills it. Everything travels by the packer as before (records grow at their ends); no new message kind, no new frame section, no new
panel, no new ground op.

- **Orders** (checked on the host as before; `Fits` now takes kinds up to TakeAlive):
  `FireAt` (v035-orders): Group one of the side's own squads, X, Z on the map; the default check (own group). A squad order, never a war order; the rules refuse it from vehicles.
  `Recrew` (v035-orders): Group a building of the side's own (a Sky gun or Gun nest; the rules check it is silent), Man -1.
  `TakeAlive` (v035-raid): Group one of the side's own squads, What a bug building's Number (the rules check it is a living Warren with a young left), Man -1.
  The bugs' side gives none of the three.
- **Call kinds.** `CallKind.Plug` (after Weapons): the Plug call (v035-orders). A call row with `canCall` false is never in the guest's call list and is refused on the host.
- **Round kinds.** `RoundKind.Plug` (after Sky): the Plug's bore charge in the Rounds frame. Shot and Blast happenings: What 21 the Plug's bore charge.
- **Wreck kinds.** `WreckKind.Carcass` (after Ruin): the shadow of a big dead bug lying as cover (v035-bugs); the picture never draws it as a wreck (the body is drawn).
- **Purposes.** `Purpose.Cradle` (after Cistern): a young taken alive (v035-raid), a building of ours like a crate; it travels in Buildings and Places as any building.
- **View fields** (each a record grown at its end):
  `BuildingNow` Alight, Burnt (v035-siege), Study (v035-raid: seconds left of a study there, 0 none);
  `PlaceView.Charred` (a ruin of ours that fell burning; rides the Places frame as a bool after `Open`);
  `PieceView.Plated` (a plated wall crib, v035-siege; in the Pieces panel);
  `GroupInfo` FireX, FireZ (v035-orders: where a squad fires here now; NaN when it doesn't);
  `WreckView.Half` (v035-bugs review: a carcass's block half size in m, 0 for every other wreck; in the Wrecks panel, so the guest's click finds a carcass anywhere on it).
- **Hover words.** InspectBug code 21 "Healing" (a Builder bug at a crater, v035-bugs).
- **v035-raid, the cradle on the wire** (no new field): a cradle being carried rides the Lifts panel as a crate does (`LiftNow`), with its three bay shares at `BattleSim.CradleMark` (-1),
  which the picture reads as "a cradle, its own model" (Crowd/CradleDraw.cs). A cradle a Basket bug or Biter carries home rides the same panel (no men's Ids), at the bug's back. Standing, it
  is a building in Buildings and Places. Its carriers' hover words ("Carrying the cradle") come from `BodyView.Job` CarryingCrate with `JobOf` the cradle row. The bugs always see it
  (the host's `KnownToViewer`). Take alive's refusal words ride FetchWhy as Get crate's do (the guest's hands see none, as with Get crate).
- **Limits.** Unchanged.

## 14. v0.3.6 (protocol 7): fixes only

v0.3.6 is a fixes-only update (the owner, 11 December 2026). One thing on the wire changed, so the protocol is 7 (server `PROTOCOL` 7; redeploy the lobby with it at release):

- **View fields.** `GroupInfo.Idle` (bool, at the record's end): squads, vehicles and Engineers that stand Holding or Ready with nothing queued; a household of the bug player's with
  nothing left to do (v036-bughand), sent only where its goals are told. For the idle buttons and keys (v036-bughand).
- **Not sent.** `WarRecords` (Records, and the end's Numbers) are read from the host's own war only; the guest shows none, as before. The bug counters added to it are not sent either.
- **Orders, panels, ground ops, limits.** Unchanged.

## 15. v0.3.9 (protocol 8): minds, medics, motions, signs

One raise for the whole second half of v0.3.9 (issue 36, `docs/reports/v039-contract2.md`), so the protocol is 8 (server `PROTOCOL` 8; redeploy the lobby with it at release, not before).
Everything here is empty until the track named fills it. Nobody raises the number again for v0.3.9.

- **Body fields.** Bit 22 Marks: u16 `BodyMarks` (1 limping, 2 bandaged, 4 calls for a medic, 8 being dragged, 16 on a stretcher, 32 raises an arm), then i32 helper and i32 helper2 (the body
  that drags him; on a stretcher the front and the back bearer; they mean something only with 8 or 16 set, and -1 is nobody). Ident gains u8 rank at its end (v039-temper).
- **Values that ride bytes already sent.** `Act` Bandage to LeanRight; `BodyJob` Bandaging to Flanking; `GroupKind` Medics; `Made` MedicTeam.
- **View fields, by the packer.** `GroupInfo.Status` (`SquadStatus`, at the record's end; the other side's groups are sent with None). `ManInfo` gains Rank, Temper and Marks.
- **Panel 41 Stretchers.** A packer list of `StretcherView` (`IWar.CopyStretchers`): to the ship's guest all of them, to a bug guest those where it watches.
- **Order `Tend`** (the last kind). Group = a Medic team of the ship's, man = a body of the ship's: go and treat him. The ship's only.
- **Ask 25 Thought.** What one body has in mind, asked only while somebody looks at him: never in a frame, and never answered about the other side's bodies.
- **Not sent.** Temper, but for the card's `ManInfo`.
- **Ground ops, limits.** Unchanged.

## 16. v0.3.10 (protocol 9): human aircraft, the strip, requests, the Rocket bug

One raise for the whole of v0.3.10 (issue 74, `docs/reports/v0310-contract.md`): `Wire.Protocol` 9 and the server's `PROTOCOL` 9. The lobby is deployed with the release, not before.
Nobody raises the number again for v0.3.10. What each thing is for: `docs/v0310/20-aircraft-plan.md`; section numbers in brackets are that plan's.

**The code is the truth.** 16.1 is what it sends now; every list in it is empty until its track fills it. 16.2 is what tracks must still add. A track that adds something moves its line
from 16.2 to 16.1 in the same pull request and says so in its report.

### 16.1 What is sent now

**Names.** An aircraft is named by its `Number`: 1,000,000 and up, one more for each aircraft made, never used again in that war (-1 is none). It is the same in orders, views and a passenger's
`Within`. Its place in the rules' list of 64 is used again and never leaves the rules. So a late order finds nobody and is dropped; it can't reach the next aircraft in that place.
A strip and a hangar are named by their building's Number. **A body's Id can be the same number as an aircraft** (Ids pass 1,000,000 once a place has been used 15 times), so read `Where` before
`Within`, and never put an aircraft's Number where a body's Id belongs.

**Orders**, after `Tend`: `StripDraw`, `CraftDo`, `AskSend` (the last kind). The ship's only; refused for the bugs.

| Order | Fields | The host's gate (`Fits`) |
|---|---|---|
| `Call`, a row of kind Strike | x, z to toX, toZ the line, the way it is flown; `dir` the load: 0 the crew choose, 1 cannon, 2 bombs, 3 small bombs, 4 fire bombs, 5 smoke, 6 rockets, 7 big bomb, 8 from the ship (`CraftLoad`) | group -1 |
| `Call`, kind Cover | x, z the middle; `group` the squad it goes with, or -1 for the place | -1 or one of the ship's own squads (never a battery) |
| `Call`, kind Lift | x, z where to; `dir` **0 land, 1 ropes**; `group` the squad to fetch, or -1 | as Cover |
| `StripDraw` | x, z the home end to toX, toZ; `what` -1 a new strip, else the Number of the strip made longer, to toX, toZ | group -1, man -1; `what` -1 or a building of the ship's |
| `CraftDo` | `what` is a `CraftJob`: 0 come home, 1 fix its load, 2 keep up, 3 move its circle, 4 move its route, 5 medics out. `group` the aircraft's Number (keep up: the strip's). `dir` the load (1) or how many (2). x, z, toX, toZ the circle's middle or the route's two ends | man -1; `what` 0 to 5; the aircraft or strip is in its list now |
| `AskSend` | `group` the request's Number (`AskNow.Number`), `dir` another load than his (0 his own) | group over 0, man -1 |

- **The highest `dir` depends on the kind** and stands in one place (`MostDir`, `War/BattleSim.War.Online.cs`): `Call`, `CraftDo` and `AskSend` 8, `Labour` 4, every other kind 3. Over it the host
  drops the order without a word. The gate doesn't look whether a `dir` makes sense for that row or job: the rules do.
- A Medic team goes aboard by `Move` with `what` 2 onto the aircraft, as onto a truck. The gate lets it through as it is.
- A hangar is put down with `Build`, anywhere near the long side of a strip: the rules move it to the piece it snaps to. The question before it (`CanBuild`) answers with that place (`BuildGuess.Snapped`, SnapX, SnapZ, SnapYaw), also when it says no.
- Making an aircraft: `Make` (with `force`: keep making it) and `Unmake` at the hangar, as at any building with a line. Taking down a strip or a hangar: `Deconstruct`; refused for a hangar with an aircraft in it, on its way in, or being made there, and for a strip with a hangar beside it or a Sparrow that stands at it or comes home to it.

**Frame section 11 Craft** (`Sec.Craft`). A packer list of `CraftView` at the frame's tick, **whole, in every frame while there is one;** no section: no aircraft. At most 64 (the rules' list).
A section and not a panel, because panels go at most `match.panelsPerSecond` times a second: 40 m apart for what flies 120 m/s.
- `CraftView`: Number; Kind (0 Sparrow, 1 Billygoat, 2 Lifter Mach 1); X, Y, Z to ToX, ToY, ToZ (its middle at the start and the end of the tick, Y metres above sea level); Speed; Yaw; Nose; Roll
  (to its right); Doing; Health (0..1); EnginesOut (a bit each); Wheels; Doors (0..1); Firing; Load; Boxes (of clinker left); Medics (the team's group, -1 none); Wounded. After Why, Packed (v0310-picture):
  how full the crates aboard are, five bits each from the low end (31 full): cartridges, shells, rockets. The picture also reads Rockets and Passes, at the record's very end: what hangs outside. All 0 for the bugs.
- Doing (`CraftDoing`): 0 Parked, 1 Readying, 2 Taxiing, 3 Rolling, 4 Climbing, 5 Flying, 6 Circling, 7 Attacking, 8 Hovering, 9 Ropes, 10 Landing, 11 Landed, 12 Falling, 13 Burning.
- The ship's guest gets all of them. A bug guest gets those where his side watches, with Boxes 0, Medics -1 and Wounded 0.
- The ship's own bombing craft are never in this list. They are drawn from `CallNow`, as before.
- **A Billygoat with a circle** (v0310-cover): Task 2 or 3, TaskX, TaskZ the circle's middle now (it goes with the squad), TaskReach its radius, TaskGroup the squad. Shown as long as it has the circle: in the air, on its way home, in its bay
  and on its way back. Why Reload (25): it went home to be filled; Rocket bug (7) while it stands in its bay: it waits there until that ring is gone; SquadGone (26), without a circle any more: nobody of its squad is left. Squads joined as one: TaskGroup is their first. GunYaw, GunPitch the chin gun; at the record's end DoorYaw, DoorPitch: the manned door gun,
  positive the left one, negative the right one, 0 neither (not for the bugs). Doing is Attacking while its guns fire.

**Panels** (section 7.1's list).

| Id | List | For the ship's guest | For a bug guest |
|---|---|---|---|
| 42 Strips | `StripNow`: Number; X, Z (the home end), ToX, ToZ; Yaw; Height, ToHeight (the plane's two ends); Laid, Broken (u32: a bit for each piece from the home end); Longest (m, its longest sound run); State (0 Levelling, 1 Laying, 2 Light, 3 Full, 4 Broken); Rolls (the aircraft on it, -1 none); KeepUp; Levelled, Stoned (u32: ground levelled, stone in; planks carried off: Stoned and not Laid); PieceLong (m); Red (its crossing lamps are red); Work0 to Work3 (u64: a byte a piece, how far it is: `StripNow.Piece`); Right, Left, RightHoles, LeftHoles (u32: the lanes beside it, and holes in them); Says (`StripSays`: the last answer an aircraft got, for 2 s: 0 Fine, 1 NoStrip, 2 Short, 3 Cut, 4 Blocked, 5 Bugs, 6 People, 7 Taken, 8 Wreck); RedPieces (u32: the pieces whose lamp is red) | all | only what his bugs saw: X, Z to ToX, ToZ from the first to the last piece they know (bit 0 is that first one), each piece as last seen. State, Longest, Red, Work, Says, RedPieces 0, Rolls -1. One that was taken down unseen stays until they look again. Its building (2 Buildings) has the same place and share |
| 43 Hangars | `HangarNow`: Number; Strip (-1 none); Left, Right, each a `BayNow`: State (0 Empty, 1 Building, 2 Ready, 3 Out, 4 Loading, 5 Mending, 6 Waiting), Kind (also of one being built), Craft (-1 none), Load, Seconds (until it is ready), Why, Fixed (the load the player fixed, 0 the crew choose), Job (`BayJob`: 0 None, 1 Mend, 2 Coal, 3 Box, 4 Belts, 5 Hang, 6 TakeOff, 7 Rounds), Part (how far that is, 0..1), Hangs (the load Hang hangs or TakeOff takes off, else 0). One that waits beside the strip is Ready, with its Why. Then Held: it can't be taken down now (an aircraft is in it, on its way in or out, or being made) | all | empty |
| 44 Asks | `AskNow`, one or none: Number; Squad; Who (the sergeant's `Born`, or his Id when that is 0); What (0 Bombs, 1 Smoke, 2 Billygoat, 3 Wounded, 4 Rounds); X, Z, ToX, ToZ; Since, Until (battle seconds); State (0 None, 1 Asking, 2 Sent, 3 Answered, 4 Over); Load (what he would have dropped; 0: it is no Sparrow he asks for) | the one, also when it is over, until the next | empty |
| 45 BurntWoods | `BurntWood`: CellX, CellZ (place / 64 m, rounded down), at most 1,024 | all, no fog | the same: everyone sees the smoke |

A hangar's store and what it has in hand to make go in 7 Stores, as any building's.

**Ask 26 GuessStrip** (an order of kind `StripDraw`; the ship's guest only). `StripGuess`: Can, Why, Pieces; New, Good, Right, Left (a u32 each: what the order adds, its ground will do, a hangar fits on that side); HomeOpen,
FarOpen; X, Z to ToX, ToZ, Height, ToHeight, Long as it would be laid; Price, Seconds, CanPay; Blocker (the building in the way, -1 none); Outside. Waiting is the guest's own: the answer is on its way. Work of the bugs that he
hasn't found, and ground he doesn't watch that was changed, are left out; the order is checked again in full. The gate looks that `StripDraw.what` is a building of ours, the rules that it is a strip.
A `Build` of an airstrip, and ask 0 CanBuild about one, are refused for the far side: a strip is only drawn by `StripDraw` and asked by ask 26, which are counted (4 a second).

**Records grown at their ends.**
- `GroupInfo.Craft`: the aircraft the squad is in, -1 none. A guest is sent his own groups only, so a bug guest never reads it.
- `CallInfo.Ready`: a u64, one byte for each load from 0 (any load) to 7: how many Sparrows hang it and are ready. Load 8 has no byte (`ReadyWith` answers 0).
- `CallInfo.Hanging`: a u64, a byte a load as in Ready: the seconds until the next Sparrow has it hung, 0 not told, 255 none can (`HangsIn`). `CallGuess`, at its end: Load (what would be dropped, the crew's choice told), Sparrows (how many come), Trips (how often a Lifter Mach 1 flies).
  Strike fills Hanging, Load and Sparrows (counted twice a second); lift fills Trips.
- `CallNow.Load`, and `CallNow.Craft`: one aircraft's Number, -1 the ship's own or none yet. `CallNow.Fall`: the seconds a ship's run's bombs fall; `CallNow.Height` is the level on the map its craft bomb from (both 0 until the smoke stands).
- **A `Call` of kind Cover** is never in the calls' list (no `CallNow`, no smoke, no man who points). Its radius is the distance from x, z to toX, toZ, held to 40 to 90 m; under 10 m: 60 m. `CraftDo` move its circle the same; refused for an
  aircraft without one, and over a place from then on. `CraftDo` come home ends the circle wherever the aircraft is. `CallGuess`: Seconds until it is there, Enemies and Ours inside, Mark the circle (round the squad when `group` is one), Danger 0.
- `Steer.Craft` (the aircraft whose gun is in hand, by its Number, 0 none; `body` is then -1) and, at the end of `SteerNow`, `Craft` with Mode 4: TurretYaw, TurretPitch the gun as it lies in the world, EyeX, EyeY, EyeZ over it, LandX, LandZ where a
  round would land, Rounds, Rockets, Reach, Word. `SteerNow` goes as a packer record; frame 7 carries `Craft` as its last field (`FrameWriter.Steer`, `FrameReader.Steer`). The guest's window asks with T, goes on asking each frame
  until a `SteerNow` names that aircraft or says why not (2 s, then "No answer"), and only then changes its view. Letting go: `body` -1 and `craft` 0.
- `EnterGuess.Craft` (ask 4, at its end; hand): the answer is about the aircraft with this Number, 0: not about one. The window says "Medics aboard", and sends the order, only when it names the Lifter Mach 1 under the mouse. Nobody fills it
  yet: medics' lifter (16.2).
- `CraftView`, at its very end (hand): Rounds (u16), Rockets (u8): what a Billygoat's gun and pods hold; Passes (u8): for how many passes a Sparrow still has its Load; Belts (u8): for how many its cannon has shells. All 0 for the bugs.
- A Smoke or Gas happening with Other -2 (`BattleSim.Blown`): no new cloud; the one that stands there ends in What seconds (an aircraft's wind). Either side gets it only where it watches (`Hides`), and none starts where none is drawn.
- A Fire happening with Other -3 (`Happening.PutOut`): nothing new burns; the fire that stands there dies down in What seconds (a Rocket bug's missile came down on it). Either side gets it only where it watches.
- A Shot or a Bolt with a Body below 0 comes from an aircraft (its Number below nought). The bugs' eyes get it only where they watch (`Hides`). So does a Blast of an aircraft's load that no man of ours pointed out, or of a load that goes up in its wreck.

**A lifter's work** (v0310-lift; the ship's guest only, but for the men on the ground).
- A `Call` of kind Lift is never in the calls' list (no `CallNow`, no smoke, no man who points). `group` a squad, or the head of squads that go together: they are fetched, always by landing, and set down (`dir` 0) or roped down (`dir` 1);
  group -1: a supply route. `dir` over 1 is refused. `CallGuess`: Mark the place the rules found, the nearest good one to where was asked (a Block of the landing square, or a Disc of the ropes' hole); Seconds until the last is down;
  Enemies the bugs seen that would keep it from coming down; Trips how many flights, 0 for a route. Given while every lifter is busy it waits for one.
  Why not, beside the places' own: "No room to fetch them" (no landing square near the men), "Every Lifter Mach 1 has a route" (a route more than there are lifters). A route's Mark near one that is there already is that one's.
- `CraftView`: Task 4 a lift: TaskX, TaskZ where it fetches them, TaskToX, TaskToZ where it brings them. Task 5 a route: its bay, and its far end (where it lands, near the place told; the place told itself between trips, and at once when the route was moved while the trip still ends at the old place); shown while it waits in its bay too. TaskGroup the first squad it fetches.
  **Ropes: its men go down by rope; the ropes hang out while Doing is Ropes** (9). Doors 0..1 side doors and ramp. Firing: its door guns. After cover's two angles, at the record's end: Crates (aboard) and Hook (m it is down, the next crate on it): not for the bugs.
- `CraftWhy`, at its end: BugsThere (27), NoRoom (28), NobodyCame (29), NoGoods (30), NoMedics (31).
- A man on a rope or in the door, on the ramp and in his seat has `Where` 7 and a `Lift` and a place of his own; his acts: Walk, Run, Ride, AtPost, RopeOut, RopeSlide, OnStretcher. On the ground again he plays RopeLand (`Where` 0).
  Wounded in its racks are in the stretchers' list (Front and Back -1) while it stands.
- `CraftDo` move its route: toX, toZ the far end (x, z if those are 0); refused for an aircraft without one. `CraftDo` come home: in the air it turns with whoever is aboard; on the ground they get out; a route is over wherever its aircraft is, also when it was on its way home already.
- `Why` StripBusy ("Waiting to land") also while another lifter has the only landing place; RocketBug or NoRoom on one in its bay: a Lift waits or was given up for that.

**A lifter with a Medic team** (v0310-medics-lifter; the ship's guest only, but for the men on the ground).
- Aboard: `Move` with `what` 2 at the aircraft's own place, of a Medic team; also while it flies (the place it has at that moment). Ask 4 CanEnter answers for it: `EnterGuess.Craft` (at the record's end) is the aircraft's Number in every answer
  about one, refusals too, and 0 in all others. Can: they go aboard. Why not: "Use Lift" (any other squad, on one that stands), "Has a Medic team", "They are aboard", "Get them out first", "Nobody left to go in".
- Off: `CraftDo` medics out, or any order to the team: done at once while none of it is aboard or at work round the aircraft, else the next time that stands at home. `CraftView.Medics` is the team while one of it is aboard or it works round its aircraft; a team on its way there isn't named yet. `CraftDo` medics out without a team: nothing.
- `CraftView` on its own flight: Task 6. TaskX, TaskZ where the wounded lie; TaskToX, TaskToZ where it is going now: there, then to the beds. TaskReach: how many are still to be brought in (no circle), 0 once it has left them.
  Wounded: how many are aboard. No new field.
- `CraftWhy`, at its end: TooFar (32), BugsNearThem (33), RocketNearThem (34), OurFireThere (35): why it goes home, waits over them, or (in its bay, with a team) leaves wounded men alone for now. After them StripPeople (36): people of ours stay on the airstrip though its lamps are red.
- `Act` BearWait, StretcherOnLow, StretcherOnHigh, StretcherOffLow, StretcherOffHigh and StretcherHeld are sent now: two of the team and the man on the stretcher, at a rack. All three have `Where` 7 from the foot of the ramp on.
  Their stretcher is in the stretchers' list, with Front and Back the one toward the nose and the one toward the tail.
- A `Tend` order to a team that is aboard or at work round its aircraft: that goes for the man next, however light his wound.
- `CraftDo` come home with wounded aboard: it brings them to their beds first (Task 6 goes on, `Why` is Told), and goes home then. Once its team is gone it is an ordinary lifter again.

**A sergeant's request, and Sparrows kept up** (v0310-asks; the ship's guest only).
- `AskNow`: the rules move its line while he asks, as the bugs move; Load may change with it. X, Z and ToX, ToZ the same: a place, or a click on a known Rocket bug (the strike's line is then in the answer below). Until is the radio line's end (25 s); the
  mark's is Since + `craft.asks.marked` (60 s), and until then it can be sent. Asking becomes Sent (it was sent), Answered (a strike, a circle or a supply route of the player's own comes there, or a lifter with medics) or Over.
- **What Send would do now** is ask 24 GuessCall with an order of kind `AskSend`, the very order Send gives: `group` the request's Number (the gate lets it through for this kind only), `dir` another load,
  0 his own (the window sends 0). The answer is a `CallGuess` as for the same call drawn by hand: Mark, Danger, Seconds, Enemies, Ours, Load, Sparrows, Marker, or why not ("Ours are there", "Not needed now", "Every Lifter Mach 1 is out" and the calls' own words).
- `AskSend` (`group` the Number, `dir` as above) asks the rules the very same again and then flies it. One that comes late or twice finds the request no longer Asking, and flies nothing. The order's places aren't read. For wounded and rounds it is one flight of a Lifter Mach 1 and then over: `CraftView` Task 5, as a route.
- `CraftDo` keep up: `dir` 0 to `craft.keepMost` (2); more is refused. `StripNow.KeepUp` is what was asked for, not how many are up. `CraftView` Task 7: it circles over the ship, TaskX, TaskZ the ship, TaskReach how wide. Aircraft of
  any kind have Task 7 while Bomber bugs are near their strip. Why NoCoal (20) on a Sparrow in its bay: its hangar hasn't the coal to keep it up.

**Values in bytes already sent.**
- `Where` 7: aboard an aircraft. `Within` is then its Number, `Lift` the aircraft's height over the ground. Body kind 22 `bug_snuffer` (the Rocket bug), with its own role, sent like any body.
- `CallKind` Strike, Cover, Lift. `RoundKind` CraftCannon, SmallBomb, FireCan, SmokeCan, BigBomb, Dart (the bugs'), Clinker; a Sparrow's 12 kg bombs fall as FlightBomb. A rocket is no round: it is a Shot and
  a Blast, below.
- `Purpose` Airstrip, Hangar. `Made` Craft (war.json `makes`: sparrow, billygoat, lifter_mach_1). `BodyJob` LayingStrip (41), LoadingAircraft (42), Roping (43: in an aircraft's door or on its rope); `Act` PinPlank while planks are pinned, HangBomb, PushTrolley and TurnWinch
  in a hangar. `MakeInfo.Side` Nobody: a row nobody may see yet (war.json `hidden`); it keeps its place, as orders name makes by place.
- 19 Wrecks: a bug player (here or online) gets only wrecks his bugs have looked at or saw come down (`Wreck.BugSaw`), and goes on seeing those. At the end of `WreckView`: Fell (i64, the tick it was made): one found late doesn't smoke or throw its pieces as a new one.
- Frame section 2 Places gives a bug guest an airstrip as 42 Strips does: the middle, direction and share of the pieces he has seen, and a Version made from those.
- `WreckKind` Sparrow, Billygoat, LifterMach1. `GroundOpKind` Level (section 11). `BugInfo.Doing` 22 growing (20 feeling was there).
- **What** of a Shot or a Blast: 22 the cannon (a Billygoat's gun too), 23 a 12 kg bomb, 24 a small bomb, 25 a fire can, 26 a smoke can, 27 a rocket, 28 the big bomb, 29 a dart, 30 clinker. 31 is the next free.
  **An aircraft's rocket is two numbers:** a Shot with What 11 (the Sower's: only 2 and 11 are drawn flying) and a Blast with What 27 (its own harm, and no fire left, as the Sower's 10 leaves).

**Not sent.** The soldiers' comments (each PC works out its own; the bug player gets none). Thoughts of aircraft and Rocket bugs (F12, offline only). Why the crew chose a load.

### 16.2 Still to add
Fields go **at the end of a track's own record** (a nought must mean "nothing"); values at the end of their enum. The protocol stays 9: nothing was released at 9. "Fault" marks what goes wrong as the code stands.

**craft (issue 75).** Craft is merged (pull request 100) without these lines: they still need somebody.
- **Fault: aircraft stutter at the guest.** A frame covers two ticks. On its first tick the guest shows bodies part way, but keeps the last frame's aircraft, so each flies its last tick twice and then jumps.
  `RemoteWar.One` (`Net/RemoteWar.Read.cs`) must carry them part way too: from the ToX, ToY, ToZ shown last, towards the frame's; turns likewise.
- **Fault: passengers are shown to the bugs** wherever they watch the place. `ShowBodies` (`Battle/BattleSim.cs`) must leave out `Where` 7 for the bugs' eyes. Their squad needs nothing: a guest is sent his own groups only.
- **Fault: a bug guest is told the load.** `CraftOut` must itself blank Load (Crew), Boxes, Medics, Wounded and every new field below but GunYaw and GunPitch for the bugs' eyes, so it holds offline too.
- `CraftOut` decides what the bugs' eyes see. `NetHost.Aircraft` then must not ask `WatchedAt` again: an aircraft is seen much further than the ground is watched (Rocket bug, below).
- `CraftView`, for its panel, both maps and the picture: **Task** (u8: 0 none, 1 a strike, 2 a circle over a place, 3 over a squad, 4 a lift, 5 a route, 6 the wounded, 7 kept up); **TaskX, TaskZ, TaskToX,
  TaskToZ, TaskReach, TaskGroup** (the line, circle and radius, route, squad); **Call** (the Serial of the `CallNow` it flies: up to four Sparrows share a line and `CallNow.Craft` names one); **Ropes** (its lift is
  by rope); **GunYaw, GunPitch**; **Why** (a u8, 0 nothing: why it goes home or waits; the rules keep it as `CraftWhy`, with its words in `CraftWord`; 13 to 24 are strike's: why one never got off, or couldn't line up; 25 and 26 cover's, 27 to 31 lift's, 16.1). Strike, cover, lift, medics' lifter and asks (kept up) fill them.
  **No string in this record:** it is read afresh in every frame, and a string is made new each time it is read. What it does is told by Doing and Task.
- `CraftDo` is handed to the track whose job it is, and that track refuses what the gate lets by. Hangar, fix its load: a load over 7, or anything but a Sparrow. Asks, keep up: more than `craft.keepMost`.
  Cover and lift: a circle or route it doesn't have. Medics' lifter: medics out with none aboard.

**strip (76):** nothing more on the wire. The words for `StripSays` are the hand's (90).

**hangar (77):** nothing more on the wire.

**strike (78): in the code.** Nothing new on the wire; protocol 9.
- **The row `strike`** stands in `calls` after the ship's; then `cover`, then `lift`. It is sent from our side's first Sparrow on, with Left and Cooldown 0 always; the Bombing row goes on beside it and is load 8. A `Call` of the Strike row with `dir` 8 is taken as one of the
  Bombing row, and comes back as a `CallNow` of kind Bombing with Load 8.
- **Counted apart:** lines of our Sparrows' (`craft.lines`, 8) and calls from the ship (`overhead.most`). They share one list of 16 (`_calls`); no longer than that: `NetHost`, `CallMarks`, `WarMap` and `RoundsPart` hold 16.
- A far end less than 10 m from the start is a plain click: the crew choose the way, and the line lies over the click. A drag is cut to whole parts of `craft.each` m, one for each Sparrow: what comes back in `CallGuess.Mark` is what is flown. The big bomb
  has a line of 10 m at its place. A line may move under the same Serial until its run begins: over a marked Rocket bug that walks on, and a plain click's after a dart.
- `Stage` Marking holds from the order on, also while the load is hung and the Sparrow is on its way: `Lands` is then the rules' estimate. `Of` is the seconds from the smoke to the first burst, never under `craft.smokeLeast`.
- The bugs' eyes get Load 0, Craft -1, and the width, length and height of a line of plain bombs whatever is flown.
- **An aircraft's rocket:** its Shot (What 11) and its Blast (What 27) carry the same Body: the aircraft's Number below nought. A cannon's Shots (What 22) too.
- **Cover and Lift** never have a place in that list: `CoverGuess`, `CoverGiven`, `CoverWhy` and the three of Lift (`Overhead.cs`) are asked before the limit, the man who points and the smoke. They must fill what the guess says whole.

**down (79)**
- **Fault: a wreck gives no iron back.** `IronBackOf` (`War/BattleSim.War.Wrecks.cs`) asks `RecipeIron` for the three aircraft, which looks in `recipes` only, and they are `makes` (hangar, above). Read the iron of the make with that name.
- A What for an aircraft striking the ground (31), if its burst is to be drawn and heard as its own; named in `OursBurst`.

**Rocket bug (80), its second part: in the code.**
- **Panel 46 RocketMarks**, the ship's guest only (a bug guest gets an empty list): a packer list of `RocketMarkNow` (`IWar.CopyRocketMarks`): X, Z; Ring (m); Seen (the battle second it was last seen or heard); Lasts (the mark is gone so
  many seconds after); Rough (heard only by a Mast: it stands somewhere near). At most 16. The last panel now: the `Panels` loop in `NetHost.cs` ends at it, so the next one must move that end.
- Clinker goes in section 4 Rounds as an ordinary fall of kind Clinker; `CraftView.Boxes` counts down.

**Rocket bug, its first part: in the code.** Nothing new on the wire but fields at the end of lists that were already sent:
- `Make` with toX 4, `what` the make `snuffer`; `QueueNow.Nest` 4. Refused with `place` (not the Great Comb), `hearth` (no Hearth stands) or `room` (three alive or waiting).
- A bug player's `Attack` with an aircraft's Number (1,000,000 and up) in `what`: that aircraft first. Nobody walks. `kind`: no Snuffer with that household; `reach`: cut off, or his bugs don't know where the aircraft is.
- `NestNow`, at its end: `Snuffers`, `Darts`, `NextDart` (seconds, 0 none is growing).
- `BodyView` of a Rocket bug: `Rockets` the darts on its back and the next one growing (16.3), `Legs` the stem that fires (0 to 3), or, dead, 1 when it died with its stems up. No new `Act`: its model's clips stand under Burrow, Lift, Aim, Fire, SetDown and Reload.
- Each dart is a Dart round, as 16.3 says. `CraftOut` gives the bugs' eyes an aircraft some linked bug sees (`hive.json` `bugPlayer.seesCraft`, `seesCraftNight`) or a Snuffer feels, looked at twice a second.

**cover (81):** nothing more on the wire. (16.1.)

**lift (82):** nothing more on the wire. (16.1.)

**medics' lifter (83):** nothing more on the wire. (16.1.)

**asks (84): in the code**, both halves: the rules, and the window's line, marks and Keep up (hand). Nothing more on the wire. (16.1.)

**picture (89)**
- `FxRounds` for darts (16.3). `FxRounds.ModelOf` draws every kind it doesn't name as a Glue bug's pod: name the seven new ones.
- **An aircraft's rocket flies on past its burst:** `EffectsPart.Blast` ends a drawn rocket for What 3 and 10 only. Add 27.

**sound wiring (92).** `PlaySound` ends the Sower's rocket (Shot 11) on a Blast of What 10 only: add 27.

**hand (90)**
- *Done: calls carry the load, or land or ropes, and the squad; the drag's end is kept for Strike and Cover; `what` is the tile's `CallInfo.Number`; Strike has its line and arrow. One place makes every call's order: `CallAim.Orders` (`Play/CallAim.Air.cs`).*
- A click on a map is given only once the host has answered for that very place (2 s at most), and never with ours inside a strike. On the land the click goes out unanswered, as before: the host weighs it.
- *Done: an aircraft's gun by hand. Frame 7 carries `Steer.Craft` (16.1).* Only the ship's guest, only an aircraft in the list; when it lands or is lost the rules let go.
- *Done: a sergeant's request, the window's half (44 Asks, `AskSend`, ask 24).*

**bugs and minds (85):** in the code; nothing on the wire. What the Hive knows of hangars, strips and aircraft, and what the computer's humans mean to do, is never sent.

**Spectate (93):** nothing more on the wire.

### 16.3 Rules worth keeping

**Never to a bug guest:** loads, how many are ready, requests, hangars' bays, who has medics or wounded aboard, what a strip can carry, who is in an aircraft (neither the men nor their squad: `ShowBodies` and, for the squad's sign in 13 KnownBugs, `StepBugSight`), what an aircraft is told to do. He gets
an aircraft only while his bugs see or feel it, and a strike only from the smoke on.

**No strike without a click.** One `Call` or one `AskSend` is one strike. No order and no field makes one that flies later, again or by itself. `AskSend` flies the rules' own line, never one sent by the guest, and the rules look again
whether ours are inside.

**A dart is a round that steers.** `RoundView` is a fall between two fixed ends, and a dart turns. So the rules give it **as a short leg, new each tick, with the same Serial**: From is where it is now, at Left = now; To is where it will
be a quarter of a second on, at Lands. It goes in section 4 Rounds like any other. A leg that ends is not a burst: the burst is its Blast, What 29. A Clinker is an ordinary fall.
`RoundsPart` (`Effects/FxRounds.cs`) was made for falls; offline and online alike it would show one leg and then nothing. For kind Dart:
- **A dart is looked up by its Serial among the kept rounds, and never measured against `_lastSerial`.** Found: it gets the new leg. Not found: it is added, **however old its Serial**. `OnTick` skips every Serial not above the
  last one, and a dart that flies into view was fired long before (a guest is sent a bug's round only while he watches one of its ends). Nor may a dart move `_lastSerial`: rounds listed after it would be lost.
- **ToY stays as sent.** `OnTick` puts every kept round's end on the ground each tick, but for kind Sky.
- **The old leg is drawn until the new one's Left.** The frame drawn is behind the rules, and `Frame` draws nothing before Left: with the new leg alone the dart would never show.
- **It goes when it is missing from the list,** once the frame drawn reaches that tick, not at its last leg's Lands: else it flies on past its burst.
- **It is hidden where nobody of ours watches.** `CopyRounds` already calls it the bugs', but `Frame` hides pods and stones only.

**Its darts on its back** go with the body, in `Rockets`, which a Rocket bug uses otherwise than a Sower: the low three bits are the darts it has, the other five how far the next has grown (0 none is growing, else 1 to 31). A human guest is sent them too: they stand on its back in plain sight.

**The Level operation** (fields: section 11). A flat box on a sloped plane, its sides run back to the ground that is there. Cells in the box are set, not added to, so mending a piece is the same operation again and pieces end to end meet without a step.
- **Only the slope creeps:** each time it is done again, the ground beside the box moves nearer the plane, so a bank mended often grows steeper.
- **One for each piece, and one for each hangar's ground,** laid along the strip so that it has the strip's slope; never one for a whole strip.
- The guest drops one longer than 256 m, with a half width over 64 m, with sides over 32 m, or with an end over 30 m from the untouched land there. He says nothing, and his ground no longer matches.
- **Keep it small all the same:** `GroundBook.HoldsIn` looks 48 m round a held change's X, Z. A piece of 30 by 36 m and a hangar's ground of 30 by 56 m with 6 m of slope fit in that; a larger one doesn't.
- Trees under a strip and 12 m beside it, and under a hangar's ground, are cleared by the guest from the strips and hangars he knows, not by a message. They are not burnt squares.
