# Naval movement integration — 2026-10-03

Status: candidate under native testing. Do not equate a path reaching its endpoint with complete movement integration. The 0.1.5 release is not accepted: author testing exposed a command/input defect that its fixture did not cover.

## Observed failure, not speculation

The author's October 3 log records a custom mouse-down voyage to `(419,379)` at tick 5480, followed by a native tribe order to `(0,0)` at tick 5482. The latter cancels the voyage. `ShipInput` consumed mouse-down but let the later mouse-up through. The native engine had never captured the press destination. Separately, native sea cursor resolution discards the coordinates because sea has no land-navigation component; land-only reachability therefore selects blocked feedback and refusal speech.

The previous fixture called `TroopSelection(rightDown: true)` without completing the release or supplying the coordinates to `DLL_RunTick`. Its cursor assertions called the sprite replacement hook with invented blocked/move frames. Those checks proved interception and sprite substitution, not native command correctness. Retain the old reports as historical evidence, with this limitation.

## Ownership of movement

1. The game's managed input code submits its actual mouse edges and map coordinates.
2. Native cursor resolution retains a valid map hit for an owned ship selection, including sea. It does not rewrite the shared terrain or land pathing grids.
3. During native move-input validation only, the navigation provider answers reachability using the same sea, hull and route constraints as execution.
4. The native dispatcher captures the press, consumes the release, queues the move and produces its normal acknowledgment and feedback.
5. For a ship-only tribe, the SE tribe hook explicitly selects native `0x118E00`, the engine's outside-land-component fallback. This retains waypoint/destination records and unit command initialization while avoiding land formation's hardcoded Catapult crew gate. This is necessary even when editor-painted sea retains stale land PCL data.
6. Registered ships receive sea paths through SE's unit-move event. Ordinary units receive their original implementation.
7. Native interpolation, facing and spatial registration advance the unit. A pre-step swept-hull guard enforces the ship's multi-tile occupancy.
8. Stop, retarget, arrival, queued waypoints and session recovery must each have explicit tests; preserving a native call alone does not establish correctness.

Removed from the candidate: gameplay mouse diversion, the custom whole-tribe sailing loop, and movement-cursor sprite swapping. Development hotkeys remain explicitly diagnostic and are not evidence of normal player commands. The native fallback's per-unit callback assigns clear individual berths and copies each berth to the native formation target fields (`+0x2D8/+0x2DA`), which the marker renderer reads.

## Audited implementation points

All RVAs refer to CrusaderDE.dll SHA-256 `FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2`. The startup guard also verifies hook prologues and SE unit layout. Changed or conflicting binaries must fail closed.

| Native point | Role |
|---|---|
| `0x879A0` DLL_TroopSelection | Stores mouse edges/selection; does not supply world-map coordinates. |
| `0x86680` DLL_RunTick | Receives map X/Y, resolves cursor, runs input dispatch, consumes simulation commands. |
| `0x459D0` | Cursor target resolver. Sea PCL 0 ordinarily becomes resolved tile 0. Ship extension preserves the actual hit at cursor offsets `+0x68/+0x6C/+0x70`; ships cannot target wall tops. |
| `0x8C5F0` | Original input dispatcher. Native press/release, default/classic controls and action modes remain here. The extension scopes movement validation and observes results. |
| `0xE2610` | Returns a land component toward a destination. Override only inside ship movement input, where callers use it as a boolean. **Never globally return 1**: pathfinding callers need an actual component ID. |
| `0x195E30` | Queues the native move and tests connectivity for native short/long/refusal speech categories 6/10/9. Called inside input scope. |
| `0x11B520` | Native tribe MoveHere, exposed by SE. Ordinary/mixed tribes retain this routine; ship-only tribes choose its native fallback below. |
| `0x118E00` | Existing PCL-zero fallback: stores tribe waypoints, initializes unit move commands and requests individual paths. |
| `0x196280` | Per-unit MoveHere, already exposed by SE; supply a sea route only for exact ship identities. |
| `0x1855A0` | Native step executor. Guard the whole swept hull before advancing. |
| `0x180230` | Spatial registration after movement, **too late** for collision prevention. |
| `0x1222A0` / `0x417A0` | Native destination-marker generation and overlay insertion. Moving units use GM107 frames 82–106 at their formation destination. The tribe hook mirrors the original `+0x78=16` initial pulse for a new move. No replacement marker graphic is drawn. |

The test observes native overlay records: cursor base `0x3A11DC0`, count at `+0x622248`, records at `+0x6206F0 + i*0x1C` (frame/file/tile offsets `+0/+4/+0x10`). Hover-only reachability is cached for at most 100 ms/four simulation ticks with the same selection and target; presses and releases always recompute against the current world.

## Native runs, including failures

