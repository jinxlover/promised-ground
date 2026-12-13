"""The two sound judges (docs: 16-sound-pipeline.md, section 4): CLAP ("does this sound like a jet?") and Audiobox Aesthetics ("is this a clean recording?").

    E:/ComfyUI/venv/Scripts/python.exe tools/audio/judge.py votes     can they tell the owner's kept takes of 5 and 6 December from the ones he turned down?
    (cut.py and check.py use Judge below)

They run on the processor, slowly and at low priority (or on the graphics card with JUDGE=cuda, only through tools/run.py --gpu), out of E:/Dirtside-data/v0310-sound/judge. Nothing of them goes into the game. What they said is
kept in judge/said.pkl by the sound's own bytes, so a take is heard once.
"""
import ctypes, hashlib, json, os, pickle, subprocess, sys
import numpy as np
ROOT = "E:/Dirtside-data/v0310-sound/"
SAID = ROOT + "judge/said.pkl"

def quiet():
    """Below every other program on this PC."""
    try: ctypes.windll.kernel32.SetPriorityClass(ctypes.windll.kernel32.GetCurrentProcess(), 0x4000)
    except AttributeError: pass

def decode(path, rate=48000, ss=None, t=None):
    """Any sound file as mono floats. A stereo one: its louder side, never the sum, which hollows a moving sound out."""
    a = ["ffmpeg", "-v", "error"] + (["-ss", str(ss)] if ss else []) + (["-t", str(t)] if t else []) + ["-i", path]
    n = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=channels", "-of", "csv=p=0", path], capture_output=True, text=True).stdout.strip().strip(",")
    ch = int(n or 1)
    b = subprocess.run(a + ["-f", "f32le", "-ar", str(rate), "-ac", str(ch), "-"], capture_output=True, check=True).stdout
    x = np.frombuffer(b, np.float32).reshape(-1, ch)
    return x[:, int(np.argmax((x.astype(np.float64) ** 2).sum(0)))].copy() if ch > 1 else x[:, 0].copy()

