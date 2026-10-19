# N-14: legacy installer retirement (2026-10-19)

Source-only correction qualified by a controlled offline entry regression. No
plugin build, live game access, installation, rollback or native test occurred.

## Defect and correction

The old `runtime/install.ps1` loaded `common.ps1`, printed dirty working-tree
status, then could build and copy files without the shared install lock or ABI
gate. `runtime/README.md` warned against that route but its path table still
advertised it as the build/install command.

The replacement retains the existing `GamePath` and `DryRun` parameter names and
unconditionally refuses before loading helpers or accessing a game path, process,
compiler or destination. Its single actionable error points to the existing
committed-source route: `runtime/stage_from_commit.py`, the main project's
`tools/abi/install_abi_migration.py`, then `runtime/record_install.py`. The README
now describes that route consistently. The old implementation remains in Git;
this change adds no alternative installer and does not change `rollback.ps1` or
`common.ps1`.

N-14 remains open for the broader install/version/changelog policy. This script
retirement neither changes a plugin version nor deploys the pending source.

## Maintained regression and execution boundary

Run the test from this repository using PowerShell 7:

```powershell
pwsh -NoProfile -NonInteractive -File runtime/tests/test-legacy-install-retired.ps1
```

The test reads the installer as data. It validates the exact plain parameters and
root attribute, rejects executable root blocks, parsed requirements and traps,
and requires the exact initial error preference. For the old source it extracts
only that statement and its first exact `common.ps1` dot-source; for the new shim
it permits only that statement and the exact literal unconditional throw. It
reparses the extracted prefix before invocation. No original installer tail is
placed in the executable fixture.

The invoked prefix lives in a unique owned temporary directory. Its only helper
writes an owned marker and immediately throws. No actual naval `common.ps1` is
loaded; supplied game paths are nonexistent children of that same directory.
Cleanup removes only the fixture's three named files and its empty directory.

Two PowerShell test processes used the same maintained test against the frozen
old source and replacement. All four cases execute before the final assertion:

| Entry mode | Old prefix | Replacement shim |
|---|---|---|
| Default | Helper reached; RED | Refused before helper; PASS |
| `-DryRun` | Helper reached; RED | Refused before helper; PASS |
| Owned nonexistent `-GamePath` | Helper reached; RED | Refused before helper; PASS |
| Owned path plus `-DryRun` | Helper reached; RED | Refused before helper; PASS |

The old test process returned **1** at the intended retirement assertion after
all four observations. The replacement returned **0**, with four PASS cases and
empty stderr. This proves the frozen entry refusal boundary; it does not execute
or qualify the old unsafe tail, real helpers, guarded staging/install transaction,
rollback, Windows PowerShell 5.1, or gameplay.

## Provenance and closure

Baseline: committed `b5b289ddf9d2742a44a0097d82103a0d01f3d967`.
The selected original installer and README were clean in HEAD, index and working
tree. Foreign work remained untouched.

| Artifact | SHA-256 |
|---|---|
| Original installer (11,754 bytes) | `c9587c039277a7d3d0535f3e03240db8f56da31dc3fe5c80d544cc0528844c0a` |
| Replacement installer (1,026 bytes) | `4574246423074a04636700f60264c37593928607e64fd2a2de230abdba639a10` |
| Maintained test (5,254 bytes) | `aae76f25dd19c40be57c0217e7364b69eb3df029ce8648a7b75c59f9986b59ef` |
| Controlled-pair receipt | `68b660634961e05cef7832741c23b1c9b9ed324ce8bcd5f68e0303f64d2e27a0` |
| Independent result readback | `555e5f0c4a3043f845f4addfe474666ebaeb3e183bd4001ff657d4a94b79368b` |

The raw pair receipt and logs remain in the main repo's ignored
`_work/bc7-dds-20261012/dds-followups-20261018-1/backlog-20261019-1/naval-offline-audit-1/n14-retirement2/`.
The receipt pins the two commands, runtime/helper/source inputs, raw stdout and
stderr. All eleven held input tuples matched before and after execution. Both
owned jobs ended with zero active processes, and all job/process handles closed.
The pair took 1.424 seconds and recorded 99,116 bytes of evidence; maximum owned
job commit was 45,940,736 bytes, below the explicit 1 GiB/process and 2 GiB/job
caps (30 seconds/command, 90 seconds total, 16 MiB output ceiling).

The first unexecuted proposal is preserved separately. Independent safety review
identified trap/parsed-requirement rejection missing from its test validator;
the successor added those rejections before this sole controlled pair. No unsafe
test invocation or passing-test replay was used.
