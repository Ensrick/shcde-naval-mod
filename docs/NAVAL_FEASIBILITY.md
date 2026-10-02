# Naval mod feasibility (native side)

> **Later validation, 2026-10-02:** [0.1.3 movement verification](MOVEMENT_0.1.3.md) supersedes the movement-proof status below. Critical correction: `+0x29C` is a **WORD**, not a DWORD. `+0x29E` is the tile occupant link. The two must not be cleared together, even though SE's current struct groups them as a uint. Transport remains incomplete.

> **2026-10-02 audit:** Read [NAVAL_IMPLEMENTATION_PLAN.md](NAVAL_IMPLEMENTATION_PLAN.md) first. The native movement route below is a research hypothesis supported by decompilation, not a verified working ship. The installed prototype still needs a movement proof. In particular, the early claim that three passenger fields suffice is incomplete: correct spatial unlink/relink and lifecycle handling are required. Sea-only sailing supersedes this document's optional river support. Historical findings are retained below for reference.

Research only, 2026-09-27. No game launch, no installs. Every RVA is for `CrusaderDE.dll`
SHA-256 `FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2` (3,451,392 bytes,
2026-08-24, the installed file; MD5 matches the Ghidra project `C:\Tools\ghidra_projects\shcde.gpr`).
Image base `0x180000000`. Unit record = `unitMgr(RVA 0x67E8400) + 0x65C + id*0x490`; field offsets below
are struct offsets (SE `GameUnit`), manager-relative = +0x65C. Tile manager = RVA `0x405EDB0`
(`LogicGrid` at +0x898400). Sources: SE 2.10.4 `shcde-script-extender/src`, Serpens66 native baseline
(`ranger-sprite-prototype/vendor/runtime-research/Serpens66/_inspect/CrusaderDE-Native-Baseline`,
`exports/decompiled-functions.c`), AOB re-resolution of the SE signatures on the installed DLL
(`scratchpad/aob_scan.py`). Anything not read in the decompile or the SE source is marked [unverified].

**Verdict: feasible.** Sea is impassable for every unit type in one shared grid, so a ship cannot be
made by extending a native per-type passability mask. It can be made by (1) planning water paths in the
plugin, (2) writing the plan into the carrier unit's native packed path buffer, and (3) setting one
per-unit field (`+0x90`) that makes the native step executor skip its edge validators. The executor
runs from the unit loop, not from the unit's state machine, so the carrier's own AI never has to
cooperate. Boarding has no native container; a plugin registry plus three native fields covers it.

## 1. Water and passability

### 1.1 Tile representation (`GameTileManagerAPI`, `Interop/Enums/TileProperty.cs`)

| Water kind | `TilePropertyFlag` bit (LogicGrid, Int32 per tile) | Visual (`TileType`, Logic2 byte) | Editor mapper (`eMappers`, brush `0x6FE90`) |
|---|---|---|---|
| Sea / ocean | `Sea = 1<<0` | any | `MAPPER_SEA=4` -> flag `1` (mapper switch `0x93750`) |
| River | `River = 1<<20` | `BeachOrWaves 0x20` optional | `MAPPER_RIVER=14` -> `0x100000` |
| Ford (wadeable river) | `River | Ford(1<<21)` | | `MAPPER_FORD=15` -> `0x200000` |
| Marsh | `IsLand | IsSwamp(1<<29)` | | `MAPPER_MARSH=17` -> `0x20000000` |
| Moat (dug) | `IsLand | IsMoat(1<<30)`; planned `PlannedMoat(1<<14)` | | moat tools |
| Beach / shallows | no logic bit found; `MAPPER_BEACH=8` sets Logic2 `0x20` (waves) only; `MAPPER_SHALLOWS=9` [unverified, not in the switch dump] | `BeachOrWaves 0x20` | |

