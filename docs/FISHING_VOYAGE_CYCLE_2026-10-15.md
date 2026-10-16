# Fishing voyage cycle — 0.2.10 candidate (PROPOSED)

The author wants fishermen to move about the deck, cast nets occasionally,
bring the catch aboard, sail to another fishing spot, repeat, and return to the
Wharf. A fishing voyage should look like work on a boat, not a stationary timer.
This note separates the **implemented voyage decisions** from the **unrendered
crew actions** so a passing runtime test cannot be mistaken for finished art.

## Voyage decisions implemented in source

1. Five native peasant workers reach the Wharf and board as before. The vessel
   is created only with the complete crew.
2. A voyage chooses two or three stops from the dock's saved random stream.
   Each target must fit the existing full sea-water hull footprint and pass
   `ShipController.SailAutomatic`; consecutive stops must be at least eight
   tiles apart. The ship stops at each target before the work timer starts.
3. The `Fishing` phase represents casting and a short wait for the weighted
   net. `Hauling` represents pulling it aboard. The existing 480 fishing-work
   ticks are divided between the stops, approximately 2:1 cast/wait to haul.
4. Only a completed haul puts Fish aboard. The existing 12 Fish per voyage are
   divided across the planned stops (six each for two, four each for three).
   If no further spot is reachable, the boat returns with its partial catch;
   it cannot silently gain the missing share.
5. The ship returns to its home sea berth, one carrier disembarks and brings
   the catch to an owned Granary, then rejoins the crew for the next voyage.
   If the return order fails because the berth is blocked, `ReturnPending`
   retries without duplicating the catch.

The v3 Fish save adds planned/completed/total cast counts. It preserves v1/v2
one-stop voyages as one remaining cast and retains the old numeric phase IDs.
The native batch fixture will require at least two completed casts after each
of two deliveries, plus the existing native save/load and 12/24-Fish checks.

## Visual actions still required

| Runtime moment | Proposed Tartane deck action | Current evidence |
|---|---|---|
| Sailing to a stop | Crew steady themselves; one tends the helm; no cast net deployed | R1 hull and R2 secured fishing rig are concept reviews; travel rig missing |
| Arriving/stopping | Five fishermen walk to distinct rail stations rather than leaving four in placeholder idles | R5 gives each R12 fisherman a 1.32 m deck route; stations 1/3/5 face port and 2/4 face starboard. The 350 individual and 102 coordinated frames pass provisional deck-foot/crew-spacing checks. |
| `Fishing` | All five cast weighted circular nets, with starts offset so they do not move in lockstep | R5 joins five R3 casts on one hull with independent handlines and nonoverlapping landing circles. This is a Cycles concept preview, not an eight-facing game sprite or a complete haul. |
| `Hauling` | Each caster recovers his own line and net; a free sailor may help lift a heavy pouch; the catch is emptied into a tub | No convincing haul or fish-transfer action yet; raw UAL and R7 reverse-throw probes were rejected |
| Sailing to next stop | Net secured; crew relocate naturally; boat turns and leaves | Runtime can choose a distinct next destination; no ship/crew transition art |
| Returning to Wharf | Crew idle/travel pose, then carrier takes the full fish tub inland | Native carrier and Fish ledger exist; replacement Tartane and tub art not installed |

The current gear is a hand-cast circular net. Research for the R7 retrieval
probe establishes one hauler per net as the base action; a second sailor may
assist at the rail for a heavy catch. Handline tension draws the weighted rim
into a pouch, which is lifted over the gunwale and emptied into a tub. The R7
reverse-throw probe did not produce a convincing pull or net silhouette and
is explicitly **REJECTED**, not a visual completion of `Hauling`; see
`art/fishing/tartane_r7/changes.md`.

The current ship atlas supports five bob phases and eight facings, with no
fishing-action channel. Do not select the R3 cast frames by overriding stock
sprite indices or animate the five hidden native workers individually. A later
art/render integration must add explicit, synchronized travel, deck walk,
casting, waiting and hauling phases for all eight facings, with the same
waterline/pivot and hull bounds, then log the active visual phase against the
runtime dock phase. It also needs the reviewed ~15 m hull's matching atlas
canvas, sea footprint and Wharf berth; the installed Iolla legacy remains
until these gates pass.

The R4 multi-angle review and reproducible headless render commands are in
`art/fishing/tartane_r4/changes.md` (`d086300`). Its foot check is based on
foot-bone ray casts, not complete boot/rail mesh collision. The travel, haul,
fish-transfer and sprite-integration rows above remain open.

R5 supersedes the one-caster-only visual concept: its five-station review and
reproduction commands are in `art/fishing/tartane_r5/`. The runtime still has
one `Fishing` phase per stop; binding five offset deck actions to that timer is
future integration work, so the preview does not imply that this is installed.

This version is source-only. Offline tests prove deterministic accounting and
save compatibility; they do not prove that the NPC actions or boat are visible
in game. The author will assess the separate multi-angle 3D actions before
sprite export and test the eventual installed result in game.
