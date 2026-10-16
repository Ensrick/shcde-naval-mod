"""Pin R6 review inputs/media and bounded RED/GREEN locomotion evidence."""

import hashlib
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parents[3]
ROUND = ROOT / "art/fishing/tartane_r6"
INPUTS = (
    "art/fishing/assets/fan3d_tartane/tartaneV2.blend",
    "art/fishing/review/fisherman_heavy_wear_r12_standing.blend",
    "art/fishing/assets/quaternius/UAL1_Standard.glb",
    "art/fishing/assets/quaternius/UAL2_Standard.glb",
    "art/fishing/tools/render_tartane_cast_r3.py",
    "art/fishing/tools/render_tartane_deck_walk_r4.py",
    "art/fishing/tools/render_tartane_five_stations_r5.py",
    "art/fishing/tools/render_tartane_crew_cast_r5.py",
    "art/fishing/tools/audit_tartane_walk_source_r6.py",
    "art/fishing/tools/audit_tartane_locomotion_r6.py",
    "art/fishing/tools/tartane_crew_locomotion_r6.py",
    "art/fishing/tools/render_tartane_crew_cast_r6.py",
    "art/fishing/tools/make_tartane_r6_review.py",
)
MEDIA = ("five_crew_walk_turn_cast.gif", "deck_walk_turn_close.gif",
         "walk_turn_cast_detail.jpg")


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    locomotion = json.loads((ROOT / "art/out/tartane_r6_locomotion_audit.json").read_text())
    full = json.loads((ROOT / "art/out/tartane_r6_full_audit/crew_cast_r6_audit.json").read_text())
    red, green = locomotion["failed_R5"], locomotion["candidate_R6"]
    frames = full["frames"]
    assert len(frames) == 132 and frames[-1]["deployed_nets"] == 5
    assert red["heading_above_45_degrees"] > 0
    assert green["heading_above_45_degrees"] == 0
    assert green["planted_foot_mean_m_per_frame"] < 0.025
    low = min(row["min_foot_bone_gap"] for row in frames)
    high = max(row["max_foot_bone_gap"] for row in frames)
    spacing = min(row["nearest_crew_root"] for row in frames)
    assert 0 <= low <= high <= 0.36 and spacing > 0.75
    manifest = {
        "schema": "byzantine_review_manifest/1",
        "issue": "N-21", "round": "Tartane R6 deck locomotion", "state": "PROPOSED",
        "failed_baseline_commit": "ea42d06", "blender": "4.4.0",
        "renderer": "cycles-review", "author_verdict": None,
        "inputs": {name: sha256(ROOT / name) for name in INPUTS},
        "media": {name: {"sha256": sha256(ROUND / name), "bytes": (ROUND / name).stat().st_size}
                  for name in MEDIA},
        "gates": {
            "failed_R5_reproduction": red,
            "candidate_R6_locomotion": green,
            "full_sequence": {"frames": len(frames), "crew": full["crew_count"],
                              "foot_bone_gap_m": [low, high],
                              "minimum_crew_root_distance_m": spacing,
                              "deployed_nets": frames[-1]["deployed_nets"]},
            "boot_mesh_rail_collision": "not_checked",
            "eight_facing_sprite_atlas": "not_checked",
            "native_game": "not_checked",
        },
    }
    ROUND.mkdir(parents=True, exist_ok=True)
    (ROUND / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print("R6 manifest", len(frames), "frames", f"gap {low:.4f}..{high:.4f} m")


if __name__ == "__main__":
    main()
