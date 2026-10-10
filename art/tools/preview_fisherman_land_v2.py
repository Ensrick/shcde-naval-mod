"""Second, non-destructive Quaternius fisherman outfit review.

Open fisherman_land_v1.blend with headless Blender. R1 remains untouched.
The source peasant mesh and rig provide the tunic, arms, legs, and footwear.
"""
from pathlib import Path
import hashlib
import os
import bpy
import bmesh
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[1] / "fishing" / "review"
ASSETS = ROOT.parent / "assets" / "quaternius"
RIG = bpy.data.objects["Fisherman_CC0_Rig"]


def cloth_material(name, dark, light, grain=75, roughness=0.9, bump=0.006):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    coord = nodes.new("ShaderNodeTexCoord")
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = grain
    noise.inputs["Detail"].default_value = 2.5
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.22
    ramp.color_ramp.elements[0].color = (*dark, 1)
    ramp.color_ramp.elements[1].position = 0.78
    ramp.color_ramp.elements[1].color = (*light, 1)
    normal = nodes.new("ShaderNodeBump")
    normal.inputs["Strength"].default_value = 0.20
    normal.inputs["Distance"].default_value = bump
    links.new(coord.outputs["Generated"], noise.inputs["Vector"])
    links.new(noise.outputs["Fac"], ramp.inputs[0])
    links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(noise.outputs["Fac"], normal.inputs["Height"])
    links.new(normal.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


# Retain R1's fitted hat mesh. A fine irregular grain reads as woven fibre
# without the pronounced chevrons that projected cross-bands make on a dome.
hat = bpy.data.objects["Fisherman_Woven_Sun_Hat"]
weave = cloth_material("Fisherman_Deep_Brown_Woven_Hat", (0.026, 0.012, 0.005), (0.14, 0.065, 0.023), 145, 0.92, 0.006)
hat.data.materials.clear()
hat.data.materials.append(weave)
bpy.data.objects["Fisherman_Hat_Band"].data.materials.clear()
bpy.data.objects["Fisherman_Hat_Band"].data.materials.append(
    cloth_material("Fisherman_Dark_Brown_Hat_Band", (0.022, 0.010, 0.005), (0.065, 0.028, 0.011), 35)
)

# Use Quaternius's actual modular hair and beard, already source-verified for
# the sibling Byzantine characters. The prior face-paint beard and scalp copy
# are rejected; R1's scalp copy is removed from this review scene.
old_hair = bpy.data.objects.get("Fisherman_Quaternius_Head_Geometry_Short_Hair")
if old_hair:
    bpy.data.objects.remove(old_hair, do_unlink=True)
expected = {
    "Hair_Beard.gltf": "80013b9791ce12c65fbe693cf669b02ef5c38091c653bf13b9415d2d8380e0ce",
    "Hair_Beard.bin": "bf2f46ef5808665ef31082f787bc68c51ff063e81b76ca1a51ac86a9ae723be7",
    "Hair_Long.gltf": "27e2c63e8f98c79fb600268ffcc92b36c621b8653b5a7dcbadb08328f3f887a9",
    "Hair_Long.bin": "268fd531d2c2ac321783d36fcf106d15c5c76e8923eec2c8704d5fe9de953589",
    "T_Hair_1_BaseColor.png": "bc7aa863bd22ab0a995cd838cceb4d3a5186ee54ee2fb0108fad85d20c057e6e",
    "T_Hair_1_Normal.png": "57fd0ad8c96a4d01b38769637e066cecaa285b456f6e48ce00863754a457affb",
    "T_Hair_2_BaseColor.png": "f9f4f2fb3eeeefb0b6f0fdef38b0770fd6607640c1c680b8139dd76697e9f9b3",
    "T_Hair_2_Normal.png": "172f230aae0d4366c3cfc0402b2e6d1811b11f8487344bff28605eeacac1558d",
}
for name, digest in expected.items():
    assert hashlib.sha256((ASSETS / name).read_bytes()).hexdigest() == digest, name

for kind in ("Beard", "Long"):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(ASSETS / f"Hair_{kind}.gltf"))
    imported = list(set(bpy.data.objects) - before)
    donor = next(obj for obj in imported if obj.type == "ARMATURE")
    donor_rest = donor.matrix_world @ donor.data.bones["Head"].matrix_local
    target_rest = RIG.data.bones["Head"].matrix_local
    fitted = []
    for obj in imported:
        if obj.type != "MESH" or obj.name.startswith("Icosphere"):
            continue
        obj.data.transform(target_rest @ donor_rest.inverted() @ obj.matrix_world)
        obj.parent = RIG
        obj.matrix_parent_inverse = Matrix.Identity(4)
        obj.matrix_basis = Matrix.Identity(4)
        obj.vertex_groups.clear()
        group = obj.vertex_groups.new(name="Head")
        group.add(list(range(len(obj.data.vertices))), 1, "REPLACE")
        for modifier in list(obj.modifiers):
            obj.modifiers.remove(modifier)
        modifier = obj.modifiers.new("Fisherman Head Follow", "ARMATURE")
        modifier.object = RIG
        modifier.use_deform_preserve_volume = True
        obj.name = f"Fisherman_Quaternius_Hair_{kind}"
        obj["source_author"] = "Quaternius"
        obj["license"] = "CC0 1.0 Universal"
        obj["source_file"] = f"Hair_{kind}.gltf"
        for index, old_material in enumerate(obj.data.materials):
            material = old_material.copy()
            material.name = f"Fisherman_Chestnut_{kind}_{index}"
            obj.data.materials[index] = material
            nodes, links = material.node_tree.nodes, material.node_tree.links
            shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
            old = list(shader.inputs["Base Color"].links)
            if old:
                original_texture = old[0].from_socket
                links.remove(old[0])
                tint = nodes.new("ShaderNodeMixRGB")
                tint.blend_type = "MULTIPLY"
                tint.inputs[0].default_value = 1.0
                tint.inputs[2].default_value = (0.24, 0.11, 0.05, 1)
                links.new(original_texture, tint.inputs[1])
                links.new(tint.outputs[0], shader.inputs["Base Color"])
            shader.inputs["Metallic"].default_value = 0
            shader.inputs["Roughness"].default_value = 0.62
        fitted.append(obj)
    for obj in imported:
        if obj not in fitted:
            bpy.data.objects.remove(obj, do_unlink=True)
    assert len(fitted) == 1, (kind, [obj.name for obj in fitted])
    print("R2_QUATERNIUS", fitted[0].name, len(fitted[0].data.vertices))

