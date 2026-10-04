# Naval expansion: implementation plan and audit

Original audit 2026-10-02; status/tracking updated 2026-10-03. **Current starting point: [Coastal structures and Fish](COASTAL_STRUCTURES_AND_FISH.md).** The author accepts installed 0.1.6 movement ("All seems to work!") and asks for coastal docks, boarding berths, autonomous fishing boats and a separate Fish food. Next gate is N-08a coastal placement/berths, then docking and safe transport. This update changes documentation only. The audit snapshot below explains earlier defects; it is not the installed movement status.

Follow-up implementation: [Version 0.1.3](MOVEMENT_0.1.3.md) replaces the staged 0.1.2 candidate.
Actual headless runs have now demonstrated all three ships sailing and returning with no engineers.
Read its validation record for the exact deployed build and coverage. Version 0.1.5 adds a fixed round multi-tile navigation hull; see [its validation record](HULL_0.1.5.md). Author QA subsequently rejected its movement input/feedback. [The 0.1.6 integration record](NATIVE_MOVEMENT_INTEGRATION.md) supersedes earlier claims of movement completeness and records native input, speech and marker evidence. The evidence table below is the earlier audit snapshot, not the current installation state. Transport, combat and naval AI remain open.

## Author's current direction

- Make the three existing placeholder ships move before replacing their graphics.
- Ships sail on **sea water only**. Rivers, fords, moats, marshes and land are not sailing terrain.
- Every ship type may carry troops, with a capacity appropriate to its size and role.
- Make ships larger, with clearance and selection that agree with their visible hulls.
- Eventually show sailors and embarked troops on deck.
- Add naval combat and AI-controlled fleets/transport on naval maps.
- A downloaded Byzantine vessel is reserved for later model work: `C:/Users/danjo/Downloads/dromon-medieval-ship.zip` (53,323,748 bytes, downloaded 2026-10-01). It was located, not modified or imported. Inspect its contents, licence, dimensions and rig when art work begins.

## October 2 audit snapshot (superseded for movement, transport findings still open)

The project already implements ship identity, a water pathfinder, move-order interception, placeholder rendering, a passenger manifest and save data. Reuse those pieces selectively. The immediate problem is establishing that orders reach a tagged ship and that its native movement executor consumes our path. This has not been demonstrated by the evidence available today.

There is no verified single Script Extender setting that turns a catapult into a boat. Native land routing excludes sea in a shared navigation grid. Changing that grid globally would also affect land troops. The existing design instead supplies a separate water route to the native per-unit movement machinery. That remains the best first experiment because it could preserve native interpolation, facing and spatial registration.

The most serious transport issue is separate: changing a passenger's coordinates and visibility is not sufficient to remove and restore it correctly in the engine's spatial lists.

### Evidence captured today

| Item | Evidence / status |
|---|---|
| Repository | HEAD `8497c0be95b420679b4d9401e8c3b3838dde69a2`, September 27 install commit. Before this documentation pass, only `art/tools/__pycache__/` was untracked. |
| Installed plugin | `ByzantineNaval` 0.1.1, installed September 27 against SE 2.12.0. DLL SHA-256 `0CDB543419805A7567B14F3BCF29F42A92EBE8AE3233DABC15F73140436EF45B`, matching `runtime/installed.json`. This establishes deployment, not successful sailing. |
| Native DLL | SHA-256 `FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2`, matching the baseline used in September's native research. All RVAs below are specific to it. |
| Installed configuration | MovementMode=2, SpeedTier=3, UseRivers=true, capacity=10 for each ship. River support conflicts with the new sea-only requirement. These values were read, not changed. |
| Latest naval log | October 2, through 13:28:24 local: startup hooks, loaded art and editor buttons. No spawn/order/path/arrival trace in this session. It cannot locate the reported movement failure. |
| Script Extender source inspected | Local checkout `f8d51730fcb54b25af43d3c9348d57db058e077f`. Check API availability against the installed 2.12.0 assembly before implementing; a local checkout is not necessarily identical to the installed build. |
| Runtime proof | None performed in this pass. User reports that the existing ships do not move. |

