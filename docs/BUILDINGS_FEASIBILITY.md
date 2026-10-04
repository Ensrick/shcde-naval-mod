# Dock + Fishery feasibility (research, 2026-09-27)

> **Historical audit, superseded for implementation on 2026-10-03.** Read
> [Coastal structures and Fish](COASTAL_STRUCTURES_AND_FISH.md). The author wants
> autonomous fishing boats and a genuine separate Fish food. The meat alias,
> timer-only fishery, three-neighbour coastal test and automatic Barracks-carrier
> recommendation below are not current decisions. Fixed native arrays rule out
> merely appending a good, not an independently saved resource with complete
> economy adapters. Newly inspected native creation at `0xB47E0` forces dock
> type 109 to owner zero; its enum presence does not prove an owned production dock.

Scope: carrier choice, coastal placement, fishing behaviour, dock ship production, milestone-1 proof.
Research only; nothing built, installed or launched. `[unverified]` = not confirmed in source/binary.

Sources: SE source `shcde-script-extender/src` at 2.10.4 (`dc86a6b`); decompiled Assembly-CSharp under
`ranger-sprite-prototype/vendor/runtime-research/Serpens66/_inspect/AssemblyCSharp`; precedents
`ranger-sprite-prototype/runtime-research/NativeRangerPlacement.cs` + `RUNTIME_FINDINGS.md`,
`stronghold-static-preview/src/Garrison*.cs`, `crusader-de-tweaker/.../MakeTroopRecruitHook.cs`.
RVAs below are into the native game DLL the SE loads (Ranger/Garrison audited build, game 2.8.x); every
RVA must be re-fingerprinted (SHA256 of 256 bytes, as `NativeRangerPlacement.VerifyEntry`) before use.

## 0. Useful discovery: a dormant native Dock

| Item | Value | Source |
|---|---|---|
| `STRUCT_DOCK` | 109 | `Enums.cs:499`, `MainViewModel.cs:33203` |
| `MAPPER_DOCK..DOCK4` | 195-198 (four orientations) | `MainViewModel.cs:33741-33744`; SE `EnumExtensions.cs:147` maps all four to `STRUCT_DOCK` |
| `ICON_IF_DOCK` | 558 | `Enums.cs:1651` |
| UI/build button, sprites, placement rules, behaviour | none found in managed code | grep of decompiled Assembly-CSharp: only lookup-table entries |

Native handling of struct 109 (footprint, GM graphics, spawn/tick, placement) is **[unverified]**: likely an
engine leftover. Worth one Ghidra look (xrefs to 109 / mapper 195 in the spawn switch at `0xB47E0`) because a
native type with four orientations would give the Dock its own identity with no carrier tagging. Until that
check, plan on a carrier.

## 1. Carrier buildings

### Dock

| Candidate | Persistent | Several per player | Native panel | Verdict |
|---|---|---|---|---|
| **Stone Barracks isolated variant** (Garrison precedent) | yes | yes, but only with the 3 isolation detours (`0xD0630` register, `0xBD320` finder, `0xC0880` formations) | Barracks panel, replaced by our own (Garrison swaps in the Bedouin panel) | **Recommended for M1.** Proven path: paid `CreatePrefab`, exact spawn capture, global-ID tag, save/load (headless runs `20260920-205300`, `-211247`, `-213925`). Cost: 5x5 footprint and 3 training-ground sub-buildings (types 56-58) that sit on the coast too. |
| Engineer's Guild | yes | [unverified] | engineer/laddermen `MakeTroop` panel to hide | Good fallback if non-singleton; no isolation precedent. |
| Mercenary Post | yes | [unverified] (likely singleton, same finder class) | 10-slot merc panel | Same isolation problem as Barracks, no precedent. |
| Siege tent | **no**, consumed when the engine is built | yes | none | Reject: dock must persist. |
| Ruins | yes | yes | none | Reject for gameplay: editor-only mapper, no owner economy; fine only as a sprite stand-in (as `StrongholdStaticPreview` did). |

Ships do **not** need the carrier's native recruit (peasant-transform) path. The Dock only needs to be a
persistent, selectable, owned, tagged building; production is our own panel + payment + spawn (section 4).

### Fishery

| Candidate | Placement terrain | Native output | Verdict |
|---|---|---|---|
| **Hunter's Post** (`STRUCT_HUNTERS_HUT` 7, `MAPPER_HUNTER` 78) | any buildable land [unverified: no grass rule] | meat (`STORED_FOOD_MEAT`) carried to granary | **Recommended.** Only food building with no farm-grass requirement, so it can sit on a beach/coast. |
| Dairy farm | farm grass (`TileProperty.IsFarm` plots) | cheese | Reject: grass rule clashes with coast. |
| Apple orchard | farm grass | fruit | Reject: same. |

### Historical proposal: alias fish to meat (superseded)

