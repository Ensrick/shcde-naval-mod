# N-04b: keep registry mutations consistent with validated saves

2026-10-19. **Source correction committed; not installed. N-04 remains open.**
This follows the separate [load correction](N04_LOAD_IDENTITY_2026-10-19.md)
committed as `04b685708b1e318f460895bb8b9d050f80fe9707`. Its Load code is unchanged.
Installed 0.2.8 and the source 0.2.10 version are unchanged; this is not a release.

## Correction

The registry's mutation methods could create saved states that its validated
loader rejects. `AddPassenger` accepted ship IDs, nonpositive IDs and records
from another registry or an earlier load. `Add` could register an existing
passenger as a ship. `RemovePassenger` removed the reverse index before checking
the supplied record, so even a false return could damage another ship's mapping.

[`ShipRegistry`](../../runtime/src/ShipRegistry.cs) now checks current record
reference identity under its existing gate, positive passenger IDs and exclusive
ship/passenger roles. A ship-role conflict returns null from `Add`; existing
invalid-argument exceptions remain. Every failed removal returns before changing
either list or index and requires both current record identity and matching
passenger owner. A small private `OwnsRecord` helper is used only under the gate.

[`TagShip`](../../runtime/src/ShipController.cs) logs the null role conflict and
returns before `ApplyShipFields` or its success message. Its existing nullable
failure contract is preserved. This does not make every mutable record, caller,
capacity/ownership policy or native passenger operation safe.

## Actual checks and scope

The existing [maintained registry suite](../../runtime/tests/ShipRegistryTests.cs)
evaluates and prints all 17 new controls before calling the first assertion.
The baseline and candidate execute identical test bytes against actual registry
sources exported from 04b6857. The old run therefore exercises every wrong/stale
record and failed-operation case even though its first assertion later throws.

| Actual source | New mutation controls | Maintained suite result |
|---|---|---|
|04b baseline with new tests|14 guard/atomicity failures; duplicate-passenger, nonmember-removal and valid-roundtrip controls pass|Expected regression exception, raw Windows exit 3762504530|
|Corrected registry|All 17 controls pass|32,050 assertions PASS, exit 0|

The controls cover self/other-ship IDs, zero/negative IDs, null/foreign/stale/
removed records, duplicate boarding, passenger-to-ship retagging, wrong-owner
removal, missing forward membership, successful boarding/unboarding, repeated
removal, Add idempotence and valid save roundtrip. Rejection compares serialized
forward state, reverse membership and the supplied record list. The previously
committed Load controls pass in both runs. No standalone unchanged test was
replayed. Both BCL compilers exit 0 with 196 held Csc inputs each, identical
capture/actual argument vectors, and all 8 owned jobs closed. The pair takes
12.680 seconds and peaks at127,012,864 bytes of owned job commit.

The BCL project does not compile or execute `ShipController`. One separate
production Release compile covers the exact changed `TagShip` source using
SDK 9.0.311, installed SE 2.14.2 hash 577f9aab, the installed net481 reference pack,
an explicit empty package-source configuration and existing cached tools.
The committed 39-source export has only the Registry/Controller overlays;
all 19 explicit installed references and both embedded PNGs match their pins.
The actual compiler has177 held Csc inputs, equal capture/actual arguments,
exit 0 and no detected warnings. Its 3 prepare/capture/build jobs close cleanly
(phase execution total3.739s; peak162,553,856 bytes). The earlier
relative-resource collector refusal and continuation-directory bookkeeping stop
are preserved separately; both occurred before the single real compiler.

The emitted DLL is
`976946f196f0ed34ebbe6b2cbe4785cada35e34a27d7c27ad623a17f1312aa03`.
Cecil metadata-only readback confirms 20 emitted AssemblyRefs, including
`SHCDESE, Version=2.14.2.0`, the two Fish Market resources and all five changed/
helper methods. The candidate assembly is never loaded or invoked. The compiler
artifact retains version 0.2.10.0 and is nondeployable qualification output.

Evidence pins: BCL result`12dcde8b31b5a44f50f7d958f6c427f55c9269f163825bf40c96ef4472e2798f`;
production result`0ec84b3ee0e296fcd7689f4e502c037859ba405e16044836f93046e03194676e`;
emitted metadata`093cebec68c3b5d7c7aa8572865ad0e65a6edbb1da6fae2c4433b37cc53db6ac`.
Independent source/log review`8d606243faf923326d0b9209c6da39db08afe9485cdedf8edbdc9d0a0ddd589f`
and production metadata addendum
`e8e781d7a70ff62e314adaca19e376a255e0cd9781c0aacf1262d9b88ee3e203`
found no finite blocker. These are offline source/compile observations, not an
ABI/coexistence or runtime activation verdict.

## Caller and remaining boundaries

FishingController checks TagShip's null before assigning Boat; ShipPlacement
discards the result and ends after an earlier native creation. Native fixtures
either assert nonnull or, in HeadlessFishing, record FAIL from the enclosing
catch. An optional explicit Require diagnostic is not part of this change.
No foreign ShipPlacement edit or spawn rollback redesign is included.

Board already gates its native writes on AddPassenger success. Removal callers
normally use Snapshot/TryGet provenance, but ignore refusal; unload/loss paths
perform native operations around removal. Stale callbacks, native ordering,
passenger spatial detach/attach, sinking, save events, shore/capacity/ownership,
cleanup and author acceptance remain open. Experimental boarding stays disabled
by default. Any future deployment needs a coherent new runtime version,
committed build, current dependency/cohort/ABI/native gates and guarded install.
No game, installation or desktop operation occurred.
