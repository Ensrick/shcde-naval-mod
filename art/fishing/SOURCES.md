# Fishing prototype sources

- **Fishing boat: Tartane source under review.** The author provided fan3d's
  [Tartane](https://blendswap.com/blend/14709), bundled under CC BY 3.0.
  Blender 4.4 opened the source, including its packed textures. The 22.36 m
  hull is being evaluated uniformly scaled to 14.98 m with five 1.7018 m
  crew markers; see [TARTANE_R1.md](TARTANE_R1.md). The author liked that hull
  and crew scale, with scope recorded in [APPROVALS.md](APPROVALS.md). A separate
  furled-rig candidate is in [TARTANE_R2.md](TARTANE_R2.md). The source is a later
  tartane, so its rigging/deck details need a period review. No replacement
  sprite or game install exists yet. The author rejected Iolla and its review
  rounds; its earlier atlas remains only as a legacy installed visual, and
  its attribution stays in `CREDITS.md` until replaced. Historical research
  and alternatives are in
  [BOAT_SOURCE_SEARCH_2026-10-14.md](BOAT_SOURCE_SEARCH_2026-10-14.md).
- **Male Peasant outfit/body and Universal Animation Libraries 1/2**, Quaternius,
  CC0. Original source copies and accompanying licence texts are under
  `assets/quaternius/`, copied from the sibling's original assets, not its edited
  soldiers. The copied licence identifies **Modular Character Outfits – Fantasy**;
  the head comes from the original **Superhero Male Full Body** base. [Quaternius](https://quaternius.com),
  [UAL1](https://quaternius.com/packs/universalanimationlibrary.html),
  [UAL2](https://quaternius.com/packs/universalanimationlibrary2.html).
- **Hair_Beard and Hair_Long**, Quaternius,
  [Universal Base Characters](https://quaternius.com/packs/universalbasecharacters.html),
  CC0 1.0 Universal. The original glTF/BIN models and strand textures in
  `assets/quaternius/` were copied from the sibling repo's verified, human-made
  donor set. `preview_fisherman_land_v2.py` verifies their hashes and fits them
  to the fisherman's Head bone; no sibling model or source asset is edited.
- **European mackerel (`Scomber scombrus`)**, Randibu,
  [3D Model Pack – Mediterranean and River Fish](https://randibu.itch.io/3dfish),
  CC BY 4.0 (source page checked 2026-10-10). The author downloaded
  `FIshes_Itchio_2026.zip`, SHA-256
  `86CFC02E17E4D3378AE1162B57034D7B8AAFCB3CE5D8F24CCED1DA4EA75D2F2E`.
  Keep the original archive outside git, attribute Randibu in any distributed
  renders/assets, and record which model and texture files a render uses.

This directory is a separate naval asset assembly. Never edit sibling models.
The old boat assembly and sprite renderer were retired with Iolla. Keep the
fisherman and fish source assets; build a replacement hull and renderer only
after its model and crew scale are reviewed. Preserve hands; do not author
fingers independently.
Record source hashes, dimensions, seats, working positions, waterline and
exported animation timing as the art is refined.
