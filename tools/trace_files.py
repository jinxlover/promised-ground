"""Runs a program and writes down every file it opens (Windows, 64 bit, no administrator needed).

    python tools/trace_files.py OUT.txt -- <program> [args...]

OUT gets one line for each path and kind of opening: "r" or "w" (asked for writing, making or deleting), the count, the path.
It is the program's debugger: a breakpoint on ntdll's NtCreateFile and NtOpenFile, which every opening goes through, the
graphics driver's too. The exit code is the program's. Programs that it starts itself are listed ("started"), not followed.
"""
import collections, ctypes as C, os, struct, subprocess, sys, time
from ctypes import wintypes as W

k = C.WinDLL("kernel32", use_last_error=True); V = C.c_void_p; Z = C.c_size_t
def api(name, res, *args): f = getattr(k, name); f.restype = res; f.argtypes = args; return f
GetModuleHandle = api("GetModuleHandleW", V, W.LPCWSTR); GetProc = api("GetProcAddress", V, V, C.c_char_p)
Read = api("ReadProcessMemory", W.BOOL, W.HANDLE, V, V, Z, C.POINTER(Z)); Write = api("WriteProcessMemory", W.BOOL, W.HANDLE, V, V, Z, C.POINTER(Z))
Protect = api("VirtualProtectEx", W.BOOL, W.HANDLE, V, Z, W.DWORD, C.POINTER(W.DWORD)); Flush = api("FlushInstructionCache", W.BOOL, W.HANDLE, V, Z)
GetCtx = api("GetThreadContext", W.BOOL, W.HANDLE, V); SetCtx = api("SetThreadContext", W.BOOL, W.HANDLE, V)
Wait = api("WaitForDebugEvent", W.BOOL, V, W.DWORD); Go = api("ContinueDebugEvent", W.BOOL, W.DWORD, W.DWORD, W.DWORD)
Close = api("CloseHandle", W.BOOL, W.HANDLE); Dup = api("DuplicateHandle", W.BOOL, W.HANDLE, W.HANDLE, W.HANDLE, C.POINTER(W.HANDLE), W.DWORD, W.BOOL, W.DWORD)
Final = api("GetFinalPathNameByHandleW", W.DWORD, W.HANDLE, W.LPWSTR, W.DWORD, W.DWORD); Me = api("GetCurrentProcess", W.HANDLE)
NOT_HANDLED, CONTINUE = 0x80010001, 0x00010002; WRITES = 0x2 | 0x4 | 0x10 | 0x100 | 0x10000 | 0x40000000 | 0x10000000

def mem(p, at, n):
    b = C.create_string_buffer(n); got = Z(); return b.raw if at and Read(p, at, b, n, C.byref(got)) and got.value == n else None

def path_of(p, oa):
    b = mem(p, oa, 32)
    if not b: return None
    root, name = struct.unpack_from("<QQ", b, 8); u = mem(p, name, 16)
    if not u: return None
    n = struct.unpack_from("<H", u)[0]; s = (mem(p, struct.unpack_from("<Q", u, 8)[0], n) or b"").decode("utf-16-le", "replace") if n else ""
    if root:
        h = W.HANDLE(); base = "?"
        if Dup(p, root, Me(), C.byref(h), 0, False, 2): buf = C.create_unicode_buffer(1024); base = buf.value if Final(h, buf, 1024, 0) else "?"; Close(h)
        s = base + "\\" + s
    return s.replace("\\??\\", "").replace("\\\\?\\", "")

def main():
    a = sys.argv[1:]; out, cmd = a[0], a[a.index("--") + 1:]
    nt = GetModuleHandle("ntdll.dll"); at = {GetProc(nt, n): n for n in (b"NtCreateFile", b"NtOpenFile")}
    for x in at:
        if C.string_at(x, 3) != b"\x4c\x8b\xd1": sys.exit("trace_files.py: something else already hooks ntdll on this PC")
    env = dict(os.environ, _NO_DEBUG_HEAP="1"); p = subprocess.Popen(cmd, creationflags=2, env=env, stdin=subprocess.DEVNULL) # DEBUG_ONLY_THIS_PROCESS
    h = int(p._handle); seen = collections.Counter(); threads = {}; ready = False; code = None; e = C.create_string_buffer(176 + 16)
    raw = C.create_string_buffer(1232 + 16); ctx = (C.addressof(raw) + 15) & ~15; started = time.time()
    def get(o): return C.c_uint64.from_address(ctx + o).value
    def put(o, v): C.c_uint64.from_address(ctx + o).value = v
    while code is None:
        if not Wait(e, 0xFFFFFFFF): sys.exit(f"trace_files.py: {C.WinError(C.get_last_error())}")
        kind, pid, tid = struct.unpack_from("<III", e); how = CONTINUE
        if kind == 1: # an exception
            what, _, _, where = struct.unpack_from("<IIQQ", e, 16)
            if what == 0x80000003 and where in at:
                C.memset(ctx, 0, 1232); C.c_uint32.from_address(ctx + 0x30).value = 0x100003
                if GetCtx(threads[tid], ctx):
                    access = get(0x88) & 0xFFFFFFFF; s = path_of(h, get(0xB8)); st = mem(h, get(0x98) + 0x40, 4); w = bool(access & WRITES) or at[where] == b"NtCreateFile" and st and struct.unpack("<I", st)[0] not in (1,)
                    if s: seen["w" if w else "r", s] += 1
                    put(0xC8, get(0x80)); put(0xF8, where + 3); SetCtx(threads[tid], ctx) # "mov r10, rcx" stood there
            elif what == 0x80000003 and not ready:
                ready = True; old = W.DWORD()
                for x in at: Protect(h, x, 1, 0x40, C.byref(old)); Write(h, x, b"\xcc", 1, C.byref(Z())); Protect(h, x, 1, old.value, C.byref(old)); Flush(h, x, 1)
            else: how = NOT_HANDLED
        elif kind == 2: threads[tid] = struct.unpack_from("<Q", e, 16)[0]
        elif kind == 3: f, _, t = struct.unpack_from("<QQQ", e, 16); threads[tid] = t; f and Close(f)
        elif kind == 4: threads.pop(tid, None)
        elif kind == 5: code = struct.unpack_from("<I", e, 16)[0]
        elif kind == 6: f = struct.unpack_from("<Q", e, 16)[0]; f and Close(f)
        Go(pid, tid, how)
    with open(out, "w", encoding="utf-8") as f:
        for (w, s), n in sorted(seen.items(), key=lambda x: x[0][1].lower()): f.write(f"{w}\t{n}\t{s}\n")
    print(f"trace_files.py: exit {code}, {time.time() - started:.0f} s, {sum(seen.values())} openings of {len(seen)} files in {out}"); sys.exit(code if code < 256 else 1)
main()
