"""Esqueleto e movimentos da vaca e do cavalo do curral.
  blender -b Builds/curral/<vaca|cavalo>.blend -P cur_bicho.py -- <vaca|cavalo> [--prova clipe,clipe] [--jogo]
Monta 34 ossos (47 no cavalo) nas juntas medidas do modelo, pesa a pele, endireita o pescoço que o modelo trazia virado e faz os clipes por conta:
o corpo e o pescoço por curvas, as pernas por cinemática inversa a partir de onde cada casco está. --jogo grava FBX e versão leve.
O que é só do cavalo (ossos a mais, pálpebra, pose e movimentos) está em cur_cavalo.py, lido daqui. CURRAL_SAIDA muda a pasta dos FBX; CURRAL_BLENDS, a dos .blend."""
import bpy, sys, os, math, numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')).replace('\\', '/'); SAI = R + '/Builds/curral'; JOGO = os.environ.get('CURRAL_SAIDA', R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned'); BLENDS = os.environ.get('CURRAL_BLENDS', SAI)
A = sys.argv[sys.argv.index('--') + 1:]; nome = A[0]; VACA = nome == 'vaca'; s = bpy.context.scene; o = bpy.data.objects[nome]; s.render.fps = 30
def le(ob): a = np.empty(len(ob.data.vertices) * 3, np.float32); ob.data.vertices.foreach_get('co', a); return a.reshape(-1, 3).astype(float)
def poe(ob, V): ob.data.vertices.foreach_set('co', V.astype(np.float32).ravel()); ob.data.update()
def ativa(*obs):
    for x in bpy.data.objects: x.select_set(False)
    for x in obs: x.select_set(True)
    bpy.context.view_layer.objects.active = obs[-1]
V = le(o)
if VACA: V[:, 0] *= 1 + .22 * np.clip((V[:, 1] + .75) / .25, 0, 1); poe(o, V)          # a do modelo é magra demais: ganha barriga
# ------------------------------------------------------------------ juntas (m; frente em -Y)
PESC = ('pescoco1', 'pescoco2') if VACA else ('pescoco1', 'pescoco2', 'pescoco3', 'pescoco4')
if VACA:
    TRONCO = dict(bacia=((0, .62, 1.24), (0, .32, 1.17)), lombo=((0, .32, 1.17), (0, .02, 1.14)), costas=((0, .02, 1.14), (0, -.26, 1.13)), peito=((0, -.26, 1.13), (0, -.56, 1.10)),
                  pescoco1=((.0, -.56, 1.10), (.03, -.76, 1.20)), pescoco2=((.03, -.76, 1.20), (.09, -.98, 1.33)), cabeca=((.09, -.98, 1.33), (.19, -1.33, 1.17)), mandibula=((.11, -1.05, 1.22), (.17, -1.27, 1.12)),
                  orelhaE=((.19, -1.05, 1.42), (.28, -1.04, 1.45)), orelhaD=((-.02, -1.03, 1.43), (-.19, -1.0, 1.47)))
    RABO = ((0, .71, 1.33), (0, .775, 1.15), (0, .77, .90), (0, .765, .64), (0, .785, .24)); FR = dict(esc=(-.40, 1.24), om=(-.66, .90), cot=(-.50, .74), joe=.415, bol=.125, x=(.13, .20, .17)); TR = dict(om=(.52, 1.10), cot=(.36, .78), joe=.50, bol=.125, x=(.17, .20))
else:
    TRONCO = dict(bacia=((0, .66, 1.42), (0, .30, 1.42)), lombo=((0, .30, 1.42), (0, .0, 1.38)), costas=((0, .0, 1.38), (0, -.30, 1.38)), peito=((0, -.30, 1.38), (.0, -.64, 1.36)),
                  pescoco1=((.0, -.64, 1.36), (.06, -.78, 1.48)), pescoco2=((.06, -.78, 1.48), (.12, -.92, 1.60)), pescoco3=((.12, -.92, 1.60), (.205, -1.06, 1.72)), pescoco4=((.205, -1.06, 1.72), (.29, -1.20, 1.84)), cabeca=((.29, -1.20, 1.84), (.45, -1.48, 1.47)), mandibula=((.33, -1.25, 1.66), (.42, -1.42, 1.43)),
                  orelhaE=((.41, -1.29, 1.93), (.43, -1.36, 2.05)), orelhaD=((.27, -1.24, 1.94), (.30, -1.28, 2.05)))
    RABO = ((.03, .69, 1.47), (.03, .80, 1.36), (.03, .855, 1.16), (.03, .885, .94), (.03, .90, .72), (.03, .912, .50), (.03, .92, .27)); FR = dict(esc=(-.50, 1.46), om=(-.78, 1.18), cot=(-.57, .95), joe=.58, bol=.165, x=(.10, .17, .14)); TR = dict(om=(.50, 1.28), cot=(.33, 1.0), joe=.63, bol=.165, x=(.13, .17))
