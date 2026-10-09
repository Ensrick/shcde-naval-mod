# One-slot faction shipyard — implementation contract

State on 2026-10-09: **PROPOSED**, not installed or live tested. The original
[shipyard render](../art/shipyard/round1/preview.png) is ready for visual review;
the one-slot faction rule and coastal geometry are implemented as offline-only
`ShipyardPlan` with passing checks. No structure or recruitment UI is in-game yet.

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

The candidate `ShipyardPlan.TrySite` conservatively assumes a **7 x 7 all-land**
native footprint, a three-cell-wide seaward slip, an entrance on the opposite
side, and a berth eight cells beyond the first sea cell. It reuses the current
69-cell hull, but is not native placement proof. The visual round-1 shipyard
render depicts a **6 x 6 half-water** footprint; reconcile these before art
deployment, including four orientations and the cursor ghost.

Next gate: choose and statically audit a persistent, owned, selectable native
carrier with no unrelated production and no singleton collision. If Dock 109
is selected, extend ownership only in a version-fingerprinted, exact-scope
creation hook and audit selection, destruction, deletion, save/load and native
placement. Keep native placement validation in force; add coastal conditions,
never replace all of its checks with a custom “valid” result. Then expose an
exact public Byzantine Lord identity query from the owning plugin or SDK,
connect the one-slot panel and purchase queue, and run offline and author-led
in-game QA. This game install is shared; no game was launched for this design.
