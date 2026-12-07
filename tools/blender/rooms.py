"""v0.1.2 (warrenart, plan B17 1.7 and 2.1): room markers, made while a model is built and written beside it as <kind>.rooms.json.

The model scripts (bugworks/stacks.py, bugworks/hive_inside.py, humans/build_war.py, war/build_homes.py) build each place with the places' Kit
(humans/kit.py). While they lay its faces they also name its rooms, doorways, stairs, windows and slots here, in the same frame and the same
run, so the model and the rules can never disagree. `at(k)` gives the kit's own marker list (every level keeps one; only the near
level's is written). The named markers, as B17 1.7 names them:

    room_<n>  door_<a>_<b> (door_<a>_out: to the outside)  stair_<a>_<b>  win_<n>_<k>  slot_<n>_<k>  egg_<n>_<k>  flag_<k>  heart

The file (assets/places/rooms/<kind>.rooms.json; the rules read it, src/Dirtside.Sim/Battle/RoomFile.cs):

    kind     the place it belongs to (a variant's own file name: warren_low_2)
    floors   standing height of each floor (m above the ground under the model's middle), lowest first
    rooms    [{name, kind, floor, at [x, y, z], outline [[x, z] ...], slots [{name, at [x, y, z], yaw, kind}]}]
             kind: hall, rest, nursery, larder, store, guard, heart (bugs); floor, gallery, office, stair (ours)
             slot kind: corner, door (covers a doorway), window (stands at a window), egg (beside the eggs)
    doors    [{name, a, b, at [x, y, z], width, height, throat}]   b -1: the outside. throat: a bug throat (round, B17 1.3)
    stairs   [{name, a, b, path [[x, y, z] x 3]}]                  a ramp or stair from room a up to room b
    windows  [{name, room, slot, at [x, y, z], out [x, z], sill, arc}]   arc: half-angle (degrees) a man there can fire through
    eggs     [{name, room, bit, at [x, y, z], yaw, piece}]         bit: its bit in BuildingNow.EggsGone; piece: the .place drawn there
    flags    [{name, at [x, y, z], out [x, z], hang}]              hang: top (from the crown), window (down the wall)
    heart    {room, at [x, y, z], radius, height, pieces [...]}    the Hive only; pieces: whole, hurt, torn, dead

Space: metres, the model's own frame (X right, Y up, Z out of the front; the game turns it by the building's yaw). yaw in radians, 0 facing +Z.
`check(data)` is the rules' check in Python (RoomFileTests is the C# one): at most 32 rooms, every room with a slot, every link to a room
that exists, a doorway to the outside, every room reachable from it, egg bits unique and under 32, slots inside their room.
"""
import json, math, os

MOST_ROOMS = 32
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FOLDER = os.path.join(ROOT, "assets", "places", "rooms")


def r3(p): return [round(float(c), 3) for c in p]


class Rooms:
    """The markers of one model, in the order they were laid."""

    def __init__(self):
        self.floors = []; self.rooms = []; self.doors = []; self.stairs = []; self.windows = []; self.eggs = []; self.flags = []; self.heart = None

    def floor(self, y):
        self.floors.append(float(y)); return len(self.floors) - 1

    def room(self, kind, floor, at, outline):
        """A room: its kind, floor number, middle and outline (x, z points round it). Returns its number."""
        self.rooms.append(dict(name=f"room_{len(self.rooms)}", kind=kind, floor=floor, at=r3(at), outline=[[round(float(x), 3), round(float(z), 3)] for x, z in outline], slots=[]))
        return len(self.rooms) - 1

    def slot(self, room, at, yaw, kind="corner"):
        s = self.rooms[room]["slots"]; s.append(dict(name=f"slot_{room}_{len(s)}", at=r3(at), yaw=round(float(yaw), 4), kind=kind)); return len(s) - 1

    def door(self, a, b, at, width, height, throat=False):
        """A doorway from room a to room b (-1: the outside)."""
        self.doors.append(dict(name=f"door_{a}_{'out' if b < 0 else b}", a=a, b=b, at=r3(at), width=round(float(width), 3), height=round(float(height), 3), throat=bool(throat)))

    def stair(self, a, b, path):
        self.stairs.append(dict(name=f"stair_{a}_{b}", a=a, b=b, path=[r3(p) for p in path]))

    def window(self, room, at, out, sill, arc=55.0, stand=None):
        """A window of room: its middle, the way out (x, z), the sill above the floor; a window slot is made where a man stands at it
        (stand: that point, else 0.7 m in from the window)."""
        o = math.hypot(out[0], out[1]) or 1.0; ox, oz = out[0] / o, out[1] / o
        st = stand or (at[0] - ox * .7, self.floors[self.rooms[room]["floor"]], at[2] - oz * .7)
        k = self.slot(room, st, math.atan2(ox, oz), "window"); n = sum(1 for w in self.windows if w["room"] == room)
        self.windows.append(dict(name=f"win_{room}_{n}", room=room, slot=k, at=r3(at), out=[round(ox, 4), round(oz, 4)], sill=round(float(sill), 3), arc=round(float(arc), 1)))

    def egg(self, room, at, yaw, piece):
        n = sum(1 for e in self.eggs if e["room"] == room); self.eggs.append(dict(name=f"egg_{room}_{n}", room=room, bit=len(self.eggs), at=r3(at), yaw=round(float(yaw), 4), piece=piece))

    def flag(self, at, out, hang):
        o = math.hypot(out[0], out[1]) or 1.0; self.flags.append(dict(name=f"flag_{len(self.flags)}", at=r3(at), out=[round(out[0] / o, 4), round(out[1] / o, 4)], hang=hang))

    def set_heart(self, room, at, radius, height, pieces):
        self.heart = dict(name="heart", room=room, at=r3(at), radius=round(float(radius), 3), height=round(float(height), 3), pieces=list(pieces))

    def data(self, kind):
        d = dict(kind=kind, floors=[round(y, 3) for y in self.floors], rooms=self.rooms, doors=self.doors, stairs=self.stairs, windows=self.windows, eggs=self.eggs, flags=self.flags)
        if self.heart: d["heart"] = self.heart
        return d