### Relevant capabilities and gaps

| Area | Present / known | Work still required |
|---|---|---|
| Identity | All three use Catapult type 39, with an independent global-ID registry and per-ship sprites. | Keep all movement, combat, UI and statistics changes restricted to registered ships; ordinary catapults must remain unchanged. |
| Navigation | `WaterMap.cs` implements 8-direction A*, diagonal corner checks and a packed route. SE exposes `ReplaceUnitPathPlan`. | Sea-only predicate; full hull clearance; reservations; reliable execution and interruption. |
| Native execution | September decompile identifies movement executor RVA `0x1855A0`, unit loop `0x182B00`, per-unit mode `+0x90`. Mode 2 bypasses one edge validator, while mode 1 bypasses both validators at the executor. The mode-1 branch was re-read today. | Verify every required field and the carrier's state-machine interaction at runtime. Add a native-build compatibility guard before raw writes. This is not a supported general-purpose boat API. |
| Unit registration | Native routines `0x180230` -> `0x1802A0` participate in movement registration. Today's decompile read confirms the latter maintains a tile's linked unit list. | Identify the complete unlink/relocate/relink lifecycle before exposing it as a helper. Do not assume either address alone is a safe teleport call. |
| Transport | Manifest uses stable global IDs and is serialized via `ModSaveDataAPI`. | Correct passenger suspension/spatial registration, shore validation, capacity reservations and save recovery. |
| AI | SE offers simulation ticks, player data and tribe order APIs. | A naval controller, dock economy and landing planning. No working naval AI exists in the current plugin. |
| Docks | Earlier research finds dormant `STRUCT_DOCK=109` and related mapper/icon identifiers. | Enumeration entries are not proof that dock placement or production works. Investigate separately after sailing. |

