// What the Worker, the Lobby and the Match share: the bindings, the numbers, the words, tokens and small helpers.
// The protocol is docs/ONLINE.md (protocol number 2). Every number of online play comes from data/online.json, built in here.

import online from "../../data/online.json";
import type { Lobby } from "./lobby";
import type { Match } from "./match";

/** The Worker's bindings (server/wrangler.jsonc) and secrets (set by the owner with `wrangler secret put`, never in the repo). */
export interface Env {
  LOBBY: DurableObjectNamespace<Lobby>;
  MATCH: DurableObjectNamespace<Match>;
  /** New sockets per address (lobby.connectsPerMinute in a 60 s period). */
  CONNECTS: RateLimit;
  /** The builds the server takes, newest first: a JSON array of "0.3.0+commit" strings (or that array written as text). */
  GAME_BUILDS: string[] | string;
  /** Signs match tokens (HMAC-SHA256). A Worker secret. */
  TOKEN_KEY?: string;
  /** The owner's key for POST /admin/ban. A Worker secret. */
  ADMIN_KEY?: string;
}

/** Every number of online play (data/online.json, the copy of the commit this server was deployed from). */
export const N = online;

/** Wire.Protocol in the game. */
export const PROTOCOL = 9; // v0.3.10 (contract): the game's Wire.Protocol (v0.3.9 was 8, v0.3.6 was 7, v0.3.5 was 6, v0.3.4 was 5, v0.3.3 was 4)

// Numbers the server alone uses, written in docs/ONLINE.md as words rather than data keys.
/** "full": more than this many sockets in one lobby (docs/ONLINE.md section 4). */
export const MOST_SOCKETS = 1000;
/** Frame rates are judged over this many seconds (docs/ONLINE.md section 7: "more than framesPerSecondMost a second over any 5 seconds"). */
export const RATE_WINDOW_SECONDS = 5;
/** Wire.MostBuild: the longest build string. */
export const MOST_BUILD = 128;
/** A challenge's planet name: at most this many letters (docs/ONLINE.md section 3). */
export const MOST_PLANET = 64;
/** A queue war's planet: a random number below this (up to 15 digits). */
export const QUEUE_PLANETS = 1_000_000_000_000_000n;
/** A matched lobby socket still open this long after its countdown should have ended goes back to the lobby (its game never left for the war). */
export const MATCHED_GRACE_SECONDS = 30;
/** A war's record (for Resume and Again) is forgotten after this many days at the latest. */
export const RECORD_DAYS = 30;
/** The admin route's largest body. */
export const MOST_ADMIN_BODY = 1024;
/** A match nobody begins within readySeconds times this is closed and forgotten. */
export const READY_TIMES = 2;
/** While a match is kept, its alarm looks at it at least this often (seats that vanished in a restart, deadlines). */
export const MATCH_SWEEP_SECONDS = 60;
/** A war begun that its match hasn't said is still on (every MATCH_SWEEP_SECONDS) for this long leaves the wars count. */
export const WAR_STALE_SECONDS = 600;
/** lobby.messagesPerTenSeconds is counted over this many seconds (the key's own name). */
export const LOBBY_RATE_SECONDS = 10;
/** Going over lobby.messagesPerTenSeconds this many times closes the connection (refused "fast"; the first time is an error "fast"). */
export const LOBBY_RATE_STRIKES = 2;
/** A lobby socket that closes later than this before its countdown's end has left for its war; earlier, the pairing is called off. */
export const COUNTDOWN_LATE_SECONDS = 1;
/** Wire.DataHash: SHA-256 as lowercase hex. */
export const DATA_HASH_LENGTH = 64;
/** The longest token text read (a real one is about 300 letters). */
export const MOST_TOKEN = 1024;
/** EndWhy.Closed in the End frame (u8 why at byte 3): no result; not ready, different files, or the host's game closing. */
export const END_CLOSED = 3;