def at(k):
    """The marker list of this kit (one per level; the near level's is the one written)."""
    if not hasattr(k, "rooms_"): k.rooms_ = Rooms()
    return k.rooms_


def inside(pt, poly, margin=.35):
    """Point (x, z) in the polygon, or within margin of its edge."""
    x, z = pt; n = len(poly); hit = False
    for i in range(n):
        (x1, z1), (x2, z2) = poly[i], poly[(i + 1) % n]
        if (z1 > z) != (z2 > z) and x < x1 + (z - z1) * (x2 - x1) / (z2 - z1): hit = not hit
    if hit: return True
    for i in range(n):
        (x1, z1), (x2, z2) = poly[i], poly[(i + 1) % n]; dx, dz = x2 - x1, z2 - z1; L = dx * dx + dz * dz or 1e-9
        t = max(0, min(1, ((x - x1) * dx + (z - z1) * dz) / L)); px, pz = x1 + t * dx, z1 + t * dz
        if math.hypot(x - px, z - pz) <= margin: return True
    return False


def check(d):
    """What is wrong with a rooms file's data: empty when the rules can use it."""
    bad = []; rooms = d.get("rooms", []); n = len(rooms); name = d.get("kind", "?")
    if not 1 <= n <= MOST_ROOMS: bad.append(f"{name}: {n} rooms (1 to {MOST_ROOMS})")
    for i, r in enumerate(rooms):
        if not r["slots"]: bad.append(f"{name}: {r['name']} has no slots")
        if not 0 <= r["floor"] < len(d.get("floors", [])): bad.append(f"{name}: {r['name']} on floor {r['floor']}, the file has {len(d.get('floors', []))}")
        if len(r["outline"]) < 3: bad.append(f"{name}: {r['name']} has no outline")
        for s in r["slots"]:
            if not inside((s["at"][0], s["at"][2]), r["outline"]): bad.append(f"{name}: {s['name']} stands outside its room")
    links = [[] for _ in range(n)]; out = []
    for dr in d.get("doors", []):
        a, b = dr["a"], dr["b"]
        if not 0 <= a < n or not -1 <= b < n or a == b: bad.append(f"{name}: {dr['name']} joins rooms that are not there"); continue
        if b < 0: out.append(a)
        else: links[a].append(b); links[b].append(a)
    for s in d.get("stairs", []):
        a, b = s["a"], s["b"]
        if not 0 <= a < n or not 0 <= b < n or a == b or len(s["path"]) != 3: bad.append(f"{name}: {s['name']} is broken"); continue
        links[a].append(b); links[b].append(a)
    if not out: bad.append(f"{name}: no doorway to the outside")
    seen = set(out); todo = list(out)
    while todo:
        a = todo.pop()
        for b in links[a]:
            if b not in seen: seen.add(b); todo.append(b)
    for i in range(n):
        if i not in seen: bad.append(f"{name}: {rooms[i]['name']} can't be reached from an outer doorway")
    for w in d.get("windows", []):
        if not 0 <= w["room"] < n or not 0 <= w["slot"] < len(rooms[w["room"]]["slots"]): bad.append(f"{name}: {w['name']} is in no room")
    bits = [e["bit"] for e in d.get("eggs", [])]
    if len(set(bits)) != len(bits) or any(not 0 <= b < 32 for b in bits): bad.append(f"{name}: egg bits repeat or pass 31")
    for e in d.get("eggs", []):
        if not 0 <= e["room"] < n: bad.append(f"{name}: {e['name']} is in no room")
    h = d.get("heart")
    if h and not 0 <= h["room"] < n: bad.append(f"{name}: the heart is in no room")
    return bad


def write(kind, k, folder=None):
    """Writes the near kit's markers as <kind>.rooms.json; returns the problems check() finds (also printed)."""
    data = at(k).data(kind); folder = folder or FOLDER; os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, kind + ".rooms.json"), "w", encoding="utf-8") as f: json.dump(data, f, indent=1)
    bad = check(data)
    print(f"{kind}.rooms.json: {len(data['rooms'])} rooms, {sum(len(r['slots']) for r in data['rooms'])} slots, {len(data['windows'])} windows, {len(data['doors'])} doorways, {len(data['stairs'])} stairs" + ("" if not bad else f"; FAIL {bad}"), flush=True)
    return bad
