"""a62: o cabelo solto da Anahí ao lado do rabo de cavalo, para a troca durante o jogo (a Chiquinha, no acampamento). Junta em anahi_solto.fbx e anahi_solto.json o cabelo solto,
as versões dele sob chapéu e dentro da jaqueta, o diadema e o chapéu do Jacarandá assentados nele, as cadeias de ossos e os colisores.
blender -b --factory-startup -P Tools/Anahi/a62_solto.py -- <pasta Skinned de destino> [pasta do cabelo solto exportado]
Nada do rabo de cavalo muda: os ossos do solto ganham outro prefixo (Solto em vez de Cabelo), porque os dois têm franja e têmporas com o mesmo nome e lugares diferentes.
A pasta de onde lê é uma exportação inteira com o cabelo solto (ANAHI_CABELO=solta ANAHI_JOGO=<pasta> bash Tools/Anahi/refaz.sh cabelo, e os três trajes com DESTINO=<pasta>)."""
import bpy, json, os, shutil, sys
import numpy as np
ARG = sys.argv[sys.argv.index('--') + 1:]; JOGO = ARG[0]; DE = ARG[1] if len(ARG) > 1 else 'D:/19 - Zeldexile/Builds/anahi/cabelo-solto/jogo'
SOLTO = 'cabelo_solto'
# arquivo, malha, nome novo, ficha. `versao_de` com `com`: a peça toma o lugar da outra enquanto a de `com` está vestida (KayaRig.IsShown)
QUER = [('anahi', 'Anahi_Cabelo', 'Anahi_SoCabelo', dict(id=SOLTO, lugar='cabelo', materiais=['anahi_solto_cor'])),
        ('anahi_vaqueiro', 'Anahi_VqCabelo', 'Anahi_SoVqCabelo', dict(id='vaqueiro_cabelo_solto', lugar='cabelo', materiais=['anahi_solto_cor'], versao_de=SOLTO, com='vaqueiro_chapeu')),
        ('anahi_araraazul', 'Anahi_ArCabelo', 'Anahi_SoArCabelo', dict(id='araraazul_cabelo_solto', lugar='cabelo', materiais=['anahi_solto_cor'], versao_de=SOLTO, com='araraazul_jaqueta')),
        ('anahi_araraazul', 'Anahi_ArCabeloChapeu', 'Anahi_SoArCabeloChapeu', dict(id='araraazul_cabelo_solto_vaqueiro_chapeu', lugar='cabelo', materiais=['anahi_solto_cor'], versao_de=SOLTO, com='araraazul_jaqueta+vaqueiro_chapeu')),
        ('anahi_corticeira', 'Anahi_CoDiadema', 'Anahi_SoDiadema', dict(id='corticeira_diadema_solto', lugar='cabeca', materiais=['anahi_co_diadema_cor'], versao_de='corticeira_diadema', com=SOLTO)),
        ('anahi_jacaranda', 'Anahi_JaChapeu', 'Anahi_SoChapeu', dict(id='jacaranda_chapeu_solto', lugar='cabeca', materiais=['anahi_so_chapeu_cor'], versao_de='jacaranda_chapeu', com=SOLTO))]
TROCA = lambda n: 'Solto' + n[6:] if n.startswith('Cabelo') else n
bpy.ops.wm.read_factory_settings(use_empty=True); arm = None; saem = []; pecas = []
for arq in dict.fromkeys(q[0] for q in QUER):
    ja = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath='%s/%s.fbx' % (DE, arq), use_anim=False, colors_type='LINEAR'); novos = [o for o in bpy.data.objects if o not in ja]
    a = [o for o in novos if o.type == 'ARMATURE'][0]
    if arm is None: arm = a
    else:          # o mesmo esqueleto, no mesmo repouso: senão a malha se deformaria nos ossos do primeiro
        pior = max((max(abs(x - y) for x, y in zip((a.matrix_world @ b.matrix_local).col[k], (arm.matrix_world @ arm.data.bones[b.name].matrix_local).col[k])) for b in a.data.bones if b.name in arm.data.bones for k in range(4))); print('[a62] %s: esqueleto a %.6f do primeiro' % (arq, pior)); assert pior < 1e-4, (arq, pior)
    for (f, malha, nome, ficha) in QUER:
        if f != arq: continue
        o = next(o for o in novos if o.type == 'MESH' and o.name.split('.')[0] == malha); me = o.data
        g = [v.name for v in o.vertex_groups]; usa = np.zeros(len(g), bool); [usa.__setitem__(w.group, True) for v in me.vertices for w in v.groups if w.weight > 0]; fora = [n for n, s in zip(g, usa) if s and n not in arm.data.bones]; assert not fora, (malha, fora)
        for v in [v for v, s in zip(list(o.vertex_groups), usa) if not s]: o.vertex_groups.remove(v)
        m_ = o.matrix_world.copy(); o.parent = arm; o.matrix_world = m_; [o.modifiers.remove(m) for m in list(o.modifiers)]; o.modifiers.new('Armature', 'ARMATURE').object = arm
        o.name = nome; me.name = nome; saem.append(o); pecas.append(dict(malha=nome, cobre=[], guardada=True, sola=0., **ficha)); print('[a62] %-26s %6d vértices, %6d triângulos, %3d ossos, UVs %s, cor %s' % (nome, len(me.vertices), len(me.polygons), usa.sum(), [u.name for u in me.uv_layers], [c.name for c in me.color_attributes]))
        me.materials.clear(); me.materials.append(bpy.data.materials.new(ficha['materiais'][0]))
for o in saem:
    for v in o.vertex_groups: v.name = TROCA(v.name)
for b in arm.data.bones: b.name = TROCA(b.name)
usados = {v.name for o in saem for v in o.vertex_groups}; R = json.load(open(DE + '/anahi_rig.json', encoding='utf-8')); cad = [dict(c, nome='Solto' + c['nome'], ossos=[TROCA(b) for b in c['ossos']], vizinhas=['Solto' + v for v in c['vizinhas']]) for c in R['cadeias']]
falta = [b for c in cad for b in c['ossos'] if b not in arm.data.bones]; assert not falta, falta
# só os ossos que as malhas pedem e as cadeias movem, com os pais deles: o corpo já está no jogo
fica = set(); [fica.add(p.name) for n in usados | {b for c in cad for b in c['ossos']} for p in [arm.data.bones[n]] + list(arm.data.bones[n].parent_recursive)]
bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = arm; arm.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); [arm.data.edit_bones.remove(b) for b in list(arm.data.edit_bones) if b.name not in fica]; bpy.ops.object.mode_set(mode='OBJECT')
[o.select_set(True) for o in saem]; arm.data.pose_position = 'REST'; os.makedirs(JOGO, exist_ok=True)
bpy.ops.export_scene.fbx(filepath=JOGO + '/anahi_solto.fbx', use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_armature_deform_only=False, colors_type='LINEAR')
json.dump(dict(pecas=pecas, cadeias=cad, colisores=R['colisores']), open(JOGO + '/anahi_solto.json', 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
shutil.copyfile(JOGO + '/anahi_cabelo_cor.png', JOGO + '/anahi_solto_cor.png')      # nome próprio porque o material é outro: no solto os fios vêm da textura (HeroMaterials.Loose)
shutil.copyfile(DE + '/anahi_ja_chapeu_cor.png', JOGO + '/anahi_so_chapeu_cor.png')
print('[a62] %d cadeias, %d ossos (%d do cabelo), %.1f MB' % (len(cad), len(arm.data.bones), sum(n.startswith('Solto') for n in fica), os.path.getsize(JOGO + '/anahi_solto.fbx') / 1e6))
