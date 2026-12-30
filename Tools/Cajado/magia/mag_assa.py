"""A Anahí lançando com o cajado, para o visualizador da magia: roda o gesto do jogo (Tools/Cajado/caj_lanca.py) no corpo dela, veste o traje da
Arara-azul, resolve torções, meias juntas, salto alto e cabelo como o jogo faz, e grava malhas, cores e ossos por quadro. Só lê Assets; nada é reduzido.

  blender -b --factory-startup --python-exit-code 1 -P Tools/Cajado/magia/mag_assa.py -- --heroi anahi      -> Builds/cajado/magia/{anahi.bin, anahi.json, *.jpg}

Espaço do visualizador: x à esquerda dela, y para cima, z para a frente, em metros (Blender x, y, z -> x, z, -y).
"""
import base64, json, math, os, sys, zlib
import bpy, numpy as np
from mathutils import Matrix, Quaternion, Vector

AQUI = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(AQUI)))
SAI = os.path.join(RAIZ, 'Builds/cajado/magia'); os.makedirs(SAI, exist_ok=True)
FONTE = os.path.join(RAIZ, 'Tools/Cajado/caj_lanca.py')
# o gesto é o do jogo: roda o próprio roteiro até os quadros estarem gravados
cod = open(FONTE, encoding='utf-8').read(); cod = cod[:cod.index("pd = [m['punhoD'] for m in medidas]")]
exec(compile(cod.replace('__file__', repr(FONTE)), FONTE, 'exec'))
JS = os.path.join(RES, 'Skinned'); MW = arm.matrix_world.copy()
RESPIRA = 1.1                                   # segundos parada entre um golpe e outro
NQ = N + int(RESPIRA * FPS)                      # quadros do laço inteiro

# ------------------------------------------------ roupa
antes = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=JS + '/anahi_araraazul.fbx')
arm2 = next(o for o in set(bpy.data.objects) - antes if o.type == 'ARMATURE')
arara = {p['id']: p for p in json.load(open(JS + '/anahi_araraazul.json', encoding='utf-8'))['pecas']}
pecas_rig = {p['malha']: p for p in rig['pecas']}
VESTE = [('Anahi_Corpo', ['corpo', 'maos']), ('Anahi_Rosto', ['rosto', 'boca', 'tracos']), ('Anahi_Olhos', ['olhos']), ('Anahi_Cabelo', ['cabelo']),
         ('Anahi_ArMacacao', ['ar_macacao']), ('Anahi_ArBotas', ['ar_botas']), ('Anahi_ArLuvas', ['ar_luvas'])]
cobertas = [arara['araraazul_' + k] for k in ('macacao', 'botas', 'luvas')]

# ------------------------------------------------ os ossos, em matrizes 4x4 no espaço do esqueleto
nomes = [b.name.split(':')[-1] for b in arm.data.bones]; IX = {n: i for i, n in enumerate(nomes)}; pai = [IX[PAI[n]] if PAI[n] else -1 for n in nomes]
REST = [RM[n].copy() for n in nomes]; LOC = [REST[i] if pai[i] < 0 else REST[pai[i]].inverted() @ REST[i] for i in range(len(nomes))]
LQ = [m.to_quaternion() for m in LOC]; LT = [m.translation.copy() for m in LOC]
def torce(q, e):
    d = q.x * e.x + q.y * e.y + q.z * e.z; t = Quaternion((q.w, e.x * d, e.y * d, e.z * d)); return t.normalized() if t.magnitude > 1e-9 else Quaternion()
def parte(q, k):
    if q.w < 0: q = -q
    return Quaternion().slerp(q, k)
PROX = {'Arm': 'ForeArm', 'ForeArm': 'Hand', 'UpLeg': 'Leg', 'Leg': 'Foot'}
def proximo(n):
    for a in ('ForeArm', 'UpLeg', 'Arm', 'Leg'):
        if n.endswith(a): return n[:-len(a)] + PROX[a]