NR = len(RABO) - 1
# cada perna, do casco para cima: o meio dela a cada altura
b = V[V[:, 2] < .05]; frente = b[:, 1] < 0; PERNA = {}
for fr in (True, False):
    for l, sx in (('E', 1), ('D', -1)):
        q = b[(frente == fr) & (b[:, 0] * sx > 0)]; c = (q.min(0) + q.max(0)) / 2; D = FR if fr else TR; meio = {}
        for z in (.03, D['bol'], (D['bol'] + D['joe']) / 2, D['joe']):
            f = V[(np.abs(V[:, 2] - z) < .03) & (V[:, 0] * sx > 0) & (np.abs(V[:, 1] - c[1]) < .17) & (np.abs(V[:, 0] - c[0]) < .12)]; c = np.array(((f[:, 0].min() + f[:, 0].max()) / 2, (f[:, 1].min() + f[:, 1].max()) / 2, z)); meio[z] = c
        xo = D['x']; H = np.array((sx * xo[-2 if fr else 0], *D['om'])); J = np.array((sx * xo[-1], *D['cot'])); casco = meio[.03].copy(); casco[2] = .0
        PERNA[('F' if fr else 'T') + l] = dict(H=H, J2=J, J3=meio[D['joe']], F=meio[D['bol']], C=casco, esc=np.array((sx * FR['x'][0], *FR['esc'])) if fr else None, dx=0.)
        print('[cur]', nome, 'F' if fr else 'T', l, 'joelho', meio[D['joe']].round(3), 'casco', casco.round(3))
# ------------------------------------------------------------------ armadura
ro = bpy.data.objects.new(nome + '_rig', bpy.data.armatures.new(nome + '_rig')); s.collection.objects.link(ro); ativa(ro); bpy.ops.object.mode_set(mode='EDIT'); E = ro.data.edit_bones; ORD = []
def osso(n, a, z, pai):
    e = E.new(n); e.head, e.tail = Vector(a), Vector(z); e.parent = E[pai] if pai else None; e.align_roll(Vector((0, 0, 1)) if abs((Vector(z) - Vector(a)).normalized().z) < .9 else Vector((0, -1, 0))); ORD.append((n, pai))
osso('raiz', (0, 0, 0), (0, 0, .3), None); pai = 'raiz'
for n in ('bacia', 'lombo', 'costas', 'peito', *PESC, 'cabeca'): osso(n, *TRONCO[n], pai); pai = n
for n in ('mandibula', 'orelhaE', 'orelhaD'): osso(n, *TRONCO[n], 'cabeca')
pai = 'bacia'
for i in range(NR): osso(f'rabo{i + 1}', RABO[i], RABO[i + 1], pai); pai = f'rabo{i + 1}'
SEG = {}
for k, p in PERNA.items():
    pai = 'peito' if k[0] == 'F' else 'bacia'
    if k[0] == 'F': osso('escapula' + k, p['esc'], p['H'], pai); pai = 'escapula' + k
    SEG[k] = []
    for n, a, z in (('coxa', 'H', 'J2'), ('perna', 'J2', 'J3'), ('canela', 'J3', 'F'), ('casco', 'F', 'C')): osso(n + k, p[a], p[z], pai); pai = n + k; SEG[k].append(pai)
bpy.ops.object.mode_set(mode='OBJECT'); ro.data.bones['raiz'].use_deform = False
# ------------------------------------------------------------------ pesos: calor numa pele fechada e grossa, passada para a malha pelo lugar e pela normal
pr = o.copy(); pr.data = o.data.copy(); s.collection.objects.link(pr); pr.data.materials.clear(); ativa(pr); m = pr.modifiers.new('r', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = .017; bpy.ops.object.modifier_apply(modifier='r')
ativa(pr, ro); bpy.ops.object.parent_set(type='ARMATURE_AUTO'); nb = [x for x, _ in ORD]; ib = {n: i for i, n in enumerate(nb)}
def pesos(ob):
    W = np.zeros((len(ob.data.vertices), len(nb))); g = {x.index: ib[x.name] for x in ob.vertex_groups if x.name in ib}
    for v in ob.data.vertices:
        for e in v.groups:
            if e.group in g: W[v.index, g[e.group]] = e.weight
    return W
Wp = pesos(pr); Pp = le(pr); Np = np.array([v.normal[:] for v in pr.data.vertices]); print('[cur] pele de peso', len(Pp), 'sem peso', int((Wp.sum(1) < .01).sum()))
k = KDTree(len(Pp))
for i, p in enumerate(Pp):
    if Wp[i].sum() > .01: k.insert(p, i)
k.balance(); No = np.array([v.normal[:] for v in o.data.vertices]); W = np.zeros((len(V), len(nb)))
for i, p in enumerate(V):
    L = k.find_n(p, 8); w = np.array([1 / (d + .004) * (.15 + max(0, float(No[i] @ Np[j]))) for _, j, d in L]); W[i] = (Wp[[j for _, j, _ in L]] * w[:, None]).sum(0) / w.sum()
bpy.data.objects.remove(pr)
def so(quais, onde):                                                  # estes pontos só obedecem a estes ossos
    c = [ib[q] for q in quais]; m = np.zeros(len(nb)); m[c] = 1; W[onde] = W[onde] * m; f = onde & (W.sum(1) < 1e-4); W[f, c[0]] = 1
cab, bico = np.array(TRONCO['cabeca'][0]), np.array(TRONCO['cabeca'][1]); eixo = (bico - cab) / np.linalg.norm(bico - cab); t = (V - cab) @ eixo; W[:, ib['mandibula']] = 0
# mandíbula: por baixo da linha da boca, com passagem larga
lado = np.cross(eixo, np.cross((0, 0, 1.), eixo)); lado /= np.linalg.norm(lado); h = (V - cab) @ lado; h *= np.sign(lado[2]); comp = np.linalg.norm(bico - cab); boca = -.055 if VACA else -.062
su = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((x - a) / (b - a), 0, 1)); mj = su(boca + .012, boca - .03, h) * su(comp * .30, comp * .62, t) * (V[:, 1] < cab[1]) * (np.linalg.norm(V - (cab + bico) / 2, axis=1) < comp * .8)
W[mj > 0] *= (1 - mj[mj > 0])[:, None]; W[:, ib['mandibula']] += mj
CAVALO = None if VACA else open(os.path.dirname(os.path.abspath(__file__)) + '/cur_cavalo.py', encoding='utf-8').read().split('# ===== movimentos')
if not VACA: exec(CAVALO[0])                                            # ventre e beiço
if VACA:                                                              # chifres e testa não dobram
    ch = (V[:, 2] > 1.485) & (V[:, 1] < -.9); so(['cabeca'], ch)