The good/food model is hard-wired to 25 goods and 4 foods:
- `eGoods : Int16`, `STORED_NULL..STORED_METAL_ARMOUR`, `Count` = 25 (`Interop/Enums.cs:5-38`).
- Per-building storage is a fixed `UInt32` block, one slot per good, `r_NullAmount` `0x120` .. `r_ArmouryMetalArmorAmount` `0x180` (`Interop/GameBuilding.cs:100-124`).
- Per-player food stock is four fixed fields `r_FoodStockBread/Cheese/Meat/Fruit` `0x208C-0x2098`, plus `r_FoodVarietyAmount` `0x20A8` (`Interop/GamePlayerResources.cs:2097-2104`); incoming/total food fields are likewise per-type (`GameBuilding.cs:307-336`).

Appending a 26th slot directly to these native arrays is unsafe. The original recommendation was to
deliver `STORED_FOOD_MEAT`, with a fish icon only in the Fishery panel. That would count as meat for
variety and granary display, and does **not** meet the current request. Use the new design's independent
Fish ledger and audit all food-system adapters; full fifth-food support remains unproven.

## 2. Coastal placement

**Hook: `BuildingR3EventHooks.OnPlacementValidation`** (SE detour of native
`c_game_player_build_placement_validator(pTileManager, playerId, tileX, tileY, eMappers mv, a6, a7)`,
AOB `48 89 5C 24 ? 55 56 57 41 54 41 55 41 56 41 57 48 83 EC ? 44 8B BC 24`,
`Detours/BulkBuildingDetours.cs:94-96, 586-620`). The verdict is the tile-manager flag
`GameTileManagerView.IsPlacementBlocked` (`Interop/GameTileManagerView.cs:160`), not the return value.

Rule composition (keep all native checks, only ever add a block):
1. **Post** phase: if native already blocked, leave it. Else, if this validation is ours (see below) and the
   coastal rule fails, set `GameTileManagerAPI.Instance.TileManager.IsPlacementBlocked = true`. Do **not** use
   `CustomValidationRules`: it replaces the native verdict entirely (`BulkBuildingDetours.cs:607-610`).
2. Coastal rule: walk the ring of tiles just outside the footprint; count tiles with
   `HasTilePropertyFlag(tileId, TilePropertyFlag.Sea)` (`TileProperty.cs:31`, via `GetTileId(x,y)`); require
   `>= N` (start N = 3) on one side, so the mouth faces water. Footprint origin: log `tileX/tileY` on the first
   probe; the build path subtracts `floor(scale/2)` from the cursor before queueing (DLL_MapAction RVA `0x9179E`,
   `NativeRangerPlacement.cs:329-332`), so the validator's pair may be cursor or top-left [unverified].
3. "Is it ours": the validator only sees the carrier mapper (e.g. `MAPPER_BARRACKS_STONE`). Use the Garrison
   pattern: our button arms placement through `EditorDirector.placeBuildingInteraction` and a
   `StartMapperItem`/`PlaceMapperItem` detour flags "dock armed" (`GarrisonPlacementAction.cs`); the committed
   click goes through our scoped `CreatePrefab(..., bypassPlacementRules:false)`, which re-runs the validator
   inside our scope, so the rule is enforced at commit too. Ordinary carriers are never touched.
4. Overlapping shallow shore: `Sea` is "impassable and unbuildable" natively. Tiles with
   `TileType.BeachOrWaves` (`TileType.cs:45`) may already be buildable [unverified]. Allowing a footprint on
   true Sea tiles would need us to clear a native block, i.e. re-implement every native check: **out of M1**.
   M1 = footprint on buildable land, mouth-edge adjacent to Sea. A jetty over water is sprite-only (overhang).

Build button: copy `GarrisonBuildButton.cs` (Castle page = `vm.SubMode == 10 && vm.buildScreenID == 1`,
attach a cloned-style `Button` to `HUD_Main.BuildMenuGrid`, hover via `HUD_Main.MouseEnterBuildingIconHandler`).
The Castle page already holds 4 barracks buttons after the Garrison; the Dock and Fishery belong on the
Industry/Food pages. The Food page button IDs are not yet surveyed [unverified]; `NativeRuinsPage.cs` shows
the extra-page technique (clone the native arrow, `SetupNewBuildScreen` + `StartScrollSwish`, detach off-page).

## 3. Fishing behaviour

| Option | Mechanism | Risk |
|---|---|---|
| A. Fake shoal prey | Spawn a deer (`CHIMP_TYPE_DEER`) per Fishery on a shore tile, reskinned as ripples, so the native hunter FSM kills + butchers + delivers meat unchanged | High: deer wander, other players' hunters take them, deer cannot stand on Sea; needs a movement pin. |
| **B. Timed shore cycle** (recommended) | Hunter FSM runs natively but has no deer; our tick walks the worker (`GameUnitManagerAPI.MoveToTile`) to the Fishery's water-edge tile, waits N ticks, walks back, then credits meat | Medium: needs the worker's link (`r_LinkedProductionBuildingId` `0x334`, `r_LinkedProductionBuildingGlobalId` `0x364`, `GameUnit.cs:263-282`) and a pause of the native search state (`r_AIState` `0x2BC`) [unverified values]. |
| C. Pure timer | No walk; add meat on a timer | Low risk, no visible fishing. Good for the first proof only. |

