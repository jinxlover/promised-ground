// The Lobby object: one per game build ("lobby-<build>"), plus one named "bans" that only keeps the owner's ban list for lobbies made later.
// Who is online, chat, the queue with Either, challenges with expiry, pairing with signed match tokens, and the count of wars on.
// docs/ONLINE.md sections 3, 4, 5, 6 and 10. It sleeps between messages (WebSocket hibernation): each socket's facts live in its attachment,
// timeouts are checked by one alarm, and the ban list, the wars on and the war records live in SQLite.

import { DurableObject } from "cloudflare:workers";
import {
  Env, N, CLOSE, MOST_SOCKETS, MOST_PLANET, MATCHED_GRACE_SECONDS, RECORD_DAYS, WAR_STALE_SECONDS, LOBBY_RATE_SECONDS, LOBBY_RATE_STRIKES,
  COUNTDOWN_LATE_SECONDS, DATA_HASH_LENGTH, HUMANS, BUGS, EITHER, HOST, GUEST, SIZES, H,
  SideWord, QueueSide, LobbyPlayer, LobbyCounts, WarRecord, AgainMade,
  builds, shownOf, cleanName, cleanChat, isHex, randomHex, randomPlanet, makeToken, tokenExpiry, refuse, sendJson, PROTOCOL,
} from "./common";

/** An open challenge, kept on the challenger's socket. */
interface Challenge { to: string; side: SideWord; planet: string; size: string; resume: string; until: number; }

/** A pairing counting down. back: where a player from the queue goes back to if the other cancels. */
interface Matched { match: string; at: number; other: string; resume: boolean; back: { side: QueueSide; qAt: number } | null; }

/** A rate allowance: n messages since `since`; strikes: times it was broken. */
interface Allowance { n: number; since: number; strikes: number; }

/** One socket's facts (its attachment, so they survive the lobby sleeping). pid "" until hello. */
interface Att {
  h: string; pid: string; name: string; data: string;
  side: "" | QueueSide; state: "" | "lobby" | "queue" | "matched"; qAt: number;
  helloBy: number; rate: Allowance; chat: Allowance;
  ch: Challenge | null; m: Matched | null; closed?: boolean;
}

type Msg = Record<string, unknown>;

const enc = new TextEncoder();

