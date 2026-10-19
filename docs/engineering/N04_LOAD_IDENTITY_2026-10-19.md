# N-04: reject ship/passenger identity collisions while loading

2026-10-19. **Source correction PROPOSED; not installed. N-04 remains open.**
This correction validates the version-1 ship manifest at its existing load
boundary. It does not establish safe boarding, native spatial registration or
global validity of the registry's mutation methods.

The audited source baseline is `ff49fd6e89e75edb5e3d3e4070c276966c918562`.
The installed plugin remains 0.2.8 from
`1af3f118447c7ae340d234c675949f78b2c6d7a9`; its DLL is
`a8cde536cf27a16ab5069377c603e3226cf35830236b93abebe61130e12b5673`.
The installed source's registry and controller match the audited baseline after
newline normalization. No runtime version, live file or installation receipt
was changed for this source correction.

## Defect and correction

[`ShipRegistry.Load`](../../runtime/src/ShipRegistry.cs) checked passenger IDs
against ships whose records had already been read. It accepted both of these
malformed manifests:

- Ship 100 lists passenger 100 (itself).
- Ship 100 lists passenger 200, followed by ship 200's own record.

The reverse record order was already rejected. A successfully loaded manifest
reaches `ShipController.Reapply`, which applies passenger visibility and
position fields to each manifest entry. The two accepted cases could therefore
give a ship passenger treatment. This is an offline reproduction from malformed
save bytes, not an observed author-session failure.

The correction adds exactly two load checks: a ship header cannot reuse an ID
already recorded as a passenger, and a passenger cannot equal the current ship
ID. Existing duplicate-ship/passenger checks and the temporary-dictionaries
validation-before-publication boundary remain. Rejection leaves the preceding
live registry unchanged. `Add`, `AddPassenger` and `RemovePassenger` are outside
this correction and require their own invariant/caller audit.

## Actual maintained regression

[`ShipRegistryTests`](../../runtime/tests/ShipRegistryTests.cs) is invoked by the
existing [`NavalOfflineTests`](../../runtime/tests/NavalOfflineTests.csproj).
The project compiles the actual `ShipRegistry` and `ShipCatalog` sources. Tests
independently construct the version-1 payload, call the actual `Load`, and compare
the previous registry's serialized state after rejection. No registry emulator,
native library, Unity process or new native test double is used.

| Actual source | Self passenger | Future ship passenger | Earlier ship passenger | Duplicate passenger/ship | Full suite |
|---|---|---|---|---|---|
| Baseline, with the new regression | Accepted; old registry replaced | Accepted; old registry replaced | Rejected atomically | Rejected atomically | Expected regression exception, raw Windows exit 3762504530 |
| Corrected load source, same regression | Rejected atomically | Rejected atomically | Rejected atomically | Rejected atomically | 32,033 assertions PASS, exit 0 |

Valid distinct ship/passenger IDs still load and roundtrip. Additional controls
verify that transient sailing and pending-boarder bookkeeping is excluded from
`Save` and reset by `Load`; these meaningful controls also allow the isolated
production source to compile with warnings treated as errors without suppressing
CS0649. Existing fishing, paid shipyard, owner, pathfinding, hull and movement
checks complete in the passing suite.

Both actual compiler calls exited 0 using SDK 9.0.311, the existing empty-source
NuGet configuration and cached framework. Each compiler's 196 captured Csc
source/reference/analyzer inputs were held and stayed unchanged, and its actual
argument vector matched the prior capture. The two source exports differ only
in the production load guards; their test additions are identical. Existing
offline enum sources came from the declared sibling Script Extender checkout
`f8d51730fcb54b25af43d3c9348d57db058e077f`; no SE assembly/native ABI is qualified
by these source enum inputs.

Eight owned phases closed with zero remaining job processes and successful
handle closure, in 12.575 seconds. Peak owned job commit was 126,533,632 bytes.
Private output was approximately 2.5 MB. The private initial wrapper stops and
the initial isolated-field warning failure remain preserved; none is counted
as a passing runtime test. Root reviewed the exact two production guards and
maintained test diff before source admission preparation.

Reproduce the maintained suite with the declared sibling enum sources present:

```powershell
dotnet run --project runtime/tests/NavalOfflineTests.csproj -c Release
```

The sealed private result is SHA-256
`80d7d45d7803d91fdf119accc5175ceb2e76a9600a8452c10a17d8647de68be7`;
the private handoff is
`626ae83abf4b41c15ff50da7f457614b47d64743d3e66845383b1b8d17065902`.
The source diff is
`4044e8de0e1388f9397f933fb2d4c430c5b9390493fb7c601f8715cd9bb82f34`.
These evidence pins describe the private source-controlled fixture pair, not a
runtime release or current whole-plugin reproducibility claim.

## Remaining gates

N-04 still requires native passenger detach/attach and spatial-list correctness,
shore and capacity validation, cancellation/death/ownership recovery, actual
save-event lifecycle integration and author acceptance. A future runtime release
also needs a new coherent version/changelog, committed-source build, current
dependency/cohort/ABI/native gates and guarded installation. This source-only
change does not alter accepted sailing, enable experimental boarding, fix all
registry mutators or authorize a game launch.