# Remove only the two tiny, free-standing diamond sleeve plates. Each is a
# 57-vertex Quaternius mesh island; the cloth sleeve and glove remain.
arms = bpy.data.objects["Male_Peasant_Arms"]
mesh = arms.data
bm = bmesh.new()
bm.from_mesh(mesh)
bm.verts.ensure_lookup_table()
seen = set()
plates = []
for vertex in bm.verts:
    if vertex in seen:
        continue
    stack = [vertex]
    seen.add(vertex)
    island = []
    while stack:
        v = stack.pop()
        island.append(v)
        for edge in v.link_edges:
            other = edge.other_vert(v)
            if other not in seen:
                seen.add(other)
                stack.append(other)
    if len(island) == 57:
        plates.extend(island)
assert len(plates) == 114, f"Expected two 57-vertex sleeve plates, got {len(plates)} vertices"
bmesh.ops.delete(bm, geom=plates, context="VERTS")
bm.to_mesh(mesh)
bm.free()
print("R2_SLEEVE_PLATES_REMOVED", len(plates))

# The tiny bright studs on the leather shoulder tabs are separate islands in
# the tunic body, not in the arm mesh. Remove those four-per-side accents too.
body = bpy.data.objects["Male_Peasant_Body"]
bm = bmesh.new()
bm.from_mesh(body.data)
bm.verts.ensure_lookup_table()
seen = set()
studs = []
for vertex in bm.verts:
    if vertex in seen:
        continue
    stack = [vertex]
    seen.add(vertex)
    island = []
    while stack:
        v = stack.pop()
        island.append(v)
        for edge in v.link_edges:
            other = edge.other_vert(v)
            if other not in seen:
                seen.add(other)
                stack.append(other)
    if len(island) in (14, 4):
        studs.extend(island)