cau = [f'rabo{i}' for i in range(1, NR + 1)]; so(cau, (V[:, 1] > (.745 if VACA else .80)) & (V[:, 2] > .2) & (np.abs(V[:, 0]) < .12) & (V[:, 2] < (1.22 if VACA else 1.3)))
for q, p in PERNA.items():                                             # a perna não puxa a barriga
    f = su(p['J2'][1] + .24, p['J2'][1] + .10, V[:, 1]) if q[0] == 'F' else su(p['J2'][1] - .20, p['J2'][1] - .06, V[:, 1]); c = [ib[n] for n in SEG[q]]; lv = W[:, c].sum(1) * (1 - f); W[:, c] *= f[:, None]; W[:, ib['costas' if q[0] == 'F' else 'lombo']] += lv
W /= W.sum(1)[:, None] + 1e-9; viz = np.array([e.vertices[:] for e in o.data.edges]); trava = (V[:, 2] < .06)
for _ in range(3):
    S = np.zeros_like(W); n_ = np.zeros(len(V)); np.add.at(S, viz[:, 0], W[viz[:, 1]]); np.add.at(S, viz[:, 1], W[viz[:, 0]]); np.add.at(n_, viz.ravel(), 1); W = np.where(trava[:, None], W, W * .6 + .4 * S / np.maximum(n_, 1)[:, None])
for i in range(len(V)):                                               # quatro ossos por ponto, como o jogo lê
    q = np.argsort(W[i])[:-4]; W[i, q] = 0
W /= W.sum(1)[:, None]
def grava(ob, W):
    ob.vertex_groups.clear()
    for j, n in enumerate(nb):
        g = ob.vertex_groups.new(name=n); q = np.where(W[:, j] > .004)[0]
        for i in q: g.add([int(i)], float(W[i, j]), 'REPLACE')
# ------------------------------------------------------------------ endireita o pescoço e a cabeça: a pose de descanso olha para a frente
B0 = {b.name: np.array(b.matrix_local) for b in ro.data.bones}
def T4(M3, q0, q1): m = np.eye(4); m[:3, :3] = M3; m[:3, 3] = np.array(q1) - M3 @ np.array(q0); return m
def Rx(a): c, n = math.cos(a), math.sin(a); return np.array([[1, 0, 0], [0, c, -n], [0, n, c]])
def Ry(a): c, n = math.cos(a), math.sin(a); return np.array([[c, 0, n], [0, 1, 0], [-n, 0, c]])
def Rz(a): c, n = math.cos(a), math.sin(a); return np.array([[c, -n, 0], [n, c, 0], [0, 0, 1]])
D = {n: np.eye(4) for n in nb}; ap = lambda M, p: M[:3, :3] @ np.array(p, float) + M[:3, 3]; pos = np.array(TRONCO['pescoco1'][0], float); pos[0] = 0
for n in (*PESC, 'cabeca'):
    a, z = [np.array(q, float) for q in TRONCO[n]]; d = z - a; az = math.atan2(d[0], -d[1]); D[n] = T4(Rz(-az), a, pos); pos = ap(D[n], z)
for n in ('mandibula', 'orelhaE', 'orelhaD') + (() if VACA else ('beico',)): D[n] = D['cabeca']
MD = np.stack([D[n] for n in nb]); Vh = np.concatenate([V, np.ones((len(V), 1))], 1); V = np.einsum('vb,bij,vj->vi', W, MD, Vh)[:, :3]
if not VACA: V[:, 0] *= 1.0
poe(o, V); ativa(ro); bpy.ops.object.mode_set(mode='EDIT')
for n in (*PESC, 'cabeca', 'mandibula', 'orelhaE', 'orelhaD') + (() if VACA else ('beico',)):
    e = ro.data.edit_bones[n]; a, z = ap(D[n], TRONCO[n][0]), ap(D[n], TRONCO[n][1]); e.head, e.tail = Vector(a), Vector(z); e.align_roll(Vector((0, 0, 1)) if abs((e.tail - e.head).normalized().z) < .9 else Vector((0, -1, 0))); TRONCO[n] = (a, z)
