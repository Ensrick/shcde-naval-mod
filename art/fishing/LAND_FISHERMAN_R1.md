# Land fisherman outfit, round 1 — PROPOSED

**Historical source note (2026-10-14):** The boat-source scene below was
rejected and awaits local cleanup. The later fisherman scenes and fish
source remain; this R1 reproduction command is obsolete. See `SOURCES.md`.

This is a **3D review draft**, not an approved sprite set or installed worker.
The author asked for a fisherman who can walk ashore, with tan skin, hair, a
practical hat, and a revised top color while keeping the Quaternius peasant
outfit. The native game currently draws the land worker with its own peasant
sprites; the five Quaternius crew figures are baked into the boat atlas.

Source: `review/fishing_source_review.blend` (SHA-256
`D900B30739E8DCE6737BCE08A524822DD8FCA3ED32E4E7187C6BDD9E8C53D041`).
The imported Quaternius peasant outfit, base head, original face/hair texture
and animation rig stay intact. Only the head/skin shader, a derived fitted
short-hair mesh, tunic shader and bone-parented woven hat were added; legs,
boots, body geometry and pose were not edited. The hair layer derives from 259
vertices of the Quaternius head and retains its rig parent. The hat has 320
vertices and follows the Head bone. The tan skin uses the original Quaternius
`T_Superhero_Male_Dark.png` (SHA-256
`DF680CBC1967A61E85998BFAFB8F7BC0A36DD604BB3266486C4B06B1A184BB45`).

The tunic is a muted natural-linen candidate, retaining the original brown
leather trim and dark trousers. An Eastern Mediterranean linen/wool tunic is
documented by the [Museum of Byzantine Culture](https://www.mbp.gr/en/exhibit/chitonas/).
The [Metropolitan Museum's Byzantine-Egyptian linen hat](https://www.metmuseum.org/art/collection/search/443611)
supports a soft cap as another period option. **The moderate-brim woven sun
hat in this draft is a practical design inference, not a documented Byzantine
fisherman's uniform.** The source boat is Iolla under CC BY 4.0; Quaternius
body, textures and clips are CC0, with details in `SOURCES.md` and `CREDITS.md`.

Run with the source scene open, headlessly:

```powershell
& $BlenderExe -b art/fishing/review/fishing_source_review.blend -t 2 --python art/tools/preview_fisherman_land.py
```

Four Cycles stills and an editable draft scene are written to the ignored
`review/fisherman_land_v1*` files. This local pass checked front, three-quarter,
true side and back appearance, nonempty derived hair, Head-bone hat parenting,
and the Cycles render engine. It did **not** check a complete land walk, skin
deformation in motion, a fish basket/catch, sprite-size readability, or game
integration. Those remain review gates before replacing the native land worker.
