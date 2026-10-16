"""REJECTED R7 haul experiment on the preserved Tartane; not a game action.

The existing R6 walk/turn/cast frames are unchanged. After landing, twelve
brail lines draw the weighted rim into a pouch; the caster retrieves the
handline while sampling a reversed, full-body Quaternius throw motion. This is
a diagnostic probe. Visual review found a rigid cage and no convincing
hand-over-hand pull. Do not promote this to game art; see tartane_r7/changes.md.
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
import render_tartane_crew_cast_r6 as r6
import render_tartane_five_stations_r5 as stations
import tartane_crew_locomotion_r6 as motion
import render_tartane_deck_walk_r4 as poses

START_OFFSETS = r6.START_OFFSETS
HAUL_BEGIN = motion.CAST_END + 1
CLOSE_END = HAUL_BEGIN + 14
LIFT_END = CLOSE_END + 35
GATHER_END = LIFT_END + 16
LAST_FRAME = START_OFFSETS[-1] + GATHER_END
REVIEW_FRAMES = tuple(range(90, LAST_FRAME + 1, 5)) + (LAST_FRAME,)


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def pose_haul(rig, local, actions, destination):
    if local <= motion.CAST_END:
        motion.set_actor_pose(rig, local, actions, destination)
        return
    x, y = destination
    rig.rotation_mode = "XYZ"
    rig.location = (x, y, r3.base.deck_height(x, y))
    rig.rotation_euler.z = math.pi if y > 0 else 0.0
    # Work from the complete human-authored clip. Reversing its arm/torso
    # travel makes a draw stroke; the unaltered idle anchors both ends.
    end_throw = poses.pose_from_action(rig, actions["OverhandThrow"], 32)
    rest = poses.pose_from_action(rig, actions["Idle_Loop"], 0)
    if local <= CLOSE_END:
        t = smooth((local - motion.CAST_END) / (CLOSE_END - motion.CAST_END))
        source = {name: end_throw[name].lerp(rest[name], 0.30 * t)
                  for name in rest}
    elif local <= LIFT_END:
        t = (local - CLOSE_END) / (LIFT_END - CLOSE_END)
        source_frame = 27 - 22 * smooth(t)
        pulled = poses.pose_from_action(rig, actions["OverhandThrow"], round(source_frame))
        # Preserve whole-body motion but keep the sailor planted on the deck.
        source = {}
        for name in rest:
            lower = name.lower()
            influence = 0.22 if lower.startswith(("thigh", "calf", "foot", "toe", "ball")) else 0.65
            if lower in {"root", "pelvis"}:
                influence = 0.22
            source[name] = rest[name].lerp(pulled[name], influence)
    else:
        t = smooth((local - LIFT_END) / (GATHER_END - LIFT_END))
        pulled = poses.pose_from_action(rig, actions["OverhandThrow"], 5)
        source = {name: pulled[name].lerp(rest[name], t) for name in rest}
    poses.apply_pose(rig, source)


def add_brails():
    material = r3.base.material("R7_flax_brail_lines", (0.43, 0.34, 0.21), roughness=1.0)
    curve = bpy.data.curves.new("R7_brail_lines", "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = 0.009
    curve.bevel_resolution = 1
    lines = []
    for _ in range(12):
        line = curve.splines.new("POLY")
        line.points.add(2)
        lines.append(line)
    obj = bpy.data.objects.new("R7_brailed_cast_net", curve)
    bpy.context.scene.collection.objects.link(obj)
    curve.materials.append(material)
    return obj, lines


def set_net_shape(net, center, radius, depth, hand, frame):
    """Form a hanging pouch, rather than sliding an open disc onto the deck."""
    strands, rope, weights, brails = (net[key] for key in
                                     ("strands", "rope", "weights", "brails"))

    def point(ring, spoke):
        fraction = ring / r3.RINGS
        angle = 2 * math.pi * spoke / r3.SPOKES
        # A closed lip is narrow. The belly stays wider to hold fish.
        belly = math.sin(math.pi * fraction)
        breadth = radius * (0.50 * belly + 0.13 * fraction)
        return Vector((center.x + breadth * math.cos(angle),
                       center.y + breadth * math.sin(angle),
                       center.z - depth * fraction + 0.006 * math.sin(angle * 3 + frame * .08)))

    for spoke in range(r3.SPOKES):
        for ring in range(r3.RINGS + 1):
            strands[spoke].points[ring].co = (*point(ring, spoke), 1)
    for ring in range(r3.RINGS + 1):
        for spoke in range(r3.SPOKES + 1):
            strands[r3.SPOKES + ring].points[spoke].co = (*point(ring, spoke % r3.SPOKES), 1)
    for index, weight in enumerate(weights):
        weight.location = point(r3.RINGS, index)
    for index, brail in enumerate(brails):
        edge = point(r3.RINGS, index * 4)
        through = center + (edge - center) * 0.42 + Vector((0, 0, .12))
        for p, location in enumerate((center, through, edge)):
            brail.points[p].co = (*location, 1)
    halfway = hand.lerp(center, .5) + Vector((0, 0, -.12))
    for p, location in enumerate((hand, halfway, center)):
        rope.points[p].co = (*location, 1)
    return point(r3.RINGS, 0)


def update_retrieval(net, local, hand, release_hand):
    if local <= motion.CAST_END:
        r3.NET_TARGET = net["target"]
        center, radius, _ = r3.update_net(net["strands"], net["rope"],
                                          net["weights"],
                                          max(0, local - motion.CAST_BEGIN),
                                          hand, release_hand)
        # These lines lie along the net until the draw starts.
        for index, brail in enumerate(net["brails"]):
            outer = net["weights"][index * 4].location
            for p, location in enumerate((center, center.lerp(outer, .5), outer)):
                brail.points[p].co = (*location, 1)
        return center, radius, 0.0
    side = 1 if net["target"].y > 0 else -1
    if local <= CLOSE_END:
        t = smooth((local - HAUL_BEGIN + 1) / (CLOSE_END - HAUL_BEGIN + 1))
        center = net["target"] + Vector((0, 0, .24 * t))
        radius = 1.65 * (1 - t) + .72 * t
        depth = .055 * (1 - t) + .62 * t
    elif local <= LIFT_END:
        t = smooth((local - CLOSE_END) / (LIFT_END - CLOSE_END))
        center = net["target"].lerp(
            Vector((net["destination"][0], side * 2.45, 1.76)), t)
        center.z += .24 * (1 - t)
        radius, depth = .72, .62
    else:
        t = smooth((local - LIFT_END) / (GATHER_END - LIFT_END))
        center = Vector((net["destination"][0], side * (2.45 - 0.38 * t),
                         1.76 + .06 * t))
        radius, depth = .72 * (1 - .22 * t), .62 * (1 - .22 * t)
    set_net_shape(net, center, radius, depth, hand, local)
    return center, radius, depth


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    output = Path(args[0]).resolve()
    frames = tuple(int(f) for f in args[1].split(",")) if len(args) > 1 else REVIEW_FRAMES
    view = args[2] if len(args) > 2 else "close"
    audit_only = len(args) > 3 and args[3] == "no-render"
    if view not in {"close", "overview"} or any(f < 0 or f > LAST_FRAME for f in frames):
        raise ValueError("Invalid haul review view/frame")
    r3.prepare_source_hull()
    actions = r3.import_actions()
    actions["Walk_Loop"] = bpy.data.actions["Walk_Loop"]
    crew = r3.make_crew(actions)
    r6.freeze_rig_actions(crew)
    nets = []
    for index, item in enumerate(crew):
        before = set(bpy.data.objects)
        strands, rope, weights = r3.build_net()
        brail_object, brails = add_brails()
        x, y = item["xy"]
        side = 1 if y > 0 else -1
        target = Vector((x + stations.TARGET_X_OFFSETS[index], side * stations.NET_DISTANCE, .095))
        nets.append({"strands": strands, "rope": rope, "weights": weights,
                     "brails": brails, "target": target, "destination": item["xy"],
                     "objects": set(bpy.data.objects) - before})
    release_hands = []
    for item in crew:
        motion.set_actor_pose(item["rig"], motion.CAST_BEGIN + r3.RELEASE_FRAME,
                              actions, item["xy"])
        release_hands.append(r3.world_hand(item["rig"]))
    r6.freeze_rig_actions(crew)
    r3.add_review_water()
    r3.configure_render("overview", output)
    stations.set_camera("overview")
    if view == "close":
        camera = bpy.context.scene.camera
        camera.location = (5, -11, 7.3)
        camera.rotation_euler = (Vector((-1.4, -1.0, 1.2)) - camera.location).to_track_quat("-Z", "Y").to_euler()
        camera.data.ortho_scale = 10.5
    records = []
    for frame in frames:
        active = []
        for index, item in enumerate(crew):
            local = frame - START_OFFSETS[index]
            if local < 0:
                motion.set_waiting_pose(item["rig"], item["xy"], actions)
            else:
                pose_haul(item["rig"], min(local, GATHER_END), actions, item["xy"])
                active.append(index + 1)
            net = nets[index]
            for obj in net["objects"]:
                obj.hide_render = local < 0
            if local >= 0:
                hand = r3.world_hand(item["rig"])
                center, radius, depth = update_retrieval(net, min(local, GATHER_END),
                                                         hand, release_hands[index])
                assert (Vector(net["rope"].points[0].co[:3]) - hand).length < 1e-5
                if local > motion.CAST_END:
                    assert radius <= stations.NET_RADIUS and depth >= 0
        r6.freeze_rig_actions(crew)
        gaps = [row["gap"] for row in r3.foot_gaps(crew)]
        assert 0 <= min(gaps) and max(gaps) <= .36, (frame, min(gaps), max(gaps))
        records.append({"frame": frame, "active_stations": active,
                        "min_foot_bone_gap": min(gaps),
                        "max_foot_bone_gap": max(gaps)})
        if not audit_only:
            bpy.context.scene.render.filepath = str(output / f"haul_r7_{view}_{frame:03d}.png")
            bpy.ops.render.render(write_still=True)
    (output / f"haul_r7_{view}_audit.json").write_text(json.dumps({
        "source": "Quaternius UAL2 OverhandThrow reversed plus UAL1 Idle_Loop",
        "crew": len(crew), "offsets": START_OFFSETS,
        "land": motion.CAST_END, "close": CLOSE_END,
        "lift": LIFT_END, "gather": GATHER_END, "frames": records,
    }, indent=2), encoding="utf-8")
    print("TARTANE_HAUL_R7", json.dumps({"crew": len(crew), "frames": len(frames)}))


if __name__ == "__main__":
    main()
