"""Rebuilds the game's volumetric effects from scratch (task 7): bake, preview and export each preset, every Blender
run limited in time and memory and at below-normal priority (Windows job object: Blender dies with this script).

    python tools/blender/build_volumes.py [blast] [smoke] [proof] [--no-preview] [--export-only]

Default: blast and smoke -> assets/volumes/blast_ground.wlvol and smoke_white.wlvol. Caches and previews go to
E:\\WinterLine-data\\volumes\\<preset>; each bake replaces that preset's previous cache. Logs: <preset>\\*.log.
"""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import sys
import time

BLENDER = r"E:\Blender\4.2\blender.exe"
HERE = os.path.dirname(os.path.abspath(__file__))
VOLUMES = r"E:\WinterLine-data\volumes"
LIMITS = {"proof": (600, 8), "blast": (5400, 24), "smoke": (5400, 24)}  # seconds, GB per run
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
    job = k32.CreateJobObjectW(None, None)
    info = EXTENDED()
    info.Basic.LimitFlags = 0x200 | 0x2000  # JOB_MEMORY | KILL_ON_JOB_CLOSE
    info.JobMemoryLimit = int(mem_gb * 1024 ** 3)
    if not k32.SetInformationJobObject(job, 9, ctypes.byref(info), ctypes.sizeof(info)):
        raise OSError(ctypes.get_last_error(), "SetInformationJobObject failed")
    t = time.time()
    with open(log_path, "w", encoding="utf-8", errors="replace") as log:
        # cwd on E: because Mantaflow writes waveletNoiseTile.bin into the working directory
        p = subprocess.Popen(args, stdout=log, stderr=subprocess.STDOUT, creationflags=BELOW_NORMAL, cwd=VOLUMES)
        h = k32.OpenProcess(0x1F0FFF, False, p.pid)
        k32.AssignProcessToJobObject(job, h)
        k32.CloseHandle(h)
        try:
            code = p.wait(timeout=timeout_s)
        except subprocess.TimeoutExpired:
            k32.TerminateJobObject(job, 1)
            p.wait()
            code = "timeout"
    k32.QueryInformationJobObject(job, 9, ctypes.byref(info), ctypes.sizeof(info), None)
    k32.CloseHandle(job)
    peak = info.PeakJobMemoryUsed / 1024 ** 3
    print(f"  {os.path.basename(log_path)}: exit {code}, {time.time() - t:.0f} s, peak {peak:.1f} GB", flush=True)
    return code


def blender(script, preset, *extra, stage):
    os.makedirs(os.path.join(VOLUMES, preset), exist_ok=True)
    timeout_s, mem = LIMITS[preset]
    args = [BLENDER, "-b", "--factory-startup", "--python", os.path.join(HERE, script), "--", preset, *extra]
    log = os.path.join(VOLUMES, preset, f"{stage}.log")
    for attempt in (1, 2):  # one retry: Blender 4.2 once failed in save_as_mainfile right after building the scene
        code = run_limited(args, timeout_s, mem, log)
        if code == 0:
            return
        print(f"  {stage} failed (attempt {attempt}); see {log}", flush=True)
        if code == "timeout":
            break
    sys.exit(f"{preset} {stage} failed")


def main():
    args = sys.argv[1:]
    presets = [a for a in args if a in LIMITS] or ["blast", "smoke"]
    for preset in presets:
        print(f"{preset}:", flush=True)
        if "--export-only" not in args:
            blender("bake_blast.py", preset, "bake", stage="bake")
            if "--no-preview" not in args:
                blender("bake_blast.py", preset, "preview", stage="preview")
        blender("export_wlvol.py", preset, stage="export")


if __name__ == "__main__":
    main()
