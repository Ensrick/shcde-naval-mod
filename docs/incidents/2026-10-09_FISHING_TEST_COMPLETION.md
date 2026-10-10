# Fishing test completed, then its launcher timed out

On 2026-10-09, the guarded installer put ByzantineNaval 0.2.6 into the shared
game from source commit `e577c06f925349e35859f2ef261cbbe72a7fcc5d`.
The installed DLL hash is `4518DD40DB10424C7696CAADB481E03A2791DEDEC45EF9B609DB0C2395D76164`;
`runtime/installed.json` records all 20 preserved/installed files. The
whole-install ABI check passed: 25 assemblies, five existing warnings.
The game was not opened on the desktop.

The windowless `fishing` test's native fixture wrote a complete **PASS** for
paid coastal construction, two Fish deliveries, and native save/load, with
Meat unchanged. Its read-only capacity probe found the new native Granary's
`r_MaxGoodStackAmount` was **zero**. That field cannot define Fish capacity;
the provisional Fish-only ceiling remains 100, with no native food capacity
integration. The [result](../evidence/fish-0.2.6-native-20261009/result.txt)
and [trace](../evidence/fish-0.2.6-native-20261009/trace.txt) are copied from
the ignored run folder. They do not verify the panel layout or visible worker
sprites; those need the author's in-game review.

The launcher returned exit code 1 because Unity did not exit after the fixture
wrote PASS and called `Application.Quit()`. It reached its 400-second timeout
and then stopped **only its own hidden process**. Production Fish logic had
already completed successfully. The raw Unity/plugin logs and install receipt
remain in the ignored `runtime/test-output/20261009-200949/` and
`runtime/test-output/fish-stage-20261009-e577c06/` folders on this host.

`runtime/test-headless.ps1` now accepts a complete PASS/FAIL result while
continuing to reject a visible window and stopping any remaining owned
process in `finally`. `runtime/tests/test-headless-result.ps1` verifies that
missing, partial, complete and malformed result files are handled correctly.
This runner fix passed its focused test and syntax check, but the full native
voyage has **not** been rerun with the corrected launcher. The installed DLL
is unchanged by the runner fix.
