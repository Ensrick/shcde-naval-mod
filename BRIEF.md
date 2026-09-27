# SHCDE Naval mod - brief (companion to shcde-byzantine-mod)

STATUS BANNER: NO game launches, NO installs into the game folder, NO SE updates. Stage builds only; the lead asks the author for an install go.

## Author request (2026-09-27)
1. Naval conflict: troops can board ANY ship (not a dedicated transport), with a per-ship boarding limit.
2. First milestone: placeholder graphics + ships, proven in game.
3. Dock building: produces ships and docks them; must be placed along the coast.
4. New economy building(s) producing fish as food.
5. Ships themed Arabic, Byzantine and Crusader (to pair with the Byzantine mod).

## Rules
- All art made from scratch (Blender renders). No stock DE art, retiled or recoloured; no Firefly assets (see shcde-byzantine-mod CLAUDE/memory policy).
- Never edit shcde-byzantine-mod files; read them for patterns (runtime/units, runtime/preview, runtime/GARRISON_INTEGRATION.md).
- Cite RVAs/fields you rely on (Ghidra project C:\Tools\ghidra_projects\shcde.gpr, SE source shcde-script-extender/src, Assembly-CSharp via Cecil/ILSpy). Unverified = say [unverified].
- Commit only your own paths: git commit -- <paths>.
- No recursive deletes.

## Layout
- docs/  research notes (NAVAL_FEASIBILITY.md, BUILDINGS_FEASIBILITY.md)
- art/   placeholder Blender sources + tools; renders in art/out/ (git-ignored)
- runtime/ prototype BepInEx plugin (later phase)
