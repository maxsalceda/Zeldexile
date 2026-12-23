"""Fotografa luvas e botas prontas e pintadas, no repouso e em poses. Só para conferir.

    blender -b --factory-startup -P Tools/Kaya/ex_foto.py -- <saida> <peça,peça...> <pose,pose...> <vista,vista...> [couro] [forma]

couro: com o gibão e a perneira do vaqueiro no lugar da calça. Poses: repouso ou as do kaya_poses.py. Texturas de EX_CORES.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ex_comum import *  # noqa: E402,F403
import kaya_util as KU  # noqa: E402
import kaya_poses as KP  # noqa: E402

a = sys.argv[sys.argv.index('--') + 1:]; saida, pecas, poses, vistas = a[0], a[1].split(','), a[2].split(','), a[3].split(','); com_couro = 'couro' in a[4:]; modo = 'forma' if 'forma' in a[4:] else 'cor'
JOGO = os.path.join(KU.RAIZ, 'Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/'); CORES = os.environ.get('EX_CORES') or JOGO; KU.FOTOS = os.path.join(SAI, 'fotos'); base = Base()


def carrega(arq):
    z = np.load(arq); L = json.loads(str(z['partes'])); ps = []
    for i, d in enumerate(L):
        p = Parte(d['nome'], z['%d|X' % i], z['%d|F' % i], z['%d|W' % i], d['tinta'], z['%d|UV' % i], d['mat'])
        for k in d['formas']: p.D[k] = z['%d|D|%s' % (i, k)]
        ps.append(p)
    return ps, z


tapa = np.zeros(len(base.corpo.X), bool); objs = []; troca = lambda t: t      # o que a pele perde do lado direito sai do espelho
esp = [n.replace('Left', '#').replace('Right', 'Left').replace('#', 'Right') for n in base.ossos]
for nome in pecas:
    ps, z = carrega(os.path.join(SAI, nome + '.npz')); o = monta('ex_' + nome, ps, [os.path.join(CORES, 'kaya_ex_%s_cor.png' % nome)]); objs.append((o, ps)); tapa |= z['esquerda']
b_ = bpy.data.objects
if com_couro:
    for n in ('gibao', 'perneira'): ps, _ = carrega(os.path.join(OUT, 'vaqueiro', n + '.npz')); objs.append((monta('vq_' + n, ps, [JOGO + 'kaya_vq_%s_cor.png' % n, JOGO + 'kaya_traje_cor.png']), ps))
else:
    for r in (base.calca, base.camisa):
        p = Parte(r.nome, r.X, r.F, r.W, 'pano', r.UV); p.D = r.D; objs.append((monta('b_' + r.nome, [p], [JOGO + 'kaya_traje_cor.png']), [p]))
C = base.corpo; me = b_['Kaya_Corpo'].data; mi = np.zeros(len(me.polygons), int); me.polygons.foreach_get('material_index', mi); fica = ~tapa[C.F].all(1) & (C.X[C.F, 0].min(1) > -0.6)
if com_couro:                                                             # debaixo do couro a pele não existe
    fica &= ~((C.X[C.F, 2].max(1) > 0.12) & (C.X[C.F, 2].min(1) < 1.02) & (np.abs(C.X[C.F, 0]).max(1) < 0.24)) & ~((np.abs(C.X[C.F, 0]).min(1) > 0.19) & (C.X[C.F, 2].min(1) > 1.00))
partes_c = []
for k, tx in enumerate(('corpo', 'rosto', 'maos')): p = Parte('pele%d' % k, C.X, C.F[fica & (mi == k)], C.W, 'pele', C.UV[fica & (mi == k)], k); partes_c.append(p)
for o in [o for o in bpy.data.objects if o.name.startswith('Kaya_')]: bpy.data.objects.remove(o)      # senão cada pose recalcula as malhas pesadas do k53
corpo = monta('c_corpo', partes_c, [JOGO + 'kaya_%s_cor.png' % t for t in ('corpo', 'rosto', 'maos')]); objs.append((corpo, partes_c)); so = [o for o, _ in objs]; fotos = []
for ps_ in poses:
    for b in base.arm.pose.bones: b.matrix_basis.identity()
    if ps_ != 'repouso': KP.pose(base.arm, ps_)
    if ps_ != 'repouso': KR.resolve(base.arm)
    B = base.matrizes(); ac = {}; guarda = {b.name: b.matrix_basis.copy() for b in base.arm.pose.bones}
    for pc in ('Camisa', 'Calca') if ps_ != 'repouso' else (): ac.update(formas_acesas(base, pc))
    for b in base.arm.pose.bones: b.matrix_basis = guarda[b.name]
    bpy.context.view_layer.update()
    for o, ps in objs: poe_na_pose(o, ps, B, ac); o.update_tag()
    bpy.context.view_layer.update()
    O = lambda n: np.array(base.arm.pose.bones[n].matrix)[:3, 3]; mao, pe, tor = O('LeftHandMiddle1'), O('LeftToeBase'), O('LeftFoot'); R = np.array(base.arm.pose.bones['LeftHand'].matrix)[:3, :3] @ np.array(base.arm.data.bones['LeftHand'].matrix_local)[:3, :3].T; H0, ax = base.J['LeftHand'], None
    AX = unit(base.J['LeftHandMiddle1'] - H0); LAT = base.J['LeftHandIndex1'] - base.J['LeftHandPinky1']; DOR = unit(np.cross(AX, unit(LAT))); DOR = R @ (DOR if DOR[0] > 0 else -DOR); LAT = R @ unit(LAT); AXp = R @ AX; cm = mao - AXp * 0.03; cp = 0.5 * (pe + tor) + [0, 0, 0.09]
    V_ = {'dorso': (cm + DOR + LAT * 0.35 - AXp * 0.2, cm, .30), 'palma': (cm - DOR + LAT * 0.3, cm, .30), 'polegar': (cm + LAT + DOR * 0.3, cm, .30), 'lado': (cp + [1, -.1, .12], cp, .42), 'pe34': (cp + [.55, -1, .40], cp, .42), 'tras': (cp + [.4, 1, .25], cp, .42), 'corpo': (np.array([1.4, -6, 1.3]), np.array([0, 0, .86]), 1.86), 'corpolado': (np.array([6, -1.0, 1.1]), np.array([0, 0, .86]), 1.86), 'pernas': (np.array([1.8, -4, 1.2]), np.array([0, -.05, .27]), .66)}
    for v in vistas: de, al, la = V_[v]; fotos.append(KU.foto('%s-%s-%s' % (saida, ps_, v), de, al, la, (560, 560) if not v.startswith('corpo') else (520, 940), modo, so))
json.dump(dict(fotos=fotos, colunas=len(vistas)), open(os.path.join(KU.FOTOS, saida + '.json'), 'w'))
