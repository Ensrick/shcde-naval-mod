# Milestone 1 test plan (ships)

Plugin: ByzantineNaval 0.1.0 (runtime/). Nothing in this plan has run in game yet; every "expect"
below is what the code writes, not an observed result. The dedicated log is
`BepInEx\plugins\ByzantineNaval\ByzantineNaval.log` (new file each game start; the same lines are in
`BepInEx\LogOutput.log` with a `[NAVAL]` prefix). Lines start with the wall clock and the game tick
(`t0` outside a map). Single player only; a multiplayer game logs `multiplayer game: ...` once and
stays inert.

Before the game: `pwsh -NoProfile -ExecutionPolicy Bypass -File runtime\install.ps1 -DryRun`
(builds, prints the plan), then on the author's go `install.ps1` without `-DryRun`; undo with
`runtime\rollback.ps1`. Keep engineers away from the test ships: the Catapult's own crew search
(state 6) may take idle engineers of a human owner within 30 tiles [unverified].

## 0. Start-up (main menu)

Expect, in this order:

```
... t0 INFO log opened: ...\ByzantineNaval.log
... t0 INFO Byzantine naval (milestone 1) 0.1.0 awake; plugin folder ...
... t0 INFO waiting for the Script Extender's native library
... t0 INFO Dromon: 40 frames loaded from ...\art\ship_dromon (SHA-256 verified)   (and Dhow, Cog)
... t0 INFO hook installed: ModSaveDataAPI handler ByzantineNaval.Ships
... t0 INFO hook installed: TribeR3EventHooks.OnTribeIssueOrderMoveHere (Pre)
... t0 INFO hook installed: UnitR3EventHooks.OnUnitMoveHere (Pre)
... t0 INFO hook installed: UnitR3EventHooks.OnUnitDelete, OnUnitKilledByMelee, OnUnitKilledByProjectile
... t0 INFO hook installed: MapLoaderR3EventHooks.OnStartMap/OnLoadSave (Post re-apply), OnUnloadMap (clear)
... t0 INFO hook installed: GameTimeManagerAPI.OnTick (arrival, boarding, parking)
... t0 INFO hook installed: EngineInterface.StartMapperItem / PlaceMapperItem (ship buttons arm editor tool 281)
... t0 INFO hook installed: InputR3EventHooks.OnKeyDown (spawn hotkey F9)
... t0 INFO hook installed: SpriteMapping.SetBodySprite (after the stock drawing code); ship art for GM 62 on registered ships only
... t0 INFO ready: 3 ship kind(s), carrier Catapult (type 39, GM 62), editor tool 281, movementMode=2 speedTier=3 capacities Dromon=10/Dhow=10/Cog=10
... t0 INFO per-frame driver running (editor tab, sprite refresh)
```