bpy.ops.object.mode_set(mode='OBJECT'); B0 = {b.name: np.array(b.matrix_local) for b in ro.data.bones}; grava(o, W)
o.parent = ro; am = o.modifiers.new('rig', 'ARMATURE'); am.object = ro
# ------------------------------------------------------------------ pernas: do casco para cima
def resolve(H, F, p, c, d1=None):
    L1, L2, L3 = [np.linalg.norm(p[a] - p[b]) for a, b in (('H', 'J2'), ('J2', 'J3'), ('J3', 'F'))]; r1, s0 = np.linalg.norm(p['J3'] - p['H']), np.linalg.norm(p['F'] - p['H']); e = F - H; sF = np.linalg.norm(e); e = e / sF
    d1 = r1 * (1 - c * (1 - sF / s0)) if d1 is None else d1; d1 = min(max(d1, abs(L1 - L2) * 1.02, sF - L3 * .9995, L3 - sF), (L1 + L2) * .9992, sF + L3 * .9995); sF = min(sF, d1 + L3 * .9995)
    n = np.array((1., 0, 0)); n = n - (n @ e) * e; n /= np.linalg.norm(n); f = np.cross(n, e)
    ang = lambda a, b, c_: math.acos(np.clip((a * a + b * b - c_ * c_) / (2 * a * b), -1, 1)); g3 = ang(d1, sF, L3) * p['s3']; u = math.cos(g3) * e + math.sin(g3) * f; J3 = H + d1 * u; g2 = ang(L1, d1, L2) * p['s2']; w = np.cross(n, u); J2 = H + L1 * (math.cos(g2) * u + math.sin(g2) * w)
    return H, J2, J3, H + sF * e, n
for q, p in PERNA.items():
    e = p['F'] - p['H']; f = np.cross((1., 0, 0), e); u = p['J3'] - p['H']; p['s3'] = 1. if q[0] == 'T' else -1.; p['s2'] = np.sign(np.cross((1., 0, 0), u) @ (p['J2'] - p['H']))        # joelho para a frente, jarrete para trás
    p['rep'] = resolve(p['H'], p['F'], p, .6)
def quadro(a, b, n): y = (b - a) / np.linalg.norm(b - a); x = n - (n @ y) * y; x /= np.linalg.norm(x); return np.stack([x, y, np.cross(x, y)], 1)
MEIA = {q: np.array((0, (PERNA[q[0] + 'E']['C'][1] + PERNA[q[0] + 'D']['C'][1]) / 2 - PERNA[q]['C'][1], 0)) for q in PERNA}       # cascos lado a lado: o passo parte daí
g = math.radians
def pose(P):
    """P: graus e metros. corpo=(x,y,z), arfa (nariz para baixo +), rola, guina; curva (coluna), pesc=(p1,p2,cab) em arfagem, vira=(..) em guina, tomba (cabeça de lado),
    boca, orE, orD, rabo=(lado, trás, onda), casco[perna]=(dy, dz, flexão, dx, d1), estica (pescoço)."""
    D = {'raiz': np.eye(4)}; q0 = np.array(TRONCO['bacia'][0]) * (1, 1, 1); pivo = np.array((0, .1, q0[2] * .75)); G = Rz(g(P.get('guina', 0))) @ Ry(g(P.get('rola', 0))) @ Rx(g(P.get('arfa', 0))); D['bacia'] = T4(G, pivo, pivo + np.array(P.get('corpo', (0, 0, 0)))); cur, lat = P.get('curva', 0), P.get('lateral', 0); ant = 'bacia'
    for n in ('lombo', 'costas', 'peito'): a = TRONCO[n][0]; D[n] = D[ant] @ T4(Rz(g(lat / 3)) @ Rx(g(cur / 3)), a, a); ant = n
    pe, vi = P.get('pesc', (0, 0, 0)), P.get('vira', (0, 0, 0)); es = P.get('estica', 0.)
    for i, n in enumerate(('pescoco1', 'pescoco2', 'cabeca')):
        a = np.array(TRONCO[n][0]); de = np.zeros(3) if i == 0 else (np.array(TRONCO[ant][1]) - np.array(TRONCO[ant][0])) * es; M = Rz(g(vi[i])) @ Rx(g(pe[i]))
        if i == 2: ex = np.array(TRONCO[n][1]) - a; ex /= np.linalg.norm(ex); K = np.array([[0, -ex[2], ex[1]], [ex[2], 0, -ex[0]], [-ex[1], ex[0], 0]]); to = g(P.get('tomba', 0)); M = M @ (np.eye(3) + math.sin(to) * K + (1 - math.cos(to)) * K @ K)
        D[n] = D[ant] @ T4(M, a, a + de); ant = n
    a = TRONCO['mandibula'][0]; bo = P.get('boca', 0); D['mandibula'] = D['cabeca'] @ T4(Rz(g(P.get('mastiga', 0))) @ Rx(g(bo)), a, a)
    for l, sx in (('E', 1), ('D', -1)): a = TRONCO['orelha' + l][0]; e = P.get('or' + l, (0, 0)); D['orelha' + l] = D['cabeca'] @ T4(Ry(g(e[0]) * sx) @ Rz(g(e[1]) * sx) @ Rx(g(e[2]) if len(e) > 2 else 0), a, a)
    rl, rt, on = P.get('rabo', (0, 0, 0)); ant = 'bacia'
    for i in range(4): a = RABO[i]; D[f'rabo{i + 1}'] = D[ant] @ T4(Ry(g(rl * (.5, .9, 1.1, 1.2)[i] + on * math.sin(P.get('fase', 0) - i * .9))) @ Rx(g(rt * (1, .6, .1, -.3)[i])), a, a); ant = f'rabo{i + 1}'
    for q, p in PERNA.items():
        c = (list(P.get('casco', {}).get(q, (0, 0, 0))) + [0, None])[:5] if len(P.get('casco', {}).get(q, (0, 0, 0))) < 5 else P['casco'][q]; pai = 'bacia'
        if q[0] == 'F': a = p['esc']; pai = 'escapula' + q; D[pai] = D['peito'] @ T4(Rx(g(np.clip(-c[0] * 26 + P.get('esc', 0), -16, 16))), a, a)
        H = ap(D[pai], p['H']); C = p['C'] + (c[3], c[0], c[1]); pq = Rx(g(c[2])); F = C + pq @ (p['F'] - p['C']); r = p['rep']; h = resolve(H, F, p, .55 if q[0] == 'F' else .62, c[4])
        for i in range(3): Q = quadro(h[i], h[i + 1], h[4]) @ quadro(r[i], r[i + 1], r[4]).T; D[SEG[q][i]] = T4(Q, r[i], h[i])
        D[SEG[q][3]] = T4(pq, r[3], h[3])
    return D
