"""O corpo inteiro em pose, como o jogo o desenha, sem abrir o jogo: mexe os ossos zx_* como VillagerJoints.cs (torções, meias-juntas, dedos, pano do ombro e
faixa) com a ficha <nome>_rig.json, e fotografa com o material e o traço da bancada (retrato/morador.osl).
blender -b -P poses.py -- <pasta com nome.blend, nome_so_cor.png, nome_rig.json, nome_rosto.json> <nome> <saida.jpg> <folha.json>      FATIA=k/n divide as fotos
depois: python ../retrato/retrato.py junta saida.jpg
folha: {"n": colunas, "px": lado, "fotos": [{leg, pose, dir:[giro, subida], alvo:[x, y, z] ou nome de osso, larg, sol, barro, lod}, ...]}. pose: nome em POSES, ou dict.
Uma pose: {osso: [[eixo, graus], ...]} (eixos do Blender: x lado esquerdo dele, -y frente, z alto) + 'braco_E'/'braco_D': dict(cima=direção, ante=direção, mao=direção, palma=direção),
'pulso_E'/'pulso_D': [graus para a palma, graus para o polegar, torção], 'dedos_E'/'dedos_D': 'solta', 'bengala' ou 'aberta', 'senta': True."""
import json, math, os, shutil, sys, tempfile
import bpy, numpy as np
from mathutils import Matrix, Quaternion, Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); pasta, nome, out, folha = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.open_mainfile(filepath=os.path.join(pasta, nome + '.blend')); sc = bpy.context.scene; C = json.load(open(os.path.join(pasta, nome + '_rosto.json'))); FI = json.load(open(os.path.join(pasta, nome + '_rig.json')))
for o in bpy.data.objects: o.hide_render = True
uni = lambda v: np.asarray(v, float) / (np.linalg.norm(v) + 1e-15); EIXO = dict(x=(1, 0, 0), y=(0, 1, 0), z=(0, 0, 1)); fromU = lambda p: np.array((-p[0], -p[2], p[1]), float)


def gira(eixo, g):
    e = uni(eixo); a = math.radians(g); K = np.array([[0, -e[2], e[1]], [e[2], 0, -e[0]], [-e[1], e[0], 0]]); return np.eye(3) + math.sin(a) * K + (1 - math.cos(a)) * K @ K
def quat(R): return Matrix(R.tolist()).to_quaternion()
def leva(a, b): return np.array(Vector(a).rotation_difference(Vector(b)).to_matrix())
def quadro(f, n): f = uni(f); n = uni(n - f * (f @ n)); return np.stack([f, n, np.cross(f, n)], 1)
def slerp(a, b, t): a, b = np.array(a, float), np.array(b, float); la, lb = np.linalg.norm(a), np.linalg.norm(b); q = Quaternion().slerp(Vector(a).rotation_difference(Vector(b)), min(max(t, 0), 1)); return np.array(q @ Vector(a / la)) * (la + (lb - la) * t)
def torce(R, e): q = quat(R); return math.degrees(math.remainder(2 * math.atan2(np.dot((q.x, q.y, q.z), e), q.w), 2 * math.pi))


class Boneco:
    def __init__(s):
        s.ro = bpy.data.objects['mor'].data; s.h = {b.name: np.array(b.head_local) for b in s.ro.bones}; s.t = {b.name: np.array(b.tail_local) for b in s.ro.bones}; s.pai = {b.name: b.parent.name if b.parent else None for b in s.ro.bones}; s.ordem = []
        def desce(b): s.ordem.append(b.name); [desce(c) for c in b.children]
        [desce(b) for b in s.ro.bones if not b.parent]

    def monta(s, L, raiz=(0, 0, 0), fixo=None):
        """L: giro de cada osso em relação ao pai, nos eixos do corpo; fixo: {osso: (R, p)} já no mundo."""
        s.G, s.p = {}, {}
        for b in s.ordem:
            q = s.pai[b]
            if fixo and b in fixo: s.G[b], s.p[b] = fixo[b]; continue
            Gp, pp, hp = (s.G[q], s.p[q], s.h[q]) if q else (np.eye(3), np.array(raiz, float) + s.h[b], s.h[b]); s.G[b] = Gp @ L.get(b, np.eye(3)); s.p[b] = Gp @ (s.h[b] - hp) + pp

    def ponto(s, b, x): return s.G[b] @ (np.asarray(x) - s.h[b]) + s.p[b]