Crediting food, two ways: (1) put meat in the hut's local storage (`AddLocalGoodsAmountEx(buildingId,
STORED_FOOD_MEAT, n, null)`, a custom SE write, "may not match native logic") and let the native worker carry
it [unverified that a hunter hauls pre-stocked meat]; (2) deliver straight to the nearest granary with
`AddGoodToGoodsyard(granaryId, globalId, STORED_FOOD_MEAT, n, null, true)`, which calls the native
`c_game_add_good_to_goodsyard` (`GameBuildingManagerAPI.cs:619`); whether it accepts a granary id is
[unverified]. First probe must test both. Hunter state values need a trace: reuse `HeadlessNativeUnitTrace.cs`
(read-only state/target transitions) on a hunter.

## 4. Dock producing ships

- Panel: selected-building detection `GameData.Instance.lastGameState.in_structure` + our identity store
  (`GarrisonRecruitmentPanel.cs:44-46`); show our panel, hide the carrier's.
- Payment: `GamePlayerManagerAPI.GetPlayerGold/SetPlayerGold/AddPlayerGold` (`GamePlayerManagerAPI.cs:1553-1585`)
  and wood via the player's resources; check-then-deduct under `EngineInterface.threadLock` on a sim tick
  (`GameTimeManagerAPI.OnTick`), singleplayer-gated, like `NativeRangerPlacement.OnTick`.
- Not `GameAction(MakeTroop)` (1007): that path transforms a peasant into a barracks/merc troop and ships are not
  in that table. The `MakeTroopRecruitHook` detour is only relevant if we ever reuse a native recruit button.
- Spawn: `GameUnitManagerAPI.CreateUnitWorld(owner, color, x, y, height, eChimps)` -> native
  `c_game_unit_spawn_ex` (`GameUnitManagerAPI.cs:594`); this fires `OnUnitCreate` Post, where we tag the new
  global ID as a ship (gotcha #4: recruits do not fire it, direct spawns do). Coordinate scaling: the SE's own
  names are inconsistent (`CreateUnitLocal` multiplies by 8) - log both on the first probe [unverified].
- Spawn tile: nearest `Sea` tile touching the Dock mouth (same ring scan as section 2). Which `eChimps` carrier
  a ship uses and how it moves on Sea tiles is the naval-unit research (NAVAL_FEASIBILITY.md), not this doc.
- Persistence: tag Dock and Fishery by building global ID in `ModSaveDataAPI` (gotcha #13), as the Garrison does.

## 5. Milestone-1 proof (smallest, in a disposable map)

| Step | Hooks / APIs | Risk |
|---|---|---|
| 1. Fishery = tagged Hunter's Post from a Food-page button; coastal rule; pure-timer meat credit (option C) into granary | `OnPlacementValidation` Post, `StartMapperItem`/`PlaceMapperItem` managed detours, `CreatePrefab` + `OnBuildingSpawn` capture, `AddGoodToGoodsyard`, `ModSaveDataAPI` | Low-Med. Hunter's Post is not a singleton [unverified], so no native isolation hooks. |
| 2. Dock = isolated Stone Barracks variant (reuse `NativeRangerPlacement` isolation) with coastal rule and a one-button panel | the 3 isolation detours `0xD0630/0xBD320/0xC0880` (fingerprinted), Garrison button/panel code | Med. Proven headless, still no windowed QA of the Garrison itself. |
| 3. Dock button spawns one placeholder ship at the mouth, pays gold | `SetPlayerGold`, `CreateUnitWorld`, `OnUnitCreate` Post tag | Med-High: depends on the naval unit carrier; the spawn itself is a public SE API. |
| 4. Save/load keeps both tags; ordinary Hunter's Post / Barracks unchanged | `ModSaveDataAPI`, `OnLoadSave` + `OnStartMap` Post | Low. |

Acceptance: an inland placement of either building is refused (red ghost) while a coastal one succeeds; meat
rises in the granary with no deer on the map; one ship unit appears on water next to the Dock and gold drops
by its price; ordinary buildings of the carrier types still place and work; all survives save/load.

Open checks (cheap, offline first): Ghidra xrefs for `STRUCT_DOCK` 109 / mapper 195; singleton status of
Hunter's Post and Engineer's Guild (callers of finder `0xBD320`); whether `c_game_add_good_to_goodsyard`
accepts a granary; validator coordinate convention.
