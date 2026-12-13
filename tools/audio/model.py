"""The sounds nobody ever recorded, made with Stable Audio 3 Medium on this PC (docs: 16-sound-pipeline.md, 5.2 step 5). No window, no server.

    python tools/run.py --gpu --max 20 -- E:/ComfyUI/venv/Scripts/python.exe tools/audio/model.py [NAME...]

Reads tools/audio/model_v0310.json: for each name the words, the seconds, the recording it starts from and how far it may leave it ("change": 1 is from
the words alone), and how many tries. Writes E:/Dirtside-data/v0310-sound/model/NAME_SEED.wav, and what made it in model/made.json. Run again to carry on.
The sounds go through the same cut and the same checks as the recordings; check.py picks.
"""
import json, os, sys, time
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = "E:/Dirtside-data/v0310-sound/"; COMFY = "E:/ComfyUI"
names = sys.argv[1:]; sys.argv = sys.argv[:1]
sys.path.insert(0, HERE); import numpy as np
import cut as C
todo = json.load(open(HERE + "/model_v0310.json", encoding="utf8")); made = {}
try: made = json.load(open(ROOT + "model/made.json", encoding="utf8"))
except OSError: pass
os.makedirs(ROOT + "model", exist_ok=True); jobs = [(n, t, s) for n, t in todo.items() if n[0] != "_" and (not names or n in names) for s in range(1, t["tries"] + 1) if not os.path.exists(f"{ROOT}model/{n}_{s}.wav")]
print(len(jobs), "to make", flush=True)
if not jobs: sys.exit()
os.chdir(COMFY); sys.path.insert(0, COMFY)
import torch, comfy.sd, comfy.sample, comfy.utils, nodes
from comfy_extras.nodes_audio import vae_decode_audio, EmptyLatentAudio
t0 = time.time(); clip = comfy.sd.load_clip(ckpt_paths=[COMFY + "/models/text_encoders/t5gemma_b_b_ul2.safetensors"], clip_type=comfy.sd.CLIPType.STABLE_AUDIO)
words = {}
with torch.inference_mode():
    for w in {t["words"] for _, t, _ in jobs} | {""}: words[w] = clip.encode_from_tokens_scheduled(clip.tokenize(w))
    del clip; model, _, vae = comfy.sd.load_checkpoint_guess_config(COMFY + "/models/checkpoints/stable_audio_3_medium.safetensors", output_vae=True, output_clip=False)[:3]; print(f"loaded in {time.time() - t0:.0f} s", flush=True)
    rate = getattr(vae, "audio_sample_rate", 44100); print("its rate", rate, flush=True)
    for n, t, s in jobs:
        L = t["seconds"]; frm = t.get("from"); frm = frm[(s - 1) % len(frm)] if isinstance(frm, list) else frm
        if frm:
            src, a, b, o = C.parse(frm); x, _ = C.sound(src); y = x[int(a * C.SR):int((a + L) * C.SR)]; y = np.pad(y, (0, int(L * C.SR) - len(y))); y = C.shift(y, o.get("st", 0)); y *= 10 ** ((-18 - C.lufs(y)) / 20)
            y = C.resample_poly(y, rate, C.SR) if rate != C.SR else y; lat = {"samples": vae.encode(torch.from_numpy(np.stack([y, y]).astype(np.float32))[None].movedim(1, -1))}
        else: lat = EmptyLatentAudio.execute(L, 1).args[0]
        out = nodes.common_ksampler(model, 310000 + s, 8, 1.0, "lcm", "simple", words[t["words"]], words[""], lat, denoise=t.get("change", 1.0))[0]
        a = vae_decode_audio(vae, {"samples": out["samples"]}); w = a["waveform"][0].float().cpu().numpy(); r = a["sample_rate"]; w = w[int(np.argmax((w ** 2).sum(1)))].astype(np.float64)
        w = C.resample_poly(w, C.SR, r) if r != C.SR else w; w = w / max(1, np.abs(w).max() / .98); C.save(f"{ROOT}model/{n}_{s}.wav", w)
        made[f"{n}_{s}"] = dict(words=t["words"], seed=310000 + s, steps=8, change=t.get("change", 1.0), started_from=frm, model="Stable Audio 3 Medium"); json.dump(made, open(ROOT + "model/made.json", "w"), indent=1); print(n, s, f"{len(w) / C.SR:.1f} s of sound, {time.time() - t0:.0f} s in", flush=True)