bmesh.ops.delete(bm, geom=studs, context="VERTS")
bm.to_mesh(body.data)
bm.free()
print("R2_SHOULDER_STUDS_REMOVED", len(studs))

# Retain the source tunic image/trim and overlay fine uneven fibres in the
# material normal. This affects the entire cloth, not per-sprite paint.
tunic = bpy.data.materials["Fisherman_Unbleached_Linen_Tunic_Draft"]
nodes, links = tunic.node_tree.nodes, tunic.node_tree.links
bsdf = nodes.get("Principled BSDF")
bsdf.inputs["Roughness"].default_value = 0.87
old_normal = bsdf.inputs["Normal"].links[0].from_socket if bsdf.inputs["Normal"].is_linked else None
fibre = nodes.new("ShaderNodeTexNoise")
fibre.inputs["Scale"].default_value = 170
fibre.inputs["Roughness"].default_value = 0.76
fibre_bump = nodes.new("ShaderNodeBump")
fibre_bump.inputs["Strength"].default_value = 0.25
fibre_bump.inputs["Distance"].default_value = 0.0035
links.new(fibre.outputs["Fac"], fibre_bump.inputs["Height"])
if old_normal:
    links.new(old_normal, fibre_bump.inputs["Normal"])
links.new(fibre_bump.outputs["Normal"], bsdf.inputs["Normal"])

# Give the linen a mild uneven yarn colour, while retaining the Quaternius
# painted folds, fastening, and base texture beneath it.
base_tunic_color = bsdf.inputs["Base Color"].links[0].from_socket
grain = nodes.new("ShaderNodeTexNoise")
grain.inputs["Scale"].default_value = 125
grain.inputs["Detail"].default_value = 2
grain_ramp = nodes.new("ShaderNodeValToRGB")
grain_ramp.color_ramp.elements[0].position = 0.27
grain_ramp.color_ramp.elements[0].color = (0.80, 0.77, 0.72, 1)
grain_ramp.color_ramp.elements[1].position = 0.73
grain_ramp.color_ramp.elements[1].color = (1.06, 1.03, 0.99, 1)
links.new(grain.outputs["Fac"], grain_ramp.inputs[0])
rough_mix = nodes.new("ShaderNodeMixRGB")
rough_mix.blend_type = "MULTIPLY"
rough_mix.inputs[0].default_value = 1.0
links.new(base_tunic_color, rough_mix.inputs[1])
links.new(grain_ramp.outputs["Color"], rough_mix.inputs[2])
links.new(rough_mix.outputs["Color"], bsdf.inputs["Base Color"])

# Retain the intact Quaternius Peasant boots for this review. The locally
# available Peasant and Ranger outfits both have tall boots; a quick
# boot-shaft cutout trial revealed open lace slots and was rejected.

# Four matching angles, using R1's camera/light setup and pose.
scene = bpy.context.scene
scene.cycles.samples = 24
camera = scene.camera
views = [
    ("front", (0, -4.2, 1.75)),
    ("three_quarter", (3.1, -4.1, 2.0)),
    ("side", (4.1, 0, 1.75)),
    ("back", (0, 4.2, 1.75)),
]
requested = set(os.environ.get("FISHERMAN_PREVIEW_VIEWS", "front,three_quarter,side,back").split(","))
for label, position in views:
    if label not in requested:
        continue
    camera.location = position
    camera.rotation_euler = (Vector((0, 0, 1.05)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = str(ROOT / f"fisherman_land_v2_{label}.png")
    bpy.ops.render.render(write_still=True)

for image in bpy.data.images:
    if image.source == "FILE" and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / "fisherman_land_v2.blend"))
