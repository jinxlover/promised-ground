// The Worker: routes, the build and protocol check, the speed bump on new sockets, match tokens, and the owner's ban route.
// docs/ONLINE.md section 2. IP addresses are used only for the speed bump and are never stored or logged.

import { Env, H, PROTOCOL, CLOSE, MOST_ADMIN_BODY, HOST, builds, shownOf, readToken, refuse, sameSecret, isHex, cleanName } from "./common";

export { Lobby } from "./lobby";
export { Match } from "./match";

const json = (body: unknown, status = 200): Response => new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json", "cache-control": "no-store" } });

/** A socket accepted only to be told why and closed (a game reads the words; a plain HTTP error would only say "failed"). */
function refuseSocket(why: string, need?: string, code: number = CLOSE.refused): Response {
  const pair = new WebSocketPair(); const [client, server] = Object.values(pair) as [WebSocket, WebSocket];
  server.accept(); refuse(server, why, need, code);
  return new Response(null, { status: 101, webSocket: client });
}

/** Closed with a code and no words (a bad token: 4001). */
function closeSocket(code: number, reason: string): Response {
  const pair = new WebSocketPair(); const [client, server] = Object.values(pair) as [WebSocket, WebSocket];
  server.accept(); try { server.close(code, reason); } catch { /* closed */ }
  return new Response(null, { status: 101, webSocket: client });
}

/** Where a new war's relay should live: near the host, as Cloudflare places the host's request. */
function hintFor(request: Request): DurableObjectLocationHint | undefined {
  const cf = request.cf as IncomingRequestCfProperties | undefined; if (!cf) return undefined;
  const lon = Number(cf.longitude);
  switch (cf.continent) {
    case "NA": return Number.isFinite(lon) && lon < -100 ? "wnam" : "enam";
    case "SA": return "sam";
    case "EU": return Number.isFinite(lon) && lon > 20 ? "eeur" : "weur";
    case "AS": return "apac";
    case "OC": return "oc";
    case "AF": return "afr";
    default: return undefined;
  }
}

/** The socket routes' shared checks: the speed bump (lobby only), then protocol and build. A refusal as a socket, or the build.
 *  Match sockets skip the speed bump: a refused socket never reconnects, so a bump on a rejoin (two players behind one address, a Cloudflare
 *  restart cutting both links) would end a war; a match socket needs a signed token instead. */
async function door(request: Request, env: Env, bump: boolean): Promise<{ refused: Response } | { build: string }> {
  const ip = request.headers.get("CF-Connecting-IP");
  if (bump && ip && env.CONNECTS) { const { success } = await env.CONNECTS.limit({ key: ip }); if (!success) return { refused: refuseSocket("fast") }; }
  const list = builds(env), need = list.length > 0 ? shownOf(list[0]) : undefined;
  if (request.headers.get(H.proto) !== String(PROTOCOL)) return { refused: refuseSocket("proto", need) };
  const build = request.headers.get(H.build) ?? "";
  if (!list.includes(build)) return { refused: refuseSocket("update", need) };
  return { build };
}

async function lobbyRoute(request: Request, env: Env): Promise<Response> {
  const d = await door(request, env, true); if ("refused" in d) return d.refused;
  const h = new Headers(request.headers); h.set(H.build, d.build);
  return env.LOBBY.getByName("lobby-" + d.build).fetch(new Request(request, { headers: h }));
}

/** GET /count: the same speed bump as new sockets, on its own key (a menu asks once a minute), so no one address can use up the day's requests. */
async function countRoute(request: Request, env: Env): Promise<Response> {
  const ip = request.headers.get("CF-Connecting-IP");
  if (ip && env.CONNECTS) { const { success } = await env.CONNECTS.limit({ key: "count:" + ip }); if (!success) return json({ online: 0, humans: 0, bugs: 0, either: 0, wars: 0 }, 429); }
  const build = request.headers.get(H.build) ?? "";
  if (!builds(env).includes(build)) return json({ online: 0, humans: 0, bugs: 0, either: 0, wars: 0 });
  return json(await env.LOBBY.getByName("lobby-" + build).counts());
}

async function matchRoute(request: Request, env: Env, id: string): Promise<Response> {
  const d = await door(request, env, false); if ("refused" in d) return d.refused;
  const token = request.headers.get(H.token) ?? "";
  const t = await readToken(env.TOKEN_KEY!, token);
  // An expired token is passed on: the Match lets it back into the seat of the war it was made for (a war longer than match.tokenHours), and refuses it otherwise.
  if (!t || t.m !== id || t.b !== d.build) return closeSocket(CLOSE.token, "token");
  const h = new Headers(request.headers);
  h.delete(H.token); h.set(H.build, d.build); h.set(H.match, id); h.set(H.seat, t.r); h.set(H.side, t.s); h.set(H.pid, t.p); h.set(H.stamp, String(t.e));
  const hint = t.r === HOST ? hintFor(request) : undefined;
  const stub = hint ? env.MATCH.getByName(id, { locationHint: hint }) : env.MATCH.getByName(id);
  return stub.fetch(new Request(request, { headers: h }));
}

/** POST /admin/ban {"name"|"id", "ban"}: Authorization: Bearer ADMIN_KEY. Applies to every accepted build's lobby and the ban list new lobbies copy. */
async function banRoute(request: Request, env: Env): Promise<Response> {
  const auth = request.headers.get("Authorization") ?? "";
  if (!env.ADMIN_KEY || !auth.startsWith("Bearer ") || !sameSecret(auth.slice(7), env.ADMIN_KEY)) return json({ done: false }, 401);
  const text = await request.text(); if (text.length > MOST_ADMIN_BODY) return json({ done: false }, 400);
  let body: Record<string, unknown>; try { body = JSON.parse(text); } catch { return json({ done: false }, 400); }
  if (typeof body !== "object" || body === null || typeof body.ban !== "boolean") return json({ done: false }, 400);
  const lobbies = builds(env).map(b => env.LOBBY.getByName("lobby-" + b));
  let id: string | null = null;
  const given = typeof body.id === "string" ? body.id.toLowerCase() : "";
  if (isHex(given, 32)) id = given;
  else if (typeof body.name === "string") {
    const name = cleanName(body.name); if (!name) return json({ done: false }, 404);
    for (const l of lobbies) { id = await l.idOfName(name); if (id) break; }
    if (!id) return json({ done: false }, 404);
  } else return json({ done: false }, 400);
  await env.LOBBY.getByName("bans").setBan(id, body.ban);
  for (const l of lobbies) await l.setBan(id, body.ban);
  return json({ done: true, id });
}

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url), path = url.pathname;
    const socket = request.headers.get("Upgrade")?.toLowerCase() === "websocket";
    if (path === "/count" && request.method === "GET") return countRoute(request, env);
    if (path === "/admin/ban" && request.method === "POST") return banRoute(request, env);
    if (path === "/lobby" || path.startsWith("/match/")) {
      if (request.method !== "GET" || !socket) return new Response("A WebSocket is needed here.", { status: 426, headers: { Upgrade: "websocket" } });
      if (!env.TOKEN_KEY) return new Response("The server isn't set up yet (TOKEN_KEY).", { status: 503 });
      if (path === "/lobby") return lobbyRoute(request, env);
      const id = path.slice("/match/".length);
      if (!isHex(id, 16)) return closeSocket(CLOSE.token, "token");
      return matchRoute(request, env, id);
    }
    return new Response("Promised Ground online.", { status: 404 });
  },
} satisfies ExportedHandler<Env>;

