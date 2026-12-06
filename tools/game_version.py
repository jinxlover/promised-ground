"""Build 5: the game's version, from Directory.Build.props (the one line every project reads). Used by publish_play.py and publish_itch.py.

    NUMBER  "0.1.0"
    SHOWN   "v0.1"  (a trailing ".0" dropped: 0.1.1 is "v0.1.1"), as the game's own GameVersion.Shown
"""
import os, re
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

def number(props=os.path.join(HERE, "Directory.Build.props")):
    return re.search(r"<Version>\s*([^<\s]+)\s*</Version>", open(props, encoding="utf-8").read())[1]

def shown(n):
    n = re.split(r"[+-]", n)[0].strip(); parts = n.split(".")
    return "v" + (".".join(parts[:2]) if len(parts) >= 3 and parts[2] == "0" else n)

NUMBER = number(); SHOWN = shown(NUMBER)
