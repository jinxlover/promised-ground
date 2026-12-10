# Online play: the protocol (v0.3)

The one description of everything that travels between a game and the server, and between the two games of a war. The game
(`src/Dirtside/Net/Wire.cs`) and the server (`server/src`) both follow it. The design and its reasons are in
`E:/Dirtside-data/mp-prep/00-plan.md`; who builds what is in `E:/Dirtside-data/mp-prep/contract.md`.

**Protocol number: 1** (`Wire.Protocol`). Any change to a message, frame, field, limit or word below raises it, here first.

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
| `GET /count` | `{"online":12,"humans":2,"bugs":3,"either":0,"wars":4}` for the caller's build (header `X-PG-Build`). An unknown build: all 0. |
| `GET /match/<id>` (WebSocket) | One war's relay. Headers `X-PG-Build`, `X-PG-Proto` and `X-PG-Token` (from `matched`). |
| `POST /admin/ban` | Body `{"name":"Rook","ban":true}` or `{"id":"<private id>","ban":false}`; header `Authorization: Bearer <ADMIN_KEY>`. A name bans the private id of whoever has that name online now. Applies to every build's lobby. 200 `{"done":true,"id":"..."}`, 401 without the key, 404 no such player. |

- The lobby object is `LOBBY.getByName("lobby-" + build)`. The match object is `MATCH.getByName(<match id>)`, created by the
  **host's** connection, with a `locationHint` from the host's `request.cf` (only the first `get()` honours it).
- A wrong build or protocol on a socket route: the Worker accepts the socket, sends one `refused` (section 3) and closes
  (code 4006). The game shows the words; it does not reconnect.
- New sockets per address are rate limited (`lobby.connectsPerMinute`, the Rate Limiting binding, 60 s period). Over it:
  `refused {why:"fast"}`. IP addresses are used for this only and never stored or logged.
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
| `welcome` | `you` (a player), `players` (all others), `counts` | After `hello`. |
| `counts` | `counts` | To everyone on every change. |
| `joined` | `player` | |
| `changed` | `player` | Side or state changed. |
| `left` | `id` | A handle. |
| `chat` | `from`, `name`, `text` | `from`: a handle. Not sent back to the sender (the sender shows its own line). |
| `challenged` | `from`, `name`, `side`, `planet`, `size`, `resume`?, `seconds` | To the challenged. `side` is the **challenger's** side. `seconds`: until it expires (`lobby.challengeSeconds`). |
| `sent` | `to`, `seconds` | To the challenger: it went. |
| `declined` | `by` | To the challenger. |
| `cancelled` | `by` | To the challenged: the challenger took it back, joined the queue, or left. |
| `expired` | `from`, `to` | To both. |
| `matched` | `match`, `token`, `role`, `side`, `opponent`, `planet`, `size`, `resume`?, `seconds` | To both. `role`: `host` or `guest` (the Humans player hosts). `side`: this player's. `opponent`: a player. `seconds`: the countdown (`lobby.countdownSeconds`). Queue wars: size `standard`, planet a random number as text (up to 15 digits). |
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
- A **Resume** challenge carries `resume`. Accepting it pairs the same two players again with the same sides; the host's game
  finds its automatic save `OnlineStart.SaveFile` and goes on from it. A host without that save answers by declining.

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
`refused`; a lost link is `lost`.

## 5. Tokens

