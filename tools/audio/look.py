"""Pictures of sounds, for agents who can't listen: a waveform and a spectrogram per reel.

python -P tools/audio/look.py <reels folder> [group ...]

Writes <reels folder>/look_<group>.png (time across, frequency up on a log scale, level in colour). Nothing is played.
"""
import glob
import os
import sys

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
import numpy as np  # noqa: E402
from scipy import signal  # noqa: E402

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import forge as F  # noqa: E402


def picture(path, out):
    fmt, data = F.read_wav(path)
    x = np.frombuffer(data, dtype="<i2").astype(np.float64) / 32768.0
    t = np.arange(len(x)) / F.R
    f, tt, S = signal.spectrogram(x, F.R, nperseg=1024, noverlap=768)
    fig, (a, b) = plt.subplots(2, 1, figsize=(14, 5), sharex=True, gridspec_kw={"height_ratios": [1, 2]})
    a.plot(t, x, lw=0.4, color="k")
    a.set_ylim(-1, 1)
    a.set_title(os.path.basename(path))
    b.pcolormesh(tt, f[1:], 10 * np.log10(S[1:] + 1e-12), vmin=-120, vmax=-30, shading="auto", cmap="magma")
    b.set_yscale("log")
    b.set_ylim(40, 20000)
    b.set_xlabel("seconds")
    b.set_ylabel("Hz")
    fig.tight_layout()
    fig.savefig(out, dpi=70)
    plt.close(fig)


def main():
    folder = sys.argv[1]
    wanted = set(sys.argv[2:])
    for p in sorted(glob.glob(os.path.join(folder, "*.wav"))):
        g = os.path.splitext(os.path.basename(p))[0]
        if wanted and g not in wanted:
            continue
        picture(p, os.path.join(folder, f"look_{g}.png"))
        print(g, flush=True)


if __name__ == "__main__":
    main()
