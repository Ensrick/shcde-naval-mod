# Replacement fishing vessel: source search (2026-10-14)

## Author's acceptance boundary

The Iolla boat and all of its boat-only review rounds are rejected. Tracked
review files/scripts are retired; ignored local source and generated files
remain pending cleanup because automated deletion was rejected. Retain the
approved fisherman and mackerel work. The replacement must read as a wooden
Mediterranean vessel of approximately AD 900–1400 and hold several 1.7018 m
(5 ft 7 in) sailors at credible scale. Do not stretch a smaller model merely
to create a larger silhouette. Do not put a sourced model in the sprite
pipeline before verifying its licence and Blender compatibility.

## Strongest historical basis

**Yenikapı 14 (YK 14)** is the best design and scale reference. The excavation
study dates it to about AD 900, describes an approximately 14.5 m long,
3.5–4.0 m wide, lightly built Byzantine coastal vessel, and identifies a
single lateen sail and two quarter rudders. That is approximately 8.5 sailor
heights long and 2.1–2.4 sailor heights wide. It was a *merchant/coastal*
vessel, not an excavated fishing boat; fishing gear and workflow would be our
fictional adaptation. The dissertation is research reference, not an asset
licence or a downloadable mesh.

- Michael R. Jones, excavation/reconstruction abstract and dissertation:
  https://oaktrust.library.tamu.edu/items/ec8fa2de-89a1-4f32-8e1a-733634ffc839
- Institute of Nautical Archaeology, Yenikapı project:
  https://nauticalarch.org/projects/yenikapi-byzantine-shipwrecks-project/

**Les Sorres X** is a second, later Mediterranean reference: a late-14th-century
Catalan coastal boat around 9.5–10 m long, possibly with lateen sail and oars.
It transported fish, probably preserved, but is not proof of a fishing vessel
that cast nets. Its smaller hull is a poor primary size match for our five
fishermen. The government report has a CC BY-NC-ND label; use documented facts
for research, do not copy/adapt its protected drawings or redistribute the
museum's scan. No downloadable licensed mesh was found.

- Generalitat de Catalunya report: https://drac.cultura.gencat.cat/handle/20.500.12368/420?locale-attribute=en
- Museu Marítim de Barcelona display: https://www.mmb.cat/en/exhibitions/les-sorres-x/

## Mesh candidates actually found