def solve(L):
    """KayaRig.Solve: torções ao longo do membro e meias juntas. L: giro local de cada osso, já com o repouso."""
    for g in rig['torcoes']:
        if g['osso'] not in IX or g['filho'] not in IX: continue
        o, f = IX[g['osso']], IX[g['filho']]; e = LT[f].normalized()
        if g['modo'] == 'proprio':
            v = torce(LQ[o].inverted() @ L[o], e).inverted()
            for n in g['niveis']: i = IX[n['osso']]; L[i] = LQ[i] @ parte(v, 1 - n['f'])
        else:
            t = torce(L[f] @ LQ[f].inverted(), e)
            for n in g['niveis']: i = IX[n['osso']]; L[i] = parte(t, n['f']) @ LQ[i]
    for h in rig['meias']:
        if h['osso'] not in IX or h['filho'] not in IX: continue
        b, f = IX[h['osso']], IX[h['filho']]; r, a = LQ[f], L[f]
        if h['modo'] == 'meio': a = a if r.dot(a) >= 0 else -a; q = r.slerp(a, .5)
        elif h['modo'] == 'balanco':
            p = proximo(h['filho'])
            if p not in IX: continue
            t = r.inverted() @ a; q = r @ parte(t @ torce(t, LT[IX[p]].normalized()).inverted(), .5)
        else: t = a @ r.inverted(); w = torce(t, LT[f].normalized()); q = parte(t @ w.inverted(), .5) @ w @ r
        L[b] = q
def frente(L, raiz):
    G_ = [None] * len(nomes)
    for i in range(len(nomes)):
        m = L[i].to_matrix().to_4x4(); m.translation = LT[i]
        if pai[i] < 0: m.translation = LT[i] + raiz
        G_[i] = m if pai[i] < 0 else G_[pai[i]] @ m
    return G_

sola, salto = arara['araraazul_botas']['sola'], arara['araraazul_botas']['salto']; SOBE = sola - next(p['sola'] for p in rig['pecas'] if p['id'] == 'alpercatas')
def cai(v): return math.degrees(math.asin(max(-1, min(1, -v.normalized().z))))
CHATO = {l: cai(RP[l + 'ToeBase'] - RP[l + 'Foot']) for l in ('Left', 'Right')}
def sobe_salto(agora, chato):
    """HeelLift.Added"""
    s_ = lambda g: math.sin(rad(g)); alto = min(82, chato + salto + 20); q = math.degrees(math.asin(max(-1, min(1, s_(agora) + s_(chato + salto) - s_(chato))))); o = q - (alto - 8)
    if o > 0: q = alto - 8 + 8 * (1 - math.exp(-o / 8))
    return max(0, q - agora)

MUNDO = []; PALMAS = []; LINHAS = []
respira = lambda f: math.sin(2 * math.pi * f / (NQ / 2)) * .5 + .5      # duas respirações por laço
for f in range(NQ):
    k = min(f, N); s, m = pose(k / FPS, k)
    L = [None] * len(nomes); G3 = {}
    peito = G('X', -1.3 * respira(f))                                   # o peito abre um pouco: parada não é congelada
    for i, n in enumerate(nomes):
        g = s.g[n]
        if n == 'Spine1': s.g[n] = g = g @ peito
        gp = s.g[nomes[pai[i]]] if pai[i] >= 0 else Matrix.Identity(3); r0 = REST[i].to_3x3()
        # giro local = (pai)^-1 . este, com os repousos de cada um
        L[i] = ((gp @ (REST[pai[i]].to_3x3() if pai[i] >= 0 else Matrix.Identity(3))).transposed() @ g @ r0).to_quaternion()
        if n == 'Spine1': s.g[n] = g @ peito.transposed(); 
    # os ossos que o gesto não move seguem o pai em repouso (Spine1 mexido acima só mexe nele)
    solve(L); raiz = s.loc + Vector((0, 0, SOBE)); A4 = frente(L, raiz)
    for l in ('Left', 'Right'):
        t, d = IX[l + 'Foot'], IX[l + 'ToeBase']; v = A4[d].translation - A4[t].translation; e = v.cross(Vector((0, 0, -1)))
        if e.length < .001: continue
        ad = sobe_salto(cai(v), CHATO[l]); gm = A4[t].to_quaternion(); gd = A4[d].to_quaternion(); q = Quaternion(e.normalized(), rad(ad)); pq = A4[pai[t]].to_quaternion(); novo = q @ gm
        L[t] = pq.inverted() @ novo; L[d] = novo.inverted() @ gd
    solve(L); A4 = frente(L, raiz); MUNDO.append(A4)
    mao = A4[IX['RightHand']]; PALMAS.append(mao @ (REST[IX['RightHand']].inverted() @ RP['Encaixe_MaoD'])); LINHAS.append(m['linha'].normalized())
