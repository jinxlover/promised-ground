"""Run a command with a hard cutoff, and (with --gpu) one at a time on the graphics card.

    python tools/run.py [--gpu] [--max MINUTES] -- <command> [args...]

--max  the hard cutoff (default 20, the most allowed): the command and everything it started are killed. Exit code 124.
--gpu  waits for its turn first (waiting doesn't count towards the cutoff). Windows frees the lock if this process dies.
"""
import msvcrt, os, shutil, subprocess, sys, time
LOCK = r"E:\Dirtside-data\gpu.lock"; HARD = 20.0

def take_gpu(what):
    f = open(LOCK, "a+b"); start = time.time(); said = 0
    while True:
        try:
            f.seek(0); msvcrt.locking(f.fileno(), msvcrt.LK_NBLCK, 1); break
        except OSError:
            if time.time() - start > 3 * 3600: sys.exit("run.py: waited three hours for the graphics card, giving up (exit 1)")
            if time.time() - said > 120: print("run.py: waiting for the graphics card...", flush=True); said = time.time()
            time.sleep(3)
    print(f"run.py: has the graphics card after {time.time() - start:.0f} s", flush=True)
    return f

def main():
    a = sys.argv[1:]
    if "--" not in a: sys.exit(__doc__)
    opts, cmd = a[:a.index("--")], a[a.index("--") + 1:]; gpu, limit = False, HARD
    while opts:
        o = opts.pop(0)
        if o == "--gpu": gpu = True
        elif o == "--max": limit = min(float(opts.pop(0)), HARD)
        else: sys.exit(__doc__)
    if not cmd: sys.exit(__doc__)
    cmd[0] = shutil.which(cmd[0]) or (os.path.abspath(cmd[0]) if os.path.exists(cmd[0]) else sys.exit(f"run.py: no such program: {cmd[0]}"))
    lock = take_gpu(cmd[0]) if gpu else None
    t = time.time(); p = subprocess.Popen(cmd, stdin=subprocess.DEVNULL)
    try:
        code = p.wait(limit * 60)
    except (subprocess.TimeoutExpired, KeyboardInterrupt) as e:
        subprocess.run(["taskkill", "/T", "/F", "/PID", str(p.pid)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL); p.wait()
        print(f"run.py: CUT OFF after {(time.time() - t) / 60:.1f} minutes ({type(e).__name__})", flush=True); code = 124
    if lock: lock.close()
    print(f"run.py: exit {code}, {time.time() - t:.1f} s", flush=True); sys.exit(code)
main()
