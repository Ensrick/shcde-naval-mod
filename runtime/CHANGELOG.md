# ByzantineNaval changelog

Every change gets its own version and entry, released or not. Versions live in three places that
install.ps1 cross-checks: `ByzantineNaval.csproj` (`<Version>`), `info.json` and `src/NavalPlugin.cs`.

## 0.1.0 - 2026-09-27 (staged, not installed, not tested in game)

Milestone 1, ship part, built from docs/NAVAL_FEASIBILITY.md hooks H0-H7.

- Carrier: `CHIMP_TYPE_CATAPULT` (39, sprite file GM 62), tagged by global unit ID and kept in a
  registry saved through `ModSaveDataAPI` (`ByzantineNaval.Ships`, "NAVL" v1).
- Editor: a "Place Ships" tab beside the native troop tabs with Dromon, Dhow and Cog buttons. A
  button arms the Catapult troop tool (`MAPPER_PEOPLE_CATAPULTS` 281); the click on a sea tile spawns
  the carrier through `CreateUnitWorld` (no terrain check) and tags it. F9 (configurable) spawns the
  armed or default kind on the hovered water tile, in the editor and in a skirmish.
- Art: one atlas per ship packed by `tools/pack_ship_atlases.py` from `art/out/ship_*/final`
  (5 phases x 8 facings, 64 PPU, mask for the Unlit/TeamColour shader). A `SpriteMapping.SetBodySprite`
  hook draws the frame by facing and a bob phase on registered ships and on the editor cursor.
- Sailing: `OnTribeIssueOrderMoveHere` (Pre) plans an A* path over Sea (and river) tiles for each
  ship in the tribe, writes it into the native packed path plan and the movehere fields, sets the
  per-unit movement mode (+0x90 = 2) so the step executor accepts water tiles, and skips the native
  order. A land target sails to the nearest water tile and unloads there. `OnUnitMoveHere` (Pre)
  re-plans the game's own requests for a ship on water and refuses land tiles.
- Boarding: troops right-clicked onto or beside an own ship walk to the shore next to it and board
  on arrival (per-ship capacity, default 10): hidden (+0x64), unavailable (+0x29C), unselectable,
  parked on the ship tile every tick. Unload puts them on free land around the target. A destroyed
  or deleted ship kills its passengers (configurable) or puts them ashore.
- Session: single-player gate, re-apply on `OnStartMap`/`OnLoadSave` Post, clear on unload.
- Log: every hook install and every spawn, order, plan, board, unload, arrival and loss goes to
  `BepInEx\plugins\ByzantineNaval\ByzantineNaval.log` (truncated per game start) and the BepInEx log.
- Scripts: `install.ps1 -DryRun` / `install.ps1`, `rollback.ps1`; replaced folders go to
  `BepInEx\plugins_archive\`. Build: 0 warnings against Script Extender 2.10.4.