def poe_quadro(P, f):
    D = pose(P)
    for n, pai in ORD:
        b = ro.pose.bones[n]; Dp = D[pai] if pai else np.eye(4); M = np.linalg.inv(B0[n]) @ np.linalg.inv(Dp) @ D[n] @ B0[n]; b.matrix_basis = Matrix(M.tolist()); b.keyframe_insert('rotation_quaternion', frame=f); b.keyframe_insert('location', frame=f)
# ------------------------------------------------------------------ os clipes: função do tempo (0 a 1) -> pose
S = lambda x, f=0.: math.sin(2 * math.pi * (x + f)); suv = lambda a, b, x: float(su(a, b, x)); bate = lambda x, c, w: max(0., 1 - abs((x - c) / w)) ** 1. * (1 if abs(x - c) < w else 0); golpe = lambda x, c, w: math.exp(-((x - c) / w) ** 2)
def soma(a, b, k):
    if a is None: a = 0
    return a * (1 - k) + b * k
def mistura(A, B, k):
    r = {}
    for c in set(A) | set(B):
        a, b = A.get(c), B.get(c)
        if c == 'casco':
            r[c] = {}
            for q in PERNA:
                x, y = [list((d or {}).get(q, (0, 0, 0))) for d in (a, b)]; x += [0, None][len(x) - 3:] if len(x) < 5 else []; y += [0, None][len(y) - 3:] if len(y) < 5 else []
                r1 = np.linalg.norm(PERNA[q]['J3'] - PERNA[q]['H']); m = [soma(x[i], y[i], k) for i in range(4)]; m.append(None if x[4] is None and y[4] is None else soma(x[4] or r1, y[4] or r1, k)); r[c][q] = m
        elif isinstance(a if a is not None else b, tuple): v = a if a is not None else b; a_, b_ = a or (0,) * len(v), b or (0,) * len(v); r[c] = tuple(soma(x, y, k) for x, y in zip(a_, b_))
        else: r[c] = soma(a, b or 0, k)
    return r
def vivo(t, P, resp=2, cauda=1.):
    """Respiração, orelhas e rabo por cima de qualquer pose parada; tudo volta ao começo no fim da volta."""
    P = dict(P); c = P.get('corpo', (0, 0, 0)); P['corpo'] = (c[0], c[1], c[2] + .003 * S(t * resp)); P['curva'] = P.get('curva', 0) + .5 * S(t * resp); a = golpe(t, .22, .018) + golpe(t, .27, .018); b = golpe(t, .64, .02); e = P.get('orE', (0, 0)); d = P.get('orD', (0, 0)); P['orE'] = (e[0] + 16 * a + 3 * S(t), e[1] - 14 * a); P['orD'] = (d[0] + 18 * b + 3 * S(t, .3), d[1] - 14 * b)
    r = P.get('rabo', (0, 0, 0)); k = cauda * (suv(.36, .42, t) * suv(.62, .54, t)); k2 = cauda * suv(.80, .85, t) * suv(.99, .94, t); P['rabo'] = (r[0] + 2.5 * S(t) + 17 * k * S(t * 10) + 13 * k2 * S(t * 11), r[1] + 5 * max(k, k2), r[2] + 2 + 9 * k); P['fase'] = 2 * math.pi * t * 10; return P
