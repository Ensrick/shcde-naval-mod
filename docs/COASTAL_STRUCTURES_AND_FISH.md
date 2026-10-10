# Coastal docks, troop boarding and fishing

Updated 2026-10-04. Current design and implementation queue. This supersedes the
September building recommendations where they conflict. **A playable Fishing Wharf
placeholder is deployed in version 0.2.1; the military Dock, troop transport,
and Fish as a consumable food remain future work.**

The fishing prototype passes paid coastal construction, five-person
staffing/boarding, two native sea trips and granary deliveries, and actual
save/load. Version 0.2.0 added a Food-menu build button, fishing boat art, and
a selected-Granary Fish count. See [skirmish test](FISHING_WHARF_SKIRMISH.md)
for player steps and limits. Version 0.2.1 lets shore/water clicks resolve to
a land worker carrier and sea berth. Fish remains a separate saved ledger; native food
consumption is still a release gate.

The author reports that movement now works on the installed 0.1.6 build. Preserve
that baseline. This feedback does not establish transport, combat, mixed land/ship
orders, patrol or heavy-traffic support. See [movement evidence](NATIVE_MOVEMENT_INTEGRATION.md).

### N-12 incremental stock review (0.2.6 installed, author QA pending)

The separate Fish save now records each Granary's owner as well as its global ID.
Old version-one saves migrate by adopting the owner of the live Granary; a
destroyed or captured Granary loses its old Fish. The native Granary food report
and Trading Food overview now display the player's read-only Fish icon and
aggregate count, while the selected Granary still displays its local count.
The native trade screen is **not** enabled for Fish, and the icon is not a
clickable buy/sell control. Fish is not consumed and does not affect popularity.
This is installed from a committed-source guarded bundle; the author's visual
review is still required. The native fishing fixture passed its two deliveries
and save/load, but the old runner timed out after the PASS result (see the
[completion incident](incidents/2026-10-09_FISHING_TEST_COMPLETION.md)). Its
capacity probe found `r_MaxGoodStackAmount = 0` on the new native Granary, so
the next round must identify a different native storage rule before replacing
the provisional 100-Fish ceiling.

## Requested experience

- Coastal structures can only be placed on a usable sea coast.
- A dock provides berths where the existing ships stop to load and unload troops.
- A separate fishing building sends autonomous worker boats out, varies their
  fishing locations, visibly casts nets, and brings the catch home.
- **Fish is a distinct food**, with its own stock, consumption and presentation.
  Do not implement the old proposal to disguise native meat as fish.
- Preserve the three faction ships and ordinary buildings/units. All military
  ship kinds retain the planned ability to transport troops.

Interpretation: "NPC economic structure" means a player-owned workplace whose
fishermen work automatically, like other production workers. A neutral trading
port would be a separate feature.

