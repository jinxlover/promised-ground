// The Match object: one war's relay between the host's game and the guest's ("match-<id>" by its match id; made by the host's connection, near the host).
// It passes every frame on unchanged, reads Hello, Leave, End and Again, and makes Gone, Back and Matched (docs/ONLINE.md sections 7, 9 and 10).
// Its small state (seats, rejoin deadlines, begun, over) lives in SQLite, so a restart of the object loses nothing but the sockets, and both games
// reconnect with their tokens. Once both have left for good it forgets everything, keeping only a marker until the tokens expire.

import { DurableObject } from "cloudflare:workers";
import { Env, N, H, CLOSE, FRAME, HOST, RATE_WINDOW_SECONDS, READY_TIMES, MATCH_SWEEP_SECONDS, END_CLOSED, isHex } from "./common";

/** A seat: 0 host, 1 guest (SeatRole in Wire.cs). */
type Seat = 0 | 1;

interface SeatRow { seat: number; pid: string; hello: number; gone: number; final: number; left: number; again: number; }

/** A socket's attachment: its seat; replaced: another socket took the seat and this one is closing. */
interface Att { seat: Seat; replaced?: boolean; }

const word = (s: Seat): string => (s === 0 ? "host" : "guest");

const enc = new TextEncoder();

export class Match extends DurableObject<Env> {
  private sql: SqlStorage;
  /** Frames counted per socket over RATE_WINDOW_SECONDS (kept in memory: a match that sleeps has nothing to count). */
  private rates = new Map<WebSocket, { n: number; since: number }>();

  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    this.sql = ctx.storage.sql;
    this.tables();
  }

  private tables(): void {
    this.sql.exec("CREATE TABLE IF NOT EXISTS meta (k TEXT PRIMARY KEY, v TEXT NOT NULL)");
    this.sql.exec("CREATE TABLE IF NOT EXISTS seats (seat INTEGER PRIMARY KEY, pid TEXT NOT NULL, hello INTEGER NOT NULL DEFAULT 0, gone INTEGER NOT NULL DEFAULT 0, final INTEGER NOT NULL DEFAULT 0, left INTEGER NOT NULL DEFAULT 0, again INTEGER NOT NULL DEFAULT 0)");
  }

  // ---- A game connects (the Worker has checked its token)

  async fetch(request: Request): Promise<Response> {
    if (request.headers.get("Upgrade")?.toLowerCase() !== "websocket") return new Response("A WebSocket is needed here.", { status: 426 });
    const seatWord = request.headers.get(H.seat), pid = request.headers.get(H.pid) ?? "", match = request.headers.get(H.match) ?? "", build = request.headers.get(H.build) ?? "";
    const stamp = Number(request.headers.get(H.stamp));
    if ((seatWord !== "host" && seatWord !== "guest") || !isHex(pid, 32) || !isHex(match, 16) || !Number.isFinite(stamp)) return this.closed(CLOSE.token, "token");
    const seat: Seat = seatWord === HOST ? 0 : 1, now = Date.now();
    const tomb = this.num("tomb"), cur = this.num("stamp");

    // A token past its expiry (a war longer than match.tokenHours) still brings its player back to their own seat of the war it was made for; nothing else.
    if (stamp * 1000 <= now) {
      const r = tomb === null && cur === stamp ? this.row(seat) : null;
      if (!r || r.pid !== pid || r.final || r.left) return this.closed(CLOSE.token, "token");
    }

    // Which war this is. A token made later than the war's own (a Resume of the same match) starts it afresh; an older one finds it over.
    // The old war's state goes before anything waits on the lobby, so a connect from the other seat meanwhile already finds the new war.
    let told: { match: string; stamp: number } | null = null;
    if (tomb !== null) { if (stamp <= tomb) return this.closed(CLOSE.gone, "over"); await this.wipe(); }
    else if (cur !== null && stamp > cur) {
      if (this.num("begun") !== null && this.num("told") === null) told = { match: this.meta("match") ?? "", stamp: cur };
      this.retireAll(CLOSE.gone, "over"); await this.wipe();
    }
    else if (cur !== null && stamp < cur) return this.closed(CLOSE.gone, "over");
    if (this.num("stamp") === null) { this.setMeta("stamp", String(stamp)); this.setMeta("match", match); this.setMeta("build", build); this.setMeta("created", String(now)); }

    const row = this.row(seat);
    if (row && (row.final || row.left)) return this.closed(CLOSE.gone, "over");
    if (row && row.pid !== pid) return this.closed(CLOSE.token, "token");

    // A socket already in the seat (a half-dead link) is replaced.
    for (const old of this.socketsOf(seat)) this.retire(old, CLOSE.replaced, "replaced");

    const pair = new WebSocketPair(); const [client, server] = Object.values(pair) as [WebSocket, WebSocket];
    this.ctx.acceptWebSocket(server, [word(seat)]);
    server.serializeAttachment({ seat } satisfies Att);

    if (!row) this.sql.exec("INSERT INTO seats (seat, pid) VALUES (?, ?)", seat, pid);
    else if (row.gone > 0) { this.sql.exec("UPDATE seats SET gone = 0 WHERE seat = ?", seat); this.toOther(seat, new Uint8Array([FRAME.back, 0, seat])); }

    // Tell the newcomer if the other is away.
    const other = this.row(this.other(seat));
    if (other && this.socketsOf(this.other(seat)).length === 0) {
      if (other.final || other.left) server.send(new Uint8Array([FRAME.gone, 0, this.other(seat), 1]));
      else if (other.gone > 0) server.send(new Uint8Array([FRAME.gone, 0, this.other(seat), 0]));
    }
    await this.schedule();
    if (told) await this.lobby().ended(told.match, told.stamp); // the Resumed war's old run is no longer on
    return new Response(null, { status: 101, webSocket: client });
  }

  // ---- Frames

  async webSocketMessage(ws: WebSocket, message: string | ArrayBuffer): Promise<void> {
    const a = ws.deserializeAttachment() as Att | null; if (!a || a.replaced) return;
    // Every message counts against the size and rate caps, text too, before it is read or ignored.
    const size = typeof message === "string" ? (message.length * 3 <= N.match.frameMostBytes ? message.length : enc.encode(message).length) : message.byteLength;
    if (size > N.match.frameMostBytes) { this.retire(ws, CLOSE.big, "big"); await this.seatGone(a.seat, ws); return; }
    const now = Date.now(); let r = this.rates.get(ws); if (!r) { r = { n: 0, since: now }; this.rates.set(ws, r); }
    if (now - r.since >= RATE_WINDOW_SECONDS * 1000) { r.n = 0; r.since = now; }
    if (++r.n > N.match.framesPerSecondMost * RATE_WINDOW_SECONDS) { this.retire(ws, CLOSE.fast, "fast"); await this.seatGone(a.seat, ws); return; }
    if (typeof message === "string") return; // frames are binary
    if (message.byteLength < 2) return;
    const b = new Uint8Array(message), kind = b[0], seat = a.seat;
    switch (kind) {
      case FRAME.gone: case FRAME.back: case FRAME.matched: return; // only the server makes these
      case FRAME.hello: {
        const row = this.row(seat);
        if (row && !row.hello) {
          this.sql.exec("UPDATE seats SET hello = 1 WHERE seat = ?", seat);
          const o = this.row(this.other(seat));
          if (o?.hello && this.num("begun") === null) { this.setMeta("begun", "1"); await this.lobby().begun(this.meta("match") ?? "", this.num("stamp") ?? 0); }
        }
        break;
      }
      case FRAME.leave:
        this.sql.exec("UPDATE seats SET left = 1 WHERE seat = ?", seat);
        await this.over(true);
        break;
      case FRAME.end:
        if (seat !== 0) return; // only the host ends a war
        await this.over(!(b.length >= 4 && b[3] === END_CLOSED)); // u8 winner, u8 why: "closed" (not ready, files, the host's game closing) is no result
        break;
      case FRAME.again:
        if (this.num("over") !== null && b.length >= 3) {
          this.sql.exec("UPDATE seats SET again = ? WHERE seat = ?", b[2] ? 1 : 0, seat);
          this.toOther(seat, message);
          await this.maybeAgain();
          return;
        }
        break;
      default: break;
    }
    this.toOther(seat, message);
  }

  async webSocketClose(ws: WebSocket, code: number, reason: string): Promise<void> {
    this.rates.delete(ws);
    const a = ws.deserializeAttachment() as Att | null;
    try { ws.close(code >= 1000 && code < 5000 && ![1004, 1005, 1006, 1015].includes(code) ? code : 1000, reason); } catch { /* closed */ }
    if (!a || a.replaced) return;
    if (this.socketsOf(a.seat).some(s => s !== ws)) return;
    await this.seatGone(a.seat, ws);
  }

  async webSocketError(ws: WebSocket): Promise<void> {
    this.rates.delete(ws);
    const a = ws.deserializeAttachment() as Att | null; if (!a || a.replaced) return;
    if (this.socketsOf(a.seat).some(s => s !== ws)) return;
    await this.seatGone(a.seat, ws);
  }

  /** Deadlines: a seat not back within rejoinSeconds is gone for good; a match never begun, or that no one can reach any more, is forgotten. */
  async alarm(): Promise<void> {
    const tomb = this.num("tomb");
    if (tomb !== null) { if (Date.now() >= tomb * 1000) { await this.ctx.storage.deleteAll(); this.tables(); } else await this.ctx.storage.setAlarm(tomb * 1000); return; }
    if (this.num("stamp") === null) return;
    await this.sweep();
  }

  // ---- The war's course

  /** A seat's socket closed: the other is told (Gone, final 0), and the rejoin time runs; a seat that left is gone for good at once. */
  private async seatGone(seat: Seat, closing?: WebSocket): Promise<void> {
    const row = this.row(seat); if (!row || row.final) return;
    // A player who wanted Again and then went (Back to the lobby, closed the game) no longer does: the other is told (Again 0), so a later Again never starts a war with nobody.
    if (row.again) { this.sql.exec("UPDATE seats SET again = 0 WHERE seat = ?", seat); this.toOther(seat, new Uint8Array([FRAME.again, 0, 0]), closing); }
    if (row.left) { this.sql.exec("UPDATE seats SET final = 1 WHERE seat = ?", seat); this.toOther(seat, new Uint8Array([FRAME.gone, 0, seat, 1]), closing); }
    else if (row.gone === 0) { this.sql.exec("UPDATE seats SET gone = ? WHERE seat = ?", Date.now() + N.match.rejoinSeconds * 1000, seat); this.toOther(seat, new Uint8Array([FRAME.gone, 0, seat, 0]), closing); }
    await this.sweep(closing);
  }

  /** Looks at every seat: away with no deadline (its socket vanished in a restart): the deadline starts; past the deadline: gone for good. Forgets the match when it's done. */
  private async sweep(closing?: WebSocket): Promise<void> {
    const now = Date.now();
    for (const seat of [0, 1] as Seat[]) {
      const row = this.row(seat); if (!row || row.final) continue;
      if (this.socketsOf(seat).some(s => s !== closing)) continue;
      if (row.left) { this.sql.exec("UPDATE seats SET final = 1 WHERE seat = ?", seat); this.toOther(seat, new Uint8Array([FRAME.gone, 0, seat, 1]), closing); continue; }
      if (row.gone === 0) { this.sql.exec("UPDATE seats SET gone = ? WHERE seat = ?", now + N.match.rejoinSeconds * 1000, seat); this.toOther(seat, new Uint8Array([FRAME.gone, 0, seat, 0]), closing); continue; }
      if (row.gone <= now) {
        this.sql.exec("UPDATE seats SET final = 1 WHERE seat = ?", seat);
        this.toOther(seat, new Uint8Array([FRAME.gone, 0, seat, 1]), closing);
        if (seat === 0) await this.endedOnce(); // the host's game has closed: the war is no longer on (it stays in the host's save for Resume)
      }
    }
    const connected = this.ctx.getWebSockets().filter(s => s !== closing && !(s.deserializeAttachment() as Att | null)?.replaced).length;
    const rows = [this.row(0), this.row(1)], created = this.num("created") ?? now, stamp = this.num("stamp") ?? 0;
    const allGone = rows.every(r => !r || r.final), over = this.num("over") !== null;
    if (connected === 0 && (allGone || over)) { await this.done(); return; }
    if (this.num("begun") === null && now >= created + N.match.readySeconds * READY_TIMES * 1000) {
      this.retireAll(CLOSE.over, "over");
      await this.done(); return;
    }
    await this.schedule();
    // A war still on tells its lobby so, so the wars count never keeps one that vanished (Lobby.prune).
    if (this.num("begun") !== null && this.num("told") === null && !over) await this.lobby().still(this.meta("match") ?? "", stamp);
  }

  /** The war is over (End from the host, or a Leave): the lobby counts it ended. Sockets stay for the end panel and Again.
   *  result: it ended with a winner (won, left, not back); an End "closed" has none, and the war can still be Resumed. */
  private async over(result: boolean): Promise<void> {
    if (this.num("over") === null) this.setMeta("over", String(Date.now()));
    if (result) this.setMeta("result", "1");
    await this.endedOnce();
  }

  /** Both seats' last Again after the war ended said yes: the lobby makes the next war (sides swapped), each game gets its Matched, and both sockets close. */
  private async maybeAgain(): Promise<void> {
    const h = this.row(0), g = this.row(1);
    if (!h?.again || !g?.again || this.num("againDone") !== null) return;
    if (this.socketsOf(0).length === 0 || this.socketsOf(1).length === 0) return; // both games must be here to begin the next war at once
    this.setMeta("againDone", "1");
    const made = await this.lobby().again(this.meta("match") ?? "");
    if (!made) { this.sql.exec("DELETE FROM meta WHERE k = 'againDone'"); return; }
    const frame = (json: string): Uint8Array => { const body = new TextEncoder().encode(json), f = new Uint8Array(body.length + 2); f[0] = FRAME.matched; f[1] = 0; f.set(body, 2); return f; };
    for (const s of this.socketsOf(0)) { try { s.send(frame(made.oldHost)); } catch { /* closed */ } this.retire(s, CLOSE.over, "again"); }
    for (const s of this.socketsOf(1)) { try { s.send(frame(made.oldGuest)); } catch { /* closed */ } this.retire(s, CLOSE.over, "again"); }
    await this.done();
  }

  /** Tells the lobby once that this war is no longer on. */
  private async endedOnce(): Promise<void> {
    if (this.num("begun") === null || this.num("told") !== null) return;
    this.setMeta("told", "1");
    await this.lobby().ended(this.meta("match") ?? "", this.num("stamp") ?? 0);
  }

  /** Forgets the match; a marker stays until the tokens expire. The match's own state goes first, before anything waits on the lobby.
   *  The lobby's record of the war: a war with a result goes (no Resume after an end); a war that never began, or ended "closed", goes only
   *  if it was never played (a Resume that failed to start keeps its war); a war whose host closed keeps it for Resume. */
  private async done(): Promise<void> {
    const match = this.meta("match") ?? "", stamp = this.num("stamp") ?? 0;
    const begun = this.num("begun") !== null, tell = begun && this.num("told") === null, over = this.num("over") !== null, result = this.num("result") !== null;
    const lobby = this.lobby();
    this.retireAll(CLOSE.gone, "over");
    await this.wipe();
    this.setMeta("tomb", String(stamp));
    await this.ctx.storage.setAlarm(Math.max(Date.now(), stamp * 1000));
    if (tell) await lobby.ended(match, stamp);
    if (result) await lobby.forget(match, true);
    else if (over || !begun) await lobby.forget(match, false);
  }

  private async wipe(): Promise<void> {
    const build = this.meta("build");
    await this.ctx.storage.deleteAlarm(); await this.ctx.storage.deleteAll(); this.tables();
    if (build !== null) this.setMeta("build", build);
  }

  // ---- Small things

  private lobby() { return this.env.LOBBY.getByName("lobby-" + (this.meta("build") ?? "")); }

  private other(seat: Seat): Seat { return seat === 0 ? 1 : 0; }

  /** The open sockets of a seat (not ones being replaced). */
  private socketsOf(seat: Seat): WebSocket[] {
    return this.ctx.getWebSockets(word(seat)).filter(s => !(s.deserializeAttachment() as Att | null)?.replaced);
  }

  /** Passes a frame to the other seat, if it is there. */
  private toOther(seat: Seat, data: ArrayBuffer | Uint8Array, except?: WebSocket): void {
    for (const s of this.socketsOf(this.other(seat))) if (s !== except) { try { s.send(data); } catch { /* closed */ } }
  }

  private row(seat: Seat): SeatRow | null {
    const r = this.sql.exec<Record<string, string | number>>("SELECT seat, pid, hello, gone, final, left, again FROM seats WHERE seat = ?", seat).toArray();
    return r.length > 0 ? (r[0] as unknown as SeatRow) : null;
  }

  private meta(k: string): string | null { const r = this.sql.exec<{ v: string }>("SELECT v FROM meta WHERE k = ?", k).toArray(); return r.length > 0 ? r[0].v : null; }
  private num(k: string): number | null { const v = this.meta(k); if (v === null) return null; const n = Number(v); return Number.isFinite(n) ? n : null; }
  private setMeta(k: string, v: string): void { this.sql.exec("INSERT OR REPLACE INTO meta (k, v) VALUES (?, ?)", k, v); }

  private closeQuietly(ws: WebSocket, code: number, reason: string): void { try { ws.close(code, reason); } catch { /* closed */ } }

  /** Closes a socket that no longer holds its seat (replaced, or the match is ending): its close event later changes nothing. */
  private retire(ws: WebSocket, code: number, reason: string): void {
    const a = ws.deserializeAttachment() as Att | null;
    if (a && !a.replaced) { a.replaced = true; try { ws.serializeAttachment(a); } catch { /* closed */ } }
    this.rates.delete(ws); this.closeQuietly(ws, code, reason);
  }

  private retireAll(code: number, reason: string): void { for (const s of this.ctx.getWebSockets()) this.retire(s, code, reason); }

  /** A socket accepted only to be closed with a code. */
  private closed(code: number, reason: string): Response {
    const pair = new WebSocketPair(); const [client, server] = Object.values(pair) as [WebSocket, WebSocket];
    server.accept(); this.closeQuietly(server, code, reason);
    return new Response(null, { status: 101, webSocket: client });
  }

  /** The next look: the earliest rejoin deadline, and at least every MATCH_SWEEP_SECONDS while the match is kept. */
  private async schedule(): Promise<void> {
    const now = Date.now(); let next = now + MATCH_SWEEP_SECONDS * 1000;
    for (const seat of [0, 1] as Seat[]) { const r = this.row(seat); if (r && !r.final && r.gone > 0) next = Math.min(next, Math.max(now, r.gone)); }
    const cur = await this.ctx.storage.getAlarm();
    if (cur === null || next < cur) await this.ctx.storage.setAlarm(next);
  }
}