`<payload>.<signature>`, both base64url without padding. Payload: UTF-8 JSON
`{"m":"<match id>","r":"host"|"guest","s":"humans"|"bugs","b":"<build>","p":"<private id>","e":<expiry, Unix seconds>}`.
Signature: HMAC-SHA256 of the payload's base64url text with the Worker secret `TOKEN_KEY`. Made by the lobby (and by the match
for Again); checked by the Worker on `/match/<id>` before the match object is reached: the signature, `m` equal to the path's
id, `b` equal to `X-PG-Build`, and `e` not past. A token is good for its seat of its match until `e` (`match.tokenHours`), so
reconnects reuse it. The game treats it as an opaque string.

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
| 6 | Order | guest to host | u32 seq, u8 kind, i32 group, f32 x, f32 z, f32 toX, f32 toZ, i32 what, u8 shape, u8 then, u8 dir, u8 force, i32 man (the `Order` record's fields in order). |
| 7 | Steer | guest to host | u32 seq, i32 body, f32 moveX, f32 moveY, f32 yaw, f32 pitch, u16 keys, f32 aimX, f32 aimZ, u8 view. Once a frame while driving. |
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
| 19 | Again | game to game | u8 wants. **The server reads it**: once both seats' last Again said 1 after End, it makes the next match (same planet and size, sides swapped, the new Humans player hosts), sends each seat a `Matched`, and closes both sockets with 4000. |
| 20 | Matched | server to game | UTF-8 JSON: a lobby `matched` message for the next war (no countdown: `seconds` 0). |

Unknown kinds are dropped by the games and passed on by the server.

### 7.1 The Frame body (mp-netwar writes the exact layout here)

Sections, each a u8 section id and a u32 byte length, so a reader can skip one it doesn't know: bodies (only those the guest's
side sees; ids, a changed-field mask, positions packed; still bodies cost nothing; bodies further than `match.farMetres` from the
guest's camera only every `match.farEvery` frames), places (on `Version` change), happenings of both ticks (already filtered by
the guest's fog), rounds in the air, fog maps (`Seen`, `Watched`, as differences), panel lists (the guest's side, at most
`match.panelsPerSecond` a second, only lists that changed), the guest's driven body (`SteeringOf`), ground changes
(`GroundOp`: u8 kind, f32 x, f32 z, f32 a..f, u8 flags; at most `Wire.MostGroundOps`). Every count and index is checked against
section 8 before use.

### 7.2 Asks

Args and answers by kind, in the order of the `BattleSim` side overloads (`War/BattleSim.War.Online.cs`). An Order is written as
in frame 6 without seq; a list is a u16 count and its items. The guest keeps an answer for `match.askCacheMs` per identical
question. The guest answers `InNestRange`, `InInfluence` and `EdgeDepth` itself from the circles in its frames where it can.

| Kind | Args | Answer |
|---|---|---|
| CanBuild | order | BuildGuess: u8 can, str why, i32 patch, f32 seconds, u8 canPay, i32 blocker, u8 outside |
| Guess | order | FireGuess: every field in order (LandMark as mid x, y, along x, y, wide, deep, grow, u8 shape) |
| Stakes | order | list of (f32 x, f32 z), then FireNow (every field in order) |
| Posts | list of orders | list of PostGuess (i32 body, f32 x, z, yaw, cover, u8 act, u8 trench, u8 level) |
| CanEnter | i32 group, f32 x, f32 z | EnterGuess: u8 can, i32 fit, str why, u8 truck, i32 rooms, i32 windows |
| LineUp | list of i32 groups, order | list of orders |
| CanEntrench | order | u8 can, str why |
| Deconstruct | f32 x, z, toX, toZ | i32 count, str what, u8 unmark, list of (f32 x, f32 z) |
| CrateStands | i32 squad, f32 x, f32 z | u8 |
| DepotFor | f32 x, f32 z | i32 |
| WhyShort | i32 group | str why, u8 cut |
| JoinRefused | list of i32 groups | u8 has, str |
| InNestRange, InInfluence | f32 x, f32 z | u8 |
| EdgeDepth | f32 x, f32 z | f32 |

At most `match.asksPerSecond` asks and `match.ordersPerSecond` orders (with steering) a second from the guest; more are dropped.
Every field of an order is checked on the host before it is used (`BattleSim.GiveAs`).

## 8. Limits

