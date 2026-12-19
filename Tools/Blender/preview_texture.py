# Renders a model with another base color texture, unlit (the texture exactly as painted), from the front and
# the back side by side: to judge a texture before it goes in the game.
# blender -b --factory-startup -P Tools/Blender/preview_texture.py -- model.fbx texture.png out.png
import os
import sys

import bpy

model, texture, out = sys.argv[sys.argv.index("--") + 1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=model)
body = next(o for o in bpy.data.objects if o.type == "MESH")
mat = bpy.data.materials.new("Previa")
mat.use_nodes = True
nodes, links = mat.node_tree.nodes, mat.node_tree.links
nodes.clear()
tex = nodes.new("ShaderNodeTexImage")
tex.image = bpy.data.images.load(texture)
emit = nodes.new("ShaderNodeEmission")
outn = nodes.new("ShaderNodeOutputMaterial")
links.new(tex.outputs["Color"], emit.inputs["Color"])
links.new(emit.outputs["Emission"], outn.inputs["Surface"])
body.data.materials.clear()
body.data.materials.append(mat)

scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE"
scene.view_settings.view_transform = "Standard"
scene.render.resolution_x, scene.render.resolution_y = 800, 800
scene.render.film_transparent = True
dims = body.dimensions
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.data.type = "ORTHO"
cam.data.ortho_scale = max(dims) * 1.1
scene.camera = cam
center_z = (min((body.matrix_world @ v.co).z for v in body.data.vertices) + max((body.matrix_world @ v.co).z for v in body.data.vertices)) / 2
shots = []
for name, loc, rot in (("frente", (0, -10, center_z), (1.5708, 0, 0)), ("costas", (0, 10, center_z), (1.5708, 0, 3.14159))):
    cam.location = loc
    cam.rotation_euler = rot
    path = os.path.splitext(out)[0] + "_" + name + ".png"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    shots.append(path)
print("PREVIEW", shots)
