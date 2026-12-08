"""Every file the game opens, as the publish scripts check it: tools/release_needs.txt (v0.1.2 textdocs: the tracks' tools/release_needs.d lists are folded into it;
one list again). Comment lines start with #; a line with * needs at least one file."""
import glob, os

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

def files():
    """The one list, and any tools/release_needs.d/*.txt a late branch brings back (read, so no file is dropped unseen; fold it into the list)."""
    return [os.path.join(HERE, "tools", "release_needs.txt")] + sorted(glob.glob(os.path.join(HERE, "tools", "release_needs.d", "*.txt")))

def lines():
    """Every needed line, stripped, no comments or blanks."""
    out = []
    for f in files():
        for l in open(f, encoding="utf-8"):
            l = l.strip()
            if l and not l.startswith("#"): out.append(l)
    return out