Fishing suits the theme: the Metropolitan Museum describes fishing as an important
Byzantine trade in its entry for a bowl dated 1000–1300. This supports the subject,
not a particular yield or building design. [Museum source](https://www.metmuseum.org/art/collection/search/473100).

## First delivery: a usable coastal dock

The author additionally requested a separate naval-style recruitment building
with **one warship slot**. It chooses Cog for Crusader, Dromon for Byzantine,
and the Arabic warship for Arabic and Bedouin Lords. See
[the one-slot shipyard contract](SHIPYARD_ONE_SLOT.md). The building carrier,
panel and production are not yet implemented; do not treat the original art
candidate or offline rule checks as an installed Dock.

Start with a Dock that provides one operational berth and a land muster point.
Its eventual panel queues ship construction and shows the berthed ship's manifest,
capacity, Load and Unload controls. Costs and construction time remain balance
parameters; first prove placement, ownership and docking with existing ships.
Fisheries get their own smaller working berth so they do not monopolize warship berths.

A dock site consists of four named regions, rotated together in four orientations:

| Region | Required checks |
|---|---|
| Land building footprint | Native build rules, owner, bounds, cost and collision checks still apply. Initially use a building on land with an appropriately positioned jetty. |
| Land entrance and muster area | Connected walkable land at a usable height; troops must actually reach it. A cliff, wall, isolated pocket or entrance blocked by the dock is invalid. |
| Water berth | Every cell of the ship's clearance footprint must be valid sea. Current warships use **69 cells within 9×9**. A sea tile beside the building is not enough. |
| Approach and boarding connector | A hull-clear route from the berth out to surrounding navigable water, plus an explicit short connector from the land loading point to the ship's boarding point. The art, pier collision and connector must agree. |

The current radius-four hull means the ship's **centre cannot touch the beach**.
Fit the berth and pier to that geometry; never shrink collision at docks just to
make a ship appear closer. The pier must not occupy cells the ship needs to sail
through. Reserve its water obstruction explicitly even if it is an art overhang;
do not put ground troops on arbitrary sea tiles to simulate boarding.

Check static terrain, pier overlap and access for the placement ghost and again
at the committed build. A ship temporarily passing through a future berth should
not permanently invalidate coastal construction, but construction must not place
a solid pier through it. Berth acquisition, launching and departure also perform
fresh dynamic clearance checks. Existing boats occupying the berth cause a queue,
not overlapping spawns or a second payment.

Use one placement/berth service for player, editor and eventual AI requests.
Preserve native placement rejection; add coastal rejection only within our exact
placement scope. Keep a reason for rejection (no sea access, insufficient room,
blocked land entrance, etc.). Store orientation, entrance, berth, ownership and
stable building identity in versioned mod save data; slots are lookup hints only.

### Building implementation decision still to make

The dormant identifiers are real: `STRUCT_DOCK=109`, mappers `195..198`, and the SE
scale table gives them scale 7. **They are not a turnkey owned dock.** On the pinned
native baseline, creation at RVA `0xB47E0` sets the requested owner to zero when
the structure type is `0x6d` (109), then writes it into the record's owner field.
Record base is manager + `0x5c + slot*0x32c`; owner is record + `0xd6`.
This is static evidence, not a live owned-dock test.

Audit that type's placement, selection, damage, ownership, deletion and save/load
before choosing it. Compare it with an independently tagged owned carrier. The
old Barracks proposal brings training-ground subbuildings and finder isolation;
do not choose it solely because the Garrison used it. The chosen carrier must
support multiple docks without registering as or replacing a faction barracks.
Use guarded native extensions where needed, rather than bypassing placement or
writing an owner back every tick. No carrier is accepted yet.

## Boarding follows the dock proof

First prove a **dock-to-dock** voyage. This is a first milestone, not a decision to
forbid beach landings permanently. Start with two infantry passengers, then the
current ten-slot test capacity. The earlier medium-Dromon suggestion of 50 remains
a later balance trial; cavalry and siege cargo require separate rules.

1. Reserve seats and send selected eligible troops to the dock's reachable muster
   point. Only an owned, stationary ship with the berth lease can board them.
2. Transfer them one at a time through an audited passenger suspension operation:
   preserve global identity, health, equipment, variants and population accounting;
   correctly remove their independent pathing, combat, selection and spatial entries.
3. The ship may leave after loading, or the player may cancel loading and sail.
   Release outstanding reservations; do not pull distant troops aboard.
4. At the destination, reserve reachable free land positions and restore passengers
   through the matching native reattachment operation. Blocked exits leave them
   safely aboard. Never unload across a wall or cliff to the nearest arbitrary land.

The existing experimental transport remains **disabled**: hiding units and
rewriting their coordinates does not correctly suspend and restore them. See the
specific defects in [the transport audit](NAVAL_IMPLEMENTATION_PLAN.md#second-milestone-safe-troop-transport).
Save/load, cancellation, destruction of either dock, captured/lost ownership and
sinking must have explicit recovery paths. An offshore sinking policy still
needs author review before combat with passengers is enabled.

## Fishing Wharf and worker boat

Proposal: one boat per staffed wharf initially, using a distinct economic boat
identity and smaller footprint matched to its eventual art. Reuse the sea-route,
collision and order services; do not treat it as a warship with a free food timer.
Exact worker count, replacement cost, catch size and trip times are unbalanced.

```mermaid
flowchart LR
  A[Staffed wharf] --> B[Sail to reachable fishing spot]
  B --> C[Stop and cast nets]
  C --> D[Haul catch into boat]
  D --> E[Return to reserved berth]
  E --> F[Unload into wharf]
  F --> G[Carry fish to granary]
  G --> A
```

Choose varied reachable fishing spots inside a bounded home range, outside ship
lanes and reserved berths. Start with ordinary sea rather than requiring a new
map resource. Reserve spots to spread boats out. Random choices use saved
simulation state, never wall-clock time; reloading must not reroll a catch or
create a second boat. Depletion or visible shoals are optional later design work.

The catch exists in one place at a time: boat hold, wharf storage, worker load or
granary. Commit each transfer once. No consumable food is credited until delivery.
Full storage, an occupied berth, no route or an unstaffed building makes the
operation wait or return; it does not generate fish elsewhere. Fish aboard a
destroyed boat is lost. Deleting the home building must stop replacement launches
and resolve its worker, boat and stored/carrying stock without duplication.

The first art set will need a small hull with readable crew, eight-way sailing,
stationary net-casting/hauling, cargo indication, and land-worker carry frames.
Reuse suitable licensed human-authored assets where possible. Prototype logic
can use placeholders; a stopped timer is not acceptance of visible net fishing.

## Fish as a fifth food: feasible direction, unproven integration

The game exposes 25 native goods and four food stock/enable fields. **Do not append
an enum and index past those arrays.** The proposed route is independent saved
Fish stock per granary, with adapters for the native economy and presentation.
The sibling mod's Medium armour has this pattern for storage, worker batches,
capacity accounting, trade and saves. That source is useful precedent, not proof
of a working fifth food, and must not be edited from this chat.

| Integration | Required result before Fish is complete |
|---|---|
| Storage and hauling | Fish stock is tied to actual owned granaries, shares their capacity, reserves delivery space, and is lost/recovered consistently when buildings or carriers disappear. |
| Consumption | Fish can feed a population by itself and in mixed diets at every ration setting, with the native consumption cadence and no double consumption. Audit fractional demand and starvation handling. |
| Food variety/popularity | Fish counts as a distinct available, enabled food. Proposal: retain the existing maximum variety bonus initially rather than adding an unbalanced fifth-tier bonus. This balance choice is not approved yet. |
| Granary/HUD | Fish icon, count, allow/disallow control, totals, remaining food time and shortage feedback agree with consumption. Do not temporarily relabel meat. |
| Market | Separate buy/sell stock and configurable prices, with capacity checks and native-style feedback. |
| AI | AI can staff fisheries, recognize Fish as edible stock, handle its enabled state and later trade it; the same commands apply to humans and AI. |
| Save/load and compatibility | Save granary identity, stock, in-flight loads and work states. No borrowed native field, stale slot ownership or alteration of existing food counts. Check coexistence with other food/economy mods. |

The installed SE 2.12.0 exposes `OnPlayerFoodConsumptionTick`, but its arguments
only include player and base consumption amount. Local implementation runs at
the base-demand calculation; its Post event is **not** evidence that actual food
was consumed. It does not supply an extra food slot, food selection or starvation
handling. A full native food-cycle audit and probably additional guarded hooks
are required. Simply subtracting Fish from this demand would leave fish-only
populations and the native food UI inconsistent.
[Official event documentation](https://rawra-stronghold-crusader.gitlab.io/shcde-script-extender/api/SHCDESE.EventAPI.Player.PlayerFoodConsumptionTickEventArgs.html).

## Work order and acceptance

| Gate | Work | Evidence required |
|---|---|---|
| N-08a, next | Audit/select building carrier; implement coastal placement and berth geometry | Four orientations; valid coast accepted; inland, river, cliff, obstructed entrance, undersized bay and map edge rejected; ordinary buildings unchanged; owned selection/delete/save work. |
| N-08b | Dock/undock existing ships; ship production queue | Hull-clear arrival/departure, reservations and blocked-berth waiting; pay once, spawn once, cancel/refund policy; save/load. |
| N-04 / N-05 | Safe loading and unloading at two docks | Identity and native spatial membership preserved; two then ten passengers, competing reservations, cancellation, blocked exits, mid-operation saves and destruction. |
| N-11 | Fishing wharf and autonomous small boat | Complete visible trip and delivery; no catch without return; blocked berth, lost worker/boat, full storage and save/load do not duplicate stock. |
| N-12 | Real Fish economy | Fish-only, mixed and disabled-Fish diets at all rations; consistent capacity/totals/variety, trade and UI; depletion and granary destruction; existing four foods unchanged. |
| N-07 | AI dock/transport/fishing use | Explicit naval-map profile first; one repeatable AI crossing and one productive fishery before general fleet strategy. |

N-11 and N-12 need an early resource/consumption feasibility probe before expensive
fishing artwork. Keep production disabled if the food adapters are incomplete.
Each gate gets its own evidence and small author review; do not silently deploy
several unfinished features on top of accepted sailing. Multiplayer remains deferred.

## Source ledger for the next implementer

- Native baseline SHA-256: `FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2`.
  Export: `ranger-sprite-prototype/vendor/runtime-research/Serpens66/_inspect/CrusaderDE-Native-Baseline/<hash>/exports/decompiled-functions.c`, `FUN_1800b47e0` (line 103383).
- SE local source commit `f8d51730fcb54b25af43d3c9348d57db058e077f`:
  `API/BuildingScales.cs` (dock scale), `Detours/BulkBuildingDetours.cs:601`
  (placement), `Interop/GameBuilding.cs:73` (owner), `Interop/Enums.cs`
  (fixed goods), `Interop/GamePlayerResources.cs:2097` (food fields),
  `Detours/BulkPlayerDetours.cs:77` (demand hook), `:214` (2/3/4-type popularity
  switch), `API/GamePlayerManagerAPI.cs:1989` (four allowed-food cases).
  Paths relative to `shcde-script-extender/src/SHCDESE.BepInEx/`.
- Installed `000shcdese/SHCDESE.dll`: ILSpy confirms `OnPlacementValidation`,
  `OnGoodsyardAddGood` and the consumption event argument type. Post placement
  may add a block; `CustomValidationRules` replaces the native verdict. Preserve
  all native refusals and scope changes to the exact custom placement.
- Sibling source inspected read-only, HEAD `47f58c67e5116f4c9d71c40aff7b4ca9a6776955`:
  `shcde-byzantine-mod/runtime/economy/armorer-ui/MediumState.cs` and
  `MediumEconomy.cs`. Separate saved batches/racks and native capacity adapters
  are implemented there. This pass did not test or certify that economy.
- Current movement geometry: `runtime/src/ShipFootprint.cs`, `WaterMap.cs` and
  `ShipCollision.cs`. Reuse their terrain/clearance rules; the September
  "three neighbouring sea tiles" test is insufficient.

No game was launched, no DLL or configuration was changed, and no sibling files
were modified for this design pass.
