"""Check the R3 boat-size audition without rendering or touching the game."""

import json
from pathlib import Path

import bpy
from mathutils import Vector


out = Path(__file__).resolve().parents[1] / "fishing" / "boat_work_r3"
scene = bpy.context.scene
boat = bpy.data.objects["Iolla_Hull_Rigging_Sail_Source"]
caster = bpy.data.objects["Net_Caster_R12"]
crew = bpy.data.objects["Second_Fisherman_R12_Static"]
net = bpy.data.objects["Cast_Net_R1"]
cord = bpy.data.objects["Net_Recovery_Cord"]
boards = [obj for obj in bpy.data.objects if obj.name.startswith("Added_Floorboard_")]
corners = [boat.matrix_world @ Vector(corner) for corner in boat.bound_box]
minimum = [min(point[axis] for point in corners) for axis in range(3)]
maximum = [max(point[axis] for point in corners) for axis in range(3)]
length = maximum[1] - minimum[1]
beam = maximum[0] - minimum[0]

assert len(boards) == 26
assert len([obj for obj in bpy.data.objects if obj.type == "ARMATURE"]) == 2
assert caster.animation_data.action.name == "Fishing_Net_Cast_R2_Planted_Lower_Body"
assert not crew.animation_data or crew.animation_data.action is None
assert len(boat.data.vertices) == 7724

max_hand_gap = max_net_gap = 0.0
lowest_foot = 10.0
for eighth in range(513):
    scene.frame_set(eighth // 8, subframe=(eighth % 8) / 8)
    hand = caster.matrix_world @ caster.pose.bones["hand_r"].head
    start = cord.matrix_world @ Vector((0, 0, 0))
    end = cord.matrix_world @ Vector((0, 0, 1))
    max_hand_gap = max(max_hand_gap, (hand - start).length)
    max_net_gap = max(max_net_gap, (net.location - end).length)
    for name in ("foot_l", "foot_r"):
        lowest_foot = min(lowest_foot, (caster.matrix_world @ caster.pose.bones[name].head).z)

net_clearance = {}
for frame in (24, 36, 52, 64):
    scene.frame_set(frame)
    net_clearance[str(frame)] = round(minimum[1] - net.location.y, 4)

report = {
    "status": "PASS" if 9.0 < length < 9.3 and 2.5 < beam < 2.7
                          and max_hand_gap < 0.03 and max_net_gap < 0.06
                          and lowest_foot > 0.25 and min(net_clearance.values()) > 0.4
                          else "FAIL",
    "boat_length_m": round(length, 4),
    "boat_beam_m": round(beam, 4),
    "crew_count": 2,
    "floorboards": len(boards),
    "eighth_frame_samples": 513,
    "max_cord_hand_gap_m": round(max_hand_gap, 5),
    "max_cord_net_gap_m": round(max_net_gap, 5),
    "lowest_foot_bone_head_m": round(lowest_foot, 5),
    "floorboard_top_m": 0.185,
    "net_center_beyond_bow_m": net_clearance,
    "limitations": "Object/bone positions only; no mesh-contact, seaworthiness, path footprint, or in-game scale test.",
}
(out / "audit.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
print("FISHING_BOAT_R3_AUDIT", json.dumps(report), flush=True)
assert report["status"] == "PASS", report
