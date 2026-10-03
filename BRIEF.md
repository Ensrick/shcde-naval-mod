# SHCDE Naval mod - brief (companion to shcde-byzantine-mod)

STATUS (2026-10-03): Version 0.1.6 is under native integration testing. Author QA rejected 0.1.5: its custom mouse-down diversion left native release without a destination, causing a `(0,0)` order, blocked feedback and refusal speech. Read docs/NATIVE_MOVEMENT_INTEGRATION.md for the replacement, failed runs and exact verified coverage. The fixed rounded 69-cell hull remains. runtime/installed.json pins the deployed hash. Never launch a visible game, control the desktop or replace a running user session. The author authorizes extending native/SE capabilities when needed; this candidate extends native navigation inside the naval plugin without replacing SE. Record actual native input/feedback/marker evidence, not just path arrival or offline assertions.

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
