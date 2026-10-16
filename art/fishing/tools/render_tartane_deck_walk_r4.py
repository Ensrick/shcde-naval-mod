"""Headless five-crew Tartane deck-walk into R3 cast review.

Usage: blender -b tartaneV2.blend --factory-startup --python-exit-code 3 \
  --python render_tartane_deck_walk_r4.py -- OUTPUT_DIR [close|overview|side] \
  [comma-separated frames] [no-render]

This is a new PROPOSED 3D action round, not game art. It imports and preserves
the R3 cast, R2 fishing rig and approved R1 hull/scale.
"""

import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

TOOLS = Path(__file__).resolve().parent
sys.path.insert(0, str(TOOLS))
import render_tartane_cast_r3 as r3


WALK_END = 24
SETTLE_END = 30
CAST_BEGIN = 31
CAST_END = CAST_BEGIN + 38
CASTER = r3.CASTER_INDEX
REVIEW_FRAMES = tuple(sorted(set(range(0, CAST_END + 1, 3)) | {CAST_END}))


def pose_from_action(rig, action, frame):
    r3.attach_action(rig, action)
    bpy.context.scene.frame_set(frame)
    return {bone.name: bone.matrix_basis.copy() for bone in rig.pose.bones}


def apply_pose(rig, matrices):
    rig.animation_data.action = None
    for bone in rig.pose.bones:
        bone.matrix_basis = matrices[bone.name]
    bpy.context.view_layer.update()


def set_caster_pose(rig, frame, actions, destination):
    x, y = destination
    walk_y = y - 0.30
    if frame <= WALK_END:
        t = frame / WALK_END
        # Travel is linear during the actual walk. The donor supplies the
        # complete gait; only the rig's world path is authored here.
        x = x - 1.32 * (1 - t)
        rig.location = (x, walk_y, r3.base.deck_height(x, walk_y))
        rig.rotation_euler.z = math.pi / 2
        r3.attach_action(rig, actions["Walk_Loop"])
        bpy.context.scene.frame_set(frame)
    else:
        if frame <= SETTLE_END:
            start = pose_from_action(rig, actions["Walk_Loop"], WALK_END)
            rest = pose_from_action(rig, actions["Idle_Loop"], 0)
            t = (frame - WALK_END) / (SETTLE_END - WALK_END)
            t = t * t * (3 - 2 * t)
            current_y = walk_y + (y - walk_y) * t
            rig.location = (x, current_y, r3.base.deck_height(x, current_y))
            rig.rotation_euler.z = (1 - t) * math.pi / 2
            apply_pose(rig, {name: start[name].lerp(rest[name], t) for name in start})
        else:
            rig.location = (x, y, r3.base.deck_height(x, y))
            rig.rotation_euler.z = 0
            r3.blend_cast_with_standing(rig, frame - CAST_BEGIN, actions)
    bpy.context.view_layer.update()


def main():
    args = sys.argv[sys.argv.index("--") + 1 :]
    output = Path(args[0]).resolve()
    view = args[1] if len(args) > 1 else "close"
    frames = tuple(int(value) for value in args[2].split(",")) if len(args) > 2 else REVIEW_FRAMES
    audit_only = len(args) > 3 and args[3] == "no-render"
    if view not in {"close", "overview", "side"} or any(f < 0 or f > CAST_END for f in frames):
        raise ValueError("Invalid R4 review view or frame")
    r3.prepare_source_hull()
    actions = r3.import_actions()
    actions["Walk_Loop"] = bpy.data.actions["Walk_Loop"]
    crew = r3.make_crew(actions)
    caster = crew[CASTER]["rig"]
    destination = crew[CASTER]["xy"]
    strands, rope, weights = r3.build_net()
    r3.add_review_water()
    r3.configure_render(view, output)

    # The same release pose/net placement as R3; only the preceding walk and
    # transition are new. No source scene or accepted R3 frames are changed.
    set_caster_pose(caster, CAST_BEGIN + r3.RELEASE_FRAME, actions, destination)
    release_hand = r3.world_hand(caster)
    records = []
    for frame in frames:
        set_caster_pose(caster, frame, actions, destination)
        hand = r3.world_hand(caster)
        net_frame = max(0, frame - CAST_BEGIN)
        center, radius, _ = r3.update_net(strands, rope, weights, net_frame, hand, release_hand)
        try:
            feet = r3.foot_gaps(crew)
        except AssertionError as exc:
            positions = {
                name: [round(float(v), 3) for v in caster.matrix_world @ caster.pose.bones[name].matrix.translation]
                for name in ("foot_l", "foot_r")
            }
            raise AssertionError(f"R4 frame {frame}: {exc}; caster feet={positions}") from exc
        assert (Vector(rope.points[0].co[:3]) - hand).length < 1e-5, "handline lost caster's hand"
        assert all(0 <= row["gap"] <= 0.36 for row in feet), (
            f"foot-bone/deck gap outside provisional gait range at {frame}: {feet}"
        )
        records.append({
            "frame": frame, "action": "deck walk" if frame <= WALK_END else
                "settle" if frame <= SETTLE_END else "cast net",
            "caster_xy": [round(float(v), 3) for v in caster.location[:2]],
            "min_foot_bone_gap": min(row["gap"] for row in feet),
            "max_foot_bone_gap": max(row["gap"] for row in feet),
            "net_center": [round(float(v), 3) for v in center],
            "net_radius": round(radius, 3),
        })
        if not audit_only:
            bpy.context.scene.render.filepath = str(output / f"r4_{view}_{frame:02d}.png")
            bpy.ops.render.render(write_still=True)
    (output / f"r4_{view}_audit.json").write_text(json.dumps({
        "crew_count": len(crew), "walk_source": "Quaternius UAL1 Walk_Loop",
        "cast_source": "Quaternius UAL2 OverhandThrow blended with UAL1 Idle_Loop",
        "frames": records,
    }, indent=2), encoding="utf-8")
    print("TARTANE_R4", json.dumps({"view": view, "frames": len(frames), "crew": len(crew)}))


if __name__ == "__main__":
    main()
