"""v0.1.1 (A4 check 2): the icon tool refuses a gap. Run: python -I -m unittest tools/test_icons.py (or python tools/test_icons.py)."""
import json
import os
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(HERE); TOOL = os.path.join(HERE, "icons", "make_icons.py")


def run(*args):
    return subprocess.run([sys.executable, TOOL, *args], capture_output=True, text=True, timeout=60)


class IconRuleTests(unittest.TestCase):
    def test_the_real_war_has_everything(self):
        r = run("--check"); self.assertEqual(r.returncode, 0, r.stderr)

    def test_a_new_building_without_a_picture_stops_it_and_is_named(self):
        war = json.load(open(os.path.join(ROOT, "data", "battle", "war.json"), encoding="utf-8"))
        war["buildings"].append({"name": "made_up_hut", "side": "humans", "shown": "Made-up hut", "does": "depot"})
        war["kits"].append({"name": "kit_made_up", "shown": "Made-up kit"})
        with tempfile.TemporaryDirectory() as tmp:
            path = os.path.join(tmp, "war.json"); json.dump(war, open(path, "w", encoding="utf-8"))
            r = run("--war", path, "--out", os.path.join(tmp, "out"))
            self.assertNotEqual(r.returncode, 0, "the tool went on with a building that has no picture")
            self.assertIn("card.building.made_up_hut", r.stderr); self.assertIn("kit.kit_made_up", r.stderr)
            self.assertFalse(os.path.exists(os.path.join(tmp, "out", "atlas.png")), "it wrote a sheet anyway")


if __name__ == "__main__":
    unittest.main()
