# Naval movement integration — 2026-10-03

Status: **0.1.6 installed; native acceptance suite passed at 17:40 on October 3; author subsequently reports "All seems to work!"** Tested and installed DLL SHA-256: `9AE7CA4E3132B3DA5CF01311EF92155B67764E7059C2FDF555BF6F47231BDFC6`. Evidence: `runtime/test-output/20261003-173526/{result.txt,result.txt.trace,ByzantineNaval.log,LogOutput.log,Unity.log,installed.json,plugin.sha256}`. Movement is author-accepted; the report does not separately enumerate every automated case. Mixed-domain orders, indefinite patrol and heavy traffic remain outside accepted coverage below. Earlier candidates are superseded; do not treat their fixture passes as equivalent. Next work is [coastal docks, boarding and Fish](COASTAL_STRUCTURES_AND_FISH.md); it is not deployed.

## Observed failure, not speculation

The author's October 3 log records a custom mouse-down voyage to `(419,379)` at tick 5480, followed by a native tribe order to `(0,0)` at tick 5482. The latter cancels the voyage. `ShipInput` consumed mouse-down but let the later mouse-up through. The native engine had never captured the press destination. Separately, native sea cursor resolution discards the coordinates because sea has no land-navigation component; land-only reachability therefore selects blocked feedback and refusal speech.

The previous fixture called `TroopSelection(rightDown: true)` without completing the release or supplying the coordinates to `DLL_RunTick`. Its cursor assertions called the sprite replacement hook with invented blocked/move frames. Those checks proved interception and sprite substitution, not native command correctness. Retain the old reports as historical evidence, with this limitation.

**Second author failure, 16:47–16:48:** `runtime/test-output/20261003-author-1648/ByzantineNaval.log` records `seaReachable=True`, but native cursor `172/65`, error `-10`, and no dispatched move for newly placed Cog and Dromon. The first native connectivity override was insufficient. Both cursor validation (`0x8C5F0`, gated by selection query `0x196B20`) and acknowledgment (`0x195E30`, gated by `0x180B60`) additionally call ground-edge BFS `0xDB650` for siege carriers. Genuine sea has no ground edges. The synthetic-sea test had retained them and concealed this defect.

The extension now answers that second probe with the same sea-route result **only within owned ship movement input and only for the actual cursor destination**. Other calls retain the original BFS. A prologue check protects this additional hook. The fixture uses real, batched editor terrain painting and asserts that this second check executes. Never use synthetic sea flags as acceptance evidence for input, pathing or save/load.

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
| `0xDB650` | Secondary ground-edge BFS for siege selection, used by both cursor validation and speech. Supply sea reachability only in ship input scope for the current cursor destination. Keep all other callers native. |
| `0x182EE6` in `0x182B00` | Unit maintenance's land-PCL comparison/branch. A registered living ship on valid sea takes the existing valid-terrain branch. Otherwise the original CMP/JNE executes unchanged. This prevents the stock outside-land-navmesh despawn after a load rebuilds PCL. |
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
| `20261003-161551` | Fixture reported PASS for modern/classic input, speech, markers, movement and collision. **Invalid as real-sea acceptance:** synthetic flags retained native ground edges, hiding the second siege BFS. Also, the old final sentence overstates UI/attack coverage; only stock/mixed hover baselines were checked. Retained for diagnosis only. |
| `20261003-162507` | Earlier movement tests passed again. Save/load test failed: the fixture's synthetic sea flags were rebuilt as land by native loading. Do not treat this run as a save/load pass. It exposed a fixture limitation hidden by movement-only tests. |
| `20261003-163136` | Failed before spawning: the attempted native sea painting did not paint the checked tile. The native command ring has 500 slots; thousands of paint commands in one locked tick overflowed it. Replaced by small batches across ticks. |
| `20261003-165210` | Real native sea painting succeeded. All three ships completed modern and classic group voyages; accepted speech, GM107 markers and hull separation passed. A subsequent near-map-edge target was correctly rejected: the later terrain dump found `MapBorder`/`RealityEdge` beneath its hull. The fixture destination moved inward; no gameplay clearance was relaxed. This run stopped before single-ship, collision, save/load and queue tests. |
| `20261003-170040` | Single-ship feedback, group voyages, retarget, Stop, swept collision and obstacle-removal resume passed on native-painted sea. Save/load restored the voyage and pause worked, but native invalid-land-PCL maintenance subsequently despawned ships. This is a real gameplay defect; see the new terrain-domain branch above. |
| `20261003-171455` | Loaded voyage continued, but timed out at step 29/31 amid concurrent rendering load. **Superseded:** the following run also exposed a flag-preservation defect in this candidate's context-hook wrapper. Survival alone is not acceptance. |
| `20261003-172555` | Saved voyage arrived but the mandatory terrain-domain hook counter was zero. Rejected. Inspection of the bundled RedBird `ContextAssemblyGenerator` showed stack SUB before flags capture and stack ADD after flags restore, corrupting the flags at a conditional-branch hook. Replaced with an explicit ABI-preserving inline wrapper; do not ship or accept this candidate. |
| `20261003-173526` | **PASS.** Real native-painted sea; all three ship kinds; full modern/classic input; accepted speech; native GM107 marker; separate group berths; detour; retarget/Stop; land/river/shore rejection; single-newest-ship hover; swept collision and obstacle removal; native save/load with PCL-zero ship validation exercised; anchored and moving ships survive; ordinary sea catapult still removed while land control survives; pause/speed; two Shift waypoints visited in order. 1,479 hull checks and 22 collision waits. Runner exited 0; exact installed hash rechecked afterward. |

