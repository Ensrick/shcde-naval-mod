"""Static audit of the direct CALLs to 0xE2610 that can run while the input dispatcher 0x8C5F0
is on the stack (FWP-COINST-01, written 2026-12-03 for the PclReachabilityBroker migration).

Read-only on CrusaderDE.dll. Functions come from the PE exception directory (.pdata; chained
fragments folded into their primary entry). Call-graph edges: direct CALL rel32 and JMP/Jcc
rel32 that leave a function (tail calls, cold fragments). Indirect CALL/JMP targets cannot be
resolved statically; their count in scope is reported, so the result is a lower bound on what
an entry detour active for the whole dispatch could have answered.

For every direct E2610 call site it records the return RVA, the owning function, whether the
function is reachable from 0x8C5F0, and whether the result is consumed as a boolean
(TEST EAX,EAX within the next four instructions).

Usage: py -3 runtime/tools/audit_e2610_scope.py <CrusaderDE.dll> <out.json>
Requires the capstone module. Does not write anywhere except <out.json>.
"""
import bisect
import hashlib
import json
import struct
import sys
from collections import deque

import capstone

ROOT, TARGET = 0x8C5F0, 0xE2610


def main():
    path, out = sys.argv[1], sys.argv[2]
    data = open(path, "rb").read()
    e = struct.unpack_from("<I", data, 0x3C)[0]
    nsec = struct.unpack_from("<H", data, e + 6)[0]
    optsize = struct.unpack_from("<H", data, e + 20)[0]
    opt = e + 24
    assert struct.unpack_from("<H", data, opt)[0] == 0x20B, "PE32+ expected"
    exc_rva, exc_size = struct.unpack_from("<II", data, opt + 112 + 3 * 8)
    secs = []
    for i in range(nsec):
        o = opt + optsize + i * 40
        vs, va, rs, rp = struct.unpack_from("<IIII", data, o + 8)
        secs.append((va, max(vs, rs), rp, rs))

    def off(rva):
        for va, size, rp, rs in secs:
            if va <= rva < va + size and rva - va < rs:
                return rp + rva - va
        return None

    funcs = []
    po = off(exc_rva)
    for i in range(exc_size // 12):
        b, en, u = struct.unpack_from("<III", data, po + i * 12)
        if b or en:
            funcs.append((b, en, u))
    funcs.sort()
    starts = [f[0] for f in funcs]

    def primary(unwind, begin):
        for _ in range(32):
            uo = off(unwind & ~1)
            if uo is None or not (data[uo] >> 3) & 0x4:
                return begin
            count = data[uo + 2]
            begin, _end, unwind = struct.unpack_from("<III", data, uo + 4 + ((count + 1) & ~1) * 2)
        return begin

    owner = {b: primary(u, b) for b, _e, u in funcs}
    members = {}
    for b, _e, _u in funcs:
        members.setdefault(owner[b], []).append(b)

    def fn_of(rva):
        i = bisect.bisect_right(starts, rva) - 1
        if i >= 0 and funcs[i][0] <= rva < funcs[i][1]:
            return owner[funcs[i][0]]
        return None

    md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)
    edges, sites, indirect = {}, [], {}
    for b, en, _u in funcs:
        fo = off(b)
        if fo is None:
            continue
        out_edges, ind = set(), 0
        insns = list(md.disasm(data[fo:fo + (en - b)], b))
        for k, ins in enumerate(insns):
            m = ins.mnemonic
            if m == "call" or m.startswith("j"):
                if ins.op_str.startswith("0x"):
                    t = int(ins.op_str, 16)
                    if m == "call":
                        out_edges.add(t)
                        if t == TARGET:
                            nxt = [f"{x.mnemonic} {x.op_str}".strip() for x in insns[k + 1:k + 5]]
                            sites.append({"returnRva": ins.address + ins.size, "callRva": ins.address,
                                          "fragment": b, "booleanConsumer": "test eax, eax" in nxt,
                                          "next": nxt})
                    elif not (b <= t < en):
                        out_edges.add(t)
                elif m in ("call", "jmp"):
                    ind += 1
        edges[b], indirect[b] = out_edges, ind

    assert fn_of(ROOT) == ROOT, "0x8C5F0 is not a function start in this image"
    reach, parent, q = {ROOT}, {ROOT: None}, deque([ROOT])
    while q:
        fn = q.popleft()
        for frag in members.get(fn, []):
            for t in edges.get(frag, ()):
                g = fn_of(t)
                if t != TARGET and g is not None and g not in reach:
                    reach.add(g)
                    parent[g] = fn
                    q.append(g)

    def chain(fn):
        path_out = []
        while fn is not None:
            path_out.append(f"{fn:X}")
            fn = parent.get(fn)
        return " <- ".join(path_out)

    rows = []
    for s in sorted(sites, key=lambda r: r["returnRva"]):
        fn = owner[s["fragment"]]
        rows.append({"returnRva": f"{s['returnRva']:X}", "callRva": f"{s['callRva']:X}", "function": f"{fn:X}",
                     "inDispatcherScope": fn in reach, "directInDispatcher": fn == ROOT,
                     "callPath": chain(fn) if fn in reach else None,
                     "booleanConsumer": s["booleanConsumer"], "next": s["next"]})
    report = {
        "schema": "naval-e2610-call-scope/1",
        "image": "CrusaderDE.dll",
        "sha256": hashlib.sha256(data).hexdigest().upper(),
        "root": f"{ROOT:X}", "target": f"{TARGET:X}",
        "method": "pdata functions, direct CALL/JMP/Jcc rel32 call graph from 8C5F0 (E2610 not descended); "
                  "indirect transfers unresolved; boolean = TEST EAX,EAX within four instructions",
        "functions": len(members), "dispatcherScopeFunctions": len(reach),
        "unresolvedIndirectTransfersInScope": sum(indirect.get(fr, 0) for fn in reach for fr in members.get(fn, [])),
        "directCallSites": len(rows),
        "dispatcherDirect": [r["returnRva"] for r in rows if r["directInDispatcher"]],
        "dispatcherCallees": [r["returnRva"] for r in rows if r["inDispatcherScope"] and not r["directInDispatcher"]],
        "sites": rows,
    }
    with open(out, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(report, fh, indent=1)
        fh.write("\n")
    print(f"E2610 sites={len(rows)} dispatcherDirect={len(report['dispatcherDirect'])} "
          f"dispatcherCallees={len(report['dispatcherCallees'])} sha256={report['sha256']}")


if __name__ == "__main__":
    main()
