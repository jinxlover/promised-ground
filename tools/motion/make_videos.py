"""Join review_blender.py frames into videos with ffmpeg.

    python make_videos.py route ROUTE_DIR NAME LABEL OUT.mp4     # game view | side view, labelled
    python make_videos.py compare TOP.mp4 BOTTOM.mp4 OUT.mp4     # two route videos stacked

Frames are 30 fps PNGs in ROUTE_DIR/NAME_game/ and ROUTE_DIR/NAME_side/.
"""

import os
import subprocess
import sys

FONT = "C\\:/Windows/Fonts/arial.ttf"


def text(label, y, size=30):
    label = label.replace(":", "\\:").replace("'", "")
    return (f"drawtext=fontfile='{FONT}':text='{label}':x=20:y={y}:fontsize={size}:"
            "fontcolor=white:box=1:boxcolor=black@0.55:boxborderw=8")


def route(route_dir, name, label, out):
    game = os.path.join(route_dir, f"{name}_game", "%04d.png")
    side = os.path.join(route_dir, f"{name}_side", "%04d.png")
    start = min(int(f[:4]) for f in os.listdir(os.path.join(route_dir, f"{name}_game")) if f.endswith(".png"))
    filt = (f"[0:v]{text(label + '  -  game camera (40 deg down)', 16)}[a];"
            f"[1:v]{text(name + '  -  side view', 16)}[b];[a][b]hstack=inputs=2,format=yuv420p")
    cmd = ["ffmpeg", "-y", "-loglevel", "error", "-framerate", "30", "-start_number", str(start), "-i", game,
           "-framerate", "30", "-start_number", str(start), "-i", side, "-filter_complex", filt,
           "-c:v", "libx264", "-crf", "18", "-movflags", "+faststart", out]
    subprocess.run(cmd, check=True, timeout=600)


def compare(top, bottom, out):
    filt = "[0:v][1:v]vstack=inputs=2:shortest=1,format=yuv420p"  # both routes have the same frame count
    cmd = ["ffmpeg", "-y", "-loglevel", "error", "-i", top, "-i", bottom, "-filter_complex", filt,
           "-shortest", "-c:v", "libx264", "-crf", "18", "-movflags", "+faststart", out]
    subprocess.run(cmd, check=True, timeout=600)


if __name__ == "__main__":
    if len(sys.argv) >= 2 and sys.argv[1] == "route" and len(sys.argv) == 6:
        route(*sys.argv[2:])
    elif len(sys.argv) >= 2 and sys.argv[1] == "compare" and len(sys.argv) == 5:
        compare(*sys.argv[2:])
    else:
        raise SystemExit(__doc__)
