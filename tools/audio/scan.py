"""List every raw download with what an agent can judge without listening.

python -I tools/audio/scan.py E:/Dirtside-data/audio [out.tsv]

For each audio file under raw_*: length, channels, peak and RMS level, spectral centroid (how bright),
how many separate hits it holds (onsets) and how loud the loudest second is. Only ffmpeg reads the files;
nothing in the downloads is run.
"""
import os
import subprocess
import sys

import numpy as np

RATE = 48000


def decode(path, rate=RATE):
    """Mono float32 at `rate` through ffmpeg."""
    out = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(rate), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(out, dtype=np.float32).copy()


def channels(path):
    out = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=channels,sample_rate",
                          "-of", "csv=p=0", path], capture_output=True, text=True).stdout.strip()
    return out


def db(x):
    return 20 * np.log10(max(float(x), 1e-9))


def onsets(x, rate=RATE, gap=0.08):
    """Start times of separate hits: the 5 ms envelope jumps 18 dB above its level 30 ms before."""
    hop = int(rate * 0.005)
    n = len(x) // hop
    if n < 8:
        return []
    env = np.sqrt(np.mean(x[: n * hop].reshape(n, hop) ** 2, axis=1)) + 1e-7
    peak = env.max()
    hits, last = [], -1e9
    for i in range(6, n):
        if env[i] > peak * 0.1 and env[i] > env[i - 6] * 8 and (i * hop - last) > gap * rate:
            hits.append(i * hop / rate)
            last = i * hop
    return hits


def centroid(x, rate=RATE):
    if len(x) < 1024:
        return 0
    spec = np.abs(np.fft.rfft(x[: min(len(x), rate * 4)] * np.hanning(min(len(x), rate * 4))))
    f = np.fft.rfftfreq(min(len(x), rate * 4), 1 / rate)
    return float((spec * f).sum() / max(spec.sum(), 1e-9))


def main():
    root = sys.argv[1]
    rows = []
    for d in sorted(os.listdir(root)):
        if not d.startswith("raw_"):
            continue
        for base, _, files in os.walk(os.path.join(root, d)):
            for f in sorted(files):
                if not f.lower().endswith((".wav", ".ogg", ".flac", ".mp3", ".aif", ".aiff")):
                    continue
                p = os.path.join(base, f)
                x = decode(p)
                rows.append((os.path.relpath(p, root).replace("\\", "/"), len(x) / RATE, channels(p), db(np.abs(x).max()),
                             db(np.sqrt(np.mean(x ** 2))), centroid(x), len(onsets(x))))
    lines = ["file\tseconds\tch,rate\tpeak_db\trms_db\tcentroid_hz\thits"]
    lines += ["%s\t%.2f\t%s\t%.1f\t%.1f\t%.0f\t%d" % r for r in rows]
    text = "\n".join(lines) + "\n"
    if len(sys.argv) > 2:
        open(sys.argv[2], "w", encoding="utf-8").write(text)
    sys.stdout.write(text)


if __name__ == "__main__":
    main()
