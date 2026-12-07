"""v0.1.2 (C0): every file the game opens, as the publish scripts check it: tools/release_needs.txt and every tools/release_needs.d/*.txt (one a track, so tracks never edit
one file). Comment lines start with #; a line with * needs at least one file."""
import glob, os

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

def files():
    """release_needs.txt first, then the folder's files in name order."""
    return [os.path.join(HERE, "tools", "release_needs.txt")] + sorted(glob.glob(os.path.join(HERE, "tools", "release_needs.d", "*.txt")))

def lines():
    """Every needed line, stripped, no comments or blanks."""
    out = []
    for f in files():
        for l in open(f, encoding="utf-8"):
            l = l.strip()
            if l and not l.startswith("#"): out.append(l)
    return out