| Candidate | Good points | Blocking point / verdict |
|---|---|---|
| [Serçe Limanı 11th-century reconstruction, TurboSquid](https://www.turbosquid.com/3d-models/ma-serce-sea-cloth/1628988) | ~15 m eastern Mediterranean ship; commercial model exists | Merchant vessel, not fishing; the seller lists Maya 2018/V-Ray-only workflow and millions of polygons. Do not buy until the seller supplies a Blender-readable sample/conversion and licence review. |
| [Yenikapı 12, TurboSquid](https://www.turbosquid.com/FullPreview/1991360) | Archaeologically based Byzantine vessel, Blender/OBJ variants | About 9.24 × 2.64 m and likely ninth-century; smaller than the author's target and outside/at edge of requested dates. Not primary. |
| [Falkuša gajeta, TurboSquid](https://www.turbosquid.com/3d-models/3d-sailing-boat-falkusa-gajeta-1299561) | Genuine Mediterranean fishing type, FBX/OBJ source | Documented form is much later; the cited fishing regatta begins in 1593. Anachronistic for our period. |
| [Greek kaiki, Sketchfab](https://sketchfab.com/3d-models/low-poly-greek-fishing-boat-315a83fe28014d2f890acbe16f04a26f) | Downloadable CC BY low-poly working boat | Creator provides no AD 900–1400 date; modern/traditional appearance and scale would need major reconstruction. No direct adoption. |
| [Medieval Fishing Sailboat, CGTrader](https://www.cgtrader.com/3d-models/watercraft/historic-watercraft/medieval-lake-fishing-boat-wooden-freshwater-rowboat) | FBX/OBJ and detailed textures at modest listed cost | Seller gives no archaeology, regional provenance or dimensions; title also says freshwater rowboat. Historical/size match unproven. |
| [Generic CC0 fishing boat, Innerscene](https://www.innerscene.com/tools/library/3d-parts/fishing-boat-3c5a6bfd) | Downloadable GLB, 8.713 × 3.481 m, clear CC0 label | Added 2026, no period/design provenance; too small as a five-crew primary hull. |

The search covered archaeology repositories, museum collections, Sketchfab,
CGTrader, TurboSquid, BlenderKit, OpenGameArt and other free-model libraries,
using English and Mediterranean-language terms. No ready-to-import licensed
mesh with an established 900–1400 Mediterranean *fishing* provenance and the
required scale was found. A marketplace tag is not historical evidence.

## Recommended next art milestone

Build an original, editable 14–15 m single-lateen coastal hull with YK 14 as
historical reference, not as a copied mesh/plan. Five 1.7018 m mannequins should
fit working positions and clear the sail, gunwale and cargo space. Model the hull,
rudders, mast, yard, benches and net gear as named, separable objects. Produce
front/side/top/three-quarter views with sailor scale markers before detailed
textures or sprite output. Record original geometry, source citations, actual
dimensions and the object's licence in `SOURCES.md` and `CREDITS.md`. Keep the
existing installed boat as an explicitly rejected legacy visual until a
replacement atlas is approved and installed under the shared game-install gate.

## Renewed search: an actual model to test (2026-10-14)

The first search imposed an unnecessarily narrow requirement: that a ready-made
mesh itself document an AD 900–1400 fishing provenance. For a sprite source we
can instead adapt a licensed Mediterranean hull if its proportions and deck
actually work with the fisherman. The author subsequently supplied the file;
the headless Blender audit is in [TARTANE_R1.md](TARTANE_R1.md). On 2026-10-15,
the author approved its hull and five-crew scale as a working base, recorded in
[APPROVALS.md](APPROVALS.md); the full rig and game art are not approved or installed.

**First candidate: [fan3d's Tartane on BlendSwap](https://blendswap.com/blend/14709).**
The author provides a 5.47 MB Blender source under CC BY. This is an actual
wooden Mediterranean lateen-sail vessel with much more potential deck room than
the rejected Iolla. The Accademia della Crusca's maritime-history entry
documents 14th-century Catalan references to tartana nets/fishers and the
single-mast lateen form, though the *specific BlendSwap model* depicts a later
17th-century tartane. A maritime-history catalogue describes later fishing
tartanas as generally 16–20 m long; **that is a reference range, not a measured
dimension of fan3d's mesh**. The author supplied the download. Its bundled
licence specifies CC BY 3.0; provenance and hashes are in `CREDITS.md`.

- Model/source/licence: https://blendswap.com/blend/14709
- Download gate: https://blendswap.com/blend/14709/download
- Period/type evidence: https://www.linguadelmare.it/schede-lessicali/tartana/20
- Later boat size/use reference: https://storia.dh.unica.it/risorse/s/asmsa/item/6745

**Validation gate:** open the old `.blend` with current headless Blender,
identify/edit the hull, mast, sails and rigging, measure its native dimensions,
and put five 1.7018 m fisherman stand-ins on the *usable* deck. If they fit
without distorting the hull, simplify later-era rigging/deck ornaments, add
fishing gear, then render a same-camera, all-facing sprite-size comparison.
Do not stretch a small hull to manufacture crew space. If the source has
compatibility or layout defects, the backup candidate is the [CC BY Greek
kaiki](https://sketchfab.com/3d-models/low-poly-greek-fishing-boat-315a83fe28014d2f890acbe16f04a26f)
(Blender/FBX/GLB, but scale and era unverified), and the original YK14-inspired
hull remains the historically tighter fallback.
