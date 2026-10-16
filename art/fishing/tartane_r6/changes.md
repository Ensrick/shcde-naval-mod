# Tartane R6 — deck locomotion correction (PROPOSED)

The author rejected R5 because the five fishermen glide sideways and do not visibly turn when moving. R5 is preserved at commit `ea42d06`; its stationary casting positions and approved R1 hull scale remain the base. No sprite atlas or game install has been changed.

| Acceptance condition | R6 evidence | State |
|---|---|---|
| Sailors face the way they travel, then turn toward the rail | Measured world-facing vector against root velocity; 0 of 200 walking comparisons exceed 45 degrees. Close motion review included. | Author accepted this concept motion: “That's good” |
| Feet stay on deck with less glide | 222 planted-foot samples average 0.01578 m/frame; full five-crew sequence has 0.0382–0.3511 m foot-bone/deck gap. | PROPOSED; boot mesh contact still needs inspection |
| All five keep their casting stations and nets | 132 combined frames, five landed nets and handline checks pass. | PROPOSED |
| Preserve the approved hull and fisherman | R1 hull source and R12 fisherman are read-only inputs with SHA-256 in `manifest.json`. | Preserved in this art candidate |

## Root cause and correction

The imported R12 fisherman rig uses quaternion object rotation. R5 wrote `rotation_euler.z`, which left the *visible* rig heading unchanged. The previous review checked root coordinates and deck height, but not the rig's world-facing vector. R5 also staged each walk outside the rail, then moved the root back inward while turning outward. Finally, it covered 1.32 m in 24 frames of a 32-frame in-place donor gait.

R6 makes the object's `XYZ` rotation mode explicit before setting its heading. The walk approaches each existing casting station from the deck's interior. Its route gradually turns each sailor toward the rail while he is still walking; the remaining turn finishes at the station without a sideways root slide. The source `Walk_Loop` is sampled over 40 frames, then blended into the existing idle before the unchanged R3 throw sequence. No finger, garment, net or hull geometry is edited.

## Checks

- Replayed the real R12 rig, original UAL1 walk and actual R5/R6 motion code headlessly on the author-supplied Tartane. R5 is RED: all 120 walking comparisons face 90 degrees away from actual root travel, with mean planted-foot travel 0.06557 m/frame. R6 is GREEN on this diagnostic: zero of 200 walking comparisons exceed 45 degrees, maximum deviation 24.6477 degrees, mean planted-foot travel 0.01578 m/frame (222 planted-foot samples). During the stationary turn, R6 planted-foot travel averages 0.01928 m/frame, with a 0.03495 m/frame maximum over 84 samples. These are bone/contact proxies, not a visual-quality verdict.
- The complete staggered five-crew R6 action passed 132 sampled global frames: deck foot-bone gap 0.0382–0.3511 m, minimum crew-root separation 1.956 m, each active handline attached, five separate deployed nets and nonoverlapping landed circles. The donor clip is Quaternius UAL1 `Walk_Loop` (CC0), and the cast remains UAL2 `OverhandThrow` blended with UAL1 `Idle_Loop` (CC0).
- Remaining checks: boot mesh/rail collisions, 8 sprite facings, game-scale readability, net haul and catch transfer. The author accepted the R6 deck movement as shown, but the whole asset remains **PROPOSED** and has not passed the game-renderer or in-game gates. The previous numerical R5 pass did not predict its visible failure.

## Review media

- `five_crew_walk_turn_cast.gif`: coordinated five-crew overview at real frame timing.
- `deck_walk_turn_close.gif`: closer view of the approach and railward turn at real frame timing.
- `walk_turn_cast_detail.jpg`: nine close views of the center sailor's approach, turn and cast entry.

See [REPRODUCE.md](REPRODUCE.md) for the exact headless commands. This is Cycles concept lighting and camera, not the final atlas renderer.
