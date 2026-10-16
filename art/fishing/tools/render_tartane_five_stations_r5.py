"""Headless review of one outward-facing cast station for each Tartane sailor.

Run Blender with the ignored, author-supplied tartaneV2.blend loaded in memory:
  blender -b tartaneV2.blend --factory-startup --python-exit-code 3 \
    --python render_tartane_five_stations_r5.py -- OUTPUT_DIR \
    [overview|port|starboard] [comma-separated local frames] [render|no-render] [stations]

Five independent 70-frame walk/settle/cast actions are evaluated. They are
presented sequentially for review, not spliced into a continuous haul cycle.
The existing hull, R12 fishermen and R3 net geometry are not saved or edited.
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
import render_tartane_deck_walk_r4 as r4


FRAMES = (0, 8, 16, 24, 30, 35, 43, 52, 61, 69)
WALK_DISTANCE = 1.32
RAIL_OFFSET = 0.30
NET_DISTANCE = 5.0
TARGET_X_OFFSETS = (-1.20, 0.0, 0.0, 0.0, 0.0)
RAIL_ENVELOPE = 2.27  # half-width of the preserved 4.54 m R1 hull
NET_RADIUS = 1.65


def reset_crew(crew, actions):
    for item in crew:
        rig = item["rig"]
        x, y = item["xy"]
        rig.location = (x, y, item["deck_z"])
        rig.rotation_euler.z = math.pi if y > 0 else 0
        r3.attach_action(rig, actions["Idle_Loop"])
    bpy.context.scene.frame_set(0)


def set_actor_pose(rig, frame, actions, destination):
    x, y = destination
    side = 1 if y > 0 else -1
    walk_y = y + side * RAIL_OFFSET
    final_heading = math.pi if side > 0 else 0
    if frame <= r4.WALK_END:
        t = frame / r4.WALK_END
        wx = x - WALK_DISTANCE * (1 - t)
        rig.location = (wx, walk_y, r3.base.deck_height(wx, walk_y))
        rig.rotation_euler.z = math.pi / 2
        r3.attach_action(rig, actions["Walk_Loop"])
        bpy.context.scene.frame_set(frame)
        # Freeze the complete sampled gait before another crew member samples
        # a different local time in the coordinated sequence.
        r4.apply_pose(rig, {bone.name: bone.matrix_basis.copy()
                            for bone in rig.pose.bones})
    elif frame <= r4.SETTLE_END:
        start = r4.pose_from_action(rig, actions["Walk_Loop"], r4.WALK_END)
        rest = r4.pose_from_action(rig, actions["Idle_Loop"], 0)
        t = (frame - r4.WALK_END) / (r4.SETTLE_END - r4.WALK_END)
        t = t * t * (3 - 2 * t)
        current_y = walk_y + (y - walk_y) * t
        rig.location = (x, current_y, r3.base.deck_height(x, current_y))
        rig.rotation_euler.z = (1 - t) * math.pi / 2 + t * final_heading
        r4.apply_pose(rig, {name: start[name].lerp(rest[name], t) for name in start})
    else:
        rig.location = (x, y, r3.base.deck_height(x, y))
        rig.rotation_euler.z = final_heading
        r3.blend_cast_with_standing(rig, frame - r4.CAST_BEGIN, actions)
    bpy.context.view_layer.update()


def set_camera(view):
    if view == "overview":
        location, target, size = (17, -20, 19), (0, 0, 1.5), 20.2
    elif view == "port":
        location, target, size = (0, -31, 9.5), (0, -0.5, 4.1), 24.0
    elif view == "starboard":
        location, target, size = (0, 31, 9.5), (0, 0.5, 4.1), 24.0
    else:
        raise ValueError(view)
    camera = bpy.context.scene.camera
    camera.location = location
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.ortho_scale = size


def main():
    args = sys.argv[sys.argv.index("--") + 1 :]
    output = Path(args[0]).resolve()
    view = args[1] if len(args) > 1 else "overview"
    frames = tuple(int(value) for value in args[2].split(",")) if len(args) > 2 else FRAMES
    audit_only = len(args) > 3 and args[3] == "no-render"
    selected = ({int(value) for value in args[4].split(",")}
                if len(args) > 4 else set(range(1, 6)))
    if view not in {"overview", "port", "starboard"} or any(
        frame < 0 or frame > r4.CAST_END for frame in frames
    ) or not selected or not selected.issubset(set(range(1, 6))):
        raise ValueError("Invalid R5 view or local frame")
    assert NET_DISTANCE - NET_RADIUS > RAIL_ENVELOPE
    r3.prepare_source_hull()
    actions = r3.import_actions()
    actions["Walk_Loop"] = bpy.data.actions["Walk_Loop"]
    crew = r3.make_crew(actions)
    strands, rope, weights = r3.build_net()
    r3.add_review_water()
    r3.configure_render("overview", output)
    set_camera(view)

    records = []
    for actor_index, item in enumerate(crew):
        if actor_index + 1 not in selected:
            continue
        reset_crew(crew, actions)
        rig, destination = item["rig"], item["xy"]
        side = 1 if destination[1] > 0 else -1
        target = Vector((destination[0] + TARGET_X_OFFSETS[actor_index],
                         side * NET_DISTANCE, 0.095))
        # The R3 procedure reads this target only while evaluating this one
        # station. Restore it after the review to leave R3's default intact.
        r3.NET_TARGET = target
        set_actor_pose(rig, r4.CAST_BEGIN + r3.RELEASE_FRAME, actions, destination)
        release_hand = r3.world_hand(rig)
        for frame in frames:
            set_actor_pose(rig, frame, actions, destination)
            hand = r3.world_hand(rig)
            net_frame = max(0, frame - r4.CAST_BEGIN)
            center, radius, _ = r3.update_net(
                strands, rope, weights, net_frame, hand, release_hand
            )
            feet = r3.foot_gaps(crew)
            gaps = [row["gap"] for row in feet]
            assert min(gaps) >= 0 and max(gaps) <= 0.36, (
                f"station {actor_index+1} frame {frame}: deck gap {min(gaps):.3f}..{max(gaps):.3f}"
            )
            assert (Vector(rope.points[0].co[:3]) - hand).length < 1e-5
            positions = [Vector(c["rig"].location[:2]) for c in crew]
            closest = min((a - b).length for i, a in enumerate(positions)
                          for b in positions[i + 1 :])
            assert closest > 0.75, f"station {actor_index+1} frame {frame}: crew roots overlap"
            if frame >= r4.CAST_BEGIN + r3.LAND_FRAME:
                assert abs(center.y) - radius > RAIL_ENVELOPE, (
                    f"station {actor_index+1} net lies across rail"
                )
            records.append({
                "station": actor_index + 1, "side": "starboard" if side > 0 else "port",
                "frame": frame,
                "deck_position": [round(v, 3) for v in destination],
                "water_target": [round(float(v), 3) for v in target],
                "actor_position": [round(float(v), 3) for v in rig.location],
                "min_foot_bone_gap": min(gaps), "max_foot_bone_gap": max(gaps),
                "nearest_crew_root": round(closest, 3),
                "net_radius": round(radius, 3),
            })
            if not audit_only:
                bpy.context.scene.render.filepath = str(
                    output / f"r5_{view}_station{actor_index+1}_{frame:02d}.png"
                )
                bpy.ops.render.render(write_still=True)
    r3.NET_TARGET = Vector((-1.38, -5.0, 0.095))
    (output / f"r5_{view}_audit.json").write_text(json.dumps({
        "crew_count": len(crew), "stations": [
            {"station": item["station"], "side": item["side"],
             "deck_position": item["deck_position"], "water_target": item["water_target"]}
            for item in records if item["frame"] == frames[0]
        ],
        "walk_source": "Quaternius UAL1 Walk_Loop",
        "cast_source": "Quaternius UAL2 OverhandThrow + UAL1 Idle_Loop blend",
        "frames": records,
    }, indent=2), encoding="utf-8")
    print("TARTANE_R5", json.dumps({"view": view, "stations": len(selected),
                                  "crew": len(crew), "samples": len(records)}))


if __name__ == "__main__":
    main()
