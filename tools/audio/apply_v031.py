"""Puts the v0.3.1 takes the owner kept on the listening board into the game (v031-audio).

python -P tools/audio/apply_v031.py [<repo>] --votes E:/Dirtside-data/v031-prep/soundboard/votes.json

The board ("New sounds for v0.3.1", E:/Dirtside-data/v031-prep/soundboard) shows each take of tools/audio/forge_v031.py as
"new_<n>". Its votes ({"votes": {"<sound>": {"new_<n>": "yes"|"no"}}}, or the bare {"<sound>": {...}} its Copy button gives)
decide. This renders the takes again with the forge (same seeds, same files), then in <repo>:
  - for each sound with a take kept: copies the kept takes to assets/audio/<sound>_pick__0.wav, __1 ... (old files of that group
    are deleted first), replaces the group's entries in assets/audio/bank.json, adds a line for them to tools/release_needs.txt
    and takes the sound out of data/audio.json "waiting" (it plays from then on);
  - a sound with nothing kept stays in "waiting" (silent), and its old files, if any, are removed;
  - writes the "v0.3.1 new takes" table in assets/CREDITS.md (every kept file, what it is and what it is made from).
Run it twice, same files. No crash check is needed for sounds (the owner, 6 Dec 2026): build and go.
"""
import glob
import json
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import forge as F  # noqa: E402
import forge_v031 as V  # noqa: E402


def votes_of(path):
    v = json.load(open(path, encoding="utf-8"))
    return v.get("votes", v)


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    if "--votes" not in sys.argv:
        raise SystemExit("give the owner's votes: --votes <votes.json>")
    vf = sys.argv[sys.argv.index("--votes") + 1]
    args = [a for a in args if a != vf]
    repo = os.path.abspath(args[0] if args else os.path.join(os.path.dirname(__file__), "..", ".."))
    votes = votes_of(vf)
    unknown = [s for s in votes if s not in V.TABLE]
    if unknown:
        raise SystemExit("votes for sounds the board doesn't have: " + ", ".join(unknown))
    sys.argv = [sys.argv[0], repo]
    V.main()  # the takes again, from their seeds
    made = json.load(open(os.path.join(V.OUT, "made.json"), encoding="utf-8"))
    aud = os.path.join(repo, "assets/audio")
    entries, kept_sounds = [], []
    for sound in V.TABLE:
        group = f"{sound}_pick"
        for old in glob.glob(os.path.join(aud, group + "__*.wav")):
            os.remove(old)
        kept = sorted((int(c[4:]) for c, v in votes.get(sound, {}).items() if v == "yes" and c.startswith("new_")))
        for k, n in enumerate(kept):
            src = os.path.join(V.OUT, sound, f"{sound}_pick__{n}.wav")
            if not os.path.exists(src):
                raise SystemExit(f"{sound}: take new_{n} is not on the board")
            name = f"{group}__{k}.wav"
            shutil.copyfile(src, os.path.join(aud, name))
            _, data = F.read_wav(os.path.join(aud, name))
            entries.append({"Group": group, "File": name, "Source": f"{made[sound]['what']}: {made[sound]['source']}",
                            "Recorded": "layered with" in made[sound]["source"], "Loop": made[sound]["loop"],
                            "Seconds": round(len(data) / 2 / F.R, 4)})
        if kept:
            kept_sounds.append(sound)
    bad = [e["File"] for e in entries if F.check_format(os.path.join(aud, e["File"]))]
    if bad:
        raise SystemExit("not in the game's format: " + ", ".join(bad))
    # bank.json: the board's groups replaced by what was kept
    p = os.path.join(aud, "bank.json")
    groups = {f"{s}_pick" for s in V.TABLE}
    bank = [e for e in json.load(open(p)) if e["Group"] not in groups] + entries
    json.dump(bank, open(p, "w", newline="\n"), indent=2)
    # data/audio.json "waiting": the kept sounds leave it (edited as text so the layout stays)
    p = os.path.join(repo, "data/audio.json")
    text = open(p, encoding="utf-8").read()
    data = json.loads(text)
    left = [w for w in data["waiting"] if w not in kept_sounds] + [s for s in V.TABLE if s not in kept_sounds and s not in data["waiting"]]
    out = []
    for line in text.split("\n"):
        if line.strip().startswith('"waiting":'):
            line = line[:line.index('"waiting"')] + '"waiting": ' + json.dumps(left) + ","
        out.append(line)
    new = "\n".join(out)
    json.loads(new)
    open(p, "w", encoding="utf-8", newline="\n").write(new)
    # tools/release_needs.txt: one line for each kept group
    p = os.path.join(repo, "tools/release_needs.txt")
    text = open(p, encoding="utf-8").read()
    mark = "# v0.3.1 (v031-audio): the new sounds the owner kept on the v0.3.1 listening board (tools/audio/apply_v031.py)"
    if mark in text:
        text = text[:text.index(mark)].rstrip("\n") + "\n"
    if kept_sounds:
        text = text.rstrip("\n") + "\n" + mark + "\n" + "".join(f"assets/audio/{s}_pick__*.wav\n" for s in kept_sounds)
    open(p, "w", encoding="utf-8", newline="\n").write(text)
    # CREDITS.md
    p = os.path.join(repo, "assets/CREDITS.md")
    text = open(p, encoding="utf-8").read()
    mark = "\n## v0.3.1 new takes\n"
    if mark in text:
        text = text[:text.index(mark)]
    lines = [mark, "Made by `tools/audio/forge_v031.py` with the forge (`tools/audio/forge.py`) and put in by `tools/audio/apply_v031.py`: "
             "synthesis layers and CC0 recordings already on this PC (Freesound CC0, 80 CC0 creature SFX, Kenney Sci-fi Sounds), a made "
             "open-field room, loudness matched to an existing game group. Only the takes the owner kept on the v0.3.1 listening board. "
             "Nothing downloaded, nothing generated by a paid service.\n",
             "| File | What | Made from |", "|---|---|---|"]
    for e in entries:
        what, src = e["Source"].split(": ", 1)
        lines.append(f"| {e['File']} | {what} | {src} |")
    open(p, "w", encoding="utf-8", newline="\n").write(text.rstrip("\n") + "\n" + "\n".join(lines) + "\n")
    print(f"{len(entries)} takes in the game for {len(kept_sounds)} sounds; still waiting: {', '.join(left) or 'none'}")


if __name__ == "__main__":
    main()
