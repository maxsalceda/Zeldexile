# Writes a model as OBJ + MTL + one base color PNG, zipped: the upload Mixamo's auto-rigger accepts without ever
# seeing a skeleton (an FBX can make it report "unable to map your existing skeleton" even with no armature).
# blender -b --factory-startup -P Tools/Blender/export_obj_zip.py -- model.fbx texture.png out.zip
import os
import shutil
import sys
import tempfile
import zipfile

import bpy

model, texture, out = sys.argv[sys.argv.index("--") + 1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=model)
for o in list(bpy.data.objects):
    if o.type != "MESH":
        bpy.data.objects.remove(o, do_unlink=True)
body = next(o for o in bpy.data.objects if o.type == "MESH")
mat = bpy.data.materials.new("Pele")
mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]
tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
tex.image = bpy.data.images.load(texture)
mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
body.data.materials.clear()
body.data.materials.append(mat)

# OBJ has no units and Mixamo reads centimeters: a 1.7 m model would arrive 1.7 cm tall.
body.scale = (100.0, 100.0, 100.0)
bpy.context.view_layer.objects.active = body
body.select_set(True)
bpy.ops.object.transform_apply(scale=True)

# Triangles only, welded, and no normals: Mixamo's OBJ reader scrambles some quad meshes.
bpy.context.view_layer.objects.active = body
body.select_set(True)
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.mesh.remove_doubles(threshold=1e-5)
bpy.ops.mesh.quads_convert_to_tris(quad_method="BEAUTY", ngon_method="BEAUTY")
bpy.ops.object.mode_set(mode="OBJECT")

work = tempfile.mkdtemp()
name = os.path.splitext(os.path.basename(out))[0]
shutil.copy(texture, os.path.join(work, os.path.basename(texture)))
bpy.ops.wm.obj_export(filepath=os.path.join(work, name + ".obj"), export_materials=True, path_mode="STRIP",
                      export_uv=True, export_normals=False, forward_axis="NEGATIVE_Z", up_axis="Y")
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for f in os.listdir(work):
        z.write(os.path.join(work, f), f)
print("ZIP", out, sorted(os.listdir(work)))
