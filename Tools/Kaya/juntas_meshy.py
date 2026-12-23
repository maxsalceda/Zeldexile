"""Lê um GLB com esqueleto do Meshy e salva a posição de cada junta no espaço do modelo sem esqueleto.

Uso: blender -b --factory-startup -P Tools/Kaya/juntas_meshy.py -- <com_rig.glb> <sem_rig.glb> <saida.json>

O modelo com esqueleto vem em outra escala (altura em metros); as juntas são levadas para o espaço do
modelo original casando as caixas envolventes das duas malhas.
"""
import bpy, sys, os, json
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
rig_path, raw_path, out = [os.path.abspath(a) for a in argv[:3]]

def bounds(objs):
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    deps = bpy.context.evaluated_depsgraph_get()
    for o in objs:
        ev = o.evaluated_get(deps); me = ev.to_mesh(); mw = ev.matrix_world
        for v in me.vertices:
            p = mw @ v.co
            for i in range(3):
                lo[i] = min(lo[i], p[i]); hi[i] = max(hi[i], p[i])
        ev.to_mesh_clear()
    return lo, hi

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=raw_path)
raw_lo, raw_hi = bounds([o for o in bpy.context.scene.objects if o.type == "MESH"])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=rig_path)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
arm = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"][0]
lo, hi = bounds(meshes)
scale = [(raw_hi[i] - raw_lo[i]) / (hi[i] - lo[i]) for i in range(3)]
def to_raw(p):
    return [raw_lo[i] + (p[i] - lo[i]) * scale[i] for i in range(3)]

bones = {}
for b in arm.data.bones:
    head = arm.matrix_world @ b.head_local
    tail = arm.matrix_world @ b.tail_local
    bones[b.name] = {"pai": b.parent.name if b.parent else None, "cabeca": to_raw(head), "cauda": to_raw(tail)}
res = {"origem": rig_path, "limites_rig": [list(lo), list(hi)], "limites_bruto": [list(raw_lo), list(raw_hi)],
       "escala_por_eixo": scale, "ossos": bones,
       "pesos": {"malhas": [{"nome": m.name, "vertices": len(m.data.vertices), "grupos": [g.name for g in m.vertex_groups]} for m in meshes]}}
with open(out, "w", encoding="utf-8") as f:
    json.dump(res, f, indent=1)
print("JUNTAS", json.dumps({k: [round(x, 4) for x in v["cabeca"]] for k, v in bones.items()}))
print("ESCALA", scale, "LIM_RIG", list(lo), list(hi))
