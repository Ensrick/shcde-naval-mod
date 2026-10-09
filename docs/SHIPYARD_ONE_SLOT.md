# One-slot faction shipyard — implementation contract

State on 2026-10-09: **PROPOSED**, not installed or live tested. The original
[shipyard render](../art/shipyard/round1/preview.png) is ready for visual review;
the one-slot faction rule and coastal geometry are implemented as offline-only
`ShipyardPlan` with passing checks. No structure or recruitment UI is in-game yet.
The author's current priority is functionality with placeholder art: the native
footprint must actually straddle land and sea, and a ship must have space to
spawn and take its first step seaward.

## Author's current selection rule

The naval-style building is a separate coastal shipyard, with one recruitment
slot rather than the Barracks roster. That slot chooses the warship from the
building owner's Lord identity, not from a global faction setting:

| Lord | One displayed and recruited warship |
|---|---|
| Crusader | Cog |
| Byzantine, by exact custom Lord identity | Dromon |
| Arabic or Bedouin | Arabic warship, currently the Dhow placeholder |

The author said “Arabic or Bedouin Lord: Arabic warship” and “The others also
matching the lord.” The editor's three existing ship entries are unaffected.
Native Lord types 1, 2, 6 and 7 use Arabic/Mosque buildings; the custom
Byzantine Lord deliberately shares native Crusader type 0. Therefore native
type 0 is **insufficient** to identify Byzantine. The recruitment action must
read the exact Byzantine Lord identity that `ByzantinePreview` owns; it must
not guess from the native type, portrait, config value or a private field.

For the owning preview plugin, the smallest stable bridge is a **public,
read-only, tri-state query** such as `TryIsByzantineLord(int owner,
out bool isByzantine)`. A successful query must resolve the current Lord's
native unit ID, use the preview route's exact global-ID/owner tag and its AI
metadata validation, and return `false` when no current Lord identity can be
proved. The naval plugin may then use native type for ordinary Crusader versus
Arabic/Bedouin Lords and the exact boolean for Byzantine. A missing bridge
must disable the ambiguous choice rather than give a Byzantine owner a Cog.
The preview source files are currently held by another session; this naval
change does not edit or reflect into them.

## Building and berth requirements

- Place the structure only on a usable sea coast, with a native-valid building
  footprint and a land entrance connected to the owner's Keep.
- Reserve a clear 69-cell ship berth outside the narrow visual slipway, plus a
  clear approach. A temporarily occupied berth queues a ship; it must not
  produce overlapping ships or debit twice.
- The one visible button shows the appropriate vessel's full-body image, cost,
  and availability. Clicking it checks owner, affordability and berth again on
  the simulation tick. A completed purchase creates exactly one existing ship
  carrier with its kind tag; no native peasant recruitment action is used.
- Multiple shipyards can coexist. Their global IDs, facing, berth and pending
  purchases survive save/load. Deletion, capture, blocked berth and cancel must
  have explicit payment/reservation recovery. Ordinary Barracks, Engineer's
  Guilds, Cathedrals and fishing wharves remain unchanged.
- Use one selection panel through `ByzantineSdk.GameBuildingUIAPI`, attached
  only to an exactly tagged owned shipyard. The SDK currently hides the three
  Barracks recruit panels, so any other native carrier panel must be scoped and
  hidden separately.

## Unresolved carrier decision — do not bypass this

`STRUCT_DOCK=109` and four mapper orientations exist, with SE scale 7, but
the audited native constructor at RVA `0xB47E0` sets Dock's owner to zero.
The old Stone Barracks carrier creates three training-ground subbuildings and
has player-registry finder effects. Neither is an accepted owned shipyard.

The candidate `ShipyardPlan.TrySite` now requires a **7 x 7 mixed footprint**:
four land rows and three sea rows, rotated to the coastline, with a connected
land entrance opposite the water. Beyond the structure's sea edge it requires
a three-cell-wide clear mouth, the full 69-cell hull berth, and one complete
first sailing step. The first two checks use independent land/sea predicates;
the native placement verdict must also pass. Offline tests cover all four
coastal directions, blocked land, blocked berth, blocked mouth, blocked first
step, no entrance, and an all-land site. This is geometric proof only, **not**
a claim that a native Dock has been placed.

Static audit of the native baseline's `FUN_18007B060` tile validator, exported
`decompiled-functions.c` lines 70520-70521, found an explicit water-tile
exception for mapper values `0xC3..0xC6` (the four Dock mappers). The game's
mapper setup assigns them facing values 0, 2, 4, 6 (lines 84559-84569), and
the Script Extender gives each a seven-tile scale. This supports trying the
native Dock as the mixed-domain carrier; it does **not** prove that every 7x7
Dock cell is accepted at a particular shoreline, that its entry tile works,
or that the building is owned. At RVA `0xB47E0`, Dock creation still forces
owner 0. A native test must verify post-creation owner correction, selection,
demolition and save/load before any production button is installed. Keep the
current 6x6 visual as an unused placeholder until orientation and footprint
alignment are observed in game.

Next gate: choose and statically audit a persistent, owned, selectable native
carrier with no unrelated production and no singleton collision. If Dock 109
is selected, extend ownership only in a version-fingerprinted, exact-scope
creation hook and audit selection, destruction, deletion, save/load and native
placement. Keep native placement validation in force; add coastal conditions,
never replace all of its checks with a custom “valid” result. Then expose an
exact public Byzantine Lord identity query from the owning plugin or SDK,
connect the one-slot panel and purchase queue, and run offline and author-led
in-game QA. This game install is shared; no game was launched for this design.

An explicit opt-in `HeadlessShipyardAudit` has been added to source version
0.2.3 and strengthened in the current uninstalled 0.2.5 candidate. After a guarded
install from committed bytes, the **author** can run
`runtime/test-headless.ps1 -Scenario shipyard-audit -AuditMap <local-map-path>`
with the game closed. It loads that map in hidden editor mode, scans for the
mixed footprint in each matching native orientation, calls native placement
without bypassing its rules, and logs the created building's global ID,
owner before/after `SetOwner`, land/sea native occupancy, access tile and full
berth plus first-step clearance after construction. It never saves the map.
The script refuses a running game or an exposed window and preserves logs.
Even a PASS here establishes only carrier creation, immediate owner correction
and land access; it does not prove later selection, save/load, demolition,
recruitment or the Byzantine Lord identity bridge. The source is not currently
installed, and this audit has not been run.

The separate `ShipyardBook` now holds one paid order per stable building global
ID. It charges only when an order is accepted, retains that order if the berth
or native spawn is blocked, serializes the paid state without a second debit,
and refunds once on cancellation, destruction or capture. If a refund fails,
the order remains recorded for recovery. The native spawn adapter must either
create and tag exactly one ship or delete its partial creation before reporting
failure. Offline checks exercise repeated clicks, blocked berths, failed spawns,
save/load, cancellation and capture. This ledger is **not connected to an
in-game recruitment button** while Dock ownership and exact Lord identity are
unverified.
