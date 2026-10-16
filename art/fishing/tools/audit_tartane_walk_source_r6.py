"""Read-only headless measurements of the source walk and fisherman forward axis."""

import json
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import render_tartane_cast_r3 as r3


def world_point(obj, point):
    return obj.matrix_world @ point


def main():
    out = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
    out.parent.mkdir(parents=True, exist_ok=True)
    r3.prepare_source_hull()
    actions = r3.import_actions()
    rig = r3.make_crew(actions)[2]["rig"]
    rig.location = (0, 0, 0)
    rig.rotation_euler.z = 0
    action = bpy.data.actions["Walk_Loop"]
    r3.attach_action(rig, action)
    rows = []
    for frame in range(0, 41):
        bpy.context.scene.frame_set(frame)
        bpy.context.view_layer.update()
        values = {}
        for name in ("foot_l", "foot_r", "hips", "head"):
            bone = rig.pose.bones.get(name)
            if bone:
                values[name] = [round(float(v), 5) for v in world_point(rig, bone.matrix.translation)]
        rows.append({"frame": frame, "bones": values})
    # The eye meshes distinguish visual forward from the armature's nominal axis.
    eyes = []
    for obj in bpy.data.objects:
        if (obj.type == "MESH" and obj.name.startswith(("Eyes", "Eyebrows"))
                and obj.parent == rig):
            center = sum((obj.matrix_world @ vertex.co for vertex in obj.data.vertices), Vector()) / max(1, len(obj.data.vertices))
            eyes.append({"name": obj.name, "center": [round(float(v), 5) for v in center]})
    payload = {"action_range": list(action.frame_range), "rows": rows, "eyes": eyes,
               "rig_scale": list(rig.scale), "bone_names": list(rig.pose.bones.keys())}
    deck = bpy.data.objects["pont"]
    inv = deck.matrix_world.inverted()
    hits = {}
    for x in (-2.4, -2.2, -2.0, -1.8, -1.6):
        sample = []
        for step in range(-15, 4):
            y = step / 10
            origin = inv @ Vector((x, y, 6))
            down = (inv.to_3x3() @ Vector((0, 0, -1))).normalized()
            hit, *_ = deck.ray_cast(origin, down)
            sample.append([y, bool(hit)])
        hits[str(x)] = sample
    payload["deck_hits"] = hits
    out.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    print("R6_WALK_SOURCE", json.dumps({"action_range": payload["action_range"],
                                        "eye_centers": eyes[:2], "samples": len(rows)}))


if __name__ == "__main__":
    main()
