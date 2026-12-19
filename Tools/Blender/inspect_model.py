# Describes what an imported model contains: objects, armatures, skin (vertex groups, armature modifiers),
# polygon counts, size and textures. Tells why an auto-rigger (Mixamo) thinks a model "already has a rig".
# blender -b --factory-startup -P Tools/Blender/inspect_model.py -- model.fbx|model.obj|model.glb ...
import os
import sys

import bpy

for path in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ext = os.path.splitext(path)[1].lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=path)
    elif ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=path)
    print("MODEL", os.path.basename(path))
    for o in bpy.data.objects:
        line = f"  {o.type:9} {o.name!r} parent={o.parent.name if o.parent else '-'} dims={tuple(round(d, 3) for d in o.dimensions)}"
        if o.type == "MESH":
            me = o.data
            tris = sum(len(p.vertices) - 2 for p in me.polygons)
            line += f" verts={len(me.vertices)} faces={len(me.polygons)} tris={tris} groups={len(o.vertex_groups)}"
            line += f" modifiers={[m.type for m in o.modifiers]} materials={[m.name for m in me.materials if m]}"
            line += f" uv={len(me.uv_layers)} shapekeys={len(me.shape_keys.key_blocks) if me.shape_keys else 0}"
        if o.type == "ARMATURE":
            line += f" bones={len(o.data.bones)} first={[b.name for b in o.data.bones][:6]}"
        print(line)
    for img in bpy.data.images:
        print(f"  IMAGE {img.name!r} {tuple(img.size)}")
    print("  ACTIONS", [a.name for a in bpy.data.actions])
