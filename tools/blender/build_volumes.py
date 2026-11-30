"""Rebuilds the game's volumetric effects from scratch (task 7). Every Blender run is limited in time and memory,
runs at below-normal priority inside a Windows job object (it dies with this script) and exits non-zero on any
Python error (--python-exit-code 1).

    python tools/blender/build_volumes.py [blast] [smoke] [--no-preview]
    python tools/blender/build_volumes.py all --no-preview     (every procedural preset, task 6 set included)
    python tools/blender/build_volumes.py directional column airburst snowburst muzzle fire column_smoke smoke_grenade cookoff --no-preview
    python tools/blender/build_volumes.py proof|mfblast|mfsmoke [--no-preview] [--export-only]

Default: blast and smoke, made by procedural_volume.py -> assets/volumes/blast_ground.wlvol and smoke_white.wlvol
(about 1 min each to generate, ~3 min each for previews). Previews: E:\\WinterLine-data\\volumes\\<preset>\\previews.
proof / mfblast / mfsmoke: the Mantaflow route (bake_blast.py + export_wlvol.py); results stay on E:.
Before anything runs, the preset's old .wlvol, stats.json and check.png are deleted, so a failed build never leaves
an older file that looks like this build's result. Logs: E:\\WinterLine-data\\volumes\\<preset>\\*.log.
"""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import sys
import time

BLENDER = r"E:\Blender\4.2\blender.exe"
HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
VOLUMES = r"E:\WinterLine-data\volumes"
PROCEDURAL = {"blast": "blast_ground", "smoke": "smoke_white", "directional": "blast_directional", "column": "blast_column",
              "airburst": "airburst", "snowburst": "snow_burst", "muzzle": "muzzle_large", "fire": "vehicle_fire",
              "column_smoke": "black_smoke_column", "smoke_grenade": "smoke_grenade", "cookoff": "cookoff_fireball"}
MANTAFLOW = {"proof": "proof", "mfblast": "mf_blast_ground", "mfsmoke": "mf_smoke_white"}
LIMITS = {"blast": (1800, 16), "smoke": (1800, 16),
          **{k: (1800, 12) for k in ("directional", "column", "airburst", "snowburst", "muzzle", "fire", "column_smoke",
                                     "smoke_grenade", "cookoff")}, "proof": (600, 8), "mfblast": (5400, 24), "mfsmoke": (5400, 24)}
BELOW_NORMAL = 0x00004000


class IO_COUNTERS(ctypes.Structure):
    _fields_ = [(n, ctypes.c_ulonglong) for n in ("r", "w", "o", "rb", "wb", "ob")]


class BASIC(ctypes.Structure):
    _fields_ = [("PerProcessUserTimeLimit", ctypes.c_int64), ("PerJobUserTimeLimit", ctypes.c_int64),
                ("LimitFlags", wt.DWORD), ("MinimumWorkingSetSize", ctypes.c_size_t),
                ("MaximumWorkingSetSize", ctypes.c_size_t), ("ActiveProcessLimit", wt.DWORD),
                ("Affinity", ctypes.c_size_t), ("PriorityClass", wt.DWORD), ("SchedulingClass", wt.DWORD)]


class EXTENDED(ctypes.Structure):
    _fields_ = [("Basic", BASIC), ("Io", IO_COUNTERS), ("ProcessMemoryLimit", ctypes.c_size_t),
                ("JobMemoryLimit", ctypes.c_size_t), ("PeakProcessMemoryUsed", ctypes.c_size_t),
                ("PeakJobMemoryUsed", ctypes.c_size_t)]


k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.CreateJobObjectW.restype = wt.HANDLE
k32.OpenProcess.restype = wt.HANDLE
k32.SetInformationJobObject.argtypes = [wt.HANDLE, ctypes.c_int, ctypes.c_void_p, wt.DWORD]
k32.AssignProcessToJobObject.argtypes = [wt.HANDLE, wt.HANDLE]
k32.TerminateJobObject.argtypes = [wt.HANDLE, wt.UINT]
k32.QueryInformationJobObject.argtypes = [wt.HANDLE, ctypes.c_int, ctypes.c_void_p, wt.DWORD, ctypes.c_void_p]
k32.CloseHandle.argtypes = [wt.HANDLE]