class Judge:
    def __init__(self, threads=6):
        quiet(); sys.path.insert(0, ROOT + "judge/pkg"); import torch
        self.torch = torch; torch.set_num_threads(threads); self._clap = self._aes = None; self.dev = os.environ.get("JUDGE", "cpu")
        try: self.said = pickle.load(open(SAID, "rb"))
        except (OSError, EOFError): self.said = {}
        self.new = 0
    def save(self):
        if not self.new: return
        with open(SAID + ".part", "wb") as f: pickle.dump(self.said, f)
        os.replace(SAID + ".part", SAID); self.new = 0
    def _keep(self, k, make):
        if k not in self.said:
            self.said[k] = make(); self.new += 1
            if self.new >= 100: self.save()
        return self.said[k]
    @staticmethod
    def key(x): return hashlib.md5(np.round(np.asarray(x) * 32767).astype(np.int16).tobytes()).hexdigest()
    def clap(self):
        if self._clap is None:
            from transformers import ClapModel, ClapProcessor
            d = ROOT + "judge/clap"; self._clap = (ClapModel.from_pretrained(d).eval().to(self.dev), ClapProcessor.from_pretrained(d))
        return self._clap
    def aes(self):
        if self._aes is None:
            from audiobox_aesthetics.model.aes import AesMultiOutput
            self._aes = AesMultiOutput.from_pretrained(ROOT + "judge/aes").eval().to(self.dev)
        return self._aes
    def ear(self, x):
        """CLAP's picture of a sound (512 numbers, length 1): ten seconds at a time, at most four, averaged."""
        def make():
            m, p = self.clap(); n = 480000; w = [x[i:i + n] for i in range(0, max(1, len(x) - n // 4), n)][:4]; out = []
            for c in w:
                c = np.asarray(c, np.float32)
                if len(c) < 2400: c = np.pad(c, (0, 2400 - len(c)))
                f = p.feature_extractor(c, sampling_rate=48000, return_tensors="pt").to(self.dev)
                with self.torch.inference_mode(): o = m.get_audio_features(**f)
                o = getattr(o, "pooler_output", o)[0].float().cpu().numpy(); out.append(o / np.linalg.norm(o))
            v = np.mean(out, 0); return (v / np.linalg.norm(v)).astype(np.float32)
        return self._keep("c" + self.key(x), make)
    def words(self, text):
        def make():
            m, p = self.clap(); f = p.tokenizer([text], return_tensors="pt", padding=True).to(self.dev)
            with self.torch.inference_mode(): o = m.get_text_features(**f)
            o = getattr(o, "pooler_output", o)[0].float().cpu().numpy(); return (o / np.linalg.norm(o)).astype(np.float32)
        return self._keep("t" + text, make)
    def clean(self, x):
        """Audiobox: CE, CU, PC, PQ, each 1 to 10 (PQ: how well it is recorded)."""
        def make():
            from scipy.signal import resample_poly
            T = self.torch; y = resample_poly(np.asarray(x, np.float64), 1, 3).astype(np.float32); n = 160000; m = self.aes(); got = []; w = []
            for i in range(0, min(len(y), 3 * n), n):
                c = y[i:i + n]; k = len(c)
                a = T.zeros(1, 1, n); a[0, 0, :k] = T.from_numpy(c.copy()); b = T.zeros(1, 1, n, dtype=T.bool); b[0, 0, :k] = True
                with T.inference_mode(): r = m({"wav": a.to(self.dev), "mask": b.to(self.dev)})
                got.append([float(r[q][0]) * m.target_transform[q]["std"] + m.target_transform[q]["mean"] for q in ("CE", "CU", "PC", "PQ")]); w.append(k)
            return np.average(got, 0, w).astype(np.float32)
        return self._keep("a" + self.key(x), make)

def auc(yes, no):
    """0.5: a coin toss. 1: always ranks a kept one over a turned down one."""
    y, n = np.array(yes)[:, None], np.array(no)[None, :]
    return float(((y > n) + 0.5 * (y == n)).mean())

def votes():
    B = "E:/Dirtside-data/build5-prep/soundboard/"; j = Judge(); rows = []
    V = json.load(open(B + "votes_all.json", encoding="utf8"))["votes"]
    what = {r["key"]: r["what"] for f in ("board_round1.json", "board.json") for r in json.load(open(B + f, encoding="utf8"))["rows"]}
    for g, t in V.items():
        for i, v in t.items():
            f = f"{B}previews/{g}__{i}.mp3" if not i.startswith("now_") else f"{B}previews/{g}__now_{int(i[4:]) + 1}.mp3"
            if v not in ("yes", "no") or not os.path.exists(f): continue
            x = decode(f); rows.append((g, i, v == "yes", j.ear(x), j.clean(x), j.words(what.get(g, g)), j.words("the sound of " + g.replace("_", " "))))
    j.save(); print(len(rows), "takes voted on,", sum(r[2] for r in rows), "kept")
    kept = {}
    for r in rows: kept.setdefault(r[0], []).append(r)
    S = {"CLAP against what the board said it was": [float(r[3] @ r[5]) for r in rows], "CLAP against its plain name": [float(r[3] @ r[6]) for r in rows],
         **{"Audiobox " + q: [float(r[4][k]) for r in rows] for k, q in enumerate(("CE enjoyable", "CU useful", "PC simple to complex", "PQ clean"))}}
    near = []
    for r in rows:  # how near to the other kept takes of its own kind (its own vote left out)
        o = [q[3] for q in kept[r[0]] if q[2] and q is not r]; near.append(float(np.mean([r[3] @ q for q in o])) if o else np.nan)
    S["CLAP near the other kept ones of its kind"] = near
    out = {}
    for n, s in S.items():
        s = np.array(s); ok = ~np.isnan(s); y = np.array([r[2] for r in rows])
        pairs = [auc(a, b) * len(a) * len(b) for g in kept if len(a := [s[i] for i, r in enumerate(rows) if r[0] == g and r[2] and ok[i]]) and len(b := [s[i] for i, r in enumerate(rows) if r[0] == g and not r[2] and ok[i]])]
        num = sum(len([1 for i, r in enumerate(rows) if r[0] == g and r[2] and ok[i]]) * len([1 for i, r in enumerate(rows) if r[0] == g and not r[2] and ok[i]]) for g in kept)
        out[n] = (auc(s[ok & y], s[ok & ~y]), sum(pairs) / max(1, num)); print(f"{n:45} all together {out[n][0]:.2f}   within each kind {out[n][1]:.2f}")
    json.dump(out, open(ROOT + "judge/votes_result.json", "w"), indent=1)

if __name__ == "__main__":
    if sys.argv[1:] == ["votes"]: votes()
    else: sys.exit(__doc__)