These folders are beneath `runtime/test-output` and retain native, plugin and Unity logs.

| Run | Outcome |
|---|---|
| `20261003-155508` | Failed: native input resolved the correct destination, but original tribe formation never started uncrewed carriers. Led to explicit use of native `0x118E00`. |
| `20261003-160323` | Group voyages, accepted speech, retarget, Stop and invalid terrain passed. Failed an incorrect test expectation that a stock catapult must always show a blocked cursor on painted sea. Stale land PCL made the original engine accept that hover; the regression control now compares against the unmodified native result. |
| `20261003-161551` | Passed: complete modern/classic clicks, speech category 6, native destination overlay GM107/91, two group voyages with separate berths, retarget/Stop, land/river rejection, unchanged stock/mixed hover, zero ship engineers versus two for stock catapult, forced collision/obstacle removal. 1,181 hull checks; 23 waiting checks. **The result's old final sentence overstates UI/attack coverage; only stock/mixed hover baselines were checked.** That description was corrected afterward. |
| `20261003-162507` | Earlier movement tests passed again. Save/load test failed: the fixture's synthetic sea flags were rebuilt as land by native loading. Do not treat this run as a save/load pass. It exposed a fixture limitation hidden by movement-only tests. |
| `20261003-163136` | Failed before spawning: the attempted native sea painting did not paint the checked tile. The fixture now rejects synthetic-flag substitution and stages small paint-command batches across simulation ticks. This change is awaiting a run, not yet established as the fix. |

Run `161551` tested plugin SHA-256 `F5D31D9BAAA647B200BEC453882C6A24B008F6BFE3FBFF2AECBFD6C1AD817EB5`. Later candidates additionally exercise save/load, pause, game speed and Shift waypoints; use their own evidence and hash, not this earlier pass.

The currently installed candidate from `163136` is SHA-256 `7D09E806EFE03C9047E961FE666DAD55F080A38945C5BA8A8EC250FD91E83812`. Its engine input changes are unchanged from the input pass, but its new save restoration is **not accepted**. Subsequent source changes defer the restored progress timer's initialization to the first real simulation tick, limit marker observation to the explicit test mode, and batch the native painter. Installation/retest stopped safely because a normal user game opened at 16:35:50. Never replace that process or its files to continue testing.

### Save restoration contract

Native saves already contain the packed path, active tile interpolation and tribe waypoints. On load, reconstruct `ShipRecord.HasOrder` and destination from those fields instead of clearing the route. Preserve the native interpolation and let the full-hull execution guard validate each step. An invalid saved destination is stopped safely. Initialize stall timing on the first restored tick, not log tick zero. Validate with an actual save file inside the disposable test directory: save a moving ship, stop it, load, verify continued movement and arrival. Pausing must hold fine world coordinates, and increased game speed must still respect hull clearance.

## Scope still requiring evidence

Native mixed ship/land selection **hover** is unchanged; this is not proof of usable mixed-domain group orders. Coordinated mixed orders, indefinite patrol, long obstructed traffic/deadlock recovery and multiplayer are not accepted by the tests above. Transport and combat remain separate later milestones. This is movement integration work with explicit acceptance coverage, not a finished naval expansion.

The added native hooks currently live in the naval plugin and use SE's existing native detour dependencies. No replacement of the installed Script Extender or edits to the sibling Byzantine mod are required for this candidate. This is a prototype navigation extension, not a claimed upstream/general-purpose SE API. If validated, extract a reusable domain-provider interface with explicit target resolution, reachability, route and clearance contracts before other mods depend on it.

## Required evidence before calling movement complete

- Complete hover/press/hold/release on valid sea, including native target coordinates, accepted cursor, acknowledgment category and destination marker output.
- Invalid shore, river, disconnected water and insufficient channel width must agree across cursor, acknowledgment and actual route; no teleport or stale `(0,0)` order.
- Single ship and all three ship kinds; groups with distinct nonoverlapping berths.
- Modern and classic controls; repeated click; in-flight retarget; Stop; Shift queue/patrol; selection changes and mixed ship/land selections.
- Native swept collision, obstacle removal, map boundaries, pause/game speed, save/load and identity reuse.
- Ordinary catapults and land troops retain crew requirements, routing and feedback. Multiplayer remains unsupported and must not receive naval overrides.
- Deployment record pins the tested DLL hash. Report what passed, failed or remains unverified separately. Never leave an untested build labelled game-ready.

The test-only input injector runs at `EditorDirector.preDLLCallActions`, immediately before the real `DLL_RunTick`. Distinct tick phases provide hover, down, held, up and settling ticks. It uses no desktop input and requires the explicit batch-mode test flags. Native hover probes call the real resolver and dispatcher, not the sprite writer.