Fail signs: `ERROR start-up failed ...`, `ERROR ... shader was not found`, `WARN ...: no art at ...`
(atlases were not packed before install), `WARN MAPPER_PEOPLE_CATAPULTS is N in this game, not 281`
(then the game's value is used; report N).

## 1. Editor: place a ship on the sea

Map editor, any map with sea; open the troop tabs. There is no separate ship tab (0.1.1): each ship
has one button directly above the troop row of its culture's tab, same style as the troop buttons:

| Tab | Ship | Button sits above |
|---|---|---|
| European troops (`RadioButtonMETroops`) | Cog | the Archer button (row start) |
| Arabian troops (`RadioButtonMEArabTroops`) | Dhow | the Arab bow button (row start) |
| Byzantine tab (ByzantineUnits, far right) | Dromon | the Hoplite tile |
| Bedouin, siege, ruins | none | |

Expect once when the HUD appears: `INFO editor: 3 ship button(s) attached above the troop rows: Cog
on the European troop tab at -16,-48 (44x55, anchor ButtonBuildMEArcher); Dhow on the Arabian troop
tab at -16,-48 (...); Dromon on the Byzantine tab (ByzantineUnits) at 1,-48 (...)` (the numbers are
the margins the code computed; report them if a button is not where the table says). Without
ByzantineUnits: `WARN Dromon button unavailable: ByzantineUnits (ByzantineEditorMenuApi) is not
loaded ...` and only two buttons attach; F9 still spawns a Dromon.

1. Open the European troops tab: the Cog button should sit above the Archer button and be visible
   only on that tab (switch to the Arabian tab: Cog gone, Dhow above the Arab bow; Byzantine tab:
   Dromon above the Hoplite; Bedouin tab: no ship button). If a button is missing, half cut off, or
   covered by HUD art, report which and set `[Editor] ButtonOffsetY = 0` plus `ButtonOffsetX = 440`
   in `BepInEx\config\ByzantineNaval.cfg` to move it into the row's free end instead. Click
   **Cog**. Expect `INFO editor: Cog button armed the Catapult tool`.
   The cursor ghost should show the Cog rest pose (`INFO Cog: first frame drawn over the
   Catapult (native image N, facing 3, editor cursor)`). If the ghost stays a Catapult, note it: the
   cursor is drawn without our frame, placement still works. The steps below say Dromon; any of the
   three works the same way from its own tab.
2. Left-click a **sea tile**. Expect:
   ```
   INFO editor click: Dromon PlaceMapperItem tile X,Y (cursor manager says X2,Y2) player P
   INFO spawn: Dromon Catapult unit U at water tile X,Y for player P (editor click)
   INFO ship tagged: Dromon unit U global G owner P at X,Y movementMode=2 speed=3 capacity=10 (editor click)
   INFO Dromon: first frame drawn over the Catapult (native image N, facing F)
   ```
   A ship sprite should stand on the water. Compare X,Y with X2,Y2: if they differ and the ship
   appears somewhere else than the click, report both pairs (the plugin trusts the click's X,Y).
   If **no** `editor click:` line appears at all, the editor refused the click before it reached
   PlaceMapperItem (red cursor on sea): use step 3 instead and report it.
3. Fallback and skirmish route: hover a sea tile and press **F9**. Expect `INFO hotkey F9: Dromon
   at hovered tile X,Y for player P` followed by the same `spawn:` / `ship tagged:` lines. Over land:
   `INFO Dromon: tile X,Y is not water (flags ...); ships go on sea or river tiles only (hotkey)` and
   nothing is placed.
4. Place one Dhow and one Cog the same way. Click a land tile with a ship button armed: expect the
   `is not water` line and no unit.
5. Select the ship (left-click the hull). It should select like a Catapult (the panel will say it
   needs engineers; ignore). Note whether the health bar and selection circle sit under the hull.

## 2. Sailing (editor or skirmish, single player)

1. Select one ship, right-click a sea tile some distance away. Expect:
   ```
   INFO order #n: tribe T -> X,Y (water), ships 1, other units 0, patrol=0 new=True moveType=...
   INFO plan #n: dromon#G unit U from SX,SY to X,Y: K steps (expanded E), pathState=2 substep=8 unloadOnArrival=False; tribe order
   ```
   The ship should move along the water and turn its bow with the course. Then:
   `INFO arrived: dromon#G unit U at X,Y (reached target)`.
   - No `order #` line at all: the HUD did not send a move chore for a sea click. Report; then try
     right-clicking a **land** tile at the shore (step 2) which the HUD always sends.
   - `no water path from ... (expanded E tiles)`: the target is not connected by water; try another.
   - `... stopped at X,Y short of ... (pathState=S, blockedWait=B); order dropped`: the executor
     refused a step. Report S and B and whether the ship moved at all; then set
     `[Sailing] MovementMode = 1` in `BepInEx\config\ByzantineNaval.cfg` and retry.
   - Ship points sideways or backwards while sailing: set `[Art] FacingOffset` (0-7) and retry; report
     the value that looks right.
2. Right-click a **land tile next to the water**. Expect `order #n: ... (land)` then a `plan #n ...
   unloadOnArrival=True at LX,LY` and on arrival `arrived: ... ; unloading at LX,LY` and
   `unload: dromon#G at X,Y landed 0 troop(s) ...` (no passengers yet).
3. Right-click a land tile far inland: expect `order #n: dromon#G rejected: no water within 3 tiles
   of X,Y` and no movement.
4. Select two ships, right-click water: two `plan #n` lines; both sail (they may overlap at the
   target; that is accepted in M1).
5. Speed check: a tier-3 ship steps one tile every 4 ticks. Note if it looks too fast or slow;
   `[Sailing] SpeedTier` is the knob.

## 3. Boarding and unloading

Skirmish or editor test mode with troops: put 12 archers (any troop) on the shore next to a Dromon
(capacity 10).

1. Select the troops, right-click the ship's hull (a water tile within 3 tiles of the ship) or the
   shore tile beside it. Expect:
   ```
   INFO order #n: board dromon#G at SX,SY: 10 troop(s) queued, 2 skipped (aboard, queued or over capacity 0/10); move target redirected from X,Y to shore LX,LY; timeout 1200 ticks
   ```
   The troops walk to the shore; as each arrives within 2 tiles of the ship:
   `INFO board: unit U global g type 22 -> dromon#G (k/10); hidden, unavailable, unselectable, parked at SX,SY`.
   Boarded troops disappear from the map and cannot be selected (drag a box over the ship).
   Stragglers: `boarding of unit U timed out: still D tiles from dromon#G` after 1200 ticks.
2. Order the ship to a land tile on another shore (section 2 step 2). On arrival:
   ```
   INFO arrived: dromon#G unit U at X,Y (reached target); unloading at LX,LY
   INFO unload: unit U global g from dromon#G to lx,ly      (one per passenger)
   INFO unload: dromon#G at X,Y landed 10 troop(s) around LX,LY, 0 kept aboard (arrival)
   ```
   The troops reappear on free land tiles around LX,LY, are selectable and take orders. `kept
   aboard` > 0 means no free land within 6 tiles; move the ship and order another land tile.
3. Passengers while sailing: select the ship mid-voyage; the troops must not be visible or
   selectable anywhere. If an enemy is near: enemy archers should shoot the ship, not the passengers.
4. Ship loss: let enemies destroy a loaded ship (or delete it in the editor). Expect `ship lost:
   dromon#G killed by projectile; N passenger(s) killed` (or `deleted; ... put ashore or removed`).
   The wreck shows the stock Catapult death art (ships have no death frames in M1).

## 4. Save and load

1. With ships placed and one loaded with troops, save the map (editor) or the game (skirmish).
2. Reload it. Expect `INFO save data loaded: N ship(s): dromon#G(10), ...` then
   `INFO session (load save): N ship(s) re-applied with 10 passenger(s), 0 record(s) dropped: ...`
   (for an editor map: `session (start map): ...`). Ships must show ship art again and passengers
   must still be hidden; then unload them (section 3 step 2) to prove they survived.
3. `save data in this file was rejected` = corrupt or foreign data; every ship becomes a plain
   Catapult. Report the file.

## 5. What to report

Paste the whole `ByzantineNaval.log` of the session plus, per failed step, what was on screen. The
plugin never claims a step passed; only the author's view does. Unverified assumptions this plan
tests for the first time: the HUD forwards a sea-tile right-click (2.1), the executor honours
movement mode 2 on sea tiles (2.1), `PlaceMapperItem` receives the clicked tile (1.2), the facing
order of the ship art (2.1), and the crew search leaving ships alone (top).
