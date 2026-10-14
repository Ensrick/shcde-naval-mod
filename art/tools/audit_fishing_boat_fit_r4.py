"""Bounded scale, foot and net checks for the proposed large fishing boat."""

import json
from pathlib import Path

import bpy
from mathutils import Vector


out = Path(__file__).resolve().parents[1] / "fishing" / "boat_work_r4"
scene = bpy.context.scene
boat = bpy.data.objects["Iolla_Hull_Rigging_Sail_Source"]
caster = bpy.data.objects["Net_Caster_R12"]
crew = bpy.data.objects["Second_Fisherman_R12_Static"]
net = bpy.data.objects["Cast_Net_R1"]
cord = bpy.data.objects["Net_Recovery_Cord"]
boards = [obj for obj in bpy.data.objects if obj.name.startswith("Added_Floorboard_")]
corners = [boat.matrix_world @ Vector(corner) for corner in boat.bound_box]
lowest_y = min(point.y for point in corners)
length = max(point.y for point in corners) - lowest_y
beam = max(point.x for point in corners) - min(point.x for point in corners)
board_tops = [max((board.matrix_world @ Vector(corner)).z for corner in board.bound_box) for board in boards]
deck_top = min(board_tops)
assert len(boards) == 26
assert len([obj for obj in bpy.data.objects if obj.type == "ARMATURE"]) == 2
assert caster.animation_data.action.name == "Fishing_Net_Cast_R2_Planted_Lower_Body"
assert not crew.animation_data or crew.animation_data.action is None
assert len(boat.data.vertices) == 7724
assert len(bpy.data.objects["Male_Peasant_Body"].data.vertices) == 1191

max_hand_gap = max_net_gap = 0.0
lowest_caster_foot = 10.0
for eighth in range(513):
    scene.frame_set(eighth // 8, subframe=(eighth % 8) / 8)
    hand = caster.matrix_world @ caster.pose.bones["hand_r"].head
    cord_start = cord.matrix_world @ Vector((0, 0, 0))
    cord_end = cord.matrix_world @ Vector((0, 0, 1))
    max_hand_gap = max(max_hand_gap, (hand - cord_start).length)
    max_net_gap = max(max_net_gap, (net.location - cord_end).length)
    for name in ("foot_l", "foot_r"):
        lowest_caster_foot = min(lowest_caster_foot, (caster.matrix_world @ caster.pose.bones[name].head).z)

clearance = {}
for frame in (24, 36, 52, 64):
    scene.frame_set(frame)
    clearance[str(frame)] = round(lowest_y - net.location.y, 4)

report = {
    "status": "PASS" if abs(length - 13.95) < 0.01 and abs(beam - 4.56) < 0.01
                          and max_hand_gap < 0.03 and max_net_gap < 0.06
                          and 0.05 < lowest_caster_foot - deck_top < 0.15
                          and min(clearance.values()) > 0.4
                          else "FAIL",
    "boat_length_m": round(length, 4),
    "boat_beam_m": round(beam, 4),
    "crew_count": 2,
    "floorboards": len(boards),
    "eighth_frame_samples": 513,
    "lowest_floorboard_top_m": round(deck_top, 5),
    "lowest_caster_foot_bone_head_m": round(lowest_caster_foot, 5),
    "max_cord_hand_gap_m": round(max_hand_gap, 5),
    "max_cord_net_gap_m": round(max_net_gap, 5),
    "net_center_beyond_bow_m": clearance,
    "limitations": "Bone/object positions only; not mesh collision, exact vessel reconstruction, game sprite or pathing proof.",
}
(out / "audit.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
print("FISHING_BOAT_R4_AUDIT", json.dumps(report), flush=True)
assert report["status"] == "PASS", report
