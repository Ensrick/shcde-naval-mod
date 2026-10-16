"""Record exact R5 source/media hashes and the two headless audit ranges."""

import hashlib
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parents[3]
ROUND = ROOT / "art/fishing/tartane_r5"
INPUTS = (
    "art/fishing/assets/fan3d_tartane/tartaneV2.blend",
    "art/fishing/review/fisherman_heavy_wear_r12_standing.blend",
    "art/fishing/assets/quaternius/UAL1_Standard.glb",
    "art/fishing/assets/quaternius/UAL2_Standard.glb",
    "art/fishing/tools/render_tartane_cast_r3.py",
    "art/fishing/tools/render_tartane_deck_walk_r4.py",
    "art/fishing/tools/render_tartane_five_stations_r5.py",
    "art/fishing/tools/render_tartane_crew_cast_r5.py",
    "art/fishing/tools/make_tartane_r5_review.py",
    "art/fishing/tools/make_tartane_r5_crew_gif.py",
)
MEDIA = (
    "crew_cast_staggered.gif", "all_five_nets_deployed.png",
    "crew_moving_to_stations.png", "five_casting_stations.gif",
    "five_casting_stations.png", "starboard_station2_net.png",
    "starboard_station4_net.png", "port_station5_net.png",
)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    individual = json.loads((ROOT / "art/out/tartane_r5_audit_final/r5_overview_audit.json").read_text())
    coordinated = json.loads((ROOT / "art/out/tartane_r5_crew_audit/crew_cast_audit.json").read_text())
    a, b = individual["frames"], coordinated["frames"]
    assert len(individual["stations"]) == 5 and len(a) == 350
    assert len(coordinated["stations"]) == 5 and len(b) == 102
    assert b[-1]["deployed_nets"] == 5
    all_frames = a + b
    lowest = min(row["min_foot_bone_gap"] for row in all_frames)
    highest = max(row["max_foot_bone_gap"] for row in all_frames)
    closest = min(row["nearest_crew_root"] for row in all_frames)
    assert 0 <= lowest and highest <= 0.36 and closest > 0.75
    manifest = {
        "schema": "byzantine_review_manifest/1",
        "round": "Tartane R5 five casting stations",
        "state": "PROPOSED",
        "author_facing": True,
        "renderer": "cycles-review",
        "renderer_gate": "pending: source review camera/lighting, not the final eight-facing atlas path",
        "baseline_commit": "b4eabd4",
        "blender": "4.4.0",
        "inputs": {name: digest(ROOT / name) for name in INPUTS},
        "media": {name: {"sha256": digest(ROUND / name),
                          "bytes": (ROUND / name).stat().st_size} for name in MEDIA},
        "gates": {
            "foot_bone_deck_gap_m": {"status": "provisional_pass", "range": [lowest, highest],
                                     "samples": len(all_frames)},
            "crew_root_spacing_m": {"status": "provisional_pass", "minimum": closest},
            "handline_attachment": {"status": "provisional_pass", "coverage": "each active frame"},
            "net_landing_non_overlap": {"status": "provisional_pass", "deployed_nets": 5},
            "boot_mesh_rail_collision": {"status": "not_checked"},
            "eight_facing_sprite_atlas": {"status": "not_checked"},
            "native_game": {"status": "not_checked"},
        },
        "rounds_on_same_defect": 1,
        "verdict": None,
    }
    (ROUND / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print("R5 manifest", len(a), "individual +", len(b), "coordinated frames",
          f"gap {lowest:.4f}..{highest:.4f} m", f"closest crew {closest:.3f} m")


if __name__ == "__main__":
    main()
