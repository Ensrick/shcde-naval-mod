# SHCDE Naval mod - brief (companion to shcde-byzantine-mod)

STATUS (2026-10-03): Version 0.1.6 is installed and passed the real native movement suite in runtime/test-output/20261003-173526; DLL SHA-256 9AE7CA4E3132B3DA5CF01311EF92155B67764E7059C2FDF555BF6F47231BDFC6. All three ships passed modern/classic input, native cursor/acknowledgment/markers, group voyages, retarget/Stop, hull collision, actual save/load, pause/speed and Shift waypoints. Normal catapults retained crew and terrain rules. Author visual QA remains pending; mixed-domain group orders, indefinite patrol and heavy traffic remain unaccepted. Read docs/NATIVE_MOVEMENT_INTEGRATION.md for exact evidence and earlier rejected candidates. Genuine sea requires two scoped native input probes plus a native terrain-validity extension; synthetic flags had hidden these land-only assumptions. The 69-cell hull remains. runtime/installed.json pins deployment. Never launch a visible game, control the desktop or replace a running user session. Native extensions live in this plugin; no SE replacement or sibling mod edits.

## Current direction (2026-10-02)
Read [the naval implementation plan](docs/NAVAL_IMPLEMENTATION_PLAN.md) first. Establish reliable movement of the three existing placeholders on **sea water only**, then safe troop transport, naval combat and AI control. Larger hulls need real clearance checks. The downloaded Dromon model is reserved for later art work. [Version 0.1.3](docs/MOVEMENT_0.1.3.md) fixes ship input and the engineer requirement. Headless native runs have demonstrated movement; use the validation record and `runtime/installed.json` for exact tested/deployed hashes. Transport remains unverified and disabled.

## Author request (2026-09-27)
1. Naval conflict: troops can board ANY ship (not a dedicated transport), with a per-ship boarding limit.
2. First milestone: placeholder graphics + ships, proven in game.
3. Dock building: produces ships and docks them; must be placed along the coast.
4. New economy building(s) producing fish as food.
5. Ships themed Arabic, Byzantine and Crusader (to pair with the Byzantine mod).

## Rules
- Original Blender art remains the default. The author now also requests later use of the downloaded Byzantine ship model; record its provenance/licence before distributing it. No stock DE art, retiled or recoloured; no Firefly assets (see shcde-byzantine-mod CLAUDE/memory policy).
- Never edit shcde-byzantine-mod files; read them for patterns (runtime/units, runtime/preview, runtime/GARRISON_INTEGRATION.md).
- Cite RVAs/fields you rely on (Ghidra project C:\Tools\ghidra_projects\shcde.gpr, SE source shcde-script-extender/src, Assembly-CSharp via Cecil/ILSpy). Unverified = say [unverified].
- Commit only your own paths: git commit -- <paths>.
- No recursive deletes.

## Layout
- docs/  research notes (NAVAL_FEASIBILITY.md, BUILDINGS_FEASIBILITY.md)
- art/   placeholder Blender sources + tools; renders in art/out/ (git-ignored)
- runtime/ prototype BepInEx plugin (later phase)