print('MAG quadros', NQ, 'sobe %.3f' % SOBE, 'palma no quadro 33', PALMAS[33][:], LINHAS[33][:])

# ------------------------------------------------ o cabelo: correntes com peso, presas à cabeça, que batem no corpo (HairChains, simplificado)
def uni(v): return Vector((-v[0], -v[2], v[1]))          # do Unity para o Blender
COL = [(IX[c['osso']], REST[IX[c['osso']]].inverted() @ uni(c['a']), REST[IX[c['osso']]].inverted() @ uni(c['b']), c['raio_a']) for c in rig['colisores'] if c['osso'] in IX and 'Hand' not in c['osso'] and 'Arm' not in c['osso']]     # o braço que arma o golpe passaria varrendo o rabo
def perto(a, z, x): ab = z - a; w = max(0, min(1, (x - a).dot(ab) / max(ab.dot(ab), 1e-9))); return (x - a - ab * w).length
CAD = [c for c in rig['cadeias'] if all(o in IX for o in c['ossos'])]; EST = []
for c in CAD:
    ids = [IX[o] for o in c['ossos']]; P0 = [REST[i].translation.copy() for i in ids] + [uni(c['ponta'])]; EST.append(dict(c=c, ids=ids, r=[REST[ids[0] if False else pai[ids[0]]].inverted() @ p for p in P0], d=[(P0[j + 1] - P0[j]).length for j in range(len(ids))], cabe=[[max(0, perto(REST[b] @ a_, REST[b] @ b_, p) - .001) for p in P0] for b, a_, b_, r in COL], p=None, v=None))
SUB = 6
def anda(f, grava):
    A4, B4 = MUNDO[f - 1 if f else NQ - 1], MUNDO[f]
    for u in range(1, SUB + 1):
        k = u / SUB; dt = 1 / FPS / SUB
        for e in EST:
            H = A4[pai[e['ids'][0]]].lerp(B4[pai[e['ids'][0]]], k); alvo = [H @ r for r in e['r']]; n = len(alvo)
            if e['p'] is None: e['p'] = [a.copy() for a in alvo]; e['v'] = [Vector() for _ in alvo]
            velho = [p.copy() for p in e['p']]; e['p'][0] = alvo[0]; e['p'][1] = alvo[1].copy() if e['c']['lugar'] == 'rabo' else e['p'][1]
            for j in range(1, n):
                rig_ = e['c']['rigidez'] + (e['c']['rigidez_ponta'] - e['c']['rigidez']) * j / (n - 1)
                e['v'][j] = (e['v'][j] + Vector((0, 0, -9.8 * dt * (1 - rig_)))) * math.exp(-9 * dt)
                p = velho[j] + e['v'][j] * dt; p = p.lerp(alvo[j], 1 - (1 - rig_) ** (dt * 60 * .9)); e['p'][j] = p
            for _ in range(3):
                for j in range(n - 1):
                    d = e['p'][j + 1] - e['p'][j]; l = d.length; e['p'][j + 1] = e['p'][j] + d * (e['d'][j] / max(l, 1e-6))
                for kc, (b, a_, b_, r) in enumerate(COL):
                    M_ = A4[b].lerp(B4[b], k); a, z = M_ @ a_, M_ @ b_; ab = z - a; q2 = max(ab.dot(ab), 1e-9)
                    for j in range(2, n):
                        # no repouso a mecha já encosta: o raio cede até onde ela nasce
                        x = e['p'][j]; w = max(0, min(1, (x - a).dot(ab) / q2)); o = x - (a + ab * w); g_ = min(r + e['c']['raios'][min(j, len(e['c']['raios']) - 1)] * .6, e['cabe'][kc][j])
                        if o.length < g_: e['p'][j] = a + ab * w + o.normalized() * g_
            e['v'] = [(e['p'][j] - velho[j]) / dt for j in range(n)]
            for v in e['v']:
                if v.length > 2.2: v.length = 2.2
    if not grava: return
    for e in EST:
        q = B4[pai[e['ids'][0]]].copy(); r = REST[pai[e['ids'][0]]]
        for j, i in enumerate(e['ids']):
            M_ = q @ (r.inverted() @ REST[i]); r0 = (M_.to_3x3() @ (REST[i].inverted().to_3x3() @ ((REST[e['ids'][j + 1]].translation if j + 1 < len(e['ids']) else uni(e['c']['ponta'])) - REST[i].translation))).normalized()
            gir = r0.rotation_difference((e['p'][j + 1] - e['p'][j]).normalized()); M_ = Matrix.Translation(e['p'][j]) @ (gir.to_matrix() @ M_.to_3x3()).to_4x4(); MUNDO[f][i] = M_; q, r = M_, REST[i]
