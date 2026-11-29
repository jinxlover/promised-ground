"""Make a labelled side-by-side comparison sheet (reference left, ours right) with ffmpeg.

    python tools/sheets.py --ref REF.jpg --ours OURS.png --label "wide | normal | 60 fps" --out SHEET.png

Both images are scaled to the same height (default 720 px) without changing their aspect ratio. Reference
images are for looking at only: sheets go to E:\\WinterLine-data\\out, never into the project.
"""

import argparse
import os
import shutil
import subprocess
import sys

FONT = "C\\:/Windows/Fonts/arial.ttf"


def escape_text(text: str) -> str:
    # drawtext treats \ ' : % specially.
    return (text.replace("\\", "\\\\").replace("'", "\u2019").replace(":", "\\:").replace("%", "\\%"))


def build_command(ref: str, ours: str, label: str, out: str, height: int, ffmpeg: str = "ffmpeg") -> list[str]:
    banner = max(28, height // 18)
    font_size = banner * 3 // 5
    caption = (f"drawtext=fontfile='{FONT}':fontcolor=white:fontsize={font_size}:box=1:boxcolor=black@0.6:"
               f"boxborderw=8:x=12:y=12:text=")
    graph = (
        f"[0:v]scale=-2:{height}:flags=lanczos,{caption}'reference'[a];"
        f"[1:v]scale=-2:{height}:flags=lanczos,{caption}'ours'[b];"
        f"[a][b]hstack=inputs=2,pad=iw:ih+{banner}:0:{banner}:color=0x202020,"
        f"drawtext=fontfile='{FONT}':fontcolor=white:fontsize={font_size}:x=12:y=({banner}-th)/2:"
        f"text='{escape_text(label)}'"
    )
    return [ffmpeg, "-hide_banner", "-loglevel", "error", "-y", "-i", ref, "-i", ours,
            "-filter_complex", graph, "-frames:v", "1", out]


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--ref", required=True, help="reference image (left)")
    parser.add_argument("--ours", required=True, help="our capture (right)")
    parser.add_argument("--label", required=True, help='banner text, e.g. "view | quality | fps"')
    parser.add_argument("--out", required=True, help="output PNG")
    parser.add_argument("--height", type=int, default=720, help="height of each image in the sheet")
    args = parser.parse_args(argv)

    for path in (args.ref, args.ours):
        if not os.path.isfile(path):
            print(f"sheets.py: no such file: {path}", file=sys.stderr)
            return 2
    ffmpeg = shutil.which("ffmpeg")
    if ffmpeg is None:
        print("sheets.py: ffmpeg is not on PATH", file=sys.stderr)
        return 2

    out_dir = os.path.dirname(os.path.abspath(args.out))
    os.makedirs(out_dir, exist_ok=True)
    try:
        subprocess.run(build_command(args.ref, args.ours, args.label, args.out, args.height, ffmpeg),
                       check=True, timeout=120)
    except subprocess.CalledProcessError as error:
        print(f"sheets.py: ffmpeg failed with exit code {error.returncode}", file=sys.stderr)
        return 1
    except subprocess.TimeoutExpired:
        print("sheets.py: ffmpeg took longer than 120 s and was stopped", file=sys.stderr)
        return 1
    print(f"Wrote {os.path.abspath(args.out)}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
