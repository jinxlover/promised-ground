"""Applies the owner's votes from the sound listening board to the game's sounds (Build 5, item 18).

python -P tools/audio/apply_votes.py [<repo>] [--votes votes.json] [--board board.json]

Reads E:/Dirtside-data/build5-prep/soundboard/votes.json ({"votes": {row: {card: "yes" | "no"}}}) and board.json (what each
card was), and for each voted row:
  - "now_N" is the N-th "Now" card of the row (the game's take N+1; the last one is the far take when the row has one),
    "fs_ID" a Freesound file in Desktop/AI STUFF/Sounds/Freesound (CC0, LICENSES.csv), "new_N" a new take made for Build 5
    (bank file <group>__N.wav).
  - "yes" keeps that take, "no" drops it. A row whose kept takes differ from today's gets its own bank group, <row>_pick:
    the kept game takes plus the kept Freesound files, cut, faded and levelled like the others (one-shots -1 dBFS peak,
    loops -18 dBFS RMS and crossfaded into loops). A row that keeps every take it showed keeps the takes it did not show too.
    One-shot pools smaller than their old group (at most 6) are filled with tape-speed copies of the kept takes.
  - The pump and the belt play nothing (the owner: "Have no pump or belt sounds please"): their sounds and takes go.
  - A row with nothing kept (bugs growing a building) points at its new group and waits in data/audio.json "waiting" (silent)
    until the owner says yes to a new take.
  - Rows of new takes ("new_N"): the "no" takes are deleted (file names are kept, so a second run changes nothing); a group
    left with no takes goes back to "waiting".
Rewrites those sounds in data/audio.json (text edits, nothing else moves), their groups in assets/audio/bank.json and the
wavs, deletes groups nothing names any more, and writes the Build 5 table of assets/CREDITS.md.
The game takes the owner heard come from git (BASE, build5 before the votes), so a second run gives the same files.
Agents can't listen: nothing is ever played.
"""
import csv
import glob
import json
import math
import os
import re
import subprocess
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_takes as M  # noqa: E402  (load, pitch, fade, onsets, loopify, tile, cut_tail, write_wav)

BASE = "3edc932"  # build5 as the owner heard it on the board (before these votes)
PREP = "E:/Dirtside-data/build5-prep/soundboard"
FS = "C:/Users/Comrade Worldpeace/Desktop/AI STUFF/Sounds/Freesound"
TMP = "E:/Dirtside-data/audio/apply_votes_tmp"
R = M.R

SILENT = ("pump", "belt")  # no sound at all
# New takes made for Build 5 (art/b5-sound), by board row: their bank group and the sounds that play it.
NEW = {
    "bugGrow": ("bug_grow", ["built_theirs", "bugGrow"]),
    "sowerRipple": ("sower_ripple", ["sowerRipple"]),
    "sowerHowl": ("sower_howl", ["sowerHowl"]),
    "sowerFar": ("sower_far", ["sowerFar"]),
    "ploughWork": ("plough_work", ["ploughWork"]),
    "ploughBite": ("plough_bite", ["ploughBite"]),
    "ploughDump": ("plough_dump", ["ploughDump"]),
    "heaveRumble": ("heave_rumble", ["heaveRumble"]),
}
REPLACED_BY = {"built_theirs": "bugGrow"}  # an old row with nothing kept, and the new row that replaces it
VARIANTS = [-1.5, 1.5, -3.0, 3.0, -0.75, 0.75]  # semitones, for filling small one-shot pools
MOST_POOL = 6


# ---- reading ------------------------------------------------------------------------------------------------------

def git_bytes(repo, rel):
    return subprocess.run(["git", "-C", repo, "show", f"{BASE}:{rel}"], capture_output=True, check=True).stdout


def base_take(repo, f):
    """A game take as it was on the board, through ffmpeg (mono 48 kHz)."""
    os.makedirs(TMP, exist_ok=True)
    p = os.path.join(TMP, f)
    with open(p, "wb") as o:
        o.write(git_bytes(repo, "assets/audio/" + f))
    return M.load(p).copy()


def fs_files():
    out = {}
    for p in glob.glob(FS + "/*/*"):
        m = re.match(r"(\d+)__", os.path.basename(p))
        if m:
            out[m.group(1)] = p
    return out


