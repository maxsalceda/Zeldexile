"""Etapa 51: põe o Kaya na pose de costura, a mesma do repouso do jogo.

  blender -b --factory-startup -P Tools/Kaya/k51_pose.py

- Dá espessura às aberturas da camisa e da calça (mangas, gola, barras), para não se ver o avesso vazado.
- Endireita as pernas (o corpo do Meshy vem com elas abertas): quadril, joelho e tornozelo numa linha vertical, pés
  quase retos para a frente e as solas no chão (z = 0). É a pose para a qual o jogo leva o esqueleto ao montar o herói,
  então nada se mexe nessa hora.
Saída: Builds/kaya/k51.blend e k51_juntas.json (juntas já na pose de costura).
"""
import bpy, os, sys, json, math
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *

abre('k50.blend')
O = bpy.data.objects
for nm in ('corpo_alto', 'traje', 'k_varetas'):
    if nm in O:
        bpy.data.objects.remove(O[nm], do_unlink=True)
corpo = O['corpo']
D = json.load(open(os.path.join(OUT, 'k50_juntas.json')))
J = {k: np.array(v) for k, v in D['juntas'].items()}; PAI = D['pais']; info = D['info']
Z = np.array([0.0, 0.0, 1.0])
X, F, UV = le(corpo)

# ---------- espessura nas aberturas das roupas ----------
for nome, faixa, esp in (('Camisa', 0.030, 0.0035), ('Calca', 0.030, 0.0035)):
    o = O[nome]; mat = o.data.materials[0]
    Xg, Fg, UVg = le(o)
    X2, F2, UV2, nf = casca(Xg, Fg, UVg, faixa, esp)
    faz(nome, X2, F2, UV2, mat)
    print('[k51] %s: %d triângulos de avesso e beirada (total %d)' % (nome, nf, len(F2)))

# ---------- quadris simétricos ----------
xc = 0.25 * (J['LeftArm'][0] + J['RightArm'][0] + J['LeftFoot'][0] + J['RightFoot'][0])
med = {}
for lado, s in (('Left', 1), ('Right', -1)):
    H, K = J[lado + 'UpLeg'], J[lado + 'Leg']
    lado_f = (X[F][:, :, 0] * s > xc * s).all(1)
    pts = []
    for t in (0.30, 0.75):
        p = H + (K - H) * t
        c = secao(X, F, p, unit(K - H), 0.13, lado_f)[0]
        pts.append(c)
    e = unit(pts[1] - pts[0])
    topo = pts[0] + e * ((H[2] - pts[0][2]) / e[2])
    med[lado] = topo
    print('[k51] %s: eixo da coxa na altura do quadril x %.4f y %.4f (Meshy x %.4f)' % (lado, topo[0], topo[1], H[0]))
meia = 0.5 * (0.5 * (med['Left'][0] - med['Right'][0]) + 0.5 * (J['LeftUpLeg'][0] - J['RightUpLeg'][0]))
hy = 0.5 * (J['LeftUpLeg'][1] + J['RightUpLeg'][1]); hz = 0.5 * (J['LeftUpLeg'][2] + J['RightUpLeg'][2])
J['LeftUpLeg'] = np.array([xc + meia, hy, hz]); J['RightUpLeg'] = np.array([xc - meia, hy, hz])
for nm in ('Hips', 'Spine', 'Spine1', 'Spine2', 'Neck', 'Head', 'HeadTop_End'):
    J[nm][0] = xc
for lado, s in (('Left', 1), ('Right', -1)):
    J[lado + 'Shoulder'][0] = xc + s * 0.032
print('[k51] meio do corpo em x %.4f; quadris a %.4f do meio, y %.4f z %.4f' % (xc, meia, hy, hz))