def run_limited(args, timeout_s, mem_gb, log_path):
    """Runs args in a job object with a memory limit; returns the exit code or "timeout". If the process cannot be
    put in the job it is killed and an error raised (it must never run unlimited)."""
    job = k32.CreateJobObjectW(None, None)
    if not job:
        raise OSError(ctypes.get_last_error(), "CreateJobObject failed")
    info = EXTENDED()
    info.Basic.LimitFlags = 0x200 | 0x2000  # JOB_MEMORY | KILL_ON_JOB_CLOSE
    info.JobMemoryLimit = int(mem_gb * 1024 ** 3)
    try:
        if not k32.SetInformationJobObject(job, 9, ctypes.byref(info), ctypes.sizeof(info)):
            raise OSError(ctypes.get_last_error(), "SetInformationJobObject failed")
        t = time.time()
        with open(log_path, "w", encoding="utf-8", errors="replace") as log:
            # cwd on E: because Mantaflow writes waveletNoiseTile.bin into the working directory
            p = subprocess.Popen(args, stdout=log, stderr=subprocess.STDOUT, creationflags=BELOW_NORMAL, cwd=VOLUMES)
            try:
                h = k32.OpenProcess(0x1F0FFF, False, p.pid)
                ok = bool(h) and bool(k32.AssignProcessToJobObject(job, h))
                err = ctypes.get_last_error()
                if h:
                    k32.CloseHandle(h)
                if not ok:
                    raise OSError(err, "could not put Blender in the job object")
                code = p.wait(timeout=timeout_s)
            except subprocess.TimeoutExpired:
                k32.TerminateJobObject(job, 1)
                p.wait()
                code = "timeout"
            except BaseException:
                p.kill()
                p.wait()
                raise
        k32.QueryInformationJobObject(job, 9, ctypes.byref(info), ctypes.sizeof(info), None)
        peak = info.PeakJobMemoryUsed / 1024 ** 3
        print(f"  {os.path.basename(log_path)}: exit {code}, {time.time() - t:.0f} s, peak {peak:.1f} GB", flush=True)
        return code
    finally:
        k32.CloseHandle(job)


def blender(script, preset, *extra, stage):
    root = os.path.join(VOLUMES, preset)
    os.makedirs(root, exist_ok=True)
    timeout_s, mem = LIMITS[preset]
    args = [BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "--python", os.path.join(HERE, script),
            "--", *extra]
    log = os.path.join(root, f"{stage}.log")
    code = run_limited(args, timeout_s, mem, log)
    if code != 0:
        sys.exit(f"{preset} {stage} FAILED (exit {code}); see {log}")


def output_of(preset):
    if preset in PROCEDURAL:
        return os.path.join(PROJECT, "assets", "volumes", PROCEDURAL[preset] + ".wlvol")
    return os.path.join(VOLUMES, preset, MANTAFLOW[preset] + ".wlvol")


def remove_stale(preset):
    root = os.path.join(VOLUMES, preset)
    out = output_of(preset)
    for p in (out, out + ".tmp", os.path.join(root, "stats.json"), os.path.join(root, "check.png")):
        if os.path.exists(p):
            os.remove(p)


def main():
    args = sys.argv[1:]
    presets = list(PROCEDURAL) if "all" in args else [a for a in args if a in LIMITS] or ["blast", "smoke"]
    for preset in presets:
        print(f"{preset}:", flush=True)
        remove_stale(preset)
        out = output_of(preset)
        if preset in PROCEDURAL:
            blender("procedural_volume.py", preset, preset, stage="generate")
            if "--no-preview" not in args:
                blender("preview_wlvol.py", preset, out, os.path.join(VOLUMES, preset, "previews"),
                        "--kind", preset, stage="preview")
        else:
            if "--export-only" not in args:
                blender("bake_blast.py", preset, preset, "bake", stage="bake")
                if "--no-preview" not in args:
                    blender("bake_blast.py", preset, preset, "preview", stage="preview")
            blender("export_wlvol.py", preset, preset, stage="export")
        if not os.path.exists(out):
            sys.exit(f"{preset}: Blender reported success but {out} is missing")
        print(f"  -> {out} ({os.path.getsize(out)} bytes)", flush=True)


if __name__ == "__main__":
    main()