C0 = {}
def rumina(P, t, n): P = dict(P); x = t * n % 1; P['boca'] = P.get('boca', 0) + 5.0 * (.5 - .5 * math.cos(2 * math.pi * x)); P['mastiga'] = 4.5 * math.sin(2 * math.pi * x); return P
def anda(t, passo, dur, alt, base):
    """Quatro tempos: traseira esquerda, dianteira esquerda, traseira direita, dianteira direita."""
    P = dict(base); P['casco'] = {}
    for q, f in dict(TE=0., FE=.25, TD=.5, FD=.75).items():
        x = (t - f) % 1; L = passo * dur
        if x < dur: y = -L / 2 + L * x / dur; z = 0; fl = 14 * suv(dur - .07, dur, x) + 0 * x
        else: k = (x - dur) / (1 - dur); y = L / 2 - L * (k - math.sin(2 * math.pi * k) * .10); z = alt * math.sin(math.pi * k ** .85) ** 1.1; fl = 14 * (1 - k) + 46 * math.sin(math.pi * min(1, k * 1.15)) ** 1.2 * (k < .87) - 6 * golpe(k, .92, .06)
        m = MEIA[q]; P['casco'][q] = (y + m[1], z, fl * (1 if True else 0), 0.)
    c = P.get('corpo', (0, 0, 0)); P['corpo'] = (.012 * S(t, .1), c[1], c[2] - .012 + .010 * S(2 * t, .15)); P['rola'] = 1.6 * S(t, .1); P['guina'] = 1.0 * S(t, .3); P['arfa'] = P.get('arfa', 0) + .7 * S(2 * t, .4); P['lateral'] = 2.2 * S(t, .55)
    n = 2.6 * S(2 * t, .55); p = P.get('pesc', (0, 0, 0)); P['pesc'] = (p[0] + n, p[1] + n * .5, p[2] - n * .8); P['vira'] = (-1.2 * S(t, .3),) * 3; P['rabo'] = (5 * S(t, .2), 3, 4); P['fase'] = 2 * math.pi * t; P['orE'] = (3 * S(2 * t), 2); P['orD'] = (3 * S(2 * t, .2), 2); return P
if VACA:
    PASTO = dict(corpo=(0, -.03, -.025), arfa=3.5, curva=5, pesc=(45, 37, -30), estica=.34, casco=dict(FE=(-.17, 0, 0), FD=(.13, 0, 0)))
    # deitada: joelho da frente no chão com o casco dobrado para trás; jarrete no chão com a canela para a frente
    FF = dict(FE=(.27, .075, 96, .05, .33), FD=(.15, .075, 96, -.05, .33)); DEITA = dict(corpo=(.0, .0, -.575), arfa=-1.0, rola=4, pesc=(-3, -4, 6), casco=dict(FF, TE=(-.55, .055, -58, .15, .47), TD=(-.36, .055, -58, -.03, .47)), rabo=(24, -14, 0))
    def pasta(t):
        P = vivo(t, PASTO, 3, .8); x = t * 4 % 1; pux = golpe(x, .62, .10); a = P['pesc']; k = S(t); P['pesc'] = (a[0] - 1.5 * pux, a[1] - 3 * pux + 1.2 * S(4 * t), a[2] - 6 * pux); P['vira'] = (6 * k, 6 * k, 5 * k - 5 * pux * (1 if int(t * 4) % 2 else -1)); P['tomba'] = 6 * pux * (1 if int(t * 4) % 2 else -1); return rumina(P, t, 14)
    def para(t): P = vivo(t, dict(vira=(5 * S(t, .1), 7 * S(t, .1), 6 * S(t, .1)), pesc=(3 + 2 * S(t), 1.5 * S(t, .1), 2 * S(t, .2)), corpo=(.012 * S(t), 0, 0)), 3); return rumina(P, t, 7)
    def deitada(t): P = vivo(t, dict(DEITA, vira=(7 * S(t, .1), 7 * S(t, .1), 5 * S(t, .1))), 3, .35); return rumina(P, t, 7)
    JOELHOS = dict(corpo=(0, -.06, -.27), arfa=15, pesc=(2, -10, -4), casco=dict(FE=(.24, .075, 96, .02, .36), FD=(.12, .075, 96, -.02, .36), TE=(-.04, 0, 0), TD=(0, 0, 0)))
    MOLE = dict(rabo=(30, -16, 0), corpo=(0, -.05, -.42), arfa=8, rola=3, pesc=(2, -8, 0), casco=dict(FE=(.26, .075, 96, .04, .34), FD=(.14, .075, 96, -.04, .34), TE=(-.34, .03, -20, .09), TD=(-.22, .03, -20, -.02)))
    def seq(t, L):
        for (a, A_), (b, B_) in zip(L, L[1:]):
            if t <= b: return mistura(A_, B_, suv(a, b, t))
        return L[-1][1]
    def deitar(t): return seq(t, [(0, para(0)), (.14, dict(para(0), pesc=(24, 12, 0), corpo=(0, .0, -.02))), (.42, JOELHOS), (.62, JOELHOS), (.80, MOLE), (1, deitada(0))])
    def levantar(t): return seq(t, [(0, deitada(0)), (.25, MOLE), (.50, JOELHOS), (.62, JOELHOS), (.88, dict(para(0), pesc=(-4, -3, 0), corpo=(0, 0, -.02))), (1, para(0))])
    def sono(t): P = vivo(t, mistura(DEITA, dict(DEITA, pesc=(16, 14, 6), vira=(16, 20, 14)), 1), 2, .0); return P
    CLIPES = dict(parado=(para, 240), pastar=(pasta, 210), andar=(lambda t: anda(t, 1.05, .66, .085, dict(pesc=(8, 5, -4))), 48), deitada=(deitada, 240), dormir=(sono, 180), deitar=(deitar, 105), levantar=(levantar, 90))
