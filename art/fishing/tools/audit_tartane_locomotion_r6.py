"""Replay rejected R5 and R6 on the real R12 rig; measure heading and foot skate."""

import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import render_tartane_cast_r3 as r3
import render_tartane_five_stations_r5 as old
import tartane_crew_locomotion_r6 as new


def run(crew, actions, kind):
    fn = old.set_actor_pose if kind == "R5" else new.set_actor_pose
    last = old.r4.SETTLE_END if kind == "R5" else new.SETTLE_END
    walk_end = old.r4.WALK_END if kind == "R5" else new.WALK_END
    records = []
    for frame in range(last + 1):
        for item in crew:
            fn(item["rig"], frame, actions, item["xy"])
        try:
            rows = r3.foot_gaps(crew)
        except AssertionError as exc:
            raise AssertionError(f"{kind} frame {frame}: {exc}; roots=" +
                                 str([(item["rig"].name, tuple(item["rig"].location),
                                       {n: tuple(new.bone_world(item["rig"], n))
                                        for n in ("foot_l", "foot_r")})
                                      for item in crew])) from exc
        by_name = {(row["rig"], row["bone"]): row["gap"] for row in rows}
        stations = []
        for item in crew:
            rig = item["rig"]
            stations.append({
                "root": Vector(rig.location[:2]),
                "yaw": float(rig.rotation_euler.z),
                "forward": Vector((rig.matrix_world.to_3x3() @ Vector((0, -1, 0)))[:2]).normalized(),
                "feet": {name: Vector((rig.matrix_world @ rig.pose.bones[name].matrix.translation)[:2])
                         for name in ("foot_l", "foot_r")},
                "gaps": {name: by_name[(rig.name, name)] for name in ("foot_l", "foot_r")},
            })
        records.append(stations)
    headings = []
    planted = []
    turn_planted = []
    unfiltered = []
    for frame, (before, after) in enumerate(zip(records, records[1:]), 1):
        for left, right in zip(before, after):
            shift = right["root"] - left["root"]
            if frame <= walk_end and shift.length > 1e-6:
                forward = right["forward"]
                headings.append(math.degrees(math.acos(max(-1, min(1, forward.dot(shift.normalized()))))))
            for name in ("foot_l", "foot_r"):
                slip = (right["feet"][name] - left["feet"][name]).length
                unfiltered.append(slip)
                if max(left["gaps"][name], right["gaps"][name]) <= 0.14:
                    (planted if frame <= walk_end else turn_planted).append(slip)
    return {
        "frames": len(records), "crew": len(crew),
        "rotation_modes": sorted({item["rig"].rotation_mode for item in crew}),
        "heading_max_degrees": round(max(headings), 4),
        "heading_above_45_degrees": sum(x > 45 for x in headings),
        "planted_foot_samples": len(planted),
        "planted_foot_max_m_per_frame": round(max(planted), 5) if planted else None,
        "planted_foot_mean_m_per_frame": round(sum(planted)/len(planted), 5) if planted else None,
        "turn_planted_foot_samples": len(turn_planted),
        "turn_planted_foot_mean_m_per_frame": round(sum(turn_planted)/len(turn_planted), 5)
                                            if turn_planted else None,
        "turn_planted_foot_max_m_per_frame": round(max(turn_planted), 5)
                                           if turn_planted else None,
        "all_foot_max_m_per_frame": round(max(unfiltered), 5),
    }


def main():
    path = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
    path.parent.mkdir(parents=True, exist_ok=True)
    r3.prepare_source_hull()
    actions = r3.import_actions()
    actions["Walk_Loop"] = bpy.data.actions["Walk_Loop"]
    crew = r3.make_crew(actions)
    baseline = run(crew, actions, "R5")
    candidate = run(crew, actions, "R6")
    assert baseline["heading_above_45_degrees"] > 0, baseline
    assert candidate["heading_above_45_degrees"] == 0, candidate
    assert candidate["heading_max_degrees"] < 30, candidate
    assert candidate["planted_foot_mean_m_per_frame"] < 0.025, candidate
    assert candidate["planted_foot_mean_m_per_frame"] < baseline["planted_foot_mean_m_per_frame"], (
        baseline, candidate)
    path.write_text(json.dumps({"failed_R5": baseline, "candidate_R6": candidate}, indent=2), encoding="utf-8")
    print("R6_LOCOMOTION", json.dumps({"R5": baseline, "R6": candidate}))


if __name__ == "__main__":
    main()
