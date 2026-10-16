"""Headless R6 five-sailor curved deck approach and staggered cast review.

All five R12 rigs move to their own rail-side stations on one preserved
Tartane. Casts are staggered; each sailor has an independently tracked net.
This stops before the still-unbuilt haul and fish-transfer actions.
"""

import json
import sys
from pathlib import Path

import bpy
from mathutils import Vector

TOOLS = Path(__file__).resolve().parent
sys.path.insert(0, str(TOOLS))
import render_tartane_cast_r3 as r3
import render_tartane_five_stations_r5 as stations
import tartane_crew_locomotion_r6 as motion


START_OFFSETS = (0, 10, 20, 30, 40)
LAST_FRAME = START_OFFSETS[-1] + motion.CAST_END
REVIEW_FRAMES = tuple(range(0, LAST_FRAME + 1, 6)) + (LAST_FRAME,)


def set_waiting_pose(rig, destination, actions):
    motion.set_waiting_pose(rig, destination, actions)


def freeze_rig_actions(crew):
    for item in crew:
        item["rig"].animation_data.action = None


def main():
    args = sys.argv[sys.argv.index("--") + 1 :]
    output = Path(args[0]).resolve()
    frames = tuple(int(value) for value in args[1].split(",")) if len(args) > 1 else REVIEW_FRAMES
    audit_only = len(args) > 2 and args[2] == "no-render"
    view = args[3] if len(args) > 3 else "overview"
    if view not in {"overview", "close"}:
        raise ValueError("R6 view must be overview or close")
    if any(frame < 0 or frame > LAST_FRAME for frame in frames):
        raise ValueError("Invalid coordinated casting frame")

    r3.prepare_source_hull()
    actions = r3.import_actions()
    actions["Walk_Loop"] = bpy.data.actions["Walk_Loop"]
    crew = r3.make_crew(actions)
    freeze_rig_actions(crew)
    net_sets = []
    for item in crew:
        before = set(bpy.data.objects)
        strands, rope, weights = r3.build_net()
        created = set(bpy.data.objects) - before
        x, y = item["xy"]
        side = 1 if y > 0 else -1
        target = Vector((x + stations.TARGET_X_OFFSETS[len(net_sets)],
                         side * stations.NET_DISTANCE, 0.095))
        assert abs(target.y) - stations.NET_RADIUS > stations.RAIL_ENVELOPE
        net_sets.append({"strands": strands, "rope": rope, "weights": weights,
                         "objects": created, "target": target})
    # Fully opened nets on the same rail must not tangle at this station plan.
    for i, a in enumerate(net_sets):
        for j, b in enumerate(net_sets[i + 1 :], i + 1):
            if a["target"].y * b["target"].y > 0:
                assert (a["target"] - b["target"]).length > 2 * stations.NET_RADIUS, (
                    f"nets at stations {i+1} and {j+1} overlap"
                )
    release_hands = []
    for item in crew:
        rig = item["rig"]
        motion.set_actor_pose(rig, motion.CAST_BEGIN + r3.RELEASE_FRAME,
                              actions, item["xy"])
        release_hands.append(r3.world_hand(rig))
    freeze_rig_actions(crew)
    r3.add_review_water()
    r3.configure_render("overview", output)
    stations.set_camera("overview")
    if view == "close":
        camera = bpy.context.scene.camera
        camera.location = (5.0, -10.0, 7.5)
        camera.rotation_euler = (Vector((-1.4, -0.8, 1.2)) - camera.location).to_track_quat("-Z", "Y").to_euler()
        camera.data.ortho_scale = 9.2

    records = []
    for global_frame in frames:
        active = []
        centers = []
        for i, item in enumerate(crew):
            rig, destination = item["rig"], item["xy"]
            local = global_frame - START_OFFSETS[i]
            if local < 0:
                set_waiting_pose(rig, destination, actions)
            else:
                motion.set_actor_pose(rig, min(local, motion.CAST_END),
                                      actions, destination)
                active.append(i + 1)
            net = net_sets[i]
            visible = local >= 0
            for obj in net["objects"]:
                obj.hide_render = not visible
            if visible:
                hand = r3.world_hand(rig)
                r3.NET_TARGET = net["target"]
                center, radius, _ = r3.update_net(
                    net["strands"], net["rope"], net["weights"],
                    max(0, min(local, motion.CAST_END) - motion.CAST_BEGIN),
                    hand, release_hands[i]
                )
                assert (Vector(net["rope"].points[0].co[:3]) - hand).length < 1e-5
                centers.append({"station": i + 1, "center": center,
                                "radius": radius, "local_frame": local})
        freeze_rig_actions(crew)
        gaps = [row["gap"] for row in r3.foot_gaps(crew)]
        assert 0 <= min(gaps) and max(gaps) <= 0.36, (
            f"frame {global_frame}: deck foot-bone gaps {min(gaps)}..{max(gaps)}"
        )
        roots = [Vector(item["rig"].location[:2]) for item in crew]
        nearest = min((a - b).length for i, a in enumerate(roots)
                      for b in roots[i + 1 :])
        assert nearest > 0.75, f"frame {global_frame}: crew roots overlap"
        # The full-size nets have separate landing circles; partial airborne
        # cloth may overlap in projection and remains a visual review item.
        for i, a in enumerate(centers):
            if a["local_frame"] < motion.CAST_BEGIN + r3.LAND_FRAME:
                continue
            for b in centers[i + 1 :]:
                if b["local_frame"] < motion.CAST_BEGIN + r3.LAND_FRAME:
                    continue
                assert (a["center"] - b["center"]).length > a["radius"] + b["radius"]
        records.append({"frame": global_frame, "active_stations": active,
                        "min_foot_bone_gap": min(gaps),
                        "max_foot_bone_gap": max(gaps),
                        "nearest_crew_root": round(nearest, 3),
                        "deployed_nets": sum(c["local_frame"] >= motion.CAST_BEGIN + r3.LAND_FRAME
                                             for c in centers)})
        if not audit_only:
            bpy.context.scene.render.filepath = str(output / f"crew_cast_r6_{global_frame:03d}.png")
            bpy.ops.render.render(write_still=True)
    r3.NET_TARGET = Vector((-1.38, -5.0, 0.095))
    (output / "crew_cast_r6_audit.json").write_text(json.dumps({
        "crew_count": len(crew), "start_offsets": START_OFFSETS, "view": view,
        "stations": [{"number": i + 1, "deck": item["xy"],
                      "water": [round(float(v), 3) for v in net_sets[i]["target"]]}
                     for i, item in enumerate(crew)],
        "frames": records,
    }, indent=2), encoding="utf-8")
    print("TARTANE_CREW_R6", json.dumps({"crew": len(crew),
                                        "frames": len(frames),
                                        "last": LAST_FRAME}))


if __name__ == "__main__":
    main()