else: exec(CAVALO[1])                                                    # pálpebras, pose, CLIPES e poe_quadro do cavalo
quer = A[A.index('--prova') + 1].split(',') if '--prova' in A else list(CLIPES); ro.rotation_mode = 'XYZ'; acoes = {}
for b_ in ro.pose.bones: b_.rotation_mode = 'QUATERNION'
ro.animation_data_create()
for c, (f, n, *fps) in CLIPES.items():
    if c not in quer: continue
    ac = bpy.data.actions.new(c); ac.use_fake_user = True; ro.animation_data.action = ac
    for i in range(0, n + 1, 1 if n < 120 or not VACA else 2): poe_quadro(f(i / n), i)
    for fc in ac.fcurves:
        for kp in fc.keyframe_points: kp.interpolation = 'LINEAR'
    acoes[c] = (ac, n, fps[0] if fps else 30); ac['fps'] = fps[0] if fps else 30
    # medidas: pele abaixo do chão e quanto o casco apoiado foge
    ba = 9.; dg = bpy.context.evaluated_depsgraph_get()
    for i in np.linspace(0, n, 22 if n < 120 else 7).astype(int): s.frame_set(int(i)); e = o.evaluated_get(dg); me = e.to_mesh(); q = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', q); ba = min(ba, q[2::3].min()); fo = q.reshape(-1, 3); e.to_mesh_clear()
    print('[cur]', nome, c, n, 'quadros; mais baixo %.3f' % ba, 'focinho z %.3f' % (ro.pose.bones['cabeca'].tail.z))