def base(ei, lado, own, x, y, z): return gira(lado, x) @ gira(ei, y) @ gira(-own, z)
def cabo(mao, raio):
    """Core e Oppose de VillagerJoints.cs: por onde passa o cabo dentro da mão fechada e como o polegar deita sobre ele. Nos eixos do corpo em repouso."""
    fr, pa, po = (fromU(mao[k]) for k in ('frente', 'palma', 'polegarPara')); R = [fromU(d['pontos'][:3]) for d in mao['dedos']]; a = np.interp(raio, (.010, .034), (84, 58)); q = [r - fr * raio * math.tan(math.radians(a / 2)) + pa * (raio + .002) for r in R]; lo, hi = (q[0] + q[1]) / 2, (q[2] + q[3]) / 2; al = uni(slerp(uni(hi - lo), uni(po), .5)); at = (lo + hi) / 2
    P = mao['polegar']; Q = [fromU(P['pontos'][i * 3:i * 3 + 3]) for i in range(4)]; ei = -uni(fromU(mao['polegarEixo'])); own = uni(Q[1] - Q[0]); lado = uni(np.cross(ei, own)); A, B, C_ = Q[1] - Q[0], Q[2] - Q[1], Q[3] - Q[2]; alvo = at + uni(pa * .94 + fr * .25) * raio + al * ((R[3] - at) @ al + 1.2 * mao['grosso'])
    def fundo(p): v = p - at; return max(0, raio * .97 - np.linalg.norm(v - al * (v @ al)))
    def custo(x):
        r = base(ei, lado, own, *x[:3]); p1 = Q[0] + r @ A; p2 = p1 + r @ gira(ei, x[3]) @ B; p3 = p2 + r @ gira(ei, 1.8 * x[3]) @ C_; pad = p2 + (p3 - p2) * .6
        return np.linalg.norm(pad - alvo) + 1.5 * (fundo(p1) + fundo(p2) + fundo((p1 + p2) / 2) + fundo(p3) + fundo(pad)) + .00008 * (max(0, abs(x[0]) - 35) + max(0, abs(x[1]) - 35) + max(0, abs(x[2]) - 45) + 10 * max(0, -x[3]) + 10 * max(0, x[3] - 60)) + .00001 * (abs(x[0]) + abs(x[1]) + abs(x[2]))
    melhor = (9, None)
    for k in range(24):
        x = np.array((-12. if k % 2 == 0 else 12., k // 2 % 3 * -30., -36. if k // 6 % 2 == 0 else 36., 28. if k // 12 == 0 else 54.)); c = custo(x); st = 16.
        while st > .6:
            ok = False
            for i in range(8):
                y = x.copy(); y[i // 2] += st if i % 2 == 0 else -st; n = custo(y)
                if n < c - 1e-7: x, c, ok = y, n, True
            if not ok: st /= 2
        if c < melhor[0]: melhor = (c, x)
    print('[poses] polegar', mao['lado'], 'custo mm', round(melhor[0] * 1000, 1), melhor[1].round()); return at, al, melhor[1], (ei, lado, own)
CABO = {}


def pose(bo, D):
    """Devolve G e p de cada osso para uma pose."""
    L = {}
    for k, v in D.items():
        if k in bo.h: R = np.eye(3); [R := gira(EIXO.get(e, e) if isinstance(e, str) else e, g) @ R for e, g in v]; L[k] = R
    if D.get('senta'):
        for ing in ('Left', 'Right'): sg = 1 if ing == 'Left' else -1; L[ing + 'UpLeg'] = gira((0, 0, 1), sg * 9) @ gira((1, 0, 0), -80); L[ing + 'Leg'] = gira((1, 0, 0), 78)
    bo.monta(L)
    for l, ing in (('E', 'Left'), ('D', 'Right')):
        a, f, m = ing + 'Arm', ing + 'ForeArm', ing + 'Hand'; mao = next(x for x in FI['maos'] if x['lado'] == l); fr, pa, po = (fromU(mao[k]) for k in ('frente', 'palma', 'polegarPara')); d1, d2 = uni(bo.h[f] - bo.h[a]), uni(bo.h[m] - bo.h[f]); b = D.get('braco_' + l)
        if b:
            Gp = bo.G[ing + 'Shoulder']; G1 = leva(Gp @ d1, uni(b['cima'])) @ Gp
            # o cotovelo é dobradiça: o plano da dobra de repouso vai para o plano pedido
            n0 = np.cross(d1, d2); n1 = np.cross(uni(b['cima']), uni(b['ante'])); 
            if np.linalg.norm(n1) > .05: G1t = np.stack([uni(b['cima']), uni(n1), np.cross(uni(b['cima']), uni(n1))], 1) @ np.stack([d1, uni(n0), np.cross(d1, uni(n0))], 1).T; G1 = G1t if b.get('plano', True) else G1
            G2 = leva(G1 @ d2, uni(b['ante'])) @ G1
            if 'mao' in b: G3 = quadro(uni(b['mao']), uni(b['palma'])) @ quadro(fr, pa).T; r = G2.T @ G3; g = torce(r, d2); G2 = G2 @ gira(d2, g); L[m] = G2.T @ G3
            L[a] = Gp.T @ G1; L[f] = G1.T @ G2
        if 'pulso_' + l in D: p_, q_, t_ = D['pulso_' + l]; L[f] = L.get(f, np.eye(3)) @ gira(d2, t_); L[m] = gira(np.cross(fr, pa), p_) @ gira(np.cross(fr, po), q_)
        bo.monta(L)
    # as torções e as meias-juntas (Solve)
    inteiro = {}
    for t in FI['torcoes']:
        b = t['base']; ante = 'Fore' in b; nx = b.replace('ForeArm', 'Hand') if ante else b.replace('Arm', 'ForeArm'); e = uni(bo.h[nx] - bo.h[b]); me = torce(L.get(b, np.eye(3)), e); tudo = me + (torce(L.get(nx, np.eye(3)), e) if ante else 0); inteiro[b] = (me, max(-165, min(165, tudo)), e); L[t['osso']] = gira(e, inteiro[b][1] * t['f'] - me)
    for h in FI['meias']:
        R = L.get(h['filho'], np.eye(3)); f = h['filho']; pul = f.endswith('Hand'); e = inteiro[f][2] if f in inteiro else inteiro[f.replace('Hand', 'ForeArm')][2] if pul else None
        if e is not None: R = R @ gira(e, torce(R, e)).T
        R = np.array(Quaternion().slerp(quat(R), .5).to_matrix())
        if pul: me, tudo, e = inteiro[f.replace('Hand', 'ForeArm')]; R = R @ gira(e, tudo * .95 - me)
        L[h['osso']] = R
    # dedos (Curl)
    for mao in FI['maos']:
        l = mao['lado']; jeito = D.get('dedos_' + l, 'solta'); fr, pa, po = (uni(fromU(mao[k])) for k in ('frente', 'palma', 'polegarPara')); eixo = uni(np.cross(fr, pa)); sinal = 1 if np.cross(pa, fr) @ po > 0 else -1
        for k, d in enumerate(mao['dedos']):
            Q = [fromU(d['pontos'][i * 3:i * 3 + 3]) for i in range(4)]; comp = [np.linalg.norm(Q[i + 1] - Q[i]) for i in range(3)]; ang = [math.degrees(math.atan2((Q[i + 1] - Q[i]) @ pa, (Q[i + 1] - Q[i]) @ fr)) for i in range(3)]; dobra = [ang[0], ang[1] - ang[0], ang[2] - ang[1]]; tarde = 3 - k
            if jeito == 'bengala':
                r = mao['grosso'] + D.get('raio', .0085); a = np.interp(r, (.010, .034), (84, 58)); b_ = min(max(2 * math.degrees(math.atan2(comp[0] - r * math.tan(math.radians(a / 2)), r)), 35), 102); c_ = min(max(2 * math.degrees(math.atan2(comp[1] - r * math.tan(math.radians(b_ / 2)), r)), 22), 62); alvo = (a, b_, c_)
            else: alvo = dict(solta=(16 + 7 * tarde, 26 + 5 * tarde, 13 + 2 * tarde), aberta=(7 + 1.5 * tarde, 9, 5), joelho=(24 + 2 * tarde, 20 + 2 * tarde, 10))[jeito]
            for i in range(3):
                R = gira(eixo, alvo[i] - dobra[i])
                if i == 0: abre = math.degrees(math.atan2((Q[1] - Q[0]) @ po, (Q[1] - Q[0]) @ fr)); leque = (k - 1.6) * 3.4 * min(max((75 - alvo[0]) / 65, 0), 1); R = R @ gira(pa, (leque - abre) * .8 * sinal)
                L[d['ossos'][i]] = R
        P = mao['polegar']; ei = uni(fromU(mao['polegarEixo'])) * -1; Q = [fromU(P['pontos'][i * 3:i * 3 + 3]) for i in range(4)]; dentro = 1 if np.cross(ei, uni(Q[3] - Q[0])) @ (pa - po) > 0 else -1
        if jeito == 'bengala':
            ch = (l, D.get('raio', .0085)); CABO[ch] = CABO.get(ch) or cabo(mao, mao['grosso'] + ch[1]); x, (e1, e2, e3) = CABO[ch][2:]; L[P['ossos'][0]] = base(e1, e2, e3, *x[:3]); L[P['ossos'][1]] = gira(e1, x[3]); L[P['ossos'][2]] = gira(e1, .8 * x[3]); continue
        for i, g in enumerate(dict(bengala=(34, 34, 28), solta=(12, 14, 10), aberta=(-6, 8, 5), joelho=(4, 12, 9))[jeito]): L[P['ossos'][i]] = gira(ei * dentro, g)
    bo.monta(L); fixo = {}
    # cadeias: brinco e cabelo ficam com a cabeça; pano do ombro e faixa caem (Guide, Bulge, Lay, sem mola)
    peito, quad = bo.G['Spine'], bo.G['Hips']; baixo = np.array((0, 0, -1.)); coxas = [(bo.p[i + 'UpLeg'], bo.p[i + 'Leg']) for i in ('Left', 'Right')]; pe = suave1((uni(coxas[0][0] - coxas[0][1])[2] - .50) / .28)
    for c in FI['cadeias']:
        if c['tipo'] not in ('pano', 'faixa'): continue
        Q = [fromU(c['pontos'][i * 3:i * 3 + 3]) for i in range(len(c['ossos']) + 1)]; dr, la = fromU(c['dir']), fromU(c['largo']); A = c['apoios']; onde = lambda a: sum(w * bo.ponto(k, fromU(a['ponto'])) for k, w in zip(a['ossos'], a['pesos'])); agora = [onde(a) for a in A]; faixa = c['tipo'] == 'faixa'; tr = quad if faixa else peito; fora, lado = tr @ dr, tr @ la
        seg = next((i for i, a in enumerate(A) if a['gomo'] < 0), None); pa_ = bo.pai[c['ossos'][0]]; de = bo.ponto(pa_, Q[0])
        if seg is not None:
            de = agora[seg] + peito @ (Q[0] - fromU(A[seg]['ponto']))
            if not faixa:
                de = (bo.p['Spine'] + peito @ (Q[0] - bo.h['Spine'])) * .6 + de * .4; r = Q[1] - Q[0]; cai = slerp(slerp(peito @ r, r, .75), baixo * np.linalg.norm(r), .55); fim = mx = 0.
                for passe in (0, 1):
                    for a, q in zip(A, agora):
                        if a['gomo'] != 0 or a['lado'] > 0 or (a['ao'] > .9) != (passe == 0): continue
                        n = (q - de - cai * a['ao'] - lado * a['lado']) @ fora + .005 - a['folga']; fim, mx = (max(fim, n), mx) if passe == 0 else (fim, max(mx, (n - a['ao'] * fim) / (1 - a['ao'])))
                de = de + fora * min(mx, .075)
        def assenta(i, de, at, comp, cai):
            tilt = 0
            for volta in range(3):
                e = d = m = 0.; largo = .05; perto = -1.
                for a, q in zip(A, agora):
                    if a['gomo'] != i: continue
                    n = ((q - de - (at - de) * a['ao'] - lado * a['lado']) @ fora + .005 - a['folga']) / a['ao']
                    if a['lado'] <= 0 or faixa: perto = max(perto, n)
                    elif n > 0: n *= a['ao'] ** 2
                    if n <= 0: continue
                    if a['lado'] < 0: e = max(e, n)
                    elif a['lado'] > 0: d = max(d, n)
                    else: m = max(m, n)
                    if a['lado']: largo = abs(a['lado'])
                if volta == 0: tilt = min(max(math.degrees(math.atan2((d - e) / 2, largo)), -28), 28)
                emp = max(m, (e + d) / 2 if volta == 0 else min(e, d))
                if cai and m <= 0 and e <= 0 and -1 < perto < 0: emp = d / 2 + .85 * max(perto, -.14)
                v = at - de + fora * emp
                if not faixa and fora[1] < 0:
                    for a, b in coxas:
                        ax = b - a; co = np.linalg.norm(ax); ax = ax / co; o_ = de + v - a; t = o_ @ ax; o_ = o_ - ax * t; far = np.linalg.norm(o_); fu = (.092 + .024 * min(max((ax[2] - .05) / .35, 0), 1) - far) * min(max((.8 + ax[2]) / .35, 0), 1) * min(max((t + .05) / .08, 0), 1)
                        if fu > 0 and far > 1e-4: v = v + uni(o_ / far + (0, 0, 1)) * fu
                at = de + uni(v) * comp
                if emp < .0005 and (volta > 0 or emp < 0): break
            return at, tilt
        for i, b in enumerate(c['ossos']):
            r = Q[i + 1] - Q[i]; comp = np.linalg.norm(r)
            if faixa:
                v = slerp(quad @ r, r, .9); a, b2 = coxas[0]; ax = b2 - a; co = np.linalg.norm(ax); ax = ax / co
                for _ in range(3):
                    t = min(max((de + v - a) @ ax, 0), co); o_ = de + v - (a + ax * t); ro_ = np.interp(t / .17, (0, 1), (.128, .098)); o_ = o_ - ax * (o_ @ ax); fu = ro_ - np.linalg.norm(o_)
                    if fu <= 0: break
                    v = uni(v + uni(uni(o_) + np.array((1, 0, 0)) * .6) * fu * 1.1) * comp
                if pe > 0: v = v + (assenta(i, de, de + v, comp, False)[0] - de - v) * pe
                at = de + uni(v) * comp; tilt = assenta(i, de, at, comp, False)[1] * pe
            else: v = slerp(slerp(peito @ r, r, .75), baixo * comp, .55); at, _ = assenta(i, de, de + uni(v) * comp, comp, True); tilt = assenta(i, de, at, comp, False)[1]
            R = gira(np.cross(lado, fora), tilt) @ leva(tr @ r, at - de) @ tr; fixo[b] = (R, de.copy()); de = at
    bo.monta(L, fixo=fixo); bo.cabos = {l: tuple(v[:2]) for (l, r), v in CABO.items() if D.get('dedos_' + l) == 'bengala' and r == D.get('raio', .0085)}; return {k: (bo.G[k].copy(), bo.p[k].copy()) for k in bo.ordem}


def suave1(t): t = min(max(t, 0), 1); return t * t * (3 - 2 * t)


NEU = dict(cima=(.30, -.02, -.95), ante=(.20, -.24, -.95), mao=(.12, -.22, -.97), palma=(-1, -.10, -.1)); esp = lambda b: {k: (-v[0], v[1], v[2]) for k, v in b.items()}
DESCE = {'LeftShoulder': [['y', 4]], 'RightShoulder': [['y', -4]]}
POSES = dict(
    molde={}, repouso=dict(DESCE, braco_E=NEU, braco_D=esp(NEU)),
    captura=dict(senta=True, dedos_E='bengala', dedos_D='joelho', braco_E=dict(cima=(.62, -.12, -.55), ante=(.62, -.62, -.12), mao=(.55, -.55, -.62), palma=(-.30, .45, -.75)), braco_D=dict(cima=(-.40, .02, -.92), ante=(-.05, -.90, -.35), mao=(.02, -.93, -.25), palma=(.1, -.25, -1)), Head=[['z', -14]], neck=[['z', -7]]),
    ergue60=dict(braco_E=dict(cima=(.866, -.05, .02), ante=(.80, -.35, .10), mao=(.80, -.38, .05), palma=(0, -.2, -1)), braco_D=esp(NEU), LeftShoulder=[['y', -10]]),
    ergue=dict(braco_E=dict(cima=(.87, -.05, -.50), ante=(.80, -.30, -.52), mao=(.80, -.33, -.52), palma=(-.4, -.2, -1)), braco_D=dict(cima=(-.87, -.05, -.50), ante=(-.80, -.30, -.52), mao=(-.80, -.33, -.52), palma=(.4, -.2, -1)), LeftShoulder=[['y', -4]], RightShoulder=[['y', 4]]),
    frente=dict(braco_E=dict(cima=(.18, -.92, -.35), ante=(.05, -.98, .10), mao=(.05, -.98, .05), palma=(-1, 0, -.2)), braco_D=dict(cima=(-.18, -.92, -.35), ante=(-.05, -.98, .10), mao=(-.05, -.98, .05), palma=(1, 0, -.2)), LeftShoulder=[['z', -8]], RightShoulder=[['z', 8]]),
    vira45=dict(DESCE, braco_E=NEU, braco_D=esp(NEU), Head=[['z', 30]], neck=[['z', 15]]), inclina25=dict(DESCE, braco_E=NEU, braco_D=esp(NEU), Head=[['y', 16]], neck=[['y', 9]]), baixa25=dict(DESCE, braco_E=NEU, braco_D=esp(NEU), Head=[['x', 16]], neck=[['x', 9]]), alto20=dict(DESCE, braco_E=NEU, braco_D=esp(NEU), Head=[['x', -13]], neck=[['x', -7]]),
    **{'pulso_' + k: dict(pulso_E=v, pulso_D=v, dedos_E='joelho', dedos_D='joelho') for k, v in dict(reto=(0, 0, 0), baixo=(50, 0, 0), alto=(-40, 0, 0), dentro=(0, 20, 0), fora=(0, -20, 0), vira=(0, 0, 80)).items()})
bo = Boneco(); F_ = json.load(open(folha, encoding='utf-8')); V, n = F_['fotos'], F_['n']; T = F_.get('px', 620); EXP = F_.get('formas', {})


class Malha:
    def __init__(s, ob):
        me = ob.data; s.nv = len(me.vertices); s.B = np.zeros(s.nv * 3); (me.shape_keys.key_blocks['base'].data if me.shape_keys else me.vertices).foreach_get('co', s.B); s.B = s.B.reshape(-1, 3)
        if me.shape_keys:
            for k, w in EXP.items(): a = np.zeros(s.nv * 3); me.shape_keys.key_blocks[k].data.foreach_get('co', a); s.B = s.B + (a.reshape(-1, 3) - s.B) * w
        me.calc_normals_split(); a = np.zeros(len(me.loops) * 3); me.loops.foreach_get('normal', a); s.n0 = a.reshape(-1, 3); s.vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', s.vi); s.F = s.vi.reshape(-1, 3)
        s.gs = [g.name for g in ob.vertex_groups]; s.W = np.zeros((s.nv, len(s.gs)))
        for v in me.vertices:
            for g in v.groups: s.W[v.index, g.group] = g.weight
        s.W /= np.maximum(s.W.sum(1, keepdims=True), 1e-9); s.uv = {}
        for l in me.uv_layers: a = np.zeros(len(s.vi) * 2, np.float32); l.data.foreach_get('uv', a); s.uv[l.name] = a

    def pele(s, X):
        P = np.zeros_like(s.B); R = np.zeros((s.nv, 3, 3))
        for j, g in enumerate(s.gs):
            k = s.W[:, j] > 0
            if k.any() and g in X: G, p = X[g]; w = s.W[k, j]; P[k] += w[:, None] * ((s.B[k] - bo.h[g]) @ G.T + p); R[k] += w[:, None, None] * G
        n = np.einsum('nij,nj->ni', R[s.vi], s.n0); return P, n / (np.linalg.norm(n, axis=1)[:, None] + 1e-12)


def vn(P, F): f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); n_ = np.zeros_like(P); [np.add.at(n_, F[:, i], f) for i in range(3)]; return n_ / (np.linalg.norm(n_, axis=1)[:, None] + 1e-15)
sc.render.engine = 'CYCLES'; sc.render.use_persistent_data = True; sc.cycles.device = 'CPU'; sc.cycles.shading_system = True; sc.cycles.samples = int(F_.get('amostras', 8)); sc.cycles.use_denoising = False; sc.cycles.max_bounces = 0; sc.cycles.transparent_max_bounces = 40; sc.view_settings.view_transform = 'Standard'; sc.render.threads_mode = 'FIXED'; sc.render.threads = 6
sc.world = bpy.data.worlds.new('w'); sc.world.use_nodes = True; sc.world.node_tree.nodes['Background'].inputs[0].default_value = (.34, .42, .50, 1); im = bpy.data.images.load(os.path.join(pasta, nome + '_so_cor.png'))
def material(nm):
    m = bpy.data.materials.new(nm); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new; s = N('ShaderNodeScript'); s.mode = 'EXTERNAL'; s.filepath = shutil.copy(os.path.join(AQUI, '..', 'retrato', 'morador.osl'), tempfile.mkdtemp()); s.update(); L(s.outputs[0], N('ShaderNodeOutputMaterial').inputs[0]); te = N('ShaderNodeTexImage'); te.image = im; L(te.outputs[0], s.inputs['tex'])
    for a, d in (('UVMap', te.inputs[0]), ('rosto', s.inputs['rosto']), ('boca', s.inputs['boca'])): u = N('ShaderNodeUVMap'); u.uv_map = a; L(u.outputs[0], d)
    for a in ('n0', 'n1'): t = N('ShaderNodeAttribute'); t.attribute_name = a; L(t.outputs['Vector'], s.inputs[a])
    p = lambda k, v: setattr(s.inputs[k], 'default_value', v); sh = C.get('shape', [.10, .60, .80, .92, 0]); v3 = lambda v: (*v, 0, 0, 0)[:3]
    for k, v in dict(EyeL=v3(C['eyeL']), EyeR=v3(C['eyeR']), EyeSize=v3(C['eyeSize']), Iris=v3(C['iris']), IrisR=C['irisRadius'], Lid=v3(C['lid']), Lash=(C['lash'][0], min(max((C['lash'][1] - .10) / .24, 0), 1), 0), Shape=v3(sh[:3]), Shape2=(sh[4], C.get('lower', 1.), sh[3]), Gap=v3(C['gap']), Asa=(C.get('wing', 0.), 0, 1 - C.get('lamp', 1.)), Branco=v3(C.get('ball', (.96, .945, .93))), Lids=(.05, 0, 0), Mouth=(C['mouth'][0], C['mouth'][1], 0)).items(): p(k, v)
    return m, s
mat, S = material('t'); tinta, S9 = material('traco'); S9.inputs['modo'].default_value = 9; MS = {}
# a bengala de verdade: um pau de 16,5 mm de raio (CampCraft.CanePiece) com a volta em cima, na mão que a segura
pau = bpy.data.materials.new('pau'); pau.use_nodes = True; nt_ = pau.node_tree; nt_.nodes.clear(); em_ = nt_.nodes.new('ShaderNodeEmission'); em_.inputs[0].default_value = (.20, .085, .035, 1); la_ = nt_.nodes.new('ShaderNodeLayerWeight'); la_.inputs[0].default_value = .35; mx_ = nt_.nodes.new('ShaderNodeMixRGB'); mx_.inputs[1].default_value = (.20, .085, .035, 1); mx_.inputs[2].default_value = (.035, .014, .008, 1); nt_.links.new(la_.outputs['Facing'], mx_.inputs[0]); nt_.links.new(mx_.outputs[0], em_.inputs[0]); nt_.links.new(em_.outputs[0], nt_.nodes.new('ShaderNodeOutputMaterial').inputs[0]); PAUS = {}
def bengala(ch, X, cabos, raio):
    for q in PAUS.values(): q.hide_render = True
    for l, (at, al) in cabos.items():
        if ch not in PAUS:
            cu = bpy.data.curves.new('pau', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = raio; cu.bevel_resolution = 5; sp = cu.splines.new('POLY'); G, p = X[('Left' if l == 'E' else 'Right') + 'Hand']; w = lambda v: G @ (np.asarray(v) - bo.h[('Left' if l == 'E' else 'Right') + 'Hand']) + p; c, d = w(at), G @ al; pt = [c + d * t for t in np.linspace(.075, -.55, 12)]; sp.points.add(len(pt) - 1); [setattr(sp.points[i], 'co', (*q, 1)) for i, q in enumerate(pt)]; cu.use_fill_caps = True; cu.materials.append(pau); o_ = bpy.data.objects.new('pau', cu); sc.collection.objects.link(o_); PAUS[ch] = o_
        PAUS[ch].hide_render = False
def objetos(lod):
    if lod in MS: return MS[lod]
    m = Malha(bpy.data.objects[nome + ('_lod%d' % lod if lod else '')]); q = []
    for nm, mt in (('t', mat), ('l', tinta)):
        x = bpy.data.meshes.new(nm); x.from_pydata(m.B.tolist(), [], m.F.tolist())
        for k, a in m.uv.items(): x.uv_layers.new(name=k).data.foreach_set('uv', a)
        x.materials.append(mt); x.attributes.new('n0', 'FLOAT_VECTOR', 'CORNER'); x.attributes.new('n1', 'FLOAT_VECTOR', 'CORNER'); ob = bpy.data.objects.new(nm, x); sc.collection.objects.link(ob); q.append(ob)
    MS[lod] = m, q; return MS[lod]
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; sc.render.resolution_x = sc.render.resolution_y = T; sc.render.resolution_percentage = 100; sc.render.image_settings.file_format = 'PNG'; feitas = {}
fat, de_ = map(int, os.environ.get('FATIA', '0/1').split('/'))
for i, v in enumerate(V):
    if i % de_ != fat: continue
    q = v.get('pose', 'repouso'); D = POSES[q] if isinstance(q, str) else q; ch = json.dumps(q, sort_keys=True); m, (corpo, traco) = objetos(v.get('lod', 0))
    for _, (a_, b_) in MS.values(): a_.hide_render = b_.hide_render = True
    if ch not in feitas: feitas[ch] = (pose(bo, D), bo.cabos)
    X, cb = feitas[ch]; bengala(ch, X, cb, .0160); P, N0 = m.pele(X); N1 = vn(P, m.F); corpo.hide_render = False; traco.hide_render = bool(v.get('barro'))
    alvo = v.get('alvo', [0, 0, 1.4]); al = Vector(X[alvo][1] + np.array(v.get('mais', (0, 0, 0)))) if isinstance(alvo, str) else Vector(alvo); a, e = map(math.radians, v.get('dir', (0, 0))); d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))); larg = v.get('larg', .6); dist = v.get('dist', max(1.35, larg * 2.4)); cam.data.angle = 2 * math.atan(larg / 2 / dist); cam.location = al + d * dist; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.data.clip_start = .05
    olho = np.array(cam.location); fu = (lambda x: x / np.linalg.norm(x, axis=1)[:, None])(P - olho)
    for ob, inc in ((corpo, 0), (traco, 1)):
        x = ob.data; x.vertices.foreach_set('co', (P + N1 * (.00075 * max(larg, .30) / .30 * inc) + fu * .004 * inc).astype(np.float32).ravel()); x.attributes['n0'].data.foreach_set('vector', N0.astype(np.float32).ravel()); x.attributes['n1'].data.foreach_set('vector', N1[m.vi].astype(np.float32).ravel()); x.update()
    S.inputs['modo'].default_value = int(bool(v.get('barro'))); sol = v.get('sol', (.35, -.80, .50) if not v.get('barro') else (.75, -.45, .5)); S.inputs['sol'].default_value = sol; S9.inputs['sol'].default_value = sol
    f = out[:-4] + '.%d.png' % i; sc.render.filepath = f; bpy.ops.render.render(write_still=True)
if fat == 0: json.dump(dict(F=[out[:-4] + '.%d.png' % i for i in range(len(V))], n=n, leg=[v.get('leg', str(v.get('pose', ''))) for v in V]), open(out + '.json', 'w', encoding='utf-8'))
