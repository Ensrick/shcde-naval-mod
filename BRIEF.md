# SHCDE Naval mod - brief (companion to shcde-byzantine-mod)

BROKER BRANCH (2026-12-03, Claude for the lead, FWP-COINST-01): branch `claude/naval-0.2.9.2-pcl-broker` (commit `461af8b`, worktree `../shcde-naval-mod-pclbroker`) is ByzantineNaval 0.2.9.2 on top of the installed `51139a4`. With APIShared's `PclReachabilityBroker` loaded (APIShared develop 0.85.0+), Naval registers its ship answer as a DispatcherBoolean transform and installs no 0xE2610 detour; otherwise it runs 0.2.9.1's path unchanged. Staged, not installed: `shcde-framework-plan/staging/naval-0.2.9.2-pclbroker-20261203/bundle` (DLL `25C00B45`). It must merge into naval main together with `51139a4` (it contains it). Known gap of the broker route: ten boolean 0xE2610 calls in 0x8C5F0's callees stay native, including the move stager's acknowledgment check at 0x195F4B (branch `runtime/CHANGELOG.md` 0.2.9.2).

INSTALLED NAVAL IS ON A SIDE BRANCH (2026-11-28, Claude for the lead): the game runs ByzantineNaval 0.2.9.1 from commit `51139a4` on branch `claude/naval-0.2.9.1-arrow-guard` (0.2.9 `28e003b` + N-15 ship arrow immunity; installed 2026-11-27, silent G0 run-20261127-130356 PASS). That branch is NOT in main. It must be merged into main before the next naval build or the N-15 arrow immunity and the U-37b/N-20 spawn-owner guard are lost. The owner (Sol) merges; Claude did not touch main's working tree (your uncommitted Fish3 files are as you left them).

CLAUDE HAND-OFF (2026-10-05): Read [the latest in-game Wharf and fishing feedback](docs/CLAUDE_HANDOFF_2026-10-05.md) before continuing. It records the author's access, worker visibility, arrow targeting, ship art and Fish economy requests. Version 0.2.1 was the installed baseline when that hand-off was written; those reports remain open until the author reviews the newer install.

CURRENT NAVAL INSTALL (2026-10-08): [N-11 access incident](docs/incidents/2026-10-08_FISHING_WHARF_ACCESS.md) records the author's failed live review and the guarded 0.2.2 install from commit `dd6bceb`. The new Wharf access correction and worker visibility logging are ready for the author's in-game test; acceptance is pending.

STATUS (2026-10-04): Version 0.2.1 is INSTALLED from commit `67c4338`
(`runtime/installed.json`). Fishing Wharf shore/water clicks resolve to a land
worker carrier and a full sea berth. Hidden native Archipelago placement and
fishing delivery/save-load tests passed. Visible skirmish placement and
Granary display remain in QA with the author, not ACCEPTED. The structure
still uses Hunter Hut art; Fish is a separate non-consumable placeholder.
The military Dock, troop transport, naval combat and AI remain future work.

## Historical status before the Fishing Wharf installation

STATUS (2026-10-03): Version 0.1.6 is installed and passed the real native movement suite in runtime/test-output/20261003-173526; DLL SHA-256 9AE7CA4E3132B3DA5CF01311EF92155B67764E7059C2FDF555BF6F47231BDFC6. All three ships passed modern/classic input, native cursor/acknowledgment/markers, group voyages, retarget/Stop, hull collision, actual save/load, pause/speed and Shift waypoints. Normal catapults retained crew and terrain rules. The author now reports "All seems to work!" and moves on to coastal structures. Record movement as author-accepted; this is not separate confirmation of every automated case. Mixed-domain group orders, indefinite patrol and heavy traffic remain unaccepted. Read docs/NATIVE_MOVEMENT_INTEGRATION.md for exact evidence and earlier rejected candidates. Genuine sea requires two scoped native input probes plus a native terrain-validity extension; synthetic flags had hidden these land-only assumptions. The 69-cell hull remains. runtime/installed.json pins deployment. Never launch a visible game, control the desktop or replace a running user session. Native extensions live in this plugin; no SE replacement or sibling mod edits.

## Historical direction (2026-10-03)
An isolated fishing implementation passed two native deliveries and actual save/load
in `runtime/test-output/20261003-232232`. Read
[Fishing prototype](docs/FISHING_PROTOTYPE.md) for the current executable,
native worker contracts, art sources, actual test results and remaining gates.
It is enabled only by the headless test flag; ordinary game deployment remains
the accepted sailing build. Do not mistake the Fish test ledger for completed
native food consumption.

Read [Coastal structures and Fish](docs/COASTAL_STRUCTURES_AND_FISH.md) first, then [the naval implementation plan](docs/NAVAL_IMPLEMENTATION_PLAN.md) for transport risks. Next: coast-only docks with full-hull berths and reachable land entrances, followed by safe dock-to-dock boarding. Track a separate Fishing Wharf with autonomous boats sailing to varied spots and visibly casting nets, and **Fish as a distinct food** with granary/rations/UI/trade integration. These are designs, not deployed features. The old fish-as-meat and timer-only recommendations are superseded. Native dock type 109 forces neutral ownership in the audited creation function, so carrier selection needs investigation. Preserve accepted 0.1.6 sailing on **sea water only**. Transport remains unverified and disabled; naval combat and AI follow. The downloaded Dromon model is reserved for later art work.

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
- Deleting follows ../shcde-byzantine-mod/CONVENTIONS.md section 1: your own build output, scratch and caches only (list them first); never another session's files.

## Layout
- docs/  research notes (NAVAL_FEASIBILITY.md, BUILDINGS_FEASIBILITY.md)
- art/   placeholder Blender sources + tools; renders in art/out/ (git-ignored)
- runtime/ prototype BepInEx plugin (later phase)
