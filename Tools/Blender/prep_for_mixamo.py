# Cleans a Meshy export for Mixamo's auto-rigger: keeps only the meshes (no armature, empties, animation or
# extra materials), applies transforms, stands it on the ground facing -Y (Blender front, Mixamo +Z), shrinks the
# base color texture to 2048 and writes one FBX with the texture embedded. Also renders front and side previews.
# blender -b --factory-startup -P Tools/Blender/prep_for_mixamo.py -- input.fbx output.fbx [height_m]
import os
import sys

import bpy
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
src, dst = args[0], args[1]
height = float(args[2]) if len(args) > 2 else 0.0

bpy.ops.wm.read_factory_settings(use_empty=True)
ext = os.path.splitext(src)[1].lower()
if ext == ".fbx":
    bpy.ops.import_scene.fbx(filepath=src)
elif ext == ".obj":
    bpy.ops.wm.obj_import(filepath=src)
else:
    bpy.ops.import_scene.gltf(filepath=src)

for o in list(bpy.data.objects):
    if o.type != "MESH":
        bpy.data.objects.remove(o, do_unlink=True)
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
for o in meshes:
    o.parent = None
    o.animation_data_clear()
    o.vertex_groups.clear()
    for m in list(o.modifiers):
        o.modifiers.remove(m)
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
body = bpy.context.view_layer.objects.active
body.name = "Corpo"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# Feet on the ground, centred, optional height.
corners = [body.matrix_world @ Vector(c) for c in body.bound_box]
low = min(c.z for c in corners)
high = max(c.z for c in corners)
cx = (min(c.x for c in corners) + max(c.x for c in corners)) / 2
cy = (min(c.y for c in corners) + max(c.y for c in corners)) / 2
body.location = (-cx, -cy, -low)
bpy.ops.object.transform_apply(location=True)
if height > 0:
    s = height / (high - low)
    body.scale = (s, s, s)
    bpy.ops.object.transform_apply(scale=True)

for img in bpy.data.images:
    if img.size[0] > 2048:
        img.scale(2048, 2048)
    img.filepath_raw = os.path.join(os.path.dirname(dst), os.path.splitext(img.name)[0] + "_2k.png")
    img.file_format = "PNG"
    img.save()
    img.filepath = img.filepath_raw
    if img.packed_file:
        img.unpack(method="REMOVE")
    img.reload()

os.makedirs(os.path.dirname(dst), exist_ok=True)
bpy.ops.export_scene.fbx(filepath=dst, use_selection=False, object_types={"MESH"}, path_mode="COPY",
                         embed_textures=True, add_leaf_bones=False, bake_anim=False, apply_scale_options="FBX_SCALE_ALL")

# Previews: front and side, flat lit.
scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE"
scene.render.resolution_x, scene.render.resolution_y = 900, 900
world = bpy.data.worlds.new("w")
scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[1].default_value = 1.6
dims = body.dimensions
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.data.type = "ORTHO"
cam.data.ortho_scale = max(dims) * 1.1
scene.camera = cam
for name, loc, rot in (("frente", (0, -10, dims.z / 2), (1.5708, 0, 0)),
                       ("lado", (10, 0, dims.z / 2), (1.5708, 0, 1.5708)),
                       ("costas", (0, 10, dims.z / 2), (1.5708, 0, 3.14159))):
    cam.location = loc
    cam.rotation_euler = rot
    scene.render.filepath = os.path.splitext(dst)[0] + "_" + name + ".png"
    bpy.ops.render.render(write_still=True)
print("PREP", dst, "dims", tuple(round(d, 3) for d in body.dimensions), "faces", len(body.data.polygons))
