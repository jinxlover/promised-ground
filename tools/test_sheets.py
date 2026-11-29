"""Unit tests for sheets.py (run: python -I -m unittest discover -s tools -p "test_*.py")."""

import os
import subprocess
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sheets  # noqa: E402


class SheetsTests(unittest.TestCase):
    def test_label_special_characters_are_escaped(self):
        self.assertEqual(sheets.escape_text("wide | 60% | a:b"), "wide | 60\\% | a\\:b")

    def test_command_puts_reference_left_and_ours_right(self):
        cmd = sheets.build_command("r.jpg", "o.png", "x", "s.png", 720)
        self.assertEqual(cmd[cmd.index("-i") + 1], "r.jpg")
        self.assertIn("hstack", cmd[cmd.index("-filter_complex") + 1])
        self.assertEqual(cmd[-1], "s.png")

    def test_missing_input_exits_2(self):
        self.assertEqual(sheets.main(["--ref", "nope.jpg", "--ours", "nope.png", "--label", "x", "--out", "s.png"]), 2)

    def test_makes_a_sheet_from_two_images(self):
        with tempfile.TemporaryDirectory() as tmp:
            a, b, out = (os.path.join(tmp, n) for n in ("a.png", "b.png", "sheet.png"))
            for path, colour in ((a, "red"), (b, "blue")):
                subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "lavfi",
                                "-i", f"color={colour}:s=320x180", "-frames:v", "1", path], check=True, timeout=60)
            self.assertEqual(sheets.main(["--ref", a, "--ours", b, "--label", "test | normal | 1 fps",
                                          "--out", out, "--height", "180"]), 0)
            probe = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=width,height", "-of", "csv=p=0",
                                    out], check=True, capture_output=True, text=True, timeout=60)
            width, height = (int(v) for v in probe.stdout.strip().split(","))
            self.assertEqual(width, 640)
            self.assertGreater(height, 180)


if __name__ == "__main__":
    unittest.main()