for volta in range(3):
    for f in range(NQ): anda(f, volta == 2)
# ossos que pendem de um osso de cabelo (se houver) seguem o pai
print('MAG cabelo', len(EST), 'correntes')

# ------------------------------------------------ grava
B2V = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1))); RI = [m.inverted() for m in REST]; V2B = B2V.inverted()
ossos = np.empty((NQ, len(nomes), 8), '<f4')
for f in range(NQ):
    for i in range(len(nomes)):
        K = B2V @ MUNDO[f][i] @ RI[i] @ V2B; q = K.to_quaternion(); ossos[f, i] = (q.x, q.y, q.z, q.w, *K.translation, 0)
blocos, partes = [], []; pos_ = 0
def poe(a):
    global pos_
    b = a.tobytes(); b += b'\0' * (-len(b) % 4); blocos.append(b); r = pos_; pos_ += len(b); return r
def grava(nome, mats, o, some=None, expr=None):
    me = o.data; nv, nl = len(me.vertices), len(me.loops); me.calc_loop_triangles(); me.calc_normals_split(); X = np.empty(nv * 3); me.vertices.foreach_get('co', X); X = X.reshape(-1, 3)
    if expr and me.shape_keys:
        for k, w in expr.items():
            b = me.shape_keys.key_blocks.get(k)
            if b: Y = np.empty(nv * 3); b.data.foreach_get('co', Y); Z = np.empty(nv * 3); me.shape_keys.key_blocks[0].data.foreach_get('co', Z); X += (Y - Z).reshape(-1, 3) * w
            else: print('MAG sem a forma', k)
    M_ = np.array(B2V @ o.matrix_world); X = X @ M_[:3, :3].T + M_[:3, 3]
    lv = np.empty(nl, int); me.loops.foreach_get('vertex_index', lv); LN = np.empty(nl * 3); me.loops.foreach_get('normal', LN); LN = LN.reshape(-1, 3) @ np.linalg.inv(M_[:3, :3]); LN /= np.maximum(np.linalg.norm(LN, axis=1, keepdims=True), 1e-9)
    uv = np.empty(nl * 2); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); cor = np.ones((nl, 4))
    if me.vertex_colors: c = np.empty(nl * 4); me.vertex_colors[0].data.foreach_get('color', c); cor = c.reshape(-1, 4)
    T = np.empty(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get('loops', T); T = T.reshape(-1, 3); tm = np.empty(len(T), int); me.loop_triangles.foreach_get('material_index', tm)
    if some is not None: fica = ~some(uv, me)[T].all(1); T, tm = T[fica], tm[fica]
    gn = {g.index: IX.get(g.name.split(':')[-1], -1) for g in o.vertex_groups}; J, W = np.zeros((nv, 4), int), np.zeros((nv, 4))
    for v in me.vertices:
        w = sorted(((g.weight, gn[g.group]) for g in v.groups if gn[g.group] >= 0 and g.weight > 0), reverse=True)[:4]
        for k, (a, b) in enumerate(w): W[v.index, k], J[v.index, k] = a, b
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    # a normal lisa do ponto serve ao traço
    SN = np.stack([np.bincount(lv, LN[:, j], nv) for j in range(3)], 1); SN /= np.maximum(np.linalg.norm(SN, axis=1, keepdims=True), 1e-9)
    ch = np.c_[lv, np.round(LN * 60).astype(int), np.round(uv * 8192).astype(int)]; _, a, inv = np.unique(ch, axis=0, return_index=True, return_inverse=True); inv = inv.ravel(); usa = np.unique(inv[T]); re = np.full(len(a), -1); re[usa] = np.arange(len(usa)); a = a[usa]; v = lv[a]; T = re[inv[T]]
    lo, hi = X[v].min(0), X[v].max(0); q16 = np.round((X[v] - lo) / np.maximum(hi - lo, 1e-9) * 65535).astype('<u2'); d = dict(nome=nome, n=len(a), lo=lo.tolist(), hi=hi.tolist())
    d['pos'] = poe(np.c_[q16, np.zeros(len(a), '<u2')].astype('<u2')); d['nor'] = poe(np.c_[np.round(LN[a] * 127), np.zeros(len(a))].astype('i1')); d['lisa'] = poe(np.c_[np.round(SN[v] * 127), np.zeros(len(a))].astype('i1'))
    d['uv'] = poe(uv[a].astype('<f4')); d['cor'] = poe(np.round(np.clip(cor[a], 0, 1) * 255).astype('u1')); d['j'] = poe(J[v].astype('<u2')); d['w'] = poe(np.round(W[v] * 65535).astype('<u2')); d['sub'] = []
    for k, mt in enumerate(mats):
        t = T[tm == k] if len(mats) > 1 else T; d['sub'].append(dict(mat=mt, i=poe(t.astype('<u4')), n=int(t.size)))
    partes.append(d); print('MAG', nome, len(a), 'pontos', len(T), 'faces', [x['n'] // 3 for x in d['sub']])

ZN = rig['zonas']
def sumida(uv, me):
    """A pele que o traje cobre some, como no jogo: por zona (UV2) e pela máscara de cada peça."""
    u2 = np.empty(len(me.loops) * 2); me.uv_layers[1].data.foreach_get('uv', u2); z = np.floor(u2[0::2] * 256).astype(int); r = np.zeros(len(uv), bool)
    for p in cobertas:
        r |= np.isin(z, [ZN.index(x) for x in p['cobre']])
        if p.get('mascara'):
            l = p['mascara_lado']; b = np.unpackbits(np.frombuffer(zlib.decompress(base64.b64decode(p['mascara'])), np.uint8), bitorder='little').reshape(l, l); ij = np.clip((uv * l).astype(int), 0, l - 1); r |= b[ij[:, 1], ij[:, 0]] > 0
    return r
ESFORCO = {'browDownLeft': .55, 'browDownRight': .55, 'eyeSquintLeft': .3, 'eyeSquintRight': .3, 'mouthPressLeft': .25, 'mouthPressRight': .25}
for nome, mats in VESTE: grava(nome, mats, bpy.data.objects[nome], sumida if nome == 'Anahi_Corpo' else None, ESFORCO if nome == 'Anahi_Rosto' else None)

# o cajado do jogo: cor por ponto, rígido
b = open(os.path.join(RES, 'Props/cajado_arara.bytes'), 'rb').read(); n, t = (int(x) for x in np.frombuffer(b[:8], '<i4')); P = np.frombuffer(b[8:8 + 12*n], '<f4').reshape(-1, 3) * [-1, 1, 1]; C = np.frombuffer(b[8 + 12*n:8 + 16*n], 'u1').reshape(-1, 4); F = np.frombuffer(b[8 + 16*n:8 + 16*n + 12*t], '<i4').reshape(-1, 3)[:, ::-1]
fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); NN = np.stack([np.bincount(F.ravel(), np.repeat(fn[:, j], 3), n) for j in range(3)], 1); NN /= np.maximum(np.linalg.norm(NN, axis=1, keepdims=True), 1e-12)
_, inv = np.unique(np.round(P * 1e5).astype(int), axis=0, return_inverse=True); inv = inv.ravel(); SS = np.stack([np.bincount(inv, NN[:, j]) for j in range(3)], 1)[inv]; SS /= np.maximum(np.linalg.norm(SS, axis=1, keepdims=True), 1e-12)
caj = dict(n=n, pos=poe(P.astype('<f4')), nor=poe(np.c_[np.round(NN * 127), np.zeros(n)].astype('i1')), lisa=poe(np.c_[np.round(SS * 127), np.zeros(n)].astype('i1')), cor=poe(C.copy()), i=poe(F.astype('<u4')), ni=int(F.size))
v3 = lambda v: [round(float(x), 5) for x in (v.x, v.z, -v.y)]
rot = poe(ossos)
json.dump(dict(quadros=NQ, golpe=N, fps=FPS, bate=BATE, ossos=len(nomes), anim=rot, partes=partes, cajado=caj, palma=[v3(p) for p in PALMAS], linha=[v3(p) for p in LINHAS], cabeca=IX['Head']), open(SAI + '/anahi.json', 'w'))
open(SAI + '/anahi.bin', 'wb').write(b''.join(blocos)); print('MAG pronto %.1f MB' % (pos_ / 1e6))