Grids of interest (`GameTileManagerView` offsets from the tile manager): `LogicGrid 0x898400` (flags),
`Logic2Grid 0x9D2500`, `HeightGrid 0xD7E5A0`, `StructureGrid 0xB0BCA0` (building id),
`TileUnitIdGrid 0xBF6C00` (head of a per-tile unit chain, next links at RVA `0x930760`), `PathConnectionGrid
0x108D8E0` (PCL = region label, UInt16), `PathEdgeMaskGrid 0x112A320` (8 direction bits per tile).
TileId = `x + MapRowLookupTable[3*y]`; neighbour deltas `tileMgr+0 [dir + y*8]`. Direction bits
(`RVA 0x312620`) = `1<<dir`, dir 0..7 = N,NE,E,SE,S,SW,W,NW (`PackedPathDirection`).

### 1.2 How walkability is decided (verified in decompile)

- **Edge rule, one grid for all types.** `c_game_update_pathfinding_for_tile_and_neighbors3x3`
  (RVA `0xD90D0`) calls the per-tile builder `0xD86F0` for a tile and its 8 neighbours and writes
  `PathEdgeMaskGrid[tile]`. A tile gets no edges at all when its flags hit mask **`0x4A5014B1`** =
  `Sea | RealityEdge | MapBorder | ImpassableEdge | IsBuilding | IsTree(unless vegetation passable) | River |
  CrenelatedHigh | IsHops | IsFarmFence | IsMoat`, or `IsBuilding|GoodsyardRelated`. `Ford` (bit 21) is
  checked first and exempts a River tile. `IsSwamp` is not in the mask (passable, slowed by `0x19B260`).
  Neighbour edges also need height difference <= 16 (`HeightGrid`) and the same mask.
- **Region labels.** `c_game_pathfinding_rebuild` (`0xE49D0`) flood-fills PCL ids over the edge grid;
  sea tiles stay PCL 0. Move orders (`c_game_unit_issueorder_movehere`, `0x196280`) resolve source and
  target PCL, route regions via `c_game_pathfinding_find_next_component_toward_destinaton` (`0xE2610`),
  pick a connection (`0xDF720`), then build the tile path with `0xF4930` (reads the edge grid at 10
  hot-path sites, see Serpens66 `EnemyGatePathfindingTest/PROJECT_FINDINGS.md`). A sea target fails in
  `0xE2610` and `0x196280` returns 0. Only `RealityEdge|MapBorder` (`& 0x30`) is rejected up front.
- **Per-step validation** in the step executor `0x1855A0` (below): `0xDCE60` then
  `c_game_unit_validate_next_tile_surface_for_type` (`0xDCD60`).

### 1.3 Per-unit-type levers that exist natively (none reach water)

| Lever | Where | Effect |
|---|---|---|
| `PathfindingProfile` table, one Int32 per `eChimps` | RVA `0x322540` (SE `GetUnitTypePathfindingProfiles`) | 0 = Large: cannot target or step `IsWall|IsElevated` tiles (`0x196280`, `0xDCD60`). Catapult, Trebuchet, Knight, Arab horseman, Arab ballista = 0. |
| Connection-class table, 6 rows x 89 Int32 | RVA `0x32BDB0` (SE `SetUnitTypeCanUsePathConnectionClass`) | class 1 ladder (archers only), class 2 (horse archer only), 3-6 gatehouses (all). |
| `0xDCD60` switch on type | types 0x1C,0x1D,0x27,0x28,0x3A,0x3B,0x3C,0x4A,0x4D,0x4E,0x53 | rejects a next tile with `IsWall|IsElevated` (writes `+0x3F0 = 5`). SE `SetUnitTypeNextTileSurfaceValidationBypass` only bypasses this. |
| Terrain speed `0x19B260` | reads `IsSwamp`, `Ford` | slows units, nothing for Sea. |

**Answer to Q1:** there is no per-type passability mask to extend. Sea is blocked at the shared edge grid
(mask `0x4A5014B1`) before any type-specific code runs. Making sea passable in that grid would let every
land unit path over water, so a ship needs its own planner.

### 1.4 The per-unit escape hatch (verified, never used by vanilla)

The step executor `0x1855A0(unitMgr, unitId, stepBudget, dryRun)`:

- Is called only from the unit loop `0x182B00` (2 sites), gated by `+0x29A == 0` and a speed timer
  (`tick(+0x350) - marker(+0x34C) > pathDelay(+0xF0) + speed(+0x346) + bonus(+0x2BA)`). It is **not**
  called by the per-type state machines (`0x321CB0[type]` dispatch, guarded only by `alive != 4`).
- Returns early when `+0x29C != 0` (movement frozen) or path state `+0xF2` is not 2 or 4.
- Per new tile: reads the next nibble from the packed plan
  (`unitMgr + 0xB4FE78 + id*1000`, `r_CurrentPathPlanIndex +0xF6`, `r_PathPlanLength +0xF8`), and
  **if `*(Int16*)(+0x90) != 1` runs `0xDCE60(ctx, id, tileId, y, dir, +0x90, +0x36C)` and `0xDCD60`;
  if `+0x90 == 1` it commits the step without any validation.**
- `0xDCE60` semantics by its `mode` (= `+0x90`): `0` = the edge-grid check (either tile's direction bit)
  plus gatehouse wait plus assassin wall-climb; `1` = only `Sea` and `RealityEdge|MapBorder` block;
  `>= 2` = returns 1 unconditionally. `+0x36C` is the "plan uses moat tiles" flag set by `0x196280`.
- `+0x90` is written natively only into manager slot 0 (`unitMgr+0x6EC = unitMgr+0x138C`,
  line 8116 of the decompile); the type initialiser `0x19A240` never sets it, so it is 0 for every live unit.
  SE exposes it as `GameUnit.N00000573` (byte at 0x90; the engine reads 16 bits, keep 0x91 = 0).

So a ship = carrier unit with `+0x90 = 2` (edge check off, wall/elevation check kept) or `1` (all off),
plus a plan we write. The native executor then snaps world position, facing (`0x186AD0`), tile commit
(`0x180230` -> `0x1802A0` writes `TileUnitIdGrid` and the per-tile chain, bumps `+0xF0` delay on
crowded tiles), and rendering offsets (`0x18BE50/0x18BC00`). This path is the same code every walking
unit uses; only the validators are skipped.

## 2. Carrier unit

Per-type tables read from the DLL (`0x19A240` copies them into the record): GM = sprite file
(`0x321F80`, -> `r_GameMaterialIndex +0x08`), HP (`0x322820`, x3/4 by difficulty), speed tier
(`0x3230C0`, lower = faster, -> `+0x346/+0x348`), profile (`0x322540`).

| Type (`eChimps`) | GM | HP | speed | profile | Crew | Native move order handling | Ranged | Notes |
|---|---|---|---|---|---|---|---|---|
| 39 CATAPULT | 62 | 10000 | 6 | Large | 2 engineers (`+0x3B0` count, ids `+0x310..`, globals `+0x318..`) | Unmanned FSM (`0x1520D0`) parks in state 6 and returns each tick; `command=3` never consumed | rocks (`r_StoneAmmoLeft +0x35E` = 40/20) vs units and buildings | Best bombardment ship. Editor tool 0x119 (281). |
| 77 ARAB_BALLISTA | 197 | 10000 | 5 | Large | 2 engineers | same crew gate in FSM `0x171C50` [assumed from Serpens66 crew analysis] | bolts vs units | Editor tool 0x165 (357). |
| 74 ARAB_HORSEMAN | 199 | 10000 | 1 | Large | none | FSM `0x16E440` consumes orders itself, auto-engages and chases | arrows | No crew hassle, but its AI fights the planner. |
| 58 SIEGE_TOWER / 59 RAM | 124/123 | 240000/150000 | 3 | Large | engineers | crew-gated | none | Huge HP pool; no attack. |
| 61 BALLISTA / 41 MANGONEL | 120/83 | 10000 | 1 | Default/Large | tower-mounted (`spawn_ex` marks the building slot) | not mobile | | Rejected. |
| animals 48/49 crow, seagull | 17 | 2500 | 1 | Default | | not selectable | | Rejected. |

**Recommendation: CATAPULT (39) for milestone 1.** Its unmanned state machine is inert (state 6, 16-tick
throttled search that, for human owners, only accepts engineers explicitly ordered onto it: command
`0x10` with target = this unit, `0x1520D0` crew loop), it is selectable, attackable, has HP and 8 facings
(`r_Direction +0x50`). Because the tribe dispatcher (`0x11E960`, MoveHere = `case 3`) only stamps
`+0x398 = 3` on members with `alive == 2 && +0x29C == 0` and leaves the move to the FSM, the ship's move
must be issued by the plugin (section 6, H3); that is true for every crewed carrier, so the crew gate
costs nothing. Later, boarded engineers can be written into the crew slots to turn the native firing
state machine on (section 4). ARAB_BALLISTA is the drop-in alternative with the same plumbing.

Movement restriction to water: no native hook is needed. The plugin plans only over tiles whose flags
have `Sea` or `River` set (optionally `Ford`, `IsMoat`), keyed by our tagged global ids (`r_GlobalId
+0x94`, assigned from the counter at RVA `0x3665F84` in `spawn_ex 0x17FEF0`). Land units never receive
such a plan; the ship never receives a native plan because `0x196280` is intercepted for tagged ids and
its `+0x90` is the only unit with validation off.

## 3. Boarding

### 3.1 Native "inside another entity" state that exists

| Concept | Native state | Evidence |
|---|---|---|
| Engineers manning an engine | engine record holds crew ids/globals `+0x310..+0x324`, count `+0x3B0`; engineers keep `alive=2`, type 0x1E, packed state `0x00070005`; they are hidden by the engine's draw, not by a flag | Serpens66 `EngineerSiegeFixTest/INVESTIGATION.md` live trace; `0x1520D0` |
| "Unavailable" unit | `+0x29C != 0` (SE `N0000019A`): skipped by the target search list scan `0x18E9A0` (candidate loop tests `+0x29C == 0` and global id), by the crew search, by the dispatcher (`case 3`), and freezes `0x1855A0`. Set to 1 by 27 sites (e.g. `0x80770` chore `0x7E0`, `0xC70B0` building entry from the stepper, `0x12B980`, `0x166FE0`), never cleared explicitly (record is reinitialised on spawn). | decompile grep |
| Suspended unit | `alive == 4` (SE `AliveState.Unknown`): unit loop skips its FSM dispatch; the archer FSM `0x13F540` sets it after a fade-out (`+0x32A` transparency, `+0x2C4` counter, `+0x36E != 0`), and the building update `0xF82B0` restores `alive = 2` for tribe members (`0x119F90` lookup) of a building. Trigger unknown [unverified]; looks like troops entering a building/keep. | decompile |
| Invisible | `r_IsInvisible +0x64`: 1 = no draw entry (draw pass `0x41D60`), not read by target scans | Ranger `STEALTH_NATIVE_AUDIT.md` |
| Ladder / tunnel / gatehouse | `PathConnectionRecord.r_RegisteredUnitIds[50]`, classes 1,3,4; tunnellers via `TribeAICommand.BuildTunnel=21` | SE `GamePathingManagerAPI` |
| Monks, siege tent | ordinary unit types (37, 50) with their own FSMs; the tent stores a pending engine type (`0x158690`) | Serpens66 |

There is no generic container, no passenger field, and no per-building garrison list for troops.

### 3.2 Proposed mechanism: plugin registry + three native fields

Registry: `shipGlobalId -> { kind, capacity, passengerGlobalIds[] }`, keyed by `r_GlobalId` (stable across
save/load and slot reuse; Byzantine `UnitIdentities.cs` pattern).

Board (troop ordered onto the ship's tile or a Board button; ship must be adjacent to a land tile the troop
stands on): for each passenger

1. `GameUnitManagerAPI.SetIsInvisible(id, true)` (`+0x64 = 1`, no draw entry).
2. Write `+0x29C = 1` (no targeting, no orders, movement frozen) and clear the plan (`ClearUnitPathPlan`,
   `+0xF2 = 0`, `r_AIState +0x2BC = 0`).
3. `SetSelectable(id, false)` (SE `DLL_TroopSelection` filter) and `SetTileUnitId(oldTile, 0)` if the
   grid head pointed at it (chain repair through `0x180230` is not exposed; for M1 accept a stale chain
   entry, it self-heals on the next tile commit) [chain behaviour unverified].
4. Park: `SetCurrentLocalTilePosition(id, shipTile)` each tick the ship moves (writes current/target/
   next/previous tile and world fields, not the grid). Passengers keep `alive = 2` so their record, HP and
   owner stay valid and save normally.

Unload (ship adjacent to land, "Unload" button or move order onto land): reverse the fields, place each
passenger on the nearest unoccupied land tile (`GetNearestUnoccupiedTile`), then `MoveToTile` them there.
Ship death (`OnUnitKilledBy*`, `OnUnitDelete` Post): passengers die (`KillUnit`) or swim to shore
(design choice).

Alternative for the FSM: `alive = 4` instead of `+0x29C` would also stop the FSM, but then `0xF82B0`-style
wake logic and every `alive == 2` scan (89 sites) treat the unit as absent; keep `alive = 2` for M1.

Native state that must stay consistent: position fields (`+0xB2/+0xB4` world, `+0xC0/+0xC2` tile,
`+0xD0` tile id), `TileUnitIdGrid`, selection (`DLL_TroopSelection` filter, `r_UnitSelected +0xAE`),
AI targeting (`+0x29C`), draw (`+0x64`), path (`+0xF2/+0xF6/+0xF8`). SE APIs: `GameUnitManagerAPI`
(`TryGetUnitById`, `SetIsInvisible`, `SetSelectable`, `SetCurrentLocalTilePosition`, `MoveToTile`,
`GetGlobalId`, `GetByGlobalId`, `KillUnit`), `GameTileManagerAPI` (`GetTilePropertyFlag`,
`GetTileUnitId/SetTileUnitId`, `GetNearestUnoccupiedTile`), `GamePathingManagerAPI`
(`ReplaceUnitPathPlan`, `ClearUnitPathPlan`), `GameTribeManagerAPI` (tribe members), `ModSaveDataAPI`.
Raw fields `+0x90`, `+0x29C`, `+0xF2`, `+0x3B0/+0x310..` need `GameUnit*` writes (SE gives the pointer).

## 4. Ship combat

| Option | Mechanism | Status |
|---|---|---|
| Ship fires as its carrier | Write boarded engineers into the catapult's crew (`+0x310/+0x312` ids, `+0x318/+0x31C` globals, `+0x3B0 = 2`), set their packed state as the native handoff does (`0x0005006D` recovery block at `0x15249A` or the observed bound state `0x00070005`); the catapult FSM then leaves state 6, runs its own target search (`0x18E9A0`) and fires rocks. It will also call `0x196280` to approach targets (`0xEF330` picks a tile at range 0x3C/0x78), which our intercept must clamp to reachable water. | Plausible, crew state semantics [unverified in game]. |
| Passengers fire from the ship | Per tick, for each boarded ranged passenger, `GameProjectileManagerAPI.CreateProjectile(sourceUnitId = ship, owner, shipWorldX/Y, elev, targetX/Y, elev, ProjectileType.ArcherArrow / CrossbowBolt / SlingerStone, targetUnitId)` at that unit's rate; targets from `GetAllUnits` within `GetUnitAttackRange(type)`. Damage uses the projectile type tables; the projectile stores the source id at `+0xB6` (`0x9B2B0`). | Straightforward, deterministic, no FSM. Recommended for M1+1. |
| Passengers' own FSMs shoot | Leave passengers `alive = 2` with `+0x29C = 0` parked on the ship tile: the archer FSM finds targets and shoots natively, but they become targetable again and their FSM will try to move. | Not recommended. |
| Ship vs ship boarding | Adjacent ships: resolve melee in the plugin (passenger vs passenger via `DamageUnitMelee`) or transfer passengers on capture. | Stretch, plugin-only. |

Enemy fire at the ship works natively (the carrier is a normal target with HP); passengers are shielded by
`+0x29C`.

## 5. Save/load and multiplayer

- The native save writes the whole unit array (`0x52B0` save writer), so carrier fields (`+0x90`,
  `+0x29C`, `+0x64`, crew, positions) persist [packed plan buffer persistence unverified; re-plan on
  load from the stored target]. Global ids persist (Byzantine and Ranger mods rely on it).
- Plugin data: `ModSaveDataAPI.RegisterModDataHandler("NavalMod.Ships", save, load, unload)` with a full
  payload every time (header + count 0 when empty; gotcha #13), validate before applying, clear on unload
  (the unload callback can arrive from a native detour off the Unity thread; set a flag and finish on the
  Unity thread). Re-apply `+0x90`, `+0x29C`, invisibility and selection filters on `OnLoadSave` Post and
  `OnStartMap` Post (both, idempotent; gotcha #10).
- Multiplayer: out of scope. Orders are replicated as chores, so the intercept would run on every peer, but
  the planner and registry would have to be bit-identical and every native field write lockstep-safe;
  nothing here is designed for that. Gate the plugin on single player (`GameNetworkAPI`).

## 6. Milestone 1: smallest in-game proof

Proof: an editor button places a tagged Catapult drawn as a ship on a sea tile; right-click (or a Sail
button) moves it over sea tiles only; a Board button takes up to N selected troops from the adjacent shore;
Unload puts them on another shore. Save and reload keeps the ship, its art and its passengers.

| # | Hook / write | Kind | Purpose | Risk |
|---|---|---|---|---|
| H0 | SHA-256 pin + AOB re-scan of the patterns used (`0x1855A0` has no SE pattern: pin by bytes) | startup | fail closed on a game patch | low |
| H1 | Editor tab button (XAML patch + `RegisterBinding`) arming a session; MonoMod hooks on `EngineInterface.StartMapperItem/PlaceMapperItem(item,x,y,...)` (Byzantine `UnitPlacement.cs`) | managed | When armed and the tile has `Sea`, call `GameUnitManagerAPI.CreateUnitWorld(player, player, x*8, y*8, 8, CHIMP_TYPE_CATAPULT)` and skip the native place: the editor's own placement mask `0x50501581` (case `0x119` in `0x93750`) refuses Sea, `spawn_ex 0x17FEF0` does not check terrain. Tag the returned id's global id. | low |
| H2 | `SpriteMapping.SetBodySprite` MonoMod hook + `OnUnitUnityVisualSpawn/Interpolate/Remove` binding (Byzantine `UnitSprites.cs`) | managed | Replace every frame of GM 62 for tagged ids with one ship frame per `r_Direction` (8) from our atlas; editor ghost handled the same way. | low, proven pattern |
| H3 | `TribeR3EventHooks.OnTribeIssueOrderMoveHere` Pre (+ `UnitR3EventHooks.OnUnitMoveHere` Pre for FSM-issued calls) | SE event | For tribes containing ships: BFS/A* over water tiles (cache a water-PCL grid per map revision), write the plan with `ReplaceUnitPathPlan(id, dirs, 0)`, set `+0xF8 = len`, `+0xF6 = 0`, `+0xF2 = 2`, `+0xF4 = 8`, target fields `+0xC4/+0xC6`, `+0xD4`, `+0xE8/+0xEA`, `+0x2BC = 0x65`; `SkipOriginalFunction = true`, `ReturnValue = 1`. Non-ship members get `MoveToTile`. | medium: field set mirrors `0x196280` success path (`+0x754/+0x74E/+0x752/+0x720..+0x734/+0x9C8/+0xAD0`); verify the HUD forwards a Sea-tile right-click at all (log the event first) |
| H4 | Write `*(UInt16*)(+0x90) = 2` on tag and after load | raw field | Executor skips `0xDCE60`; `0xDCD60` still blocks walls. | medium: path exists in code, never exercised by vanilla; fallback = own detour on `0xDCE60` keyed by tagged ids |
| H5 | none (executor is loop-driven) | | Optionally `SetSpeed` for ship speed (tier 6 = one step per 7 ticks). | low |
| H6 | Board/Unload buttons + `OnTick` parking | SE API + raw fields | Section 3.2 (`+0x29C`, `+0x64`, selection filter, positions, capacity check). | medium: `+0x29C` side effects beyond the four verified readers unverified |
| H7 | `ModSaveDataAPI` handler + `OnLoadSave`/`OnStartMap` Post re-apply; `OnUnitDelete` Post untag | SE API | persistence | low |
| H8 | `OnUnitKilledByProjectile/Melee` for ships | SE event | passenger fate | low |

Order of work: H0, H1, H2 (ship visible on water) -> H3+H4 (moves on water only; verify it cannot be
ordered onto land: planner returns no path) -> H6 (boarding) -> H7. First diagnostic before H3: subscribe
`OnTribeIssueOrderMoveHere` and confirm a right-click on sea raises it with the raw sea tile.

## 7. Open items ([unverified])

- Whether the HUD sends a move chore for a Sea-tile right-click (SHC snaps troops to the bank, which
  suggests the raw tile reaches the tribe order); otherwise a Sail button with the hover tile is needed.
- Other readers of `+0x90` besides `0x1855A0`/`0xDCE60`, and of `+0x29C` beyond `0x18E9A0`, the crew
  search, the dispatcher and the executor.
- Catapult sprite: number of facings and whether the loaded rock is a separate sprite (read
  `r_GameMaterialIndex` and the frame requests at runtime).
- Trigger of the native fade + `alive = 4` path and the wake in `0xF82B0`.
- Packed-plan persistence in saves; the `MAPPER_SHALLOWS` flag mapping.
- Enemy engineers manning an unmanned enemy catapult ship (crew search owner rules).

## Appendix: RVAs resolved on the installed DLL

| RVA | Name | Source |
|---|---|---|
| `0x1855A0` | path step executor `(mgr, id, budget, dryRun)` | Serpens66/Hobilar notes, decompile |
| `0x182B00` | unit loop; stepper calls, FSM dispatch via `0x321CB0[type]` at `0x18410C` | decompile |
| `0x180230` / `0x1802A0` | commit next tile / tile-unit grid + chain | SE pattern `48 63 C2 4C 69 C0 ...` |
| `0x196280` | `c_game_unit_issueorder_movehere` | SE pattern |
| `0xF4930`, `0xE2610`, `0xDF720`, `0xE7C40`, `0xE49D0` | path builder, next component, connection pick, region check, PCL rebuild | SE + Serpens66 |
| `0xD90D0` / `0xD86F0` | 3x3 edge update / per-tile edge rule (mask `0x4A5014B1`) | SE pattern |
| `0xDCE60` / `0xDCD60` | per-step edge validator (mode `+0x90`) / surface validator by type | SE pattern for the latter |
| `0x11E960` | tribe order dispatcher (`case 3` = MoveHere stamps `+0x398`) | Serpens66 |
| `0x1520D0`, `0x1535F0`, `0x171C50` | catapult, trebuchet, Arab ballista FSMs (state 6 crew search) | Serpens66 |
| `0x17FEF0` / `0x118CA0` | `c_game_unit_spawn_ex` / editor spawn (no terrain check) | SE patterns |
| `0x93750` | editor mapper -> unit type, placement mask `0x50501581` (Sea refused) | decompile |
| `0x6FE90` | editor brush set tile type; mapper -> flag switch near `0x93xxx` writes `RVA 0x86C1338` | decompile |
| `0x18E9A0` | unit target search (candidate filter `+0x29C == 0`) | Ranger stealth audit |
| `0x19A240` | type initialiser; tables GM `0x321F80`, HP `0x322820`, speed `0x3230C0` | decompile |
| `0x322540` / `0x32BDB0` | pathfinding profile table / connection-class table | SE displacement scans |
| `0x60AD660` / `0x405EDB0` / `0x67E8400` | pathfinding context / tile manager / unit manager | SE globals |