# ---------- pesos provisórios (calor dos ossos) ----------
aponta = {'Hips': 'Spine', 'Spine2': 'Neck', 'Head': 'HeadTop_End'}
for lado in ('Left', 'Right'):
    aponta.update({lado + 'Hand': lado + 'HandMiddle1', lado + 'ToeBase': lado + 'Toe_End', lado + 'Foot': lado + 'ToeBase', lado + 'Shoulder': lado + 'Arm'})
arm = monta_armadura('arm_tmp', J, PAI, aponta)
for b in arm.data.bones:
    if b.name.endswith('4') or b.name.endswith('_End') or (('Toe' in b.name) and b.name.endswith('3')):
        b.use_deform = False
tmp = corpo.copy(); tmp.data = corpo.data.copy(); tmp.name = 'tmp_calor'
bpy.context.scene.collection.objects.link(tmp)
for g in list(tmp.vertex_groups):
    tmp.vertex_groups.remove(g)
prende(tmp, arm, automatico=True)
W, nomes = matriz_pesos(tmp)
assert (W.sum(1) > 0.5).all(), 'calor dos ossos deixou vértices sem peso'
bpy.data.objects.remove(tmp, do_unlink=True); bpy.data.objects.remove(arm, do_unlink=True)

# ---------- a pose ----------
I3 = np.eye(3)
transf = {}
Jn = {}
alt = {}; comp = {}
for lado in ('Left', 'Right'):
    H, K, T = J[lado + 'UpLeg'], J[lado + 'Leg'], J[lado + 'Foot']
    pe = [i for i, nm in enumerate(nomes) if nm.startswith(lado) and ('Foot' in nm or 'Toe' in nm)]
    sola = X[W[:, pe].sum(1) > 0.5][:, 2].min()
    alt[lado] = T[2] - sola
    comp[lado] = (np.linalg.norm(K - H), np.linalg.norm(T - K))
sobe = np.mean([sum(comp[l]) + alt[l] for l in alt]) - J['LeftUpLeg'][2]
sub = np.array([0.0, 0.0, sobe])
padrao = (I3, np.zeros(3), sub)
for lado in ('Left', 'Right'):
    H, K, T = J[lado + 'UpLeg'], J[lado + 'Leg'], J[lado + 'Foot']
    Hn = H + sub
    esc = (Hn[2] - alt[lado]) / sum(comp[lado])
    Kn = Hn - Z * comp[lado][0] * esc
    Tn = np.array([Hn[0], Hn[1], alt[lado]])
    R1 = rot_de_para(K - H, -Z)
    R2 = rot_de_para(R1 @ (T - K), -Z)
    f = np.array(info[lado + '_pe']['frente'])
    aberto = math.atan2(f[0], -f[1])
    Rp = rot_eixo(Z, -0.5 * aberto)
    transf[lado + 'UpLeg'] = (R1, H, Hn)
    transf[lado + 'Leg'] = (R2 @ R1, K, Kn)
    for nm in nomes:
        if nm.startswith(lado) and ('Foot' in nm or 'Toe' in nm):
            transf[nm] = (Rp, T, Tn)
    Jn[lado + 'UpLeg'] = Hn; Jn[lado + 'Leg'] = Kn; Jn[lado + 'Foot'] = Tn
    for k in J:
        if k.startswith(lado + 'Toe'):
            Jn[k] = (J[k] - T) @ Rp.T + Tn
    frente = np.array([0.0, -1.0, 0.0])
    Jn[lado + 'ToeBase'] = Tn + frente * (0.06 / 0.45) - Z * 0.06
    info[lado + '_pe']['frente'] = (Rp @ f).tolist()
    for chave in ('dedos_frente', 'dedos_lado'):
        info[lado + '_pe'][chave] = (Rp @ np.array(info[lado + '_pe'][chave])).tolist()
    info[lado + '_pe']['altura_tornozelo'] = float(alt[lado])
    print('[k51] %s: perna aberta %.1f graus e inclinada %.1f; pé aberto %.1f -> %.1f graus; perna esticada %.2f%%'
          % (lado, math.degrees(math.atan2(abs((T - H)[0]), -(T - H)[2])), math.degrees(math.atan2((T - H)[1], -(T - H)[2])),
             math.degrees(abs(aberto)), math.degrees(abs(aberto)) / 2, 100 * (esc - 1)))
