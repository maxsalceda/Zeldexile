# O parado da Anahi: tira do FBX do Mixamo ("Catwalk Idle Twist R", com a moca e as roupas dela, 48 MB) so o esqueleto e o movimento.
# Fecha o laco: o que sobra de diferenca entre o ultimo quadro e o primeiro se dilui nos ultimos quadros (la vem fechado: 0,7 grau no pior dedo).
#   blender -b --factory-startup -P Tools/Anahi/parada/par_clipe.py -- <original.fbx> <saida.fbx>
import json
import os
import sys

import bpy
from mathutils import Quaternion

origem, saida = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=origem)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
# A pose T sai daqui (export_rest.py sobre a saida nao serve: sem malha, o FBX exportado guarda o primeiro quadro como repouso).
ossos = []
for x in arm.data.bones:
    m = (x.parent.matrix_local.inverted() @ x.matrix_local) if x.parent else x.matrix_local
    q, t = m.to_quaternion(), m.translation
    ossos.append({"name": x.name.split(":")[-1], "parent": x.parent.name.split(":")[-1] if x.parent else "",
                  "rot": [q.x, -q.y, -q.z, q.w], "pos": [-t.x, t.y, t.z]})
with open(os.path.splitext(saida)[0] + "_repouso.json", "w", encoding="utf-8") as f:
    json.dump({"bones": ossos}, f, indent=1)
for o in [o for o in bpy.data.objects if o.type == "MESH"]:
    bpy.data.objects.remove(o, do_unlink=True)
cena = bpy.context.scene
acao = arm.animation_data.action
a, b = (int(round(x)) for x in acao.frame_range)
cena.frame_start, cena.frame_end = a, b
FUNDE = 12  # quadros

curvas = {}
for c in acao.fcurves:
    curvas.setdefault(c.data_path, {})[c.array_index] = c
pior = 0.0
for caminho, eixos in curvas.items():
    if caminho.endswith("rotation_quaternion"):
        ler = lambda f: Quaternion([eixos[i].evaluate(f) for i in range(4)]).normalized()
        ini, fim = ler(a), ler(b)
        if ini.dot(fim) < 0.0:
            fim.negate()
        falta = fim.inverted() @ ini
        pior = max(pior, min(falta.angle, 6.283185 - falta.angle) * 57.29578)
        for f in range(b - FUNDE, b + 1):
            s = (f - b + FUNDE) / FUNDE
            s = s * s * (3 - 2 * s)
            q = ler(f) @ Quaternion().slerp(falta, s)
            antes = ler(f - 1)
            if q.dot(antes) < 0.0:
                q.negate()
            for i in range(4):
                eixos[i].keyframe_points.insert(f, q[i], options={"FAST"})
    else:
        for c in eixos.values():
            falta = c.evaluate(a) - c.evaluate(b)
            valores = [c.evaluate(f) for f in range(b - FUNDE, b + 1)]
            for k, v in enumerate(valores):
                s = k / FUNDE
                c.keyframe_points.insert(b - FUNDE + k, v + falta * s * s * (3 - 2 * s), options={"FAST"})
    for c in eixos.values():
        c.update()

bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=saida, use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False, bake_anim=True,
                         bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
print("PARADA %d quadros a %d por segundo; emenda do laco: %.2f graus no pior osso, diluida em %d quadros" % (b - a, cena.render.fps, pior, FUNDE))