Checked by the receiver before anything in a message is used (`Wire.cs`). Over a limit: the message is dropped and counted; three
broken messages in a minute end the war for the receiver with "Connection broken."

| What | Most |
|---|---|
| Bodies in a frame | `Wire.MostBodies` 65,536 |
| Places in a frame | `Wire.MostPlaces` (IWar.MostBuildings + 64) |
| Happenings in a frame | `Wire.MostHappenings` (2 x 16,384) |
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
- **Pause.** 1x only. Each player has `pause.perPlayer` pauses a war of at most `pause.seconds` each; either player may go on;
  when the time is up the war goes on by itself. The host keeps the count (Pause frames).
- **Drops.** The server sends Gone. The host's war goes on: the computer looks after the guest's side at once
  (`BattleSim.PersonLeft`), and gives it back on Back (`PersonBack`). Not back within `match.rejoinSeconds` (Gone final): the host
  sends End, the guest's side lost (why 2). A host gone: the guest shows "Lost Rook's game. Waiting 4:59"; Gone final: "Rook's game
  has closed." The war stays in the host's automatic save for Resume.
- **Rejoin.** The same token. Hello with lastTick; Ready; the host sends the pages changed so far (paced), then a full Frame. The
  guest shows "Catching up" meanwhile; the war goes on.
- **Leave.** Leave frame; the leaver loses (End why 1 from the host; the server also counts it).
- **End.** Host sends End. Both show the end panel: Keep watching, Numbers, Back to the lobby, Again.
- **Again.** Both press Again (Again frames); the server makes the next match and sends Matched; both games begin it at once
  (same planet and size, sides swapped).
- **Saving.** No saving by hand online. The host keeps one automatic save, `OnlineStart.SaveFile`, for Resume; the guest never saves.

## 10. Lobby and match together

The match object calls the lobby object of its build (Durable Object RPC, server code only): `begun(match)` when both seats have
sent Hello the first time, `ended(match)` on End, or when both seats are gone for good. The lobby counts `wars` from them and
puts both players' state back to `lobby` (if still connected) on `ended`.

## 11. Ground changes (mp-sim)

The host's rules record every change they make to the shared ground into `BattleSim.GroundBook` (a ring of 65536 changes, read by
number), at the rules' own callers (`Battle/BattleSim.Ground.cs`), never inside Earth. The guest replays each one on its own ground
with `GroundOps.Replay(earth, op)` (`TryReplay` says whether it was taken). One `GroundOp`: Kind, X, Z, A..F, Flags.

| Kind | 0-based | X, Z | A | B | C | D | E | F | Flags |
|---|---|---|---|---|---|---|---|---|---|
| Crater | 0 | middle | radius | age 0..1 | | | | | 1: its slump waited (a Settle op does it later) |
| Trench | 1 | one end | other end X | other end Z | | | | | |
| Scoop | 2 | one end | other end X | other end Z | share of the depth (-2..2; below 0 takes it back) | | | | |
| Mound | 3 | middle | radius | height | | | | | |
| Spiral | 4 | middle | yaw | radius | depth | turns | steps | under | |
| Fill | 5 | middle | radius | | | | | | |
| Rut | 6 | one end | other end X | other end Z | half width | | | | 1: it fades |
| Trample | 7 | middle | radius | amount | | | | | |
| Wear | 8 | middle | radius | amount | | | | | 1: it fades |
| Settle | 9 | middle | reach | | | | | | |
| Scorch | 10 | middle | radius | | | | | | |

- **Heights** change with Crater, Trench, Scoop, Mound, Spiral, Fill, Rut and Settle; the liquid follows them as on the host.
  Trample, Wear and Scorch change only the soil, which no check compares; they may be merged or dropped.
- **Checks on the guest.** Unknown kind, a number that isn't finite, X or Z more than 64 m off the map, a radius over 64 m, a piece
  longer than 256 m, a reach over 160 m, a depth or height over 30 m: the op is dropped.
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