// Words (Wire.cs).
export const HUMANS = "humans", BUGS = "bugs", EITHER = "either";
export const HOST = "host", GUEST = "guest";
export type SideWord = typeof HUMANS | typeof BUGS;
export type QueueSide = SideWord | typeof EITHER;
export type Role = typeof HOST | typeof GUEST;
export const SIZES = ["small", "standard", "vast"] as const;

/** Socket close codes (docs/ONLINE.md section 4). */
export const CLOSE = { normal: 1000, over: 4000, token: 4001, replaced: 4002, big: 4003, fast: 4004, gone: 4005, refused: 4006 } as const;

/** Match frame kinds the server reads or makes (FrameKind in Wire.cs). */
export const FRAME = { hello: 1, leave: 14, gone: 15, back: 16, end: 17, again: 19, matched: 20 } as const;

/** Header names (Wire.cs). The X-PG-Seat... headers are the Worker's own, set after the token is checked; anything a game sends under those names is replaced. */
export const H = {
  build: "X-PG-Build", proto: "X-PG-Proto", token: "X-PG-Token",
  seat: "X-PG-Seat", side: "X-PG-Side", pid: "X-PG-Pid", stamp: "X-PG-Stamp", match: "X-PG-Match",
} as const;

/** The builds the server takes, newest first. */
export function builds(env: Env): string[] {
  let v: unknown = env.GAME_BUILDS;
  if (typeof v === "string") { try { v = JSON.parse(v); } catch { v = [v]; } }
  return Array.isArray(v) ? v.filter((b): b is string => typeof b === "string" && b.length > 0 && b.length <= MOST_BUILD) : [];
}

/** "0.3.0+abc" is "v0.3", "0.3.1" is "v0.3.1" (GameVersion.ShownOf). */
export function shownOf(build: string): string {
  let n = build.split(/[+-]/)[0].trim(); const parts = n.split("."); if (parts.length >= 3 && parts[2] === "0") n = parts.slice(0, 2).join("."); return "v" + n;
}

/** Wire.CleanName: trimmed, inner runs of spaces made one; null when it breaks the rules. */
export function cleanName(name: unknown): string | null {
  if (typeof name !== "string") return null;
  const t = name.split(" ").filter(s => s.length > 0).join(" ");
  if (t.length < N.names.least || t.length > N.names.most) return null;
  return /^[A-Za-z0-9 _-]+$/.test(t) ? t : null;
}

/** Wire.ChatChar: printable ASCII and printable Latin-1. */
function chatChar(c: number): boolean { return (c >= 0x20 && c <= 0x7e) || (c >= 0xa1 && c <= 0xff); }

/** Wire.CleanChat: letters chat doesn't keep removed, cut to most, trimmed; "" when nothing is left. */
export function cleanChat(text: unknown, most: number): string {
  if (typeof text !== "string" || text.length === 0) return "";
  let s = "";
  for (let i = 0; i < text.length && s.length < most; i++) { const c = text.charCodeAt(i); if (chatChar(c)) s += text[i]; }
  return s.trim();
}

export function isHex(s: unknown, len: number): s is string { return typeof s === "string" && s.length === len && /^[0-9a-f]+$/.test(s); }

/** Random lowercase hex, `bytes` bytes. */
export function randomHex(bytes: number): string {
  const a = new Uint8Array(bytes); crypto.getRandomValues(a); let s = ""; for (const b of a) s += b.toString(16).padStart(2, "0"); return s;
}

/** A queue war's planet: a random number as text, 1 to 15 digits. */
export function randomPlanet(): string {
  const a = new Uint8Array(8); crypto.getRandomValues(a); let v = 0n; for (const b of a) v = (v << 8n) | BigInt(b);
  const p = v % QUEUE_PLANETS; return (p === 0n ? 1n : p).toString();
}

// ---- Tokens (docs/ONLINE.md section 5)

/** A token's payload: match, role, side, build, private id, expiry (Unix seconds). */
export interface TokenBody { m: string; r: Role; s: SideWord; b: string; p: string; e: number; }

const enc = new TextEncoder(), dec = new TextDecoder();

function b64url(bytes: Uint8Array): string {
  let s = ""; for (const b of bytes) s += String.fromCharCode(b);
  return btoa(s).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}