for k in J:
    if k not in Jn:
        Jn[k] = J[k] + sub
print('[k51] o corpo sobe %.4f; quadril em z %.4f' % (sobe, Jn['Hips'][2]))

Xn = lbs(X, W, nomes, transf, padrao)
poe_co(corpo, Xn)
for nome in ('Cabelo', 'Camisa', 'Calca', 'Alpercatas'):
    o = O[nome]
    Xg, Fg, _ = le(o)
    Wg, dist = transfere(Xg, X, F, W)
    Wg = alisa_pesos(Wg, Xg, Fg, 2)
    poe_co(o, lbs(Xg, Wg, nomes, transf, padrao))
    print('[k51] %s: distância à pele média %.4f, máxima %.4f' % (nome, dist.mean(), dist.max()))

# ponta do pé e chão
for lado in ('Left', 'Right'):
    pe = [i for i, nm in enumerate(nomes) if nm.startswith(lado) and ('Foot' in nm or 'Toe' in nm)]
    m = W[:, pe].sum(1) > 0.5
    Jn[lado + 'Toe_End'] = np.array([Jn[lado + 'ToeBase'][0], Xn[m][:, 1].min(), Jn[lado + 'ToeBase'][2]])
    print('[k51] %s: sola em z %.4f; ponta do pé em y %.4f; tornozelo %s' % (lado, Xn[m][:, 2].min(), Xn[m][:, 1].min(), np.round(Jn[lado + 'Foot'], 4).tolist()))
print('[k51] corpo: z de %.4f a %.4f; cabelo até %.4f' % (Xn[:, 2].min(), Xn[:, 2].max(), co(O['Cabelo'])[:, 2].max()))

json.dump({'juntas': {k: [float(c) for c in v] for k, v in Jn.items()}, 'pais': PAI, 'info': info, 'z_queixo': D['z_queixo'] + float(sobe), 'x_meio': D['x_meio'],
           'x_corpo': float(xc), 'sobe': float(sobe)}, open(os.path.join(OUT, 'k51_juntas.json'), 'w'), indent=1)
salva('k51.blend')

pares = [(k, v) for k, v in PAI.items() if v]
pecas = [O[nm] for nm in ('Cabelo', 'Camisa', 'Calca', 'Alpercatas')]
var = varetas('k_varetas', Jn, pares, grossura=0.004)
for nome, de in (('k51-frente', (0, -6, 0.88)), ('k51-lado', (6, 0, 0.88))):
    foto(nome + '-c', de, (0, 0, 0.88), 1.9, res=(1100, 1500), modo='forma', so=[corpo])
    foto(nome + '-v', de, (0, 0, 0.88), 1.9, res=(1100, 1500), modo='objeto', so=[var], transparente=True)
bpy.data.objects.remove(var, do_unlink=True)
voltas('k51-junto', [corpo] + pecas, modo='cor', vistas=('frente', 'esquerda', 'costas', '3-4'))
voltas('k51-forma', [corpo] + pecas, modo='forma', vistas=('frente', 'esquerda'))
foto('k51-pes', (0.5, -1.2, 0.5), (0, 0, 0.12), 0.55, res=(1200, 800), modo='cor', so=[corpo] + pecas)
foto('k51-pes-nu', (0.0, -1.2, 0.9), (0, -0.05, 0.05), 0.5, res=(1200, 800), modo='cor', so=[corpo])
foto('k51-manga', (0.9, -1.0, 1.25), (0.25, 0, 1.2), 0.5, res=(1000, 900), modo='cor', so=[corpo] + pecas)
foto('k51-barra', (0.6, -1.0, 0.25), (0.1, 0, 0.3), 0.5, res=(1000, 900), modo='cor', so=[corpo] + pecas)
print('[k51] pronto')