Run `161551` tested plugin SHA-256 `F5D31D9BAAA647B200BEC453882C6A24B008F6BFE3FBFF2AECBFD6C1AD817EB5`. Later candidates additionally exercise save/load, pause, game speed and Shift waypoints; use their own evidence and hash, not this earlier pass.

The author-tested `163136` candidate was SHA-256 `7D09E806EFE03C9047E961FE666DAD55F080A38945C5BA8A8EC250FD91E83812`; it failed on genuine sea and is superseded. Run `165210` used SHA-256 `67C272E802FC3D6EF0866F55F463B3887E8C8F7E0E77BC524207E36DEAED3CA7`. Current deployment is pinned in `runtime/installed.json`; a newer hash is not accepted just because an earlier fixture passed.

### Save restoration contract

Native saves already contain the packed path, active tile interpolation and tribe waypoints. On load, reconstruct `ShipRecord.HasOrder` and destination from those fields instead of clearing the route. Preserve the native interpolation and let the full-hull execution guard validate each step. An invalid saved destination is stopped safely. Initialize stall timing on the first restored tick, not log tick zero. Validate with an actual save file inside the disposable test directory: save a moving ship, stop it, load, verify continued movement and arrival. Pausing must hold fine world coordinates, and increased game speed must still respect hull clearance.

Loading also rebuilds the native PCL grid. Editor painting can leave stale land PCL even after updating the ground-edge grid; a real load exposes both assumptions. In `0x182B00`, land-PCL zero increments the unit's invalid-terrain counter (`+0x462`) every 16 ticks once the unit is older than 1,000 ticks. After 14 checks it selects despawn state 110. The hook at `0x182EE6` asks a sea-domain predicate using the native manager in RBX and unit ID in EDX. For an exact registered living ship currently on clear sea, it jumps to the existing valid-terrain continuation at `0x183089`; all other units execute the displaced original CMP/JNE. No shared terrain, PCL, unit identity, combat/death state or movement mode is changed. Unregistered catapults and multiplayer retain the original behavior. The fixture includes an unregistered catapult on sea that must still be removed, alongside a stock catapult on land that must survive and sailing/anchored ships that must survive. A counter must prove the ship exception actually encountered PCL zero.

**Inline-hook ABI:** preserve RFLAGS before any stack arithmetic, the seven volatile integer registers, and XMM0–5. Align the call stack to 16 bytes and reserve Windows shadow space. Restore the saved stack pointer and registers, then RFLAGS last. Nonvolatile registers follow the Windows x64 delegate ABI. The bundled RedBird context helper cannot be used to edit live comparison flags here: its stack SUB/ADD overwrite them. No shared RedBird/SE DLL is modified. The original comparison is re-executed on the native path, and the stock-unit cleanup assertion guards against an accidental global bypass.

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
