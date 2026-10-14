"""Write a headless, read-only geometry inventory for a Blender boat scene.

Run: blender -b boat.blend --python audit_boat_scene.py -- output.json
The input scene is never saved or modified on disk.
"""

import json
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def world_bounds(obj):
    points = [obj.matrix_world @ Vector(corner) for corner in obj.bound_box]
    return {
        "min": [round(min(p[i] for p in points), 5) for i in range(3)],
        "max": [round(max(p[i] for p in points), 5) for i in range(3)],
    }


def main():
    args = sys.argv[sys.argv.index("--") + 1 :]
    out_path = Path(args[0])
    meshes = [obj for obj in bpy.data.objects if obj.type == "MESH"]
    inventory = {
        "blender_version": bpy.app.version_string,
        "scene_units": {
            "system": bpy.context.scene.unit_settings.system,
            "scale_length": bpy.context.scene.unit_settings.scale_length,
        },
        "mesh_count": len(meshes),
        "total_vertices": sum(len(obj.data.vertices) for obj in meshes),
        "actions": [action.name for action in bpy.data.actions],
        "objects": [
            {
                "name": obj.name,
                "type": obj.type,
                "parent": obj.parent.name if obj.parent else None,
                "vertices": len(obj.data.vertices) if obj.type == "MESH" else None,
                "materials": [mat.name if mat else None for mat in obj.data.materials]
                if obj.type == "MESH"
                else [],
                "bounds": world_bounds(obj) if obj.type == "MESH" else None,
            }
            for obj in bpy.data.objects
        ],
        "images": [
            {
                "name": image.name,
                "path": image.filepath,
                "packed": bool(image.packed_file),
                "size": list(image.size),
            }
            for image in bpy.data.images
        ],
    }
    if meshes:
        mins = [min(world_bounds(obj)["min"][axis] for obj in meshes) for axis in range(3)]
        maxs = [max(world_bounds(obj)["max"][axis] for obj in meshes) for axis in range(3)]
        inventory["all_mesh_bounds"] = {
            "min": mins,
            "max": maxs,
            "dimensions": [round(maxs[i] - mins[i], 5) for i in range(3)],
        }
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(inventory, indent=2), encoding="utf-8")
    print(f"Boat audit written: {out_path}")


if __name__ == "__main__":
    main()