export class Lobby extends DurableObject<Env> {
  private socks = new Map<WebSocket, Att>();
  private sql: SqlStorage;
  /** Someone went back to the queue outside a queue message (a pairing called off): pair again before the handler ends. */
  private wantPair = false;

  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    this.sql = ctx.storage.sql;
    this.sql.exec("CREATE TABLE IF NOT EXISTS meta (k TEXT PRIMARY KEY, v TEXT NOT NULL)");
    this.sql.exec("CREATE TABLE IF NOT EXISTS bans (id TEXT PRIMARY KEY)");
    // wars: wars begun and not ended (stamp: the run's token expiry, so a Resumed war's old run can't end its new one; at: last heard of).
    this.sql.exec("CREATE TABLE IF NOT EXISTS wars (match TEXT PRIMARY KEY, stamp INTEGER NOT NULL, at INTEGER NOT NULL)");
    // games: war records for Resume and Again (played: it began at least once, so it may be in the host's save).
    this.sql.exec("CREATE TABLE IF NOT EXISTS games (match TEXT PRIMARY KEY, planet TEXT NOT NULL, size TEXT NOT NULL, hostPid TEXT NOT NULL, hostName TEXT NOT NULL, hostHandle TEXT NOT NULL, guestPid TEXT NOT NULL, guestName TEXT NOT NULL, guestHandle TEXT NOT NULL, played INTEGER NOT NULL DEFAULT 0, at INTEGER NOT NULL)");
    for (const ws of ctx.getWebSockets()) { const a = ws.deserializeAttachment() as Att | null; if (a && !a.closed) this.socks.set(ws, a); }
  }

  // ---- Sockets

  async fetch(request: Request): Promise<Response> {
    if (request.headers.get("Upgrade")?.toLowerCase() !== "websocket") return new Response("A WebSocket is needed here.", { status: 426 });
    const build = request.headers.get(H.build) ?? "";
    if (this.meta("build") === null && build) this.setMeta("build", build);
    if (this.meta("bansSynced") === null) {
      for (const id of await this.env.LOBBY.getByName("bans").banList()) this.sql.exec("INSERT OR IGNORE INTO bans (id) VALUES (?)", id);
      this.setMeta("bansSynced", "1");
    }
    const pair = new WebSocketPair(); const [client, server] = Object.values(pair) as [WebSocket, WebSocket];
    if (this.socks.size >= MOST_SOCKETS) { server.accept(); refuse(server, "full"); return new Response(null, { status: 101, webSocket: client }); }
    this.ctx.acceptWebSocket(server);
    const now = Date.now();
    const a: Att = {
      h: this.newHandle(), pid: "", name: "", data: "", side: "", state: "", qAt: 0, helloBy: now + N.lobby.helloSeconds * 1000,
      rate: { n: 0, since: now, strikes: 0 }, chat: { n: 0, since: now, strikes: 0 }, ch: null, m: null,
    };
    this.put(server, a);
    await this.schedule();
    return new Response(null, { status: 101, webSocket: client });
  }

  async webSocketMessage(ws: WebSocket, message: string | ArrayBuffer): Promise<void> {
    const a = this.socks.get(ws); if (!a || a.closed) return;
    const size = typeof message === "string" ? (message.length * 3 <= N.lobby.messageMostBytes ? message.length : enc.encode(message).length) : message.byteLength;
    if (size > N.lobby.messageMostBytes) { this.drop(ws, a); try { ws.close(CLOSE.big, "big"); } catch { /* closed */ } return; }
    let m: Msg | null = null;
    if (typeof message === "string") { try { const o: unknown = JSON.parse(message); if (typeof o === "object" && o !== null && !Array.isArray(o) && typeof (o as Msg).t === "string") m = o as Msg; } catch { /* not a message */ } }
    if (!a.pid) { if (!m || m.t !== "hello") { this.refuseAndDrop(ws, a, "hello"); return; } }
    // Every message counts against the allowance, ones that aren't messages too, before any is ignored.
    if (!this.allow(ws, a, a.rate, N.lobby.messagesPerTenSeconds, LOBBY_RATE_SECONDS, LOBBY_RATE_STRIKES)) return;
    if (!m) return;
    switch (m.t) {
      case "hello": if (!a.pid) await this.hello(ws, a, m); break;
      case "name": this.name(ws, a, m); break;
      case "chat": this.say(ws, a, m); break;
      case "queue": await this.queue(ws, a, m); break;
      case "unqueue": this.unqueue(a); break;
      case "challenge": await this.challenge(ws, a, m); break;
      case "cancel": this.cancel(a); break;
      case "accept": await this.accept(ws, a, m); break;
      case "decline": this.decline(ws, a, m); break;
      case "unmatch": await this.unmatch(a, m); break;
      default: break; // unknown types are dropped
    }
    if (this.wantPair) await this.pairQueue();
  }

  async webSocketClose(ws: WebSocket, code: number, reason: string): Promise<void> {
    const a = this.socks.get(ws); if (a) this.drop(ws, a);
    if (this.wantPair) await this.pairQueue();
    try { ws.close(code >= 1000 && code < 5000 && ![1004, 1005, 1006, 1015].includes(code) ? code : 1000, reason); } catch { /* closed */ }
    await this.schedule();
  }

  async webSocketError(ws: WebSocket): Promise<void> {
    const a = this.socks.get(ws); if (a) this.drop(ws, a);
    if (this.wantPair) await this.pairQueue();
    await this.schedule();
  }

  /** Timeouts: no hello in time, challenges expiring, matched sockets that never left for their war. Old wars and records are forgotten. */
  async alarm(): Promise<void> {
    const now = Date.now(); let changed = false;
    for (const [ws, a] of [...this.socks]) {
      if (a.closed) continue;
      if (!a.pid) { if (a.helloBy <= now) this.refuseAndDrop(ws, a, "hello"); continue; }
      if (a.ch && a.ch.until <= now) this.expire(a);
      if (a.m && a.m.at + (N.lobby.countdownSeconds + MATCHED_GRACE_SECONDS) * 1000 <= now) { this.restore(a, false); changed = true; }
    }
    this.prune(now);
    if (changed) this.broadcastCounts();
    if (this.wantPair) await this.pairQueue();
    await this.schedule();
  }

  // ---- What other parts of the server ask (RPC)

  /** The counts for GET /count. */
  async counts(): Promise<LobbyCounts> { this.prune(Date.now()); return this.countNow(); }

  /** The private id of whoever has this name online now, or null. */
  async idOfName(name: string): Promise<string | null> {
    const k = name.toLowerCase(); for (const a of this.socks.values()) if (a.pid && !a.closed && a.name.toLowerCase() === k) return a.pid; return null;
  }

  /** Bans or unbans a private id; a banned player online now is told and closed. */
  async setBan(id: string, ban: boolean): Promise<void> {
    if (!isHex(id, 32)) return;
    if (ban) this.sql.exec("INSERT OR IGNORE INTO bans (id) VALUES (?)", id); else this.sql.exec("DELETE FROM bans WHERE id = ?", id);
    if (ban) for (const [ws, a] of [...this.socks]) if (a.pid === id && !a.closed) this.refuseAndDrop(ws, a, "banned");
    if (this.wantPair) await this.pairQueue();
    await this.schedule();
  }

  /** The whole ban list (asked of "bans" by a lobby the first time it opens). */
  async banList(): Promise<string[]> { return this.sql.exec<{ id: string }>("SELECT id FROM bans").toArray().map(r => r.id); }

  /** A war of this build has begun (both games said Hello). stamp: that run's token expiry. Its record is marked played. */
  async begun(match: string, stamp: number): Promise<void> {
    this.sql.exec("INSERT OR REPLACE INTO wars (match, stamp, at) VALUES (?, ?, ?)", match, stamp, Date.now());
    this.sql.exec("UPDATE games SET played = 1 WHERE match = ?", match);
    this.broadcastCounts();
  }

  /** A war begun is still on (its match says so every MATCH_SWEEP_SECONDS). */
  async still(match: string, stamp: number): Promise<void> {
    this.sql.exec("UPDATE wars SET at = ? WHERE match = ? AND stamp = ?", Date.now(), match, stamp);
  }

  /** A war's run is no longer on (End, Leave, or its host gone for good). Its record stays for Resume or Again until forget.
   *  Only a pairing of that run or older goes back to the lobby: a Resume of the same match counting down now is newer and stays. */
  async ended(match: string, stamp: number): Promise<void> {
    this.sql.exec("DELETE FROM wars WHERE match = ? AND stamp <= ?", match, stamp);
    for (const a of this.socks.values()) if (a.m?.match === match && tokenExpiry(a.m.at) <= stamp) this.restore(a, false);
    this.broadcastCounts();
    await this.schedule();
  }

  /** A war's record is no longer needed. whole: it ended with a result; else only a war never played goes (a Resume that failed to start keeps its war). */
  async forget(match: string, whole: boolean): Promise<void> {
    if (whole) this.sql.exec("DELETE FROM games WHERE match = ?", match); else this.sql.exec("DELETE FROM games WHERE match = ? AND played = 0", match);
  }

  /** Again: the next war of the same two players, same planet and size, sides swapped (the new Humans player hosts). Null when the war isn't known. */
  async again(match: string): Promise<AgainMade | null> {
    const r = this.record(match); const key = this.env.TOKEN_KEY; if (!r || !key) return null;
    if (this.banned(r.hostPid) || this.banned(r.guestPid)) return null; // no next war for a player banned meanwhile
    const id = this.newMatchId(), e = tokenExpiry(Date.now()), build = this.meta("build") ?? "";
    const next: WarRecord = {
      match: id, planet: r.planet, size: r.size,
      hostPid: r.guestPid, hostName: r.guestName, hostHandle: r.guestHandle,
      guestPid: r.hostPid, guestName: r.hostName, guestHandle: r.hostHandle,
    };
    this.saveRecord(next);
    const hostToken = await makeToken(key, { m: id, r: HOST, s: HUMANS, b: build, p: next.hostPid, e });
    const guestToken = await makeToken(key, { m: id, r: GUEST, s: BUGS, b: build, p: next.guestPid, e });
    const forNewHost = { t: "matched", match: id, token: hostToken, role: HOST, side: HUMANS, opponent: { id: next.guestHandle, name: next.guestName, side: BUGS, state: "war" }, planet: r.planet, size: r.size, seconds: 0 };
    const forNewGuest = { t: "matched", match: id, token: guestToken, role: GUEST, side: BUGS, opponent: { id: next.hostHandle, name: next.hostName, side: HUMANS, state: "war" }, planet: r.planet, size: r.size, seconds: 0 };
    return { oldHost: JSON.stringify(forNewGuest), oldGuest: JSON.stringify(forNewHost) };
  }

  // ---- Messages from the game

  private async hello(ws: WebSocket, a: Att, m: Msg): Promise<void> {
    const list = builds(this.env), need = list.length > 0 ? shownOf(list[0]) : undefined;
    if (m.proto !== PROTOCOL) { this.refuseAndDrop(ws, a, "proto", need); return; }
    if (typeof m.build !== "string" || m.build !== this.meta("build")) { this.refuseAndDrop(ws, a, "update", need); return; }
    const pid = typeof m.id === "string" ? m.id.toLowerCase() : "";
    if (!isHex(pid, 32)) { this.refuseAndDrop(ws, a, "hello"); return; }
    if (this.banned(pid)) { this.refuseAndDrop(ws, a, "banned"); return; }
    const name = cleanName(m.name); if (!name) { this.refuseAndDrop(ws, a, "badname"); return; }
    for (const [ows, o] of [...this.socks]) if (ows !== ws && o.pid === pid && !o.closed) { this.drop(ows, o); refuse(ows, "replaced", undefined, CLOSE.replaced); }
    if (this.nameTaken(name, ws)) { this.refuseAndDrop(ws, a, "name"); return; }
    a.pid = pid; a.name = name; a.data = typeof m.data === "string" && m.data.length <= DATA_HASH_LENGTH ? m.data : ""; a.state = "lobby"; a.side = "";
    this.put(ws, a);
    // welcome: as many players as fit in one message; the rest follow as joined (every lobby message stays under lobby.messageMostBytes).
    const counts = this.countNow(), you = this.player(a), others: LobbyPlayer[] = [], rest: LobbyPlayer[] = [];
    let size = JSON.stringify({ t: "welcome", you, players: [], counts }).length + 64;
    for (const [ows, o] of this.socks) {
      if (ows === ws || !o.pid || o.closed) continue;
      const p = this.player(o), s = JSON.stringify(p).length * 3 + 1;
      if (size + s < N.lobby.messageMostBytes && rest.length === 0) { others.push(p); size += s; } else rest.push(p);
    }
    sendJson(ws, { t: "welcome", you, players: others, counts });
    for (const p of rest) sendJson(ws, { t: "joined", player: p });
    this.broadcast({ t: "joined", player: you }, ws);
    this.broadcastCounts();
    await this.schedule();
  }

  private name(ws: WebSocket, a: Att, m: Msg): void {
    if (a.state !== "lobby" || a.ch) { this.error(ws, "queued"); return; }
    const name = cleanName(m.name); if (!name) { this.error(ws, "badname"); return; }
    if (this.nameTaken(name, ws)) { this.error(ws, "name"); return; }
    a.name = name; this.put(ws, a); this.changed(a);
  }

  private say(ws: WebSocket, a: Att, m: Msg): void {
    if (!this.allow(ws, a, a.chat, N.chat.lines, N.chat.perSeconds, N.chat.strikes)) return;
    const text = cleanChat(m.text, N.chat.most); if (!text) return;
    this.broadcast({ t: "chat", from: a.h, name: a.name, text }, ws);
  }

  private async queue(ws: WebSocket, a: Att, m: Msg): Promise<void> {
    if (a.state === "matched") { this.error(ws, "busy"); return; }
    const side = m.side; if (side !== HUMANS && side !== BUGS && side !== EITHER) return;
    if (a.ch) this.takeBack(a);
    if (a.state === "queue" && a.side === side) return;
    a.state = "queue"; a.side = side; a.qAt = Date.now(); this.put(ws, a);
    this.changed(a); this.broadcastCounts(); await this.pairQueue();
  }

  private unqueue(a: Att): void {
    if (a.state !== "queue") return;
    a.state = "lobby"; a.side = ""; this.save(a); this.changed(a); this.broadcastCounts();
  }

  private async challenge(ws: WebSocket, a: Att, m: Msg): Promise<void> {
    if (a.state === "matched") { this.error(ws, "busy"); return; }
    if (a.ch) { this.error(ws, "one"); return; }
    if (m.to === a.h) { this.error(ws, "self"); return; }
    const t = typeof m.to === "string" ? this.byHandle(m.to) : null; if (!t) { this.error(ws, "gone"); return; }
    if (t.state === "matched" || t.ch) { this.error(ws, "busy"); return; }
    if (t.data !== a.data) { this.error(ws, "files"); return; }
    let side: SideWord, planet: string, size: string, resume = "";
    if (typeof m.resume === "string" && m.resume.length > 0) {
      const r = isHex(m.resume, 16) ? this.record(m.resume) : null;
      if (!r || !((r.hostPid === a.pid && r.guestPid === t.pid) || (r.guestPid === a.pid && r.hostPid === t.pid))) { this.error(ws, "resume"); return; }
      side = r.hostPid === a.pid ? HUMANS : BUGS; planet = r.planet; size = r.size; resume = r.match;
    } else {
      if (m.side !== HUMANS && m.side !== BUGS) return;
      side = m.side; planet = cleanChat(m.planet, MOST_PLANET) || randomPlanet();
      size = typeof m.size === "string" && (SIZES as readonly string[]).includes(m.size) ? m.size : "standard";
    }
    if (a.state === "queue") { a.state = "lobby"; a.side = ""; this.changed(a); this.broadcastCounts(); }
    const seconds = N.lobby.challengeSeconds;
    a.ch = { to: t.h, side, planet, size, resume, until: Date.now() + seconds * 1000 }; this.put(ws, a);
    const tws = this.socketOf(t);
    if (tws) sendJson(tws, resume ? { t: "challenged", from: a.h, name: a.name, side, planet, size, resume, seconds } : { t: "challenged", from: a.h, name: a.name, side, planet, size, seconds });
    sendJson(ws, { t: "sent", to: t.h, seconds });
    await this.schedule();
  }

  private cancel(a: Att): void { if (a.ch) this.takeBack(a); }

  private async accept(ws: WebSocket, a: Att, m: Msg): Promise<void> {
    const c = typeof m.from === "string" ? this.byHandle(m.from) : null; if (!c) { this.error(ws, "gone"); return; }
    if (!c.ch || c.ch.to !== a.h) { this.error(ws, "notyou"); return; }
    if (a.state === "matched" || c.state === "matched") { this.error(ws, "busy"); return; }
    if (c.data !== a.data) { this.error(ws, "files"); return; }
    const ch = c.ch; c.ch = null; this.save(c);
    if (a.ch) this.takeBack(a);
    const humans = ch.side === HUMANS ? c : a, bugs = ch.side === HUMANS ? a : c;
    await this.makeMatch(humans, bugs, ch.planet, ch.size, ch.resume, false);
  }

  private decline(ws: WebSocket, a: Att, m: Msg): void {
    const c = typeof m.from === "string" ? this.byHandle(m.from) : null; if (!c) { this.error(ws, "gone"); return; }
    if (!c.ch || c.ch.to !== a.h) { this.error(ws, "notyou"); return; }
    c.ch = null; this.save(c);
    const cws = this.socketOf(c); if (cws) sendJson(cws, { t: "declined", by: a.h });
  }

  private async unmatch(a: Att, m: Msg): Promise<void> {
    if (!a.m || a.m.match !== m.match) return;
    const match = a.m.match, resume = a.m.resume, o = this.byHandle(a.m.other);
    this.restore(a, false);
    if (o && o.m?.match === match) this.restore(o, true);
    for (const p of [a, o]) { const pws = p ? this.socketOf(p) : null; if (pws) sendJson(pws, { t: "unmatched", match, by: a.h }); }
    if (!resume) this.sql.exec("DELETE FROM games WHERE match = ?", match);
    this.broadcastCounts(); await this.pairQueue();
    await this.schedule();
  }

  // ---- Pairing

  /** Pairs the queue, oldest first, only players with the same game files: Humans with Bugs; Either fills whichever side waits; two Either: the older plays
   *  the Humans. Each player is paired with the oldest earlier player who fits. Every pair is marked matched before any await. */
  private async pairQueue(): Promise<void> {
    this.wantPair = false;
    const q = [...this.socks.values()].filter(a => a.pid && !a.closed && a.state === "queue").sort((x, y) => x.qAt - y.qAt);
    const groups = new Map<string, Record<QueueSide, Att[]>>(), pairs: [Att, Att][] = [];
    for (const p of q) {
      if (p.side === "") continue;
      let g = groups.get(p.data); if (!g) { g = { humans: [], bugs: [], either: [] }; groups.set(p.data, g); }
      const wants: QueueSide[] = p.side === HUMANS ? [BUGS, EITHER] : p.side === BUGS ? [HUMANS, EITHER] : [HUMANS, BUGS, EITHER];
      let best: Att | null = null, from: QueueSide | null = null;
      for (const w of wants) { const c = g[w][0]; if (c && (!best || c.qAt < best.qAt)) { best = c; from = w; } }
      if (best && from) { g[from].shift(); pairs.push(this.fit(best, p)); } else g[p.side].push(p);
    }
    await Promise.all(pairs.map(([h, b]) => this.makeMatch(h, b, randomPlanet(), "standard", "", true)));
  }

  /** [humans, bugs] for x (older) and y, who fit (pairQueue checked): Either takes the side the other doesn't; two Either: the older plays the Humans. */
  private fit(x: Att, y: Att): [Att, Att] {
    if (x.side === HUMANS) return [x, y];
    if (x.side === BUGS) return [y, x];
    return y.side === HUMANS ? [y, x] : [x, y];
  }

  /** Marks both matched (before any await, so nothing else pairs them), makes the match id and the two tokens, keeps the war's record and tells both. */
  private async makeMatch(humans: Att, bugs: Att, planet: string, size: string, resume: string, fromQueue: boolean): Promise<void> {
    const key = this.env.TOKEN_KEY; if (!key) return;
    const now = Date.now(), match = resume || this.newMatchId();
    for (const [p, o, side] of [[humans, bugs, HUMANS], [bugs, humans, BUGS]] as const) {
      for (const c of this.socks.values()) if (c.ch && c.ch.to === p.h && c !== o) this.expire(c);
      if (p.ch) this.takeBack(p);
      p.m = { match, at: now, other: o.h, resume: resume !== "", back: fromQueue && p.state === "queue" && p.side !== "" ? { side: p.side, qAt: p.qAt } : null };
      p.state = "matched"; p.side = side; this.save(p);
    }
    this.saveRecord({ match, planet, size, hostPid: humans.pid, hostName: humans.name, hostHandle: humans.h, guestPid: bugs.pid, guestName: bugs.name, guestHandle: bugs.h });
    this.changed(humans); this.changed(bugs); this.broadcastCounts();
    const e = tokenExpiry(now), build = this.meta("build") ?? "", seconds = N.lobby.countdownSeconds;
    for (const [p, o, role, side] of [[humans, bugs, HOST, HUMANS], [bugs, humans, GUEST, BUGS]] as const) {
      const token = await makeToken(key, { m: match, r: role, s: side, b: build, p: p.pid, e });
      const ws = this.socketOf(p); if (!ws || p.m?.match !== match) continue;
      const msg: Msg = { t: "matched", match, token, role, side, opponent: this.player(o), planet, size, seconds };
      if (resume) msg.resume = resume;
      sendJson(ws, msg);
    }
    await this.schedule();
  }

  /** Back from a pairing: to the queue at the old place (when it came from there and wasn't the one who cancelled), else to the lobby. */
  private restore(p: Att, toQueue: boolean): void {
    if (toQueue && p.m?.back) { p.state = "queue"; p.side = p.m.back.side; p.qAt = p.m.back.qAt; } else { p.state = "lobby"; p.side = ""; }
    p.m = null; this.save(p); this.changed(p);
  }

  /** The challenger takes their open challenge back: the challenged is told. */
  private takeBack(a: Att): void {
    const ch = a.ch; if (!ch) return; a.ch = null; this.save(a);
    const t = this.byHandle(ch.to); const tws = t ? this.socketOf(t) : null; if (tws) sendJson(tws, { t: "cancelled", by: a.h });
  }

  /** A challenge ran out (or its target became busy or left): both are told. */
  private expire(c: Att): void {
    const ch = c.ch; if (!ch) return; c.ch = null; this.save(c);
    const msg = { t: "expired", from: c.h, to: ch.to };
    const cws = this.socketOf(c); if (cws) sendJson(cws, msg);
    const t = this.byHandle(ch.to); const tws = t ? this.socketOf(t) : null; if (tws) sendJson(tws, msg);
  }

  // ---- Leaving

  /** A socket is gone (closed, refused, replaced): the others are told, its challenges end, and a pairing it was counting down in is called off for the other. */
  private drop(ws: WebSocket, a: Att): void {
    if (a.closed) return;
    a.closed = true; try { ws.serializeAttachment(a); } catch { /* closed */ } this.socks.delete(ws);
    if (!a.pid) return;
    this.broadcast({ t: "left", id: a.h });
    if (a.ch) this.takeBack(a);
    for (const c of this.socks.values()) if (c.ch && c.ch.to === a.h) this.expire(c);
    if (a.m && Date.now() < a.m.at + (N.lobby.countdownSeconds - COUNTDOWN_LATE_SECONDS) * 1000) {
      // closed before its countdown could have ended: the war won't happen
      const o = this.byHandle(a.m.other);
      if (o && o.m?.match === a.m.match) { const match = a.m.match; this.restore(o, true); const ows = this.socketOf(o); if (ows) sendJson(ows, { t: "unmatched", match, by: a.h }); if (!a.m.resume) this.sql.exec("DELETE FROM games WHERE match = ?", match); this.wantPair = true; }
    }
    this.broadcastCounts();
  }

  private refuseAndDrop(ws: WebSocket, a: Att, why: string, need?: string): void { this.drop(ws, a); refuse(ws, why, need); }

  // ---- Small things

  /** Counts a message against an allowance of `most` in `seconds`. Over it: "fast" once per period; at `strikes` strikes, refused. */
  private allow(ws: WebSocket, a: Att, al: Allowance, most: number, seconds: number, strikes: number): boolean {
    const now = Date.now(); if (now - al.since >= seconds * 1000) { al.n = 0; al.since = now; }
    al.n++; this.save(a);
    if (al.n <= most) return true;
    if (al.n === most + 1) { al.strikes++; this.save(a); if (al.strikes >= strikes) this.refuseAndDrop(ws, a, "fast"); else this.error(ws, "fast"); }
    return false;
  }

  private error(ws: WebSocket, why: string): void { sendJson(ws, { t: "error", why }); }

  private banned(pid: string): boolean { return this.sql.exec("SELECT id FROM bans WHERE id = ?", pid).toArray().length > 0; }

  private player(a: Att): LobbyPlayer { return { id: a.h, name: a.name, side: a.side, state: a.state || "lobby" }; }

  private changed(a: Att): void { if (a.pid && !a.closed) this.broadcast({ t: "changed", player: this.player(a) }); }

  private broadcast(msg: object, except?: WebSocket): void {
    const text = JSON.stringify(msg);
    for (const [ws, a] of this.socks) if (ws !== except && a.pid && !a.closed) { try { ws.send(text); } catch { /* closed */ } }
  }

  private countNow(): LobbyCounts {
    let online = 0, humans = 0, bugs = 0, either = 0;
    for (const a of this.socks.values()) {
      if (!a.pid || a.closed) continue; online++;
      if (a.state === "queue") { if (a.side === HUMANS) humans++; else if (a.side === BUGS) bugs++; else if (a.side === EITHER) either++; }
    }
    const wars = (this.sql.exec<{ n: number }>("SELECT COUNT(*) AS n FROM wars").one().n) | 0;
    return { online, humans, bugs, either, wars };
  }

  private broadcastCounts(): void { this.broadcast({ t: "counts", counts: this.countNow() }); }

  private nameTaken(name: string, except: WebSocket): boolean {
    const k = name.toLowerCase(); for (const [ws, a] of this.socks) if (ws !== except && a.pid && !a.closed && a.name.toLowerCase() === k) return true; return false;
  }

  private byHandle(h: string): Att | null { for (const a of this.socks.values()) if (a.h === h && a.pid && !a.closed) return a; return null; }

  private socketOf(a: Att): WebSocket | null { for (const [ws, o] of this.socks) if (o === a) return ws; return null; }

  private put(ws: WebSocket, a: Att): void { this.socks.set(ws, a); try { ws.serializeAttachment(a); } catch { /* closed */ } }

  private save(a: Att): void { const ws = this.socketOf(a); if (ws) this.put(ws, a); }

  private newHandle(): string { for (;;) { const h = randomHex(8); if (![...this.socks.values()].some(a => a.h === h)) return h; } }

  private newMatchId(): string { for (;;) { const id = randomHex(8); if (!this.record(id)) return id; } }

  private meta(k: string): string | null { const r = this.sql.exec<{ v: string }>("SELECT v FROM meta WHERE k = ?", k).toArray(); return r.length > 0 ? r[0].v : null; }

  private setMeta(k: string, v: string): void { this.sql.exec("INSERT OR REPLACE INTO meta (k, v) VALUES (?, ?)", k, v); }

  private record(match: string): WarRecord | null {
    const r = this.sql.exec<Record<string, string>>("SELECT match, planet, size, hostPid, hostName, hostHandle, guestPid, guestName, guestHandle FROM games WHERE match = ?", match).toArray();
    return r.length > 0 ? (r[0] as unknown as WarRecord) : null;
  }

  /** Keeps a war's record; a Resume's pairing updates its war's record and keeps it marked played. */
  private saveRecord(r: WarRecord): void {
    this.sql.exec("INSERT INTO games (match, planet, size, hostPid, hostName, hostHandle, guestPid, guestName, guestHandle, at) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?) " +
      "ON CONFLICT(match) DO UPDATE SET planet = excluded.planet, size = excluded.size, hostPid = excluded.hostPid, hostName = excluded.hostName, hostHandle = excluded.hostHandle, " +
      "guestPid = excluded.guestPid, guestName = excluded.guestName, guestHandle = excluded.guestHandle, at = excluded.at",
      r.match, r.planet, r.size, r.hostPid, r.hostName, r.hostHandle, r.guestPid, r.guestName, r.guestHandle, Date.now());
  }

  /** Wars not heard of for WAR_STALE_SECONDS are no longer on; records older than RECORD_DAYS are forgotten. */
  private prune(now: number): void {
    this.sql.exec("DELETE FROM wars WHERE at < ?", now - WAR_STALE_SECONDS * 1000);
    this.sql.exec("DELETE FROM games WHERE at < ?", now - RECORD_DAYS * 86400 * 1000);
  }

  /** One alarm at the earliest deadline: a hello, a challenge, a matched socket's grace. */
  private async schedule(): Promise<void> {
    let next = Infinity;
    for (const a of this.socks.values()) {
      if (a.closed) continue;
      if (!a.pid) next = Math.min(next, a.helloBy);
      if (a.ch) next = Math.min(next, a.ch.until);
      if (a.m) next = Math.min(next, a.m.at + (N.lobby.countdownSeconds + MATCHED_GRACE_SECONDS) * 1000);
    }
    if (next === Infinity) return;
    const cur = await this.ctx.storage.getAlarm();
    if (cur === null || next < cur) await this.ctx.storage.setAlarm(next);
  }
}
