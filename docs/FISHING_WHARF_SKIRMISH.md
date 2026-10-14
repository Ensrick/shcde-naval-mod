# Fishing Wharf skirmish prototype

**Historical prototype instructions (2026-10-14):** the author rejected the
Iolla source. Its tracked renderer was retired; the ignored source scene still
awaits cleanup. Do not run the
old render/rebuild commands below. Fishing mechanics and the approved sailor
and fish assets remain. The currently installed visual still uses the legacy
Iolla atlas until a replacement is reviewed and installed. See
`art/fishing/BOAT_SOURCE_SEARCH_2026-10-14.md`.

The Fishing Wharf is an independent Hunter Hut variant in the **Food** build
page. Ordinary Hunters retain their original button and work routine. On a
valid coast, the game charges the native Hunter Hut cost, creates the owned
workplace, and tags that exact building as a fishery. Five existing peasants
walk to it. Once all five board, its Iolla fishing boat makes varied sea trips
within 24 tiles, waits while fishing, returns, and one worker carries 12 Fish
to the nearest available owned Granary. The selected Granary shows a Fish icon
and a count out of the provisional 100-Fish cap. Stock, worker identities and
in-flight cargo are saved with the map; Fish never aliases Meat.

This is a **playable production placeholder**, not a finished fifth food.
Fish does not feed people, change food variety/popularity, trade in the market,
or occupy native Granary capacity. The selected native Hunter Hut art is also
a building placeholder; the separate boat sprites show five crew and four bob
phases, without net-casting art yet. Multiplayer is disabled.
Keep the plugin enabled when loading a save with an active fishing boat; crew
suspension is stored in the save and requires this controller to restore them.

## Player test

1. Launch a single-player skirmish on a map with broad **sea**, build a Keep,
   Granary and enough idle peasants, and stock enough wood for a Hunter Hut.
2. Open the Food build page. The extra side-view sailboat button above the
   Hunter is the Fishing Wharf. The ordinary Hunter button should remain
   available below it.
3. Click the shore or water immediately beside it. The placement resolver
   locates a 3×3 land-side worker building and a clear berth offshore. The
   logical wharf runs between them; the Hunter Hut building art is temporary.
   The boat's 69-cell clearance footprint still needs broad sea, so a narrow
   inlet will be rejected. Inland clicks must not build or spend wood.
4. Watch five peasants arrive and board. The boat should sail away, pause at
   sea, sail back, and send one carrier to the Granary. Select that Granary:
   **Fish: 12 / 100** appears after the first delivery. The next trip brings
   the count to 24. Native Meat remains unchanged.
5. Save and reload after a delivery. The dock, crew, boat and Fish count should
   resume without a duplicated catch. Test an ordinary Hunter elsewhere too.

If the Food button, coast rejection or Fish count is missing, save the plugin
log at `BepInEx/plugins/ByzantineNaval/ByzantineNaval.log` and the map save.
Do not infer that a paused boat has caught fish until a carrier reaches the
Granary. Full granaries hold a worker's cargo until another has space.

## Implementation and validation

- `runtime/src/FishingPlacementAction.cs`: scoped mapper 78; shoreline clicks
  resolve to a nearby land carrier and a full-clearance sea berth. Its preview
  overrides the native Hunter's land-only preview while this variant is armed.
  The actual paid land-side `CreatePrefab` is queued for the next simulation
  tick and still undergoes native build validation. It revalidates
  affordability, map epoch and coast, and tags the created Hunter by global ID.
  It checks actual resource debits afterward and removes only any shortfall;
  the native editor fixture otherwise produced a free building despite
  `bIsFree=false`.
- `runtime/src/FishingController.cs`: native Hunter and workforce detours only
  for saved tagged wharves; 5-worker roster is mod-owned because the native
  building has four safe global worker slots. Crew-board suspension and
  restoration were verified in native headless tests. The ordinary Hunter
  FSM and military ship collisions remain unchanged.
- `runtime/src/FishingGranaryPanel.cs`: read-only Fish placeholder, with its
  own saved granary ledger. Fixed native food arrays are untouched.
- `art/tools/render_fishing_sprites.py`: 30-degree camera and lighting from
  `art/sprite_config.json`, eight facings and five phase frames, five copies of
  the licensed Quaternius fisherman in the licensed Iolla hull. See
  `art/fishing/SOURCES.md`; the credit is included with the installed plugin.

Rebuild art on this workstation, using original downloads prepared per
`docs/FISHING_PROTOTYPE.md`:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b -t 2 --factory-startup art/fishing/review/fishing_source_review.blend --python-exit-code 1 --python art/tools/render_fishing_sprites.py -- --samples 16
py -3 art/tools/finish_sprites.py --assets ship_fishing
py -3 runtime/tools/pack_ship_atlases.py
py -3 art/tools/draw_fish_icon.py
pwsh -NoProfile -File runtime/install.ps1 -DryRun
```

Native test runner `runtime/test-fishing-candidate.ps1` temporarily installs
only its own candidate DLL into a headless process, then restores the accepted
DLL byte-for-byte. It refuses any already running game. The normal installer
also refuses a running game and archives the earlier plugin before copying.