def licences():
    return {r["freesound id"]: r for r in csv.DictReader(open(FS + "/LICENSES.csv", encoding="utf-8"))}


# ---- cutting ------------------------------------------------------------------------------------------------------

def env(x, hop):
    n = max(1, len(x) // hop)
    return np.sqrt(np.mean(x[: n * hop].reshape(n, hop) ** 2, axis=1)) + 1e-9


def steady(x, length):
    """The start of the loudest steady stretch `length` long (a bed)."""
    if len(x) <= length * R:
        return 0
    hop = R // 2
    e = 20 * np.log10(env(x, hop))
    n = max(1, int(length * R) // hop)
    best, bi = -1e9, 0
    for i in range(0, max(1, len(e) - n + 1)):
        w = e[i: i + n]
        sc = w.mean() - 0.5 * w.std()
        if sc > best:
            best, bi = sc, i
    return bi * hop


def events(x, length, count):
    """Up to `count` separate events (the loudest), each at most `length` seconds."""
    ons = M.onsets(x, max(0.12, length * 0.5))
    if not ons:
        hop = int(0.05 * R)
        i = int(np.argmax(env(x, hop)))
        ons = [max(0.0, i * hop / R - 0.05)]
    peaks = []
    for k, o in enumerate(ons):
        a = max(0, int((o - 0.01) * R))
        peaks.append((float(np.abs(x[a: a + int(0.15 * R)]).max()), k))
    keep = sorted(k for _, k in sorted(peaks, reverse=True)[:count])
    out = []
    for k in keep:
        a = max(0, int((ons[k] - 0.01) * R))
        b = min(len(x), a + int(length * R))
        out.append((a, x[a:b].copy()))
    return out


def one_shot_cuts(path, length, count):
    x = M.load(path)
    cuts = []
    for a, y in events(x, length, count):
        t = M.Take(y)
        M.fade(t, 0.004, min(0.25, len(y) / R * 0.25))
        cuts.append((t.x, f"from {a / R:.2f} s"))
    return cuts


def loop_cut(path, length):
    x = M.load(path)
    xf = min(1.0, length / 4)
    need = length + xf
    if len(x) < need * R:
        t = M.tile(M.Take(x), need)
        a = 0
    else:
        a = steady(x, need)
        t = M.Take(x[a: a + int(need * R)].copy())
    M.loopify(t, length, xf)
    return t.x, f"loop from {a / R:.2f} s"


def level(x, loop):
    """As make_takes.put: one-shots -1 dBFS peak, loops -18 dBFS RMS with the peak under -1 dBFS."""
    if loop:
        x = x - np.mean(x)
        ceiling = 10 ** (-1.2 / 20)
        for _ in range(8):
            x = x / max(np.sqrt(np.mean(x ** 2)), 1e-9) * 10 ** (-18 / 20)
            if np.abs(x).max() <= ceiling:
                break
            x = ceiling * np.tanh(x / ceiling)
        return np.clip(x, -ceiling, ceiling)
    x = x / max(np.abs(x).max(), 1e-9) * 10 ** (-1 / 20)
    return M.cut_tail(x)


# ---- audio.json, as text ------------------------------------------------------------------------------------------

def sounds_span(text):
    a = text.index('\n  "sounds": {')
    b = text.index('\n  "scene": {', a)
    return a, b


def block(text, key):
    """(start, end) of a sound's block in "sounds", or None."""
    a, b = sounds_span(text)
    m = re.compile(r'\n    "%s": \{\n' % re.escape(key)).search(text, a, b)
    if not m:
        return None
    end = text.index("\n    }", m.end() - 1) + len("\n    }")
    return m.start(), end


def set_takes(text, key, group):
    s, e = block(text, key)
    body = text[s:e]
    body2 = re.sub(r'"layers": \[[^\]]*\]', '"takes": "%s"' % group, body)
    body2 = re.sub(r'"takes": "[^"]*"', '"takes": "%s"' % group, body2)
    return text[:s] + body2 + text[e:]


def drop_far(text, key):
    s, e = block(text, key)
    return text[:s] + re.sub(r'\n      "far": "[^"]*",', "", text[s:e]) + text[e:]


def remove(text, key):
    span = block(text, key)
    if not span:
        return text
    s, e = span
    if text[e] == ",":
        return text[:s] + text[e + 1:]
    q = text.rindex(",", 0, s)  # the last sound: take the comma before it
    return text[:q] + text[e:]


def set_waiting(text, names):
    line = '  "waiting": [%s],\n' % ", ".join('"%s"' % n for n in names)
    m = re.search(r'\n  "waiting": \[[^\]]*\],\n', text)
    if m:
        return text[: m.start() + 1] + line + text[m.end():]
    i = text.index('  "sounds": {')
    return text[:i] + line + text[i:]


def waiting_now(text):
    m = re.search(r'\n  "waiting": \[([^\]]*)\]', text)
    return [] if not m else re.findall(r'"([^"]+)"', m.group(1))


# ---- the votes ----------------------------------------------------------------------------------------------------

def main():
    args = [a for a in sys.argv[1:]]
    votes_path, board_path = PREP + "/votes.json", PREP + "/board.json"
    if "--votes" in args:
        i = args.index("--votes"); votes_path = args[i + 1]; del args[i: i + 2]
    if "--board" in args:
        i = args.index("--board"); board_path = args[i + 1]; del args[i: i + 2]
    repo = args[0] if args else os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    audio_dir = os.path.join(repo, "assets", "audio")
    votes = json.load(open(votes_path, encoding="utf-8"))["votes"]
    board = {r["key"]: r for r in json.load(open(board_path, encoding="utf-8"))["rows"]}
    base_bank = json.loads(git_bytes(repo, "assets/audio/bank.json"))
    base_audio = json.loads(git_bytes(repo, "data/audio.json"))["sounds"]
    bank = json.load(open(os.path.join(audio_dir, "bank.json"), encoding="utf-8"))
    apath = os.path.join(repo, "data", "audio.json")
    text = open(apath, encoding="utf-8").read()
    fsf, lic = fs_files(), licences()
    by_group = {}
    for e in base_bank:
        by_group.setdefault(e["Group"], []).append(e)
    for g in by_group.values():
        g.sort(key=lambda e: int(e["File"].rsplit("__", 1)[1][:-4]))

    made = {}       # group -> [(samples, loop, source text)]
    replaced = set()  # the old groups of voted rows: removed when nothing names them any more
    waiting = [w for w in waiting_now(text)]
    report = []

    for key, v in votes.items():
        if key in NEW:
            continue
        row, s = board[key], base_audio[key]
        groups = s["layers"] if "layers" in s else [s["takes"]]
        replaced.update(groups + ([s["far"]] if "far" in s else []))
        if key in SILENT:
            text = remove(text, key)
            report.append(f"{key}: removed (no sound at all)")
            continue
        near = [n for n in row["now"] if not n["file"].endswith("__now_far.mp3")]
        has_far = len(near) < len(row["now"])
        yes_now = [i for i in range(len(near)) if v.get(f"now_{i}") == "yes"]
        yes_fs = [c["id"][3:] for c in row["candidates"] if v.get(c["id"]) == "yes"]
        if has_far and v.get(f"now_{len(near)}") == "no":
            text = drop_far(text, key)
            report.append(f"{key}: far take dropped")
        if not yes_now and not yes_fs:
            new = REPLACED_BY[key]
            text = set_takes(text, key, NEW[new][0])
            if key not in waiting:
                waiting.append(key)
            report.append(f"{key}: every take rejected; plays {NEW[new][0]} (row {new}) once the owner says yes")
            continue
        old = by_group[groups[0]]
        if len(yes_now) == len(near) and not yes_fs:
            report.append(f"{key}: unchanged (every take kept)")
            continue
        loop = bool(old[0]["Loop"])
        keep_idx = list(range(min(len(by_group[g]) for g in groups))) if len(yes_now) == len(near) else yes_now
        pool = []
        for k in keep_idx:
            if len(groups) == 1:
                f = by_group[groups[0]][k]
                pool.append((base_take(repo, f["File"]), f"game take {f['File']} ({f['Source']})"))
            else:  # a layered take: its layers mixed as the board played them
                parts = [base_take(repo, by_group[g][k]["File"]) for g in groups]
                n = max(len(p) for p in parts)
                x = np.zeros(n)
                for p in parts:
                    x[: len(p)] += p
                pool.append((x, "game take %d of %s mixed" % (k + 1, " + ".join(by_group[g][k]["File"] for g in groups))))
        secs = [e["Seconds"] for g in groups for e in by_group[g]]
        target = min(MOST_POOL, max(3, len(old))) if not loop else 0
        if loop:
            ln = float(np.median([e["Seconds"] for e in old]))
            for i in yes_fs:
                x, how = loop_cut(fsf[i], ln)
                pool.append((x, fs_source(lic[i], how)))
        else:
            ln = float(min(7.0, max(0.4, max(secs) * 1.6)))
            each = max(1, math.ceil((target - len(pool)) / max(1, len(yes_fs))))
            for i in yes_fs:
                for x, how in one_shot_cuts(fsf[i], ln, each):
                    pool.append((x, fs_source(lic[i], how)))
            real = list(pool)
            k = 0
            while len(pool) < target:
                x, src = real[k % len(real)]
                semis = VARIANTS[(k // len(real)) % len(VARIANTS)]
                t = M.pitch(M.Take(x.copy()), semis)
                pool.append((t.x, f"{src}, tape speed {semis:+.2f} semitones"))
                k += 1
        group = key + "_pick"
        made[group] = [(level(x, loop), loop, src) for x, src in pool]
        text = set_takes(text, key, group)
        report.append(f"{key}: {group} with {len(pool)} takes ({len(keep_idx)} game, {len(yes_fs)} Freesound files)")

    # New takes (made for Build 5): drop the "no" ones; a group with none left waits again.
    bank_groups = {e["Group"] for e in bank}
    for key, (group, names) in NEW.items():
        v = votes.get(key, {})
        for n in names:
            if block(text, n):
                text = set_takes(text, n, group)
        if group not in bank_groups:
            for n in names:
                if n not in waiting and block(text, n):
                    waiting.append(n)
            continue
        if not v:
            for n in names:
                if n in waiting:
                    waiting.remove(n)
            continue
        gone = [e for e in bank if e["Group"] == group and v.get("new_" + e["File"].rsplit("__", 1)[1][:-4]) != "yes"]
        for e in gone:
            bank.remove(e)
            p = os.path.join(audio_dir, e["File"])
            if os.path.exists(p):
                os.remove(p)
        left = any(e["Group"] == group for e in bank)
        for n in names:
            if left and n in waiting:
                waiting.remove(n)
            if not left and n not in waiting and block(text, n):
                waiting.append(n)
        report.append(f"{key}: {group} keeps {sum(1 for e in bank if e['Group'] == group)} new takes")

    text = set_waiting(text, waiting)
    open(apath, "w", encoding="utf-8", newline="\n").write(text)
    json.loads(text)  # still JSON

    # Write the pick groups, then drop groups nothing names any more.
    bank = [e for e in bank if e["Group"] not in made]
    for f in glob.glob(os.path.join(audio_dir, "*_pick__*.wav")):
        if f.rsplit(os.sep, 1)[-1].split("__")[0] not in made:
            os.remove(f)
    for group, takes in made.items():
        for f in glob.glob(os.path.join(audio_dir, group + "__*.wav")):
            os.remove(f)
        for i, (x, loop, src) in enumerate(takes):
            f = f"{group}__{i}.wav"
            M.write_wav(os.path.join(audio_dir, f), x)
            bank.append({"Group": group, "File": f, "Source": src + " (tools/audio/apply_votes.py)", "Recorded": True, "Loop": loop,
                         "Seconds": round(len(x) / R, 4)})
    named = names_in_use(repo, text)  # only the voted rows' old groups may go (other names are built in code)
    dropped = sorted({e["Group"] for e in bank if e["Group"] in replaced and e["Group"] not in named})
    for e in [e for e in bank if e["Group"] in dropped]:
        bank.remove(e)
        p = os.path.join(audio_dir, e["File"])
        if os.path.exists(p):
            os.remove(p)
    json.dump(bank, open(os.path.join(audio_dir, "bank.json"), "w", encoding="utf-8", newline="\n"), indent=2)
    credits(repo, bank, made, lic)
    for line in report:
        print(line)
    print("waiting (silent until the owner's yes):", ", ".join(waiting) or "none")
    print("groups no longer named, removed:", ", ".join(dropped) or "none")


def fs_source(r, how):
    return f"Freesound {r['freesound id']} \"{r['title']}\" by {r['author']} ({r['licence']}, {r['url']}), {how}"


def names_in_use(repo, text):
    """Every bank group something plays: the string values of data/audio.json (takes, far, layers, fallbacks, the scene) and the
    groups the code asks the bank for by name (_bank.Has("..."), Get, Variants). Sound names are not group names: a voted row's
    old group (bug_death, dig ...) shares its sound's name, so only values count, or the rejected takes would stay in the bank."""
    names = set()

    def walk(o):
        if isinstance(o, dict):
            for v in o.values():
                walk(v)
        elif isinstance(o, list):
            for v in o:
                walk(v)
        elif isinstance(o, str):
            names.add(o)
    walk(json.loads(text))
    for folder in ("src", "tests"):
        for p in glob.glob(os.path.join(repo, folder, "**", "*.cs"), recursive=True):
            names |= set(re.findall(r'\b(?:Has|Get|Variants)\("([A-Za-z0-9_]+)"', open(p, encoding="utf-8", errors="replace").read()))
    return names


BEGIN, END = "<!-- apply_votes.py begin -->", "<!-- apply_votes.py end -->"


def credits(repo, bank, made, lic):
    path = os.path.join(repo, "assets", "CREDITS.md")
    text = open(path, encoding="utf-8").read()
    files = {e["File"] for e in bank}
    # rows of sound files that are gone
    lines = [ln for ln in text.split("\n") if not (re.match(r"\| [A-Za-z0-9_]+__\d+\.wav \|", ln) and ln.split(" | ")[0][2:] not in files)]
    text = "\n".join(lines)
    used = sorted({m for g in made.values() for _, _, s in g for m in re.findall(r"Freesound (\d+) ", s)}, key=int)
    out = [BEGIN, "## Sound, Build 5: the owner's picks from the listening board (`tools/audio/apply_votes.py`)",
           "The owner kept or dropped every take on the listening board (E:\\Dirtside-data\\build5-prep\\soundboard\\votes.json).",
           "Each row's kept game takes and kept Freesound files are cut, faded and levelled into one group (`<row>_pick`); small",
           "one-shot pools are filled with tape-speed copies of the kept takes. Pump and belt sounds removed (the owner).",
           "Freesound files (downloaded 2026-12-05 with the owner's OK; all CC0 1.0, https://creativecommons.org/publicdomain/zero/1.0/ ,",
           "no attribution required, given anyway; the list with links: Desktop\\AI STUFF\\Sounds\\Freesound\\LICENSES.csv):"]
    for i in used:
        r = lic[i]
        out.append(f"- Freesound {i}: \"{r['title']}\" by {r['author']}, {r['url']} ({r['licence']})")
    out += ["", "| File | Kind | Made from | Source | Size |", "|---|---|---|---|---|"]
    for g in sorted(made):
        for i, (x, loop, src) in enumerate(made[g]):
            f = f"{g}__{i}.wav"
            link = ", ".join(re.findall(r"https://freesound\.org/\S+?/(?=\))", src)) or "game take (see its row above)"
            kb = os.path.getsize(os.path.join(repo, "assets", "audio", f)) // 1024
            out.append(f"| {f} | recording, cut{' and looped' if loop else ''} | {src.replace('|', '/')} | {link} | {kb} KB |")
    out.append(END)
    block_text = "\n".join(out)
    if BEGIN in text:
        a, b = text.index(BEGIN), text.index(END) + len(END)
        text = text[:a] + block_text + text[b:]
    else:
        i = text.index("## Sound, Build 4")
        text = text[:i] + block_text + "\n\n" + text[i:]
    open(path, "w", encoding="utf-8", newline="\n").write(text)


if __name__ == "__main__":
    main()