# ------------------------------------------------------------------ cabresto do cavalo: corda que assenta na cabeça
def cabresto(lados, voltas):
    """Focinheira, cabeçada e duas faces de corda, medidas na própria pele; tudo preso ao osso da cabeça. Devolve a malha e onde se amarra o cabo."""
    from mathutils.bvhtree import BVHTree
    P = V; a, z = [np.array(q, float) for q in TRONCO['cabeca']]; e = (z - a) / np.linalg.norm(z - a); comp = np.linalg.norm(z - a); x = np.array((1., 0, 0)); x -= (x @ e) * e; x /= np.linalg.norm(x); c_ = np.cross(e, x); c_ *= np.sign(c_[2]) if abs(c_[2]) > .1 else 1; r = .0085
    F = np.array([p.vertices[:3] for p in o.data.polygons]); perto = np.linalg.norm(P - (a + z) / 2, axis=1) < comp * 1.1
    def volta(p0, tomba, n, alto):
        """O contorno convexo da cabeça num plano, com a corda por fora."""
        q = e * math.cos(tomba) + c_ * math.sin(tomba); k = np.cross(q, x); h = (P - p0) @ q; T = []
        for i, j in ((0, 1), (1, 2), (2, 0)):
            A_, B_ = F[:, i], F[:, j]; m = perto[A_] & perto[B_] & (h[A_] * h[B_] < 0); u = (h[A_[m]] / (h[A_[m]] - h[B_[m]]))[:, None]; T.append(P[A_[m]] * (1 - u) + P[B_[m]] * u)
        T = np.concatenate(T); X = np.stack([(T - p0) @ x, (T - p0) @ k], 1); X = X[(np.abs(X[:, 0]) < .16) & (np.abs(X[:, 1]) < alto)]; X = X[np.lexsort((X[:, 1], X[:, 0]))]
        def meia(L):
            H_ = []
            for v in L:
                while len(H_) > 1 and np.cross(H_[-1] - H_[-2], v - H_[-2]) <= 0: H_.pop()
                H_.append(v)
            return H_[:-1]
        H_ = np.array(meia(X) + meia(X[::-1])); H2 = np.concatenate([H_, H_[:1]]); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(H2, axis=0), axis=1))]; g_ = np.linspace(0, d[-1], n, endpoint=False); C = np.stack([np.interp(g_, d, H2[:, i]) for i in (0, 1)], 1)
        for _ in range(2): C = C * .5 + .25 * (np.roll(C, 1, 0) + np.roll(C, -1, 0))
        m = C.mean(0); C = m + (C - m) * (1 + (r * .9) / np.linalg.norm(C - m, axis=1))[:, None] ; return p0 + C[:, :1] * x + C[:, 1:] * k
    foc, cab_ = volta(a + e * comp * .60, 0., voltas, .3), volta(np.array((a[0], -1.290, 1.706)), .68, voltas, .30); pts, fcs = [], []
    def tubo(L, fecha):
        L = np.array(L); n = len(L); b0 = len(pts); tg = (np.roll(L, -1, 0) - np.roll(L, 1, 0)) if fecha else np.gradient(L, axis=0); tg /= np.linalg.norm(tg, axis=1)[:, None]; u = np.cross(tg, e if fecha else c_); u /= np.linalg.norm(u, axis=1)[:, None]; w = np.cross(tg, u)
        for i in range(n):
            for j in range(lados): f = 2 * math.pi * j / lados; pts.append(L[i] + r * (u[i] * math.cos(f) + w[i] * math.sin(f)))
        for i in range(n if fecha else n - 1):
            for j in range(lados): A_, B_ = b0 + i * lados, b0 + (i + 1) % n * lados; fcs.append((A_ + j, A_ + (j + 1) % lados, B_ + (j + 1) % lados, B_ + j))
    tubo(foc, True); tubo(cab_, True); bv = BVHTree.FromPolygons([Vector(p) for p in P], [tuple(map(int, f)) for f in F])
    for sx in (1, -1):
        A_, B_ = foc[np.argmax((foc - a) @ x * sx)], cab_[np.argmax((cab_ - a) @ x * sx)]; L = []
        for u in np.linspace(0, 1, 9):
            q = A_ * (1 - u) + B_ * u; h, nn, _, _ = bv.ray_cast(Vector(q + x * sx * .12), Vector(-x * sx)); L.append(np.array(h) + x * sx * r * .8 if h is not None and 0 < u < 1 else q)
        tubo(L, False)
    laco = foc[np.argmin((foc - a) @ c_)]; m = bpy.data.meshes.new('cabresto'); m.from_pydata([tuple(p) for p in pts], [], fcs); m.update(); ob = bpy.data.objects.new('cabresto', m); s.collection.objects.link(ob); ob.vertex_groups.new(name='cabeca').add(list(range(len(pts))), 1., 'REPLACE'); uv = m.uv_layers.new(name=o.data.uv_layers.active.name)
    for i, l_ in enumerate(uv.data): q = m.loops[i].vertex_index; l_.uv = (CORDA[0] + CORDA[2] * (.2 + .6 * (q % lados) / lados), CORDA[1] + CORDA[2] * (.2 + .6 * ((q // lados) % 7) / 7))
    for p in m.polygons: p.use_smooth = True
    return ob, laco
def vaga(L=2048, B=32):
    """Um quadrado de B pixels que nenhuma face usa, com folga, para a cor da corda."""
    u = np.empty(len(o.data.loops) * 2, np.float32); o.data.uv_layers.active.data.foreach_get('uv', u); u = u.reshape(-1, 2); N = L // B; oc = np.zeros((N, N), bool)
    for p in o.data.polygons:
        q = u[list(p.loop_indices)]; i0, j0 = np.floor(q.min(0) * N - .4).astype(int); i1, j1 = np.floor(q.max(0) * N + .4).astype(int); oc[max(0, j0):j1 + 1, max(0, i0):i1 + 1] = True
    j, i = np.argwhere(~oc)[0]; return i / N, j / N, 1 / N
if not VACA:
    CORDA = vaga(); open(f'{SAI}/cavalo_corda.txt', 'w').write('%f %f %f' % CORDA); print('[cur] corda pintada em', CORDA)
    CAB, LACO = cabresto(6, 30); ativa(ro); bpy.ops.object.mode_set(mode='EDIT'); e = ro.data.edit_bones.new('laco'); e.head, e.tail = Vector(LACO), Vector(LACO) + Vector((0, 0, -.05)); e.parent = ro.data.edit_bones['cabeca']; e.use_deform = False; bpy.ops.object.mode_set(mode='OBJECT'); print('[cur] laço', np.round(LACO, 3), len(CAB.data.polygons), 'faces')
    CAB2, _ = cabresto(3, 16); CAB2.name = 'cabresto_lod'; PALP = palpebras()
    if '--jogo' not in A: CAB.parent = ro; m = CAB.modifiers.new('rig', 'ARMATURE'); m.object = ro; bpy.data.objects.remove(CAB2); PALP.parent = ro; m = PALP.modifiers.new('rig', 'ARMATURE'); m.object = ro
# ------------------------------------------------------------------ versão leve e saída
if '--jogo' in A:
    ro.animation_data.action = None
    for b_ in ro.pose.bones: b_.matrix_basis = Matrix()
    s.frame_set(0); l = o.copy(); l.data = o.data.copy(); l.name = l.data.name = nome + '_lod'; s.collection.objects.link(l); ativa(l); m = l.modifiers.new('d', 'DECIMATE'); m.ratio = .26; bpy.ops.object.modifier_move_to_index(modifier='d', index=0); bpy.ops.object.modifier_apply(modifier='d')
    if not VACA:
        for c_, d_ in ((CAB, o), (PALP, o), (CAB2, l)): ativa(c_, d_); bpy.ops.object.join()
        ativa(o); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode='OBJECT'); ativa(l); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode='OBJECT')
    o.data.materials.clear(); l.data.materials.clear(); print('[cur]', nome, len(o.data.polygons), 'e', len(l.data.polygons), 'triângulos')
    com = dict(use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False)
    ativa(o, l, ro); bpy.ops.export_scene.fbx(filepath=f'{JOGO}/{nome}.fbx', bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', colors_type='NONE', **com); ativa(ro)
    for c, (ac, n, fps) in acoes.items():
        s.render.fps = fps; ro.animation_data.action = ac; s.frame_start, s.frame_end = 0, n
        bpy.ops.export_scene.fbx(filepath=f'{JOGO}/Animacoes/{nome}_{c}.fbx', bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0., bake_anim_step=1., object_types={'ARMATURE'}, colors_type='NONE', **com)
bpy.ops.wm.save_as_mainfile(filepath=f'{BLENDS}/{nome}_rig.blend')
