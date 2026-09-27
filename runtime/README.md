# ByzantineNaval (milestone 1 plugin)

Placeholder ships on a tagged Catapult carrier for Stronghold Crusader DE with Script Extender 2.10.4.
Design and native evidence: `docs/NAVAL_FEASIBILITY.md`. Author test steps: `docs/TEST_PLAN_M1.md`.
Status: staged only (see BRIEF.md banner): nothing is installed and the game is never launched by
these tools.

| Path | Role |
|---|---|
| `ByzantineNaval.csproj`, `src/*.cs` | The BepInEx 5 plugin (net481). `dotnet build runtime\ByzantineNaval.csproj -c Release`, zero warnings. |
| `src/NavalPlugin.cs` | Entry point, config (BepInEx\config\ByzantineNaval.cfg), start-up after the SE's native library loads. |
| `src/ShipController.cs` | Orders, water planner hand-off, boarding, unloading, loss, save/load, session events (simulation thread). |
| `src/WaterMap.cs` | Water predicate and A* over tile flags in the executor's tile grid. |
| `src/NativeUnit.cs` | Raw reads/writes of the unnamed unit fields (+0x90, +0x29A, +0x29C, +0x36C, +0x3F0, +0x474). |
| `src/ShipPlacement.cs` | Editor tool arming, `PlaceMapperItem` interception, spawn hotkey. |
| `src/ShipSprites.cs`, `src/ShipArt.cs` | `SetBodySprite` hook and atlas loading. |
| `src/EditorButtons.cs`, `src/NavalDriver.cs` | One ship button above each culture's editor troop row (Dromon gated on ByzantineUnits' `ByzantineEditorMenuApi` via reflection); per-frame driver. |
| `tools/pack_ship_atlases.py` | Packs `art/out/ship_*/final` into `art/out/packed/` (atlas.png, atlas_m.png, atlas.txt, menu icons). |
| `install.ps1`, `rollback.ps1`, `common.ps1` | Build + install (with `-DryRun`), remove; replaced folders go to `BepInEx\plugins_archive\`. |
| `info.json`, `CHANGELOG.md` | Manifest and history; the version also lives in the csproj and `NavalPlugin.Version`. |

Install layout in the game: `BepInEx\plugins\ByzantineNaval\{ByzantineNaval.dll, info.json,
art\ship_<kind>\atlas.*, assets\menu_<kind>.png}`; the log is written next to the DLL.