Sources: [SE pathing API](https://rawra-stronghold-crusader.gitlab.io/shcde-script-extender/api/SHCDESE.API.GamePathingManagerAPI.html), [SE tile API](https://rawra-stronghold-crusader.gitlab.io/shcde-script-extender/api/SHCDESE.API.GameTileManagerAPI.html), local SE `GameUnitManagerAPI.cs`, `GameTimeManagerAPI.cs`, `GameTribeManagerAPI.cs`, and [native findings](NAVAL_FEASIBILITY.md). Local source confirms that `SetCurrentLocalTilePosition` writes coordinate/interpolation fields without updating the tile's linked unit list. The native baseline export is under `ranger-sprite-prototype/vendor/runtime-research/Serpens66/_inspect/CrusaderDE-Native-Baseline/<hash>/exports/decompiled-functions.c`.

## First milestone: one ship sails reliably

Use the existing Dromon placeholder. No model conversion, crew artwork, damage system or dock is necessary for this proof. Stage changes in this repository; do not install or launch the game as part of this research task.

1. **Instrument the order path.** Log one order ID through selection, native tribe/unit move callback, planning, path write and native position advancement. Record global ID, unit slot, terrain flags, carrier AI state, engineer assignment, `+0x90`, frozen `+0x29A`, unavailable `+0x29C`, path state/index/length, movement substep, speed and blocked-wait state. Sample progress and state changes rather than flooding every frame.
2. **Separate input from movement.** Add a developer sailing command that submits to the same simulation command queue as player orders. If it works but right-click does not, investigate HUD/command filtering. If it also fails, inspect the path/executor state. Do not diagnose an input failure by changing render code or merely adding engineers.
3. **Verify the native initial state.** Compare a moving ordinary catapult on land with the tagged ship on sea. `WritePlan` currently does not initialize `r_MovementSubstep`; that is a candidate to inspect, not a demonstrated bug. The carrier may also overwrite fields during initialization or normal AI updates. Verify timing rather than repeatedly forcing broad state resets.
4. **Try the least invasive executor mode first.** Validate mode 2 with a guarded sea route. Only use mode 1 in an isolated diagnostic with full plugin-side clearance checks; it bypasses native safety checks. Never enable it for all catapults or use a global sea-passability patch. If per-unit fields cannot coexist with the carrier FSM, investigate a narrowly scoped detour for registered ships, or compare another mobile carrier in a separate probe.
5. **Add stop, retarget and stuck recovery.** A path-state flag alone is not progress. Track coordinates/cursor advancement over simulation ticks; stop cleanly or replan with a bounded retry count. Failed new orders must not leave stale sailing plans active. Recheck the next swept hull area before advancing into it.
6. **Make sea-only authoritative.** Require `Sea`, valid map bounds and clear terrain/structure occupancy for every hull-covered tile, including the start and destination. Reject river-only tiles even if an old configuration says `UseRivers=true`. Exclude map edges and invalid terrain combinations. Keep the land pathfinding grid unchanged.

Acceptance: select, sail, stop and redirect one ship; go around a headland; reject an inland target and disconnected sea; reject a narrow gap; pause/resume and change game speed; save/load safely; verify an ordinary catapult still works. Then repeat with all three registered kinds. A stationary editor view is not a sailing test: SE `OnTick` does not run while the simulation is paused.

Use the exact approved headless test workflow when available, without opening desktop windows. Player visual QA remains necessary. Update the old [M1 test plan](TEST_PLAN_M1.md) as implementation lands: its acceptance of rivers, overlap and unverified passenger shortcuts is not the new target.

## Larger ships require a hull footprint

The existing A* treats a ship as one point. Enlarging the sprite alone would allow the hull to cut through beaches, piers and other ships.

Start with a conservative clearance radius for the movement proof, then use a heading-dependent capsule or rectangle and swept-turn checks for long hulls. Include oar clearance where appropriate. Reserve destinations and short route segments so two ships do not occupy the same berth; use waiting/replanning and deterministic tie-breaking at narrow channels. Bound pathfinding work per tick. The current packed path limit is 2,000 transitions; longer voyages need validated route segments rather than overflowing that buffer.

Choose final dimensions against the downloaded vessel, troop scale and actual map channels. Record sprite dimensions separately from the logical hull footprint. Selection bounds, projectile range checks and visual depth sorting also need validation. More facing frames may help large hulls later, but the initial proof can use the existing eight facings.

## Second milestone: safe troop transport

Keep each soldier's existing global identity, owner, HP, equipment, custom-unit/variant metadata and population accounting. Use a ship manifest, not delete-and-recreate copies. Keep operational sailors implicit in the ship purchase initially.

Before boarding is considered usable, replace these prototype shortcuts:

- `Board` sets a tile's unit-list head to zero when the passenger is at the head. That does not splice out just that passenger while preserving its neighbours.
- `ApplyPassengerFields` hides the unit and calls `SetCurrentLocalTilePosition`. The SE implementation does not unlink/relink spatial membership or establish a complete suspended-passenger state.
- `Disembark` inserts a tile head only when it is empty. That is not a general registration procedure for an occupied landing area.
- Distance alone authorizes boarding and nearby land searches authorize unloading. These checks do not establish a connected, accessible shoreline, suitable elevation, or a clear landing route.
- Pending reservations do not reduce available capacity, and live sailing orders/pending boarders are not restored from saves. Clearing a damaged manifest without restoring passenger flags could leave hidden troops stranded.

Define explicit states: `Approaching -> Boarding -> Embarked -> Disembarking -> Active`. All changes happen through simulation commands. Boarding requires an owned, stationary ship at a validated berth or landing shore; reserve a seat before redirecting a soldier. Cancel reservations on death, ownership change, replacement orders or timeout.

Implement and verify a complete passenger detach/attach helper, using the native lifecycle where possible. Prove that embarked units cannot continue independent combat, block paths, be selected or be targeted through stale spatial entries. Preserve their identity and define whether aboard troops contribute vision. On disembark, reserve connected clear land tiles and restore units gradually; keep passengers aboard if space is unavailable. Do not teleport them across cliffs, walls or inland to unrelated free tiles.

Specify sinking before combat is enabled. Initial proposal: an offshore sinking kills the passengers once, with correct ownership/population cleanup; any near-shore rescue rule is a separate design choice. Cover melee, projectile, fire, scripted deletion and save/load loss paths. Do not silently unload an entire ship through blocked coast terrain.

Acceptance: full/over-capacity boarding; two ships competing for troops; blocked beach; cancelled orders; save/load while approaching/aboard/unloading; sinking; custom Byzantine troop identity preserved; no lost, duplicated or invisible survivors. Start with two passengers, then ten, then the intended capacity.

### Capacity recommendation, not a historical constant

Use **50 additional infantry for the first medium/large Dromon balance trial** after the ten-passenger technical test. A range around 40–70 is a sensible starting design space; the final number depends on the vessel model and game balance. Do not equate a ship's entire historical complement with additional landing troops.

The Hellenic Maritime Museum describes large dromons with complements up to 300. Fissel's study reproduces a 949 inventory distinguishing 230 ship personnel serving as rowers/marines from another 70 marines. That supports a transported fighting party numbering in the dozens, but it does not specify a universal capacity for every dromon. Our proposed 50 is a gameplay choice. [Museum](https://www.hmmuseum.gr/en-us/Collections/Permanent-Exhibition/Byzantine-Era); [Fissel, 2024, printed p. 372 / PDF p. 40](https://www.nam-sism.org/Articoli/Articoli%202024/NAM%20N.%2018.%2012%20Mark%20Fissel%20Byzantium%E2%80%99s%20amphibious%20ways%20of%20war,%20810-896.pdf).

Give the Cog and Dhow their own capacities once their actual hull size/role is defined. Those labels cover different vessel sizes; a fixed historical number would be misleading. Start transport with infantry. Horses, siege equipment and exceptionally large units need explicit cargo rules and appropriate loading arrangements; they should not silently consume one infantry slot.

## Visible sailors and soldiers

Possible approaches, in increasing complexity:

1. Render a small permanent crew into the ship animations; add empty/partly loaded/full deck variants to indicate passengers.
2. Render separate crew/passenger figures at named deck sockets transformed with heading and ship motion. They are visual representatives of the manifest, not ordinary land units walking on sea tiles.
3. Add controlled ranged hardpoints representing embarked archers. This requires target acquisition, projectile origin, facing, timing and damage attribution; visible figures alone do not provide working deck combat.

Start with roughly 6–12 readable visible people, even if the manifest holds 50. This is a display/performance proposal, not a crew count. Verify hull occlusion, sail/mast overlap, owner colour and fog-of-war. CC0 base humans can provide later sailor art. The ship, waterline, crew and oars will need coordinated render layers; no new graphics are needed to validate transport first.

## Third milestone: naval combat

First prove that a moving registered ship can be targeted and damaged correctly while ordinary siege equipment remains unchanged. Give ships their own per-instance hull HP, armour, attack cooldown and range; do not change the shared catapult damage table. Verify native HP storage limits before picking numbers.

For an initial combat proof, use one controlled ranged weapon and a visible hit/sinking response. Audit targeting on sea, range/line of sight, projectile travel height, friendly fire, visibility, native kill attribution and passenger cleanup. Neutralize unwanted catapult rock attacks, engineer prompts and native auto-orders only for tagged ships.

A later Dromon can have a short forward Greek-fire arc/burst with recharge and fuel, building on the separate fire-siphoner research. Burning hulls must be a ship state; sea tiles should not be treated as ordinary flammable ground. Coastal buildings and troops above sea level need deliberate height/range checks. Ramming, grappling, ship capture and individual soldiers fighting across decks are later systems, not necessary for the first playable naval combat loop.

## Fourth milestone: docks and AI on naval maps

All player and AI naval orders should use the same validated command service: sail, stop, board, unload and attack. Use simulation ticks, not render-frame timing. This makes deterministic tests and future synchronized multiplayer possible, but does not make multiplayer already supported. The current multiplayer checks cover placement and tribe orders, not every update/entry point; fully gate the feature until synchronization is designed.

Do not assume adding a ship to an AI recruitment list or castle AIV teaches a lord to cross water. Implement a separate naval controller above the vanilla land AI. SE provides useful tribe/player APIs, but the strategy and transport decisions are ours to build.

Start with an explicit naval-map profile defining a friendly dock/berth, muster area, destination shore and sea component. Suggested sequence:

`Acquire ship -> Gather landing force -> Board -> Sail with escort -> Secure landing -> Unload -> Hand troops back to land attack AI -> Return`

The first AI acceptance test is one lord transporting one small force across one water channel without manual orders. A first repeatable crossing is more useful than speculative general fleet AI.

Then add ship production/payment, coastal dock placement, berth queues, patrols, interception, retreat/repair and alternate landing sites. Check reachable land components at both ends; avoid beaches trapped behind walls or cliffs. Base enemy decisions on the AI's allowed knowledge/visibility, not arbitrary global scans. Save operation state, reservations and manifests so loading does not restart recruitment or charge twice. Keep fleet/path budgets bounded and recover from a sunk transport or destroyed dock.

AIV layouts can later provide coastal dock/muster hints. General automatic coast selection follows the explicit-map proof. The dormant dock identifiers are leads for research; if they are incomplete, use a separately tagged production building without replacing an existing faction's barracks.

## Tracked work and review gates

These are local tracking IDs, not published GitHub issues. None is marked complete merely because code exists.

| ID | Deliverable | Gate / status |
|---|---|---|
| N-01 | Native ship orders and reliable movement | 0.1.6 native suite PASS; author reports movement works October 3. Mixed-domain orders and indefinite patrol remain unaccepted. |
| N-02 | Sea-only terrain policy and valid start/destination checks | 0.1.6 suite passes real-sea sailing and land/river rejection. |
| N-03 | Large hull clearance, turning, ship reservations | 69-cell hull, swept collision and distinct destinations pass the suite. Heavy-traffic recovery remains open; new art needs clearance review. |
| N-04 | Passenger lifecycle and native spatial registration | Required before trusting transport. |
| N-05 | Capacity, UI, saves, sinking and recovery | Required for transport QA at intended scale. |
| N-06 | Isolated naval targeting, damage and attacks | After N-01 through N-05; test without replacing native troops. |
| N-07 | One complete AI crossing | Uses the same orders as the player; explicit naval map profile first. |
| N-08a | Coastal dock placement, ownership and berth geometry | **Next.** Native dock 109 forces neutral ownership at creation; audit/select carrier. Full-hull sea berth and reachable land entrance required. |
| N-08b | Dock/undock and ship production queue | After N-08a; blocked berths wait; payments/spawns and reservations survive saves. |
| N-09 | Downloaded vessel, bigger graphics and deck crew | Preserve download now; prepare art after movement/footprint requirements settle. |
| N-10 | Multiplayer synchronization | Deferred; explicit unsupported-state guard required in the meantime. |
| N-11 | Fishing Wharf and autonomous net-fishing boats | Planned, not implemented. Complete sail/fish/return/unload/delivery loop and recovery required. |
| N-12 | Fish as a distinct food | Planned, not implemented. Independent saved stock plus granary capacity, consumption, variety, UI, trade and AI integration; no meat alias. |

Keep each author review small: movement is now accepted; next coastal placement/berths, then docking and one boarding/unloading trip. Audit Fish consumption early before investing in fishing artwork. Fishing, food integration, combat and AI have separate review gates in the current coastal plan. Record source commit, installed build, demonstrated result and remaining failures for every trial. A successful compile, a loaded plugin or a rendered ship does not establish that its gameplay works.