function unb64url(text: string): Uint8Array | null {
  if (!/^[A-Za-z0-9_-]*$/.test(text)) return null;
  try { const s = atob(text.replace(/-/g, "+").replace(/_/g, "/") + "===".slice((text.length + 3) % 4)); const a = new Uint8Array(s.length); for (let i = 0; i < s.length; i++) a[i] = s.charCodeAt(i); return a; }
  catch { return null; }
}

async function hmacKey(secret: string): Promise<CryptoKey> {
  return crypto.subtle.importKey("raw", enc.encode(secret), { name: "HMAC", hash: "SHA-256" }, false, ["sign", "verify"]);
}

/** `<payload>.<signature>`: the payload's JSON in base64url, and the HMAC-SHA256 of that base64url text with TOKEN_KEY. */
export async function makeToken(secret: string, body: TokenBody): Promise<string> {
  const payload = b64url(enc.encode(JSON.stringify(body)));
  const sig = new Uint8Array(await crypto.subtle.sign("HMAC", await hmacKey(secret), enc.encode(payload)));
  return payload + "." + b64url(sig);
}

/** The token's body when the signature holds and its fields are well formed; null otherwise. The caller checks match, build and expiry. */
export async function readToken(secret: string, token: string): Promise<TokenBody | null> {
  if (token.length > MOST_TOKEN) return null;
  const dot = token.indexOf("."); if (dot <= 0 || dot !== token.lastIndexOf(".")) return null;
  const payload = token.slice(0, dot), sig = unb64url(token.slice(dot + 1)), raw = unb64url(payload);
  if (!sig || !raw || sig.length !== 32) return null;
  if (!(await crypto.subtle.verify("HMAC", await hmacKey(secret), sig, enc.encode(payload)))) return null;
  let o: unknown; try { o = JSON.parse(dec.decode(raw)); } catch { return null; }
  if (typeof o !== "object" || o === null) return null;
  const t = o as Record<string, unknown>;
  if (!isHex(t.m, 16) || (t.r !== HOST && t.r !== GUEST) || (t.s !== HUMANS && t.s !== BUGS) || typeof t.b !== "string" || !isHex(t.p, 32) || typeof t.e !== "number" || !Number.isFinite(t.e)) return null;
  return { m: t.m, r: t.r, s: t.s, b: t.b, p: t.p, e: t.e };
}

/** A token's expiry for one made now. */
export function tokenExpiry(nowMs: number): number { return Math.floor(nowMs / 1000) + Math.round(N.match.tokenHours * 3600); }

/** Two secrets compared without leaking where they differ. */
export function sameSecret(a: string, b: string): boolean {
  const x = enc.encode(a), y = enc.encode(b);
  if (x.length !== y.length) { crypto.subtle.timingSafeEqual(x, x); return false; }
  return crypto.subtle.timingSafeEqual(x, y);
}

// ---- Lobby shapes (LobbyPlayer, LobbyCounts, the matched message)

export interface LobbyPlayer { id: string; name: string; side: string; state: string; }
export interface LobbyCounts { online: number; humans: number; bugs: number; either: number; wars: number; }

/** One finished pairing: a war's record, kept by the lobby of its build for Resume and Again. */
export interface WarRecord {
  match: string; planet: string; size: string;
  hostPid: string; hostName: string; hostHandle: string;
  guestPid: string; guestName: string; guestHandle: string;
}

/** The two matched messages of a new war made by Again: for the old host's seat and the old guest's seat. */
export interface AgainMade { oldHost: string; oldGuest: string; }

/** A socket that is told why and then closed (refused words, close 4006; replaced 4002). Errors on an already closed socket are ignored. */
export function refuse(ws: WebSocket, why: string, need?: string, code: number = CLOSE.refused): void {
  try { ws.send(JSON.stringify(need ? { t: "refused", why, need } : { t: "refused", why })); } catch { /* closed */ }
  try { ws.close(code, why); } catch { /* closed */ }
}

export function sendJson(ws: WebSocket, msg: object): void { try { ws.send(JSON.stringify(msg)); } catch { /* closed */ } }
