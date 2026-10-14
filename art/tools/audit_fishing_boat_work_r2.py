"""Repeatable geometric/animation checks for the proposed fishing cast R2."""

import json
from pathlib import Path

import bpy
from mathutils import Vector


FISHING = Path(__file__).resolve().parents[1] / "fishing"
OUT = FISHING / "boat_work_r2"
scene = bpy.context.scene
caster = bpy.data.objects["Net_Caster_R12"]
crew = bpy.data.objects["Second_Fisherman_R12_Static"]
boat = bpy.data.objects["Iolla_Hull_Rigging_Sail_Source"]
net = bpy.data.objects["Cast_Net_R1"]
rope = bpy.data.objects["Net_Recovery_Cord"]
assert [o.name for o in bpy.data.objects if o.type == "ARMATURE"] == [caster.name, crew.name]
assert all(not o.name.startswith("Icosphere") for o in bpy.data.objects)
assert len(boat.data.vertices) == 8080 - 96 - 98 - 162
assert len(bpy.data.objects["Male_Peasant_Body"].data.vertices) == 1191
assert caster.animation_data.action.name == "Fishing_Net_Cast_R2_Planted_Lower_Body"

r1 = bpy.data.actions["Fishing_Net_Cast_R1_UAL2_OverhandThrow"]
r2 = caster.animation_data.action
def unchanged_upper(curve):
    path = curve.data_path
    return not any(token in path for token in ("root", "pelvis", "thigh_", "calf_", "foot_", "ball_"))
original = {(f.data_path, f.array_index): [(k.co.x, k.co.y) for k in f.keyframe_points]
            for f in r1.fcurves if unchanged_upper(f)}
refined = {(f.data_path, f.array_index): [(k.co.x, k.co.y) for k in f.keyframe_points]
           for f in r2.fcurves if unchanged_upper(f)}
assert original == refined, "Upper-body donor channels changed"

max_hand_gap = max_net_gap = 0.0
min_foot = 10.0
max_foot = -10.0
worst_hand_frame = worst_net_frame = 0
for eighth in range(513):
    frame = eighth / 8
    scene.frame_set(eighth // 8, subframe=(eighth % 8) / 8)
    hand = caster.matrix_world @ caster.pose.bones["hand_r"].head
    cord_start = rope.matrix_world @ Vector((0, 0, 0))
    cord_end = rope.matrix_world @ Vector((0, 0, 1))
    hand_gap = (hand - cord_start).length
    net_gap = (net.location - cord_end).length
    if hand_gap > max_hand_gap:
        max_hand_gap, worst_hand_frame = hand_gap, frame
    if net_gap > max_net_gap:
        max_net_gap, worst_net_frame = net_gap, frame
    for name in ("foot_l", "foot_r"):
        z = (caster.matrix_world @ caster.pose.bones[name].head).z
        min_foot = min(min_foot, z)
        max_foot = max(max_foot, z)
    if frame in (24, 36, 52, 64):
        assert net.location.y < -3.2, (frame, net.location.y)

report = {
    "status": "PASS" if max_hand_gap < 0.03 and max_net_gap < 0.06 and min_foot > 0.25 and max_foot < 0.33 else "FAIL",
    "armature_count": 2,
    "eighth_frame_samples": 513,
    "boat_vertices_after_hiding_sail_cloth": len(boat.data.vertices),
    "unchanged_upper_body_channels": len(original),
    "max_cord_hand_gap_m": round(max_hand_gap, 5),
    "worst_hand_frame": worst_hand_frame,
    "max_cord_net_gap_m": round(max_net_gap, 5),
    "worst_net_frame": worst_net_frame,
    "foot_bone_head_z_m": [round(min_foot, 5), round(max_foot, 5)],
    "floorboard_top_z_m": 0.185,
    "limitations": "Bone-head and cord-endpoint check; not mesh collision or fluid simulation",
}
(OUT / "audit.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
print("FISHING_CAST_AUDIT", json.dumps(report))
assert report["status"] == "PASS", report
