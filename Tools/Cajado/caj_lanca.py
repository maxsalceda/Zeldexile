"""O golpe do cajado ("lança a magia"): gesto nosso, feito de poses e tempos no esqueleto do Kaya. Nada de captura nem de clipe comprado.

Arma (o peso vai para trás, o joelho direito sobe, o cajado passa por cima do ombro), avança a perna direita, desce o cajado num
arco e crava a ponta na direção do alvo com as duas mãos; o corpo sente o tranco, segura a mira e volta.

  blender -b --factory-startup --python-exit-code 1 -P Tools/Cajado/caj_lanca.py -- [--heroi kaya|anahi] [--fbx saida.fbx] [--tira pasta] [--quadros 0,8,16] [--medir saida.json]

Direções: V(direita, frente, cima), em metros, a partir do chão entre os pés do herói. Tempos em segundos; o clipe sai a 60 quadros por segundo.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

A = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def op(n, p=None): return A[A.index(n) + 1] if n in A else p
RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RES = os.path.join(RAIZ, 'Zeldexile/Assets/Zeldexile/Resources/Models')
HEROI = op('--heroi', 'kaya')
FPS, FIM = 60, 1.5
BATE = 0.55                # o instante em que a ponta crava na direção do alvo
ESQ = 0.26                 # a mão esquerda pega esta distância abaixo da direita
rad = math.radians


def V(d, f, c): return Vector((-d, -f, c))
def G(eixo, graus): return Matrix.Rotation(rad(graus), 3, eixo)
def giro(yaw=0., incl=0., lado=0.):
    """yaw + = vira para a esquerda; incl + = curva para a frente; lado + = tomba para a direita."""
    return G('Z', yaw) @ G('X', incl) @ G('Y', -lado)


def curva(t, ks):
    """Catmull-Rom monotônica por chaves (tempo, valor ou tupla): não passa do ponto que ninguém pediu."""
    x = [k[0] for k in ks]; v = [k[1] if isinstance(k[1], (tuple, list)) else (k[1],) for k in ks]
    if t <= x[0]: r = v[0]
    elif t >= x[-1]: r = v[-1]
    else:
        i = max(j for j in range(len(x)) if x[j] <= t); h = x[i + 1] - x[i]; s = (t - x[i]) / h; r = []
        for c in range(len(v[0])):
            d = [(v[j + 1][c] - v[j][c]) / (x[j + 1] - x[j]) for j in range(len(x) - 1)]
            m = [0.] + [2 * d[j - 1] * d[j] / (d[j - 1] + d[j]) if d[j - 1] * d[j] > 0 else 0. for j in range(1, len(x) - 1)] + [0.]
            r.append((2*s**3 - 3*s*s + 1) * v[i][c] + (s**3 - 2*s*s + s) * h * m[i] + (3*s*s - 2*s**3) * v[i+1][c] + (s**3 - s*s) * h * m[i+1])
    return r[0] if len(r) == 1 else tuple(r)


# ---------------------------------------------------------------- o gesto
# Cada parte tem os próprios tempos: a força sai do chão e chega por último à ponta do cajado.
BACIA = [(0, (0, 0, -.060)), (.12, (-.012, -.02, -.080)), (.29, (-.040, -.075, -.045)), (.36, (-.032, -.062, -.058)), (.44, (.000, .110, -.120)), (.50, (.022, .245, -.160)), (.55, (.036, .295, -.182)),
         (.62, (.045, .285, -.195)), (.98, (.045, .300, -.190)), (1.24, (.010, .09, -.080)), (1.44, (0, 0, -.060)), (1.5, (0, 0, -.060))]
BACIA_G = [(0, (0, 0, 0)), (.13, (-10, 3, 0)), (.29, (-31, -4, 3)), (.34, (-31, -3, 3)), (.51, (2, 7, 3)), (.62, (-4, 9, 4)), (.98, (-6, 8, 4)), (1.26, (-4, 3, 1)), (1.46, (0, 0, 0))]
PEITO_G = [(0, (0, 2, 0)), (.14, (-10, 8, 0)), (.33, (-44, -13, 5)), (.39, (-45, -12, 5)), (.555, (4, 33, 5)), (.625, (-2, 25, 4)), (.75, (1, 33, 5)), (1.0, (0, 32, 5)), (1.30, (-2, 6, 1)), (1.49, (0, 2, 0))]
CABECA = [(0, (0, 0, 0)), (.16, (-3, 4, 0)), (.33, (-8, -2, -3)), (.40, (-8, 0, -3)), (.57, (6, 14, 4)), (.64, (4, 6, 2)), (1.0, (4, 10, 3)), (1.3, (0, 4, 0)), (1.5, (0, 0, 0))]
# a palma direita e a linha do cajado: (altura: 90 em pé, 0 para a frente, 140 para trás; lado: quanto a ponta abre para a direita)
PALMA = [(0, (.27, .23, 1.03)), (.12, (.28, .17, 1.08)), (.33, (.28, -.07, 1.49)), (.41, (.28, -.085, 1.50)), (.49, (.33, .46, 1.46)), (.555, (.265, .925, 1.03)),
         (.61, (.265, .875, 1.06)), (.75, (.26, .92, 1.04)), (1.0, (.26, .915, 1.04)), (1.08, (.30, .82, 1.06)), (1.18, (.40, .56, 1.07)), (1.28, (.42, .38, 1.05)), (1.42, (.31, .24, 1.03)), (1.5, (.27, .23, 1.03))]
LINHA = [(0, (83, 7)), (.12, (92, 7)), (.36, (141, 14)), (.425, (146, 14)), (.50, (92, 9)), (.565, (4, 0)), (.62, (16, 0)), (.76, (6, 0)), (1.02, (7, 0)), (1.24, (64, -3)), (1.45, (84, 5)), (1.5, (83, 7))]
PUXA = [(0, 0), (.13, 0), (.29, 1), (1.02, 1), (1.17, 0), (1.5, 0)]           # a mão esquerda no cajado
LIVRE = [(0, (-.27, .03, .86)), (.18, (-.24, .26, 1.06)), (1.08, (-.16, .56, 1.06)), (1.3, (-.26, .10, .88)), (1.5, (-.27, .03, .86))]   # o pulso esquerdo, solto
OMBRO_D = [(0, (0, 0)), (.33, (-6, 16)), (.42, (-7, 18)), (.56, (24, 3)), (1.0, (21, 2)), (1.35, (0, 0))]    # (para a frente, para cima)
OMBRO_E = [(0, (0, 0)), (.22, (24, 7)), (.36, (22, 7)), (.48, (28, 9)), (1.05, (28, 9)), (1.38, (0, 0))]
POLO_D = [(0, (0, -.4, -1)), (.36, (.1, -.1, -1)), (.42, (.2, -.1, -1)), (.50, (.87, -.2, -.6)), (.56, (.95, -.17, -.85)), (1.0, (.95, -.17, -.85)), (1.3, (.1, -.4, -1))]
POLO_E = [(0, (-.5, -.8, -.4)), (.15, (-.9, -.2, -.3)), (.24, (-.9, .35, -.5)), (.32, (-.4, .45, -1)), (.42, (-.4, .45, -1)), (.50, (-.9, .25, -.7)), (.56, (-1, .25, -.75)), (1.0, (-1, .25, -.75)), (1.4, (-.5, -.8, -.4))]
# pés: (direita, frente, cima da bola do pé), (inclina: + calcanhar no alto, abre)
# O gesto nasce e termina com os pés da guarda do jogo (o esquerdo à frente, o direito atrás e aberto), para nenhum deles correr no chão na troca.
PE_D = [(0, (.31, -.19, 0)), (.10, (.31, -.19, 0)), (.27, (.20, .02, .13)), (.365, (.14, .13, .14)), (.53, (.10, .76, 0)), (1.02, (.10, .76, 0)), (1.17, (.20, .30, .07)), (1.33, (.31, -.19, 0)), (1.5, (.31, -.19, 0))]
PE_DG = [(0, (0, 48)), (.10, (8, 46)), (.28, (24, 14)), (.38, (6, 5)), (.495, (-16, 4)), (.545, (0, 4)), (1.0, (0, 4)), (1.1, (20, 10)), (1.33, (0, 48)), (1.5, (0, 48))]
PE_E = [(0, (-.18, .11, 0)), (1.5, (-.18, .11, 0))]
PE_EG = [(0, (0, 18)), (.33, (0, 18)), (.41, (7, 18)), (.55, (44, 18)), (.64, (40, 18)), (1.0, (42, 18)), (1.26, (4, 18)), (1.36, (0, 18))]
# o corpo inteiro (bacia e mãos) vai para cima do pé que sustenta: (direita, frente)
DESVIO = [(0, (0, 0)), (.10, (-.03, .02)), (.29, (-.11, .07)), (.38, (-.10, .07)), (.55, (-.05, .07)), (1.02, (-.05, .07)), (1.18, (-.07, .05)), (1.42, (0, 0)), (1.5, (0, 0))]


# ---------------------------------------------------------------- o esqueleto
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(RES, 'Skinned', HEROI + '.fbx'))
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
nucleo = [b['name'] for b in json.load(open(os.path.join(RES, 'Skinned', HEROI + '_repouso.json'), encoding='utf-8'))['bones']]
rig = json.load(open(os.path.join(RES, 'Skinned', HEROI + '_rig.json'), encoding='utf-8'))
nome = {b.name.split(':')[-1]: b.name for b in arm.data.bones}
RM = {n: arm.data.bones[nome[n]].matrix_local.copy() for n in nome}
RP = {n: RM[n].translation.copy() for n in RM}
PAI = {n: (arm.data.bones[nome[n]].parent.name.split(':')[-1] if arm.data.bones[nome[n]].parent else None) for n in nome}
ORDEM = [b.name.split(':')[-1] for b in arm.data.bones]
DEDOS = {d['osso']: d['giros'] for d in rig['dedos']}
ESC = RP['Hips'].z / 0.925


def dedo(n, graus):
    g = DEDOS[n]; f = min(max(graus / rig['passo_dedos'], 0), len(g) // 4 - 1); i = min(int(f), len(g) // 4 - 2)
    q = [Quaternion((g[4*k+3], g[4*k], -g[4*k+1], -g[4*k+2])) for k in (i, i + 1)]
    return q[0].slerp(q[1], f - i).to_matrix()


def base(d, n):
    d = d.normalized(); n = (n - d * n.dot(d)).normalized(); return Matrix((d, n, d.cross(n))).transposed()


class Pose:
    def __init__(s): s.g, s.x, s.loc = {}, {}, Vector()

    def poe(s, n, g):
        p = PAI[n]; s.g[n] = g; s.x[n] = RP[n] + s.loc if p is None else s.x[p] + s.g[p] @ (RP[n] - RP[p])

    def ik(s, a, b, c, alvo, polo, n0=None):
        s.poe(a, s.g[PAI[a]]); o = s.x[a]; u0, v0 = RP[b] - RP[a], RP[c] - RP[b]; l1, l2 = u0.length, v0.length
        d = alvo - o; L = min(max(d.length, abs(l1 - l2) + .01), (l1 + l2) * .9975); s.falta = d.length - L; d.normalize()
        k = (l1*l1 + L*L - l2*l2) / (2*L); p = (polo - d * polo.dot(d)).normalized()
        j = o + d * k + p * math.sqrt(max(0, l1*l1 - k*k)); f = o + d * L
        n = (j - o).cross(f - j).normalized(); n0 = n0 or u0.cross(v0).normalized()
        s.poe(a, base(j - o, n) @ base(u0, n0).transposed()); s.poe(b, base(f - j, n) @ base(v0, n0).transposed()); return f


EIXO = {l: (RM['Encaixe_Mao' + l].to_3x3() @ Vector((0, 1, 0))).normalized() for l in 'DE'}
PALM = {l: RP['Encaixe_Mao' + l] - RP[('Right' if l == 'D' else 'Left') + 'Hand'] for l in 'DE'}
PASSO = 5                  # graus entre as voltas experimentadas
VOLTAS = list(range(-180, 180, PASSO)); escolha = {}


NEUTRO = {'D': 40, 'E': -40}      # no repouso do modelo a mão já vem virada isto: o meio do que um antebraço torce está aí
CEDE = 34                  # graus que a haste se deita na palma, em vez de o punho dobrar


def empunha(s, l, palma, linha, polo, v, cede=CEDE):
    """A mão fecha no cajado, virada v graus em torno dele: (giro da mão, dobra do punho, torção do antebraço, quanto falta de braço)."""
    lado = 'Right' if l == 'D' else 'Left'
    gm = Matrix.Rotation(rad(v), 3, linha) @ EIXO[l].rotation_difference(linha).to_matrix(); s.ik(lado + 'Arm', lado + 'ForeArm', lado + 'Hand', palma - gm @ PALM[l], polo)
    ante = s.g[lado + 'ForeArm'] @ (RP[lado + 'Hand'] - RP[lado + 'ForeArm'])
    # o punho dobra o que pode; o que falta, a haste se deita na palma, até o limite
    eixo_m = gm @ (RP[lado + 'Hand'] - RP[lado + 'ForeArm']).normalized(); ang = eixo_m.angle(ante)
    if cede and ang > rad(18):
        volta = eixo_m.cross(ante).normalized(); gm = Matrix.Rotation(min(rad(cede), ang - rad(18)), 3, volta) @ gm; s.ik(lado + 'Arm', lado + 'ForeArm', lado + 'Hand', palma - gm @ PALM[l], polo)
    rel = s.g[lado + 'ForeArm'].transposed() @ gm; eixo = (RP[lado + 'Hand'] - RP[lado + 'ForeArm']).normalized()
    q = rel.to_quaternion(); torce = math.degrees(2 * math.atan2(Vector((q.x, q.y, q.z)).dot(eixo), q.w))
    return gm, math.degrees(eixo.angle(rel @ eixo)), (torce - NEUTRO[l] + 180) % 360 - 180, s.falta


def custo(c):
    return c[:, 0] ** 2 + 4 * np.maximum(0, c[:, 0] - 50) ** 2 + (.4 * c[:, 1]) ** 2 + 6 * np.maximum(0, np.abs(c[:, 1]) - 75) ** 2 + 4e4 * np.maximum(0, c[:, 2])


def caminho(custos):
    """A volta de cada quadro: a que menos torce o punho no gesto inteiro sem saltar de um quadro para o outro."""
    k = len(VOLTAS); d = np.abs(np.arange(k)[:, None] - np.arange(k)[None]); d = np.minimum(d, k - d) * PASSO; salto = np.where(d <= 25, 2.5 * d ** 2, 1e9)
    total = custos[0]; de = []
    for c in custos[1:]:
        m = total[:, None] + salto; i = m.argmin(0); de.append(i); total = m[i, np.arange(k)] + c
    i = int(total.argmin()); r = [i]
    for x in reversed(de): i = int(x[i]); r.append(i)
    g = np.unwrap(np.radians([VOLTAS[i] for i in reversed(r)])); n = 4; g = np.convolve(np.pad(g, n, mode='edge'), np.hanning(2 * n + 3)[1:-1] / np.hanning(2 * n + 3).sum(), 'valid')
    return np.degrees(g)


def pose(t, quadro=None, corpo=False):
    s = Pose(); m = {}; desvio = V(*curva(t, DESVIO), 0)
    s.loc = (V(*curva(t, BACIA)) + desvio) * ESC; gb = giro(*curva(t, BACIA_G)); gp = giro(*curva(t, PEITO_G)); s.poe('Hips', gb)
    qb, qp = gb.to_quaternion(), gp.to_quaternion()
    for n, k in (('Spine', .28), ('Spine1', .62), ('Spine2', 1.)): s.poe(n, qb.slerp(qp, k).to_matrix())
    gc = giro(*curva(t, CABECA)); s.poe('Neck', qp.slerp(gc.to_quaternion(), .5).to_matrix()); s.poe('Head', gc)
    for l, lado, ks, sinal in (('D', 'Right', OMBRO_D, 1), ('E', 'Left', OMBRO_E, -1)):
        fr, ci = curva(t, ks); s.poe(lado + 'Shoulder', gp @ G('Z', sinal * fr) @ G('Y', sinal * ci))
    for l, lado, kp, kg, sinal in (('D', 'Right', PE_D, PE_DG, 1), ('E', 'Left', PE_E, PE_EG, -1)):
        d, f, c = curva(t, kp); inc, abre = curva(t, kg); bola0 = RP[lado + 'ToeBase']; chao = G('Z', -sinal * abre)
        bola = bola0 + V((d - .10 if l == 'D' else d) * ESC, f * ESC, c); gf = chao @ G('X', inc)
        torn = bola + gf @ (RP[lado + 'Foot'] - bola0)
        joelho = chao @ V(.10 * sinal, 1, 0); s.ik(lado + 'UpLeg', lado + 'Leg', lado + 'Foot', torn, joelho, n0=Vector((1, 0, 0)))
        m['perna' + l] = s.falta; s.poe(lado + 'Foot', gf); s.poe(lado + 'ToeBase', chao if c < .01 or inc < 0 else gf)
        m['bola' + l] = list(s.x[lado + 'ToeBase'])
    if corpo: s.poe('RightArm', gp); s.poe('LeftArm', gp); return s, m
    palma = (V(*curva(t, PALMA)) + desvio) * ESC; alto, lado_ = curva(t, LINHA)
    linha = Matrix.Rotation(rad(-lado_ * math.sin(rad(alto))), 3, V(0, -1, 0)) @ V(0, math.cos(rad(alto)), math.sin(rad(alto))); linha.normalize()
    polo_d, polo_e = V(*curva(t, POLO_D)), V(*curva(t, POLO_E))
    if quadro is None:
        r = []
        for l, onde, polo in (('D', palma, polo_d), ('E', palma - linha * ESQ, polo_e)):
            c = np.array([empunha(s, l, onde, linha, polo, v)[1:] for v in VOLTAS]); r.append(custo(c))
        return r
    gm, *m['punhoD'] = empunha(s, 'D', palma, linha, polo_d, escolha['D'][quadro]); s.poe('RightHand', gm); palma = s.x['RightHand'] + gm @ PALM['D']
    w = curva(t, PUXA); pe = palma - linha * ESQ
    livre = (V(*curva(t, LIVRE)) + desvio) * ESC
    if w > .001: gm, *m['punhoE'] = empunha(s, 'E', pe, linha, polo_e, escolha['E'][quadro]); alvo = pe - gm @ PALM['E']
    else: alvo, gm = livre, None
    s.ik('LeftArm', 'LeftForeArm', 'LeftHand', livre.lerp(alvo, w), polo_e); solta = s.g['LeftForeArm']
    s.poe('LeftHand', solta if gm is None else solta.to_quaternion().slerp(gm.to_quaternion(), w).to_matrix())
    for n in ORDEM:
        if n in s.g: continue
        g = s.g[PAI[n]]
        if n in DEDOS:
            fecha = 1. if n.startswith('Right') else min(1, max(0, (w - .45) / .5))
            graus = (28 if 'Thumb' in n else 26) * (1 - fecha) * (.35 if 'Thumb' in n else 1) + (34 if 'Thumb' in n else 72) * fecha
            r0 = RM[n].to_3x3(); g = g @ r0 @ dedo(n, graus) @ r0.transposed()
        s.poe(n, g)
    m.update(palma=palma, linha=linha, w=w); return s, m


# ---------------------------------------------------------------- procura: onde pôr a palma e o cotovelo para o punho aguentar
if op('--procura'):
    t = float(op('--procura')); s, _ = pose(t, None, True); _alto, _l = curva(t, LINHA); linha = Matrix.Rotation(rad(-_l * math.sin(rad(_alto))), 3, V(0, -1, 0)) @ V(0, math.cos(rad(_alto)), math.sin(rad(_alto))); linha.normalize(); p0 = Vector(curva(t, PALMA)); r = []
    print('CAJ ombros', [[round(k, 2) for k in (-s.x[n].x, -s.x[n].y, s.x[n].z)] for n in ('RightArm', 'LeftArm')])
    for dd in (-.06, 0, .06):
        for df in (-.16, -.08, 0):
            for dc in (-.16, -.08, 0, .06):
                p = p0 + Vector((dd, df, dc)); pal = V(*p); tot = 0; linha_ = [tuple(round(k, 2) for k in p)]
                for l, onde in (('D', pal), ('E', pal - linha * ESQ)):
                    best = None
                    for g in range(0, 360, 30):
                        o = Vector((math.cos(rad(g)), 0, math.sin(rad(g)))); polo = V(o.x, -.2, o.z); c = np.array([empunha(s, l, onde, linha, polo, v)[1:] for v in range(-180, 180, 20)])
                        k = custo(c) + (0 if g >= 180 or g in ((0, 30) if l == 'D' else (150, 180)) else 3000); i = int(k.argmin())
                        if best is None or k[i] < best[0]: best = (float(k[i]), g, [round(float(x), 2) for x in c[i]])
                    tot += best[0]; linha_.append(best)
                r.append((tot, linha_))
    for x in sorted(r, key=lambda x: x[0])[:8]: print('CAJ', round(x[0]), x[1])
    sys.exit(0)

# ---------------------------------------------------------------- grava os quadros
if not arm.animation_data: arm.animation_data_create()
arm.animation_data.action = bpy.data.actions.new('cajado_lanca'); cena = bpy.context.scene; cena.render.fps = FPS
N = int(round(FIM * FPS)); cena.frame_start, cena.frame_end = 0, N; medidas = []; ant = {}
for pb in arm.pose.bones: pb.rotation_mode = 'QUATERNION'
custos = [pose(f / FPS) for f in range(N + 1)]
for i, l in enumerate('DE'): escolha[l] = caminho([c[i] for c in custos])
for f in range(N + 1):
    s, m = pose(f / FPS, f); medidas.append(m); m['juntas'] = {n: tuple(s.x[n]) for n in ('Hips', 'Spine2', 'Head', 'RightHand', 'LeftHand', 'RightForeArm', 'LeftForeArm', 'RightArm', 'LeftArm', 'RightFoot', 'LeftFoot', 'RightLeg', 'LeftLeg')}
    for n in nucleo:
        p = PAI[n]; r0 = RM[n].to_3x3(); gp = s.g[p] if p else Matrix.Identity(3)
        q = (r0.transposed() @ gp.transposed() @ s.g[n] @ r0).to_quaternion()
        if n in ant and q.dot(ant[n]) < 0: q.negate()
        ant[n] = q; pb = arm.pose.bones[nome[n]]; pb.rotation_quaternion = q; pb.keyframe_insert('rotation_quaternion', frame=f)
        if not p: pb.location = r0.transposed() @ s.loc; pb.keyframe_insert('location', frame=f)
for c in arm.animation_data.action.fcurves:
    for k in c.keyframe_points: k.interpolation = 'LINEAR'

pd = [m['punhoD'] for m in medidas]; pe = [m['punhoE'] for m in medidas if 'punhoE' in m and m['w'] > .9]
print('CAJ punho D: dobra %.0f torce %.0f falta %.3f | punho E: dobra %.0f torce %.0f falta %.3f | pernas falta %.3f %.3f' % (
    max(p[0] for p in pd), max(abs(p[1]) for p in pd), max(p[2] for p in pd), max(p[0] for p in pe), max(abs(p[1]) for p in pe), max(p[2] for p in pe), max(m['pernaD'] for m in medidas), max(m['pernaE'] for m in medidas)))
# o cajado contra o corpo: distância da haste ao eixo do tronco, à cabeça e às coxas
def seg(p, q, a, b):
    s_ = np.linspace(0, 1, 24)[:, None]; P = np.array(p) + s_ * (np.array(q) - np.array(p)); Q = np.array(a) + s_ * (np.array(b) - np.array(a))
    return float(np.linalg.norm(P[:, None] - Q[None], axis=2).min())
for rot, a, b, folga in (('tronco', 'Hips', 'Spine2', .15), ('cabeça', 'Head', 'Head', .13), ('coxa D', 'RightLeg', 'Hips', .09), ('coxa E', 'LeftLeg', 'Hips', .09), ('canela D', 'RightLeg', 'RightFoot', .07)):
    ds = []
    for m in medidas:
        c, l = m['palma'], m['linha']; j = m['juntas']; h = Vector((0, 0, .08)) if rot == 'cabeça' else Vector()
        ds.append(seg(c - l * .79, c + l * 1.0, Vector(j[a]) + h, Vector(j[b]) + h))
    k = int(np.argmin(ds)); print('CAJ cajado x %s: %.3f m no quadro %d%s' % (rot, ds[k], k, '  <-- PERTO' if ds[k] < folga else ''))
# o antebraço esquerdo não passa na frente do rosto: do eixo dele ao meio da cabeça
ds = [seg(m['juntas']['LeftForeArm'], m['juntas']['LeftHand'], Vector(m['juntas']['Head']) + Vector((0, 0, .08)), Vector(m['juntas']['Head']) + Vector((0, 0, .08))) for m in medidas]
k = int(np.argmin(ds)); print('CAJ antebraço E x cabeça: %.3f m no quadro %d | altura sobre o queixo %.3f%s' % (ds[k], k, max(max(m['juntas']['LeftForeArm'][2], m['juntas']['LeftHand'][2]) - m['juntas']['Head'][2] for m in medidas), '  <-- PERTO' if ds[k] < .2 else ''))
if op('--medir'):
    json.dump([{k: (tuple(v) if isinstance(v, Vector) else v) for k, v in m.items()} for m in medidas], open(op('--medir'), 'w'))

# ---------------------------------------------------------------- os braços contra o corpo: quanto a pele de um entra no outro
if op('--bracos'):
    from mathutils.bvhtree import BVHTree
    import bmesh
    RAIOS = [Vector(u).normalized() for u in ((1, .13, .21), (-1, .17, .11), (.19, 1, .23), (.11, -1, .17), (.6, .7, .31), (-.7, .6, -.23), (.5, -.8, -.19))]
    corpo = max((o for o in bpy.data.objects if o.type == 'MESH' and 'Corpo' in o.name), key=lambda o: len(o.data.vertices)); vg = {g.index: g.name.split(':')[-1] for g in corpo.vertex_groups}
    TRONCO = {'Hips', 'Spine', 'Spine1', 'Spine2', 'RightUpLeg', 'LeftUpLeg', 'Neck'}
    def dono(v): return vg[max(v.groups, key=lambda g: g.weight).group] if v.groups else ''
    donos = [dono(v) for v in corpo.data.vertices]
    faces = [tuple(f.vertices) for f in corpo.data.polygons if all(donos[i] in TRONCO for i in f.vertices)]
    grupos = {}
    for l, lado in (('D', 'Right'), ('E', 'Left')):
        perto = lambda i: (corpo.matrix_world @ corpo.data.vertices[i].co - RP[lado + 'Arm']).dot((RP[lado + 'ForeArm'] - RP[lado + 'Arm']).normalized())
        # o começo do braço é a axila: ali a pele sempre encosta
        grupos['braço ' + l] = [i for i, d in enumerate(donos) if d in (lado + 'Arm', lado + 'ArmTwist') and perto(i) > .13]
        grupos['antebraço ' + l] = [i for i, d in enumerate(donos) if d.startswith(lado + 'ForeArm')]
        grupos['mão ' + l] = [i for i, d in enumerate(donos) if d.startswith(lado + 'Hand')]
    tab = {k: [] for k in grupos}; passo = int(op('--bracos'))
    for f in range(0, N + 1, passo):
        cena.frame_set(f); ev = corpo.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh(); w = ev.matrix_world; pts = [w @ v.co for v in me.vertices]
        bvh = BVHTree.FromPolygons(pts, faces); usados = sorted({i for f_ in faces for i in f_}); novo = {i: k for k, i in enumerate(usados)}
        # o tronco é uma casca aberta no pescoço, nas axilas e nas coxas: fecha os buracos e decide por votos de que lado cada ponto está
        bm = bmesh.new(); vs = [bm.verts.new(pts[i]) for i in usados]
        for f_ in faces:
            try: bm.faces.new([vs[novo[i]] for i in f_])
            except ValueError: pass
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); fechado = BVHTree.FromBMesh(bm); bm.free()
        def dentro(p):
            votos = 0
            for u in RAIOS:
                o, k = p, 0
                while k < 40:
                    h = fechado.ray_cast(o, u)
                    if h[0] is None: break
                    k += 1; o = h[0] + u * 1e-5
                votos += k % 2
            return votos * 2 > len(RAIOS)
        for k, ids in grupos.items():
            menor = 1.
            for i in ids:
                q, nn, _, d = bvh.find_nearest(pts[i], .25)
                if q is not None: menor = min(menor, -d if dentro(pts[i]) else d)
            tab[k].append(menor)
        ev.to_mesh_clear()
    for k, v in tab.items(): print('CAJ %-12s folga menor %5.1f cm no quadro %d | %s' % (k, min(v) * 100, int(np.argmin(v)) * passo, ' '.join('%.0f' % (x * 100) if x < .25 else '.' for x in v)))

# ---------------------------------------------------------------- prova: tira de quadros de três lados
if op('--tira'):
    pasta = os.path.abspath(op('--tira')); os.makedirs(pasta, exist_ok=True)
    b = open(os.path.join(RES, 'Props/cajado_arara.bytes'), 'rb').read(); n, t = np.frombuffer(b[:8], '<i4')
    pt = np.frombuffer(b[8:8 + 12*n], '<f4').reshape(-1, 3); tr = np.frombuffer(b[8 + 16*n:8 + 16*n + 12*t], '<i4').reshape(-1, 3)
    me = bpy.data.meshes.new('cajado'); me.from_pydata(pt.tolist(), [], tr.tolist()); caj = bpy.data.objects.new('cajado', me); cena.collection.objects.link(caj); caj.color = (.55, .30, .75, 1)
    cores = {'Cabelo': (.12, .08, .06, 1), 'Calca': (.35, .33, .42, 1), 'Camisa': (.80, .74, .60, 1), 'Corpo': (.78, .55, .42, 1), 'Rosto': (.80, .57, .44, 1)}
    for o in bpy.data.objects:
        if o.type == 'MESH' and o is not caj: o.color = next((c for k, c in cores.items() if k in o.name), (.3, .2, .15, 1))
    ch = bpy.data.meshes.new('chao'); ch.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)]); co = bpy.data.objects.new('chao', ch); co.color = (.62, .66, .58, 1); cena.collection.objects.link(co)
    cena.render.engine = 'BLENDER_WORKBENCH'; sh = cena.display.shading; sh.light = 'STUDIO'; sh.color_type = 'OBJECT'; sh.show_shadows = True; sh.show_cavity = True
    cena.render.resolution_x, cena.render.resolution_y = 300, 330; cena.view_settings.view_transform = 'Standard'; cena.world = bpy.data.worlds.new('w'); cena.world.color = (.75, .78, .8); cena.display.render_aa = 'FXAA'
    cams = []
    for nm, p, alvo, esc in (('lado', V(5, .35, 1.25), V(0, .35, 1.25), 3.5), ('frente', V(-1.6, 5, 1.6), V(0, .25, 1.15), 2.75), ('costas', V(.9, -4.2, 2.3), V(0, .35, 1.10), 2.75)):
        c = bpy.data.objects.new(nm, bpy.data.cameras.new(nm)); c.data.type = 'ORTHO'; c.data.ortho_scale = esc; c.location = p; c.rotation_euler = (alvo - p).to_track_quat('-Z', 'Y').to_euler(); cena.collection.objects.link(c); cams.append(c)
    for f in [int(x) for x in op('--quadros', '0,8,16,22,27,30,32,34,37,46,60,68,76,84').split(',')]:
        cena.frame_set(f); m = medidas[f]; d = m['linha']; u = V(0, -1, 0); u = (u - d * u.dot(d)); u = u.normalized() if u.length > .05 else V(0, 0, 1)
        caj.matrix_world = Matrix.Translation(m['palma']) @ Matrix((d.cross(u), u, d)).transposed().to_4x4()
        for c in cams:
            cena.camera = c; cena.render.filepath = os.path.join(pasta, '%s_%03d.png' % (c.name, f)); bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- para o jogo: só os 65 ossos do núcleo e o repouso deles
if op('--fbx'):
    saida = os.path.abspath(op('--fbx'))
    with open(os.path.join(RES, 'Skinned', HEROI + '_repouso.json'), encoding='utf-8') as f: rep = f.read()
    with open(os.path.splitext(saida)[0] + '_repouso.json', 'w', encoding='utf-8') as f: f.write(rep)
    for o in [o for o in bpy.data.objects if o is not arm]: bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.objects.active = arm; arm.select_set(True); bpy.ops.object.mode_set(mode='EDIT')
    for e in list(arm.data.edit_bones):
        if e.name.split(':')[-1] not in nucleo: arm.data.edit_bones.remove(e)
    # os ossos do clipe ficam com Y para cima, como os do Mixamo e os do repouso; quem põe o corpo em pé é o objeto
    for e in arm.data.edit_bones: e.use_connect = False
    for e in arm.data.edit_bones: e.transform(Matrix.Rotation(rad(-90), 4, 'X'))
    bpy.ops.object.mode_set(mode='OBJECT'); arm.matrix_world = Matrix.Rotation(rad(90), 4, 'X'); bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=saida, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True,
                             bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
                             apply_scale_options='FBX_SCALE_ALL', primary_bone_axis='Y', secondary_bone_axis='X')
    # a haste, quadro a quadro, em (direita, cima, frente) do corpo, e quanto a mão esquerda está nela
    with open(os.path.splitext(saida)[0] + '_haste.json', 'w', encoding='utf-8') as f:
        json.dump({'quadros': FPS, 'bate': BATE, 'esquerda': ESQ, 'linha': [round(x, 4) for m in medidas for x in (-m['linha'].x, m['linha'].z, -m['linha'].y)], 'puxa': [round(max(0., m['w']), 3) for m in medidas]}, f)
    print('CAJ gravado', saida, len(arm.data.bones), 'ossos', N + 1, 'quadros')
