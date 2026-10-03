# Ship movement cursor — 0.1.4

The author confirmed sailing works in 0.1.3, but the pointer still shows the blocked symbol over sea. Native cursor validation still uses the land navigation grid, independently of our ship order/path handling.

## Change

Use the existing `SpriteMapping.SetBodySprite` hook to remap only the primary `GameMap.mouseCursorGO` movement indicator when every selected unit is an owned, live, registered ship. Reuse the game's native animated movement frames over clear sea and its blocked frames over land/river. Check the same `WaterMap.IsWater` terrain predicate used by sailing. Do not run A* for each rendered frame: the indicator validates terrain, not reachability across disconnected seas.

Leave mixed selections, ordinary troops, the secondary cursor renderer, UI hover, placement tools, attack commands and unrelated renderers unchanged. No new native detours or writes, art replacement, input changes, or land-grid changes.

## Evidence for frame mapping

Audited native DLL SHA-256: `FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2`.

- Cursor decision routine RVA `0x8C5F0`, blocked destination branch around `0x8F0A6` / `0x8F419`: GM `0xAC` (172, `GM_FLOATS_NEW`), base image `0x41` (65), 16-frame cycle.
- Normal movement uses GM `0x6B` (107, `GM_CURSORS`), base zero, animation phase 1–16. Phase advances at roughly 70 ms in the native routine.
- Render code around RVA `0x456D2` emits cursor frames through `0x1A28D0`: packet kind 5, GM/image at short indices 3/4.
- `Assembly-CSharp.GameMap.processTestMap`, case 5, routes the primary frame to `mouseCursorGO`; `SpriteMapping.SetBodySprite` uses one-based image IDs. `Director.setCursor` is the OS pointer and is not the blocked movement overlay.
- Cached decompile: `ranger-sprite-prototype/vendor/runtime-research/Serpens66/_inspect/CrusaderDE-Native-Baseline/<hash>/exports/decompiled-functions.c`; managed source in adjacent `AssemblyCSharp` folder.

## Verification and deployment

Installed and checked on 2026-10-02. Build passed with zero warnings/errors; all native fixture assertions passed. `runtime/installed.json` records the deployment and backup. Exact evidence is in [CURSOR_0.1.4_VALIDATION.json](CURSOR_0.1.4_VALIDATION.json).

The wrapper reached its 400-second process deadline just as the fixture wrote PASS and requested `Application.Quit`; it returned a timeout and stopped its own windowless process. All cursor and movement assertions finished successfully, but this was not a clean-exit wrapper pass. No user game session was interrupted. Physical mouse/visual review remains the author's QA.

The opt-in `runtime/test-headless.ps1` fixture now calls the actual installed sprite hook with the real map cursor renderer and compares its sprite identity with native atlas frames. It checks all 16 clear-sea frames, land, river, UI, placement, attack and unrelated-renderer preservation, then repeats with ordinary Catapult and mixed native selections. It also retains the 0.1.3 actual native sailing, retarget, Stop, terrain rejection and engineer checks. This uses an unsaved synthetic sea map, not physical desktop input or visual review.
