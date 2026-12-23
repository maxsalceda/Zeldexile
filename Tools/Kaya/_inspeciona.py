# Uso: blender -b --factory-startup -P _inspeciona.py -- a.glb [b.glb ...]
import bpy, sys, os
from mathutils import Vector
for caminho in sys.argv[sys.argv.index('--') + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.abspath(caminho), merge_vertices=True)
    print('=====', os.path.basename(caminho))
    for o in bpy.data.objects:
        print('OBJ', o.type, repr(o.name), 'pai', o.parent.name if o.parent else None, 'loc', [round(x, 4) for x in o.location], 'rot', [round(x, 3) for x in o.rotation_euler], 'esc', [round(x, 4) for x in o.scale])
        if o.type == 'MESH':
            m = o.data
            co = [o.matrix_world @ v.co for v in m.vertices]
            mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
            mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
            print('   verts', len(m.vertices), 'tris', sum(len(p.vertices) - 2 for p in m.polygons), 'uv', [u.name for u in m.uv_layers], 'grupos', len(o.vertex_groups), 'min', [round(x, 4) for x in mn], 'max', [round(x, 4) for x in mx])
            print('   mats', [(s.material.name if s.material else None) for s in o.material_slots], 'mods', [(md.type, md.name) for md in o.modifiers])
            print('   grupos', [g.name for g in o.vertex_groups])
        if o.type == 'ARMATURE':
            for b in o.data.bones:
                h = o.matrix_world @ b.head_local; t = o.matrix_world @ b.tail_local
                print('   osso', b.name, 'pai', b.parent.name if b.parent else None, 'cabeca', [round(x, 4) for x in h], 'ponta', [round(x, 4) for x in t])
    for im in bpy.data.images:
        print('IMG', im.name, tuple(im.size), im.filepath)
    print('ACOES', [a.name for a in bpy.data.actions])
