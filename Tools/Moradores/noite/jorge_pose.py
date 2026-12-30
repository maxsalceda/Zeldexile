"""As poses de prova do Jorge e a conta das juntas de VillagerJoints.cs (Solve e Swing) em Python: braço e perna de dois ossos, torções, meias-juntas e as correntes zx_saia, que levam a barra da camisa. Usado por jorge_noite.py (o pano assenta nestas poses) e por jorge_noite_prova.py.
Eixos do Blender: -Y frente, +X esquerda da pessoa."""
import json, math, os
import numpy as np
uni = lambda v: np.asarray(v, float) / (np.linalg.norm(v) + 1e-12)


# ---------------------------------------------------------------- as juntas
def rot(eixo, g): e = uni(eixo); a = math.radians(g); K = np.array(((0, -e[2], e[1]), (e[2], 0, -e[0]), (-e[1], e[0], 0))); return np.eye(3) + math.sin(a) * K + (1 - math.cos(a)) * K @ K
def eixo_ang(R):
    a = math.acos(np.clip((np.trace(R) - 1) / 2, -1, 1)); v = np.array((R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]))
    if np.linalg.norm(v) < 1e-9: return np.array((1., 0, 0)), 0. if a < 1 else math.degrees(a)
    return uni(v), math.degrees(a)
def meia(R): e, a = eixo_ang(R); return rot(e, a * .5)
def torcao(R, eixo): e, a = eixo_ang(R); q = np.r_[e * math.sin(math.radians(a) / 2), math.cos(math.radians(a) / 2)]; g = math.degrees(2 * math.atan2(q[:3] @ eixo, q[3])); return (g + 180) % 360 - 180
CAB, PAI, ORDEM, RIG, MAOS = {}, {}, [], {}, {}
def liga(ro, rig):
    """Antes de tudo: o esqueleto e a ficha <nome>_rig.json."""
    for b in ro.data.bones: CAB[b.name] = np.array(b.head_local); PAI[b.name] = b.parent.name if b.parent else None; ORDEM.append(b.name)
    RIG.update(rig); MAOS.update({m['lado']: m for m in rig['maos']})
    for c in rig['cadeias']:
        if c['tipo'] == 'saia': SAIAS.append(saia_de(c))
dirr = lambda a, b: uni(CAB[b] - CAB[a])


# ---------------------------------------------------------------- as correntes da saia (Guide e Past de VillagerJoints.cs, já em repouso: sem mola nem ar)
SAIAS, ROLICO = [], 1.1575        # ROLICO: o Girth do Jorge à noite (VillagerActor.Night.Dress)
_ex = lambda v: np.array((-v[0], -v[2], v[1])); _sv = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); LADOS = ('Left', 'Right')
def _leva(a, b):
    """O menor giro que leva a direção a à b."""
    a, b = uni(a), uni(b); v = np.cross(a, b); n = np.linalg.norm(v); return np.eye(3) if n < 1e-9 else rot(v, math.degrees(math.atan2(n, a @ b)))
def _entre(a, b, t):
    """Vector3.Slerp"""
    la, lb = np.linalg.norm(a), np.linalg.norm(b); u, v = a / la, b / lb; g = math.acos(np.clip(u @ v, -1, 1)); d = u if g < 1e-5 else (math.sin((1 - t) * g) * u + math.sin(t * g) * v) / math.sin(g); return d * (la + (lb - la) * t)
def saia_de(c):
    P = np.array(c['pontos']).reshape(-1, 3); P = np.stack([_ex(p) for p in P]); s = dict(ossos=c['ossos'], P=P, L=np.linalg.norm(np.diff(P, axis=0), axis=1), dir=_ex(c['dir'])); M0 = {n: (np.eye(3), CAB[n]) for n in CAB}; s['sala'] = {}
    if not BATATA:
        for i, l in enumerate(LADOS):
            q = uni(CAB[l + 'Foot'] - CAB[l + 'Leg']); tr = np.array((0, 1., 0)); tr = uni(tr - q * (tr @ q))
            for k in range(2): r = (.096, .081)[k]; a, f = RIG['panturrilhas'][(i * 2 + k) * 2:(i * 2 + k) * 2 + 2]; BATATA[i, k] = tr * np.clip(min(a + .008 - r, r - f), 0, .13)
    for i in range(len(c['ossos'])): _passa(s, i, P[i], P[i + 1], s['dir'], M0, True)
    return s
BATATA = {}
def _passa(s, i, de, at, face, M, aprende=False):
    g = 1. if aprende else ROLICO; at = np.array(at, float)
    for _ in range(1 if aprende else 2):
        for leg, l in enumerate(LADOS):
            for part in range(3):
                a, b = (M[l + x][1] for x in (('UpLeg', 'Leg'), ('Leg', 'Foot'), ('Foot', 'ToeBase'))[part])
                if part == 1: R = M[l + 'Leg'][0]; a = a + R @ BATATA[leg, 0]; b = b + R @ BATATA[leg, 1]
                ra, rb = (.112, .105, .070)[part] * g, (.100, .090, .052)[part] * g; al = b - a; n = np.linalg.norm(al); al = al / n; fora = face - al * (face @ al); sl = np.linalg.norm(fora)
                if sl < .2: continue
                fora = fora / sl
                for half in range(2):
                    sh = (.55, 1.)[half]; off = de + (at - de) * sh - a; t = off @ al; alem = max(-.07 - t if part == 2 else -t, t - n); r = ra + (rb - ra) * np.clip(t / n, 0, 1) + (.020 * .6 if part == 1 and half == 1 and i == len(s['ossos']) - 1 else 0); off = off - al * t; now = off @ fora; lado = np.linalg.norm(off - fora * now); k = (i, leg, part, half)
                    if aprende: s['sala'][k] = now - .004 if lado < r and alem < .10 else r; continue
                    if lado >= r or alem > .05: continue
                    need = min(math.sqrt(r * r - lado * lado), s['sala'][k])
                    if now < need: at = at + fora * ((need - now) / sh * _sv(0, 1, (r - lado) / (.3 * r)) * (1 - _sv(0, 1, alem / .05)) * np.clip((sl - .2) / .2, 0, 1))
    return at
def saias(M, solto=1.):
    H, Th = M['Hips']
    for s in SAIAS:
        P = s['P']; de = Th + H @ (P[0] - CAB['Hips']); face = H @ s['dir']; m = len(s['ossos'])
        for i, o in enumerate(s['ossos']):
            rest = P[i + 1] - P[i]; cai = _entre(H @ rest, rest, .5 * solto); best = None; most = 0.
            for leg, l in enumerate(LADOS):
                R = M[l + ('UpLeg' if i < m // 2 else 'Leg')][0]; mv = (R @ rest - cai) * _sv(-.75, .10, s['dir'][0] * (1 if leg == 0 else -1)); push = mv @ face
                if push < 0: mv = mv * .22
                if push <= most and best is not None: continue
                most, best = push, mv
            w = cai + best
            if solto > .5: w = _passa(s, i, de, de + uni(w) * s['L'][i], face, M) - de
            w = uni(w); M[o] = (_leva(H @ rest, w) @ H, de); de = de + w * s['L'][i]
class Pose:
    """L[osso]: giro em relação ao pai, nos eixos do repouso. quadril: deslocamento do osso Hips."""
    def __init__(s): s.L = {}; s.quadril = np.zeros(3); s.solto = 1.
    def gira(s, osso, *gs):
        for e, g in gs: s.L[osso] = rot(e, g) @ s.L.get(osso, np.eye(3))
        return s
    def mundo(s, n):
        R, h = np.eye(3), None; c = []; x = n
        while x: c.append(x); x = PAI[x]
        R = np.eye(3); T = np.zeros(3); ant = None
        for x in c[::-1]:
            p = CAB[x] + (s.quadril if ant is None or x == 'Hips' and ant is None else 0) if ant is None else T + R @ (CAB[x] - CAB[ant])
            if x == 'Hips' and ant is not None: p = p + s.quadril
            R = R @ s.L.get(x, np.eye(3)); T = p; ant = x
        return R, T
    def poe_mundo(s, osso, R): s.L[osso] = s.mundo(PAI[osso])[0].T @ R
    def membro(s, a, b, c, alvo, polo):
        """Dois ossos até o alvo: a (braço ou coxa), b (antebraço ou canela), c (mão ou pé), com o cotovelo ou joelho para o lado do polo."""
        P0 = s.mundo(a)[1]; l1, l2 = np.linalg.norm(CAB[b] - CAB[a]), np.linalg.norm(CAB[c] - CAB[b]); v = np.asarray(alvo, float) - P0; d = min(np.linalg.norm(v), (l1 + l2) * .9995); v = uni(v); x = (l1 * l1 - l2 * l2 + d * d) / (2 * d); h = math.sqrt(max(l1 * l1 - x * x, 0)); p = np.asarray(polo, float); p = uni(p - v * (p @ v)); J = P0 + v * x + p * h; F = P0 + v * d
        def quadro(u, w): u = uni(u); n = uni(np.cross(u, w)); return np.stack([u, n, np.cross(u, n)], 1)
        r1, r2 = dirr(a, b), dirr(b, c); perna = 'Leg' in a; dob = np.array((0, -1., 0)) if perna else uni(CAB[b] - (CAB[a] + (CAB[c] - CAB[a]) * .5)); dob = dob if perna else uni(np.array((0, 1., 0)) * .85 + dob * .15); s.poe_mundo(a, quadro(J - P0, p) @ quadro(r1, dob).T); s.poe_mundo(b, quadro(F - J, p) @ quadro(r2, dob).T); return F
    def resolve(s):
        L = dict(s.L); eye = np.eye(3); g = lambda n: L.get(n, eye); limb = {}
        for t in RIG['torcoes']:
            b = t['base']; ch = b.replace('Arm', 'ForeArm') if t['tipo'] == 'braco' else b.replace('ForeArm', 'Hand'); e = dirr(b, ch); m = torcao(g(b), e); w = m + (torcao(g(ch), e) if t['tipo'] == 'ante' else 0); w = np.clip(w, -165, 165); limb[b] = (m, w, e); L[t['osso']] = rot(e, w * t['f'] - m)
        for h in RIG['meias']:
            t = g(h['filho']); f, p = h['filho'], h['pai']; e = None
            if 'ombro' in h['osso']: e = dirr(f, f.replace('Arm', 'ForeArm'))
            elif 'cotovelo' in h['osso']: e = dirr(f, f.replace('ForeArm', 'Hand'))
            elif 'punho' in h['osso']: e = limb[p][2]
            if e is not None: t = t @ rot(e, torcao(t, e)).T
            t = meia(t)
            if 'punho' in h['osso']: m, w, e = limb[p]; t = t @ rot(e, w * .95 - m)
            L[h['osso']] = t
        M = {}
        for n in ORDEM:
            p = PAI[n]
            if p is None: R, T = g_(L, n), CAB[n] + (s.quadril if n == 'Hips' else 0)
            else: R0, T0 = M[p]; T = T0 + R0 @ (CAB[n] - CAB[p]) + (s.quadril if n == 'Hips' else 0); R = R0 @ g_(L, n)
            M[n] = (R, T)
        saias(M, s.solto); return M
def g_(L, n): return L.get(n, np.eye(3))


X, Y, Z = np.eye(3); ex_ = lambda v: np.array((-v[0], -v[2], v[1]))
def dedos(p, l, g, polegar=10, abre=0, poupa=None):
    """Fecha os dedos: g graus em cada junta, em volta do eixo que atravessa a mão."""
    m = MAOS[l]; e = np.cross(ex_(m['frente']), ex_(m['palma']))
    for i, d in enumerate(m['dedos']):
        for j, o in enumerate(d['ossos']): q = g[i] if np.ndim(g) else g; p.L[o] = rot(e, q * (.7, 1, .75)[j]) @ rot(ex_(m['palma']), 0)
    for j, o in enumerate(m['polegar']['ossos']): p.L[o] = rot(ex_(m['polegarEixo']), polegar * (.6, 1, 1)[j])
def mao(p, l, frente, palma):
    """Vira a mão: para onde vão os dedos e para onde olha a palma, no mundo."""
    m = MAOS[l]; q = lambda f, a: np.stack([uni(f), uni(a - uni(f) * (a @ uni(f))), np.cross(uni(f), uni(a - uni(f) * (a @ uni(f))))], 1); p.poe_mundo({'E': 'LeftHand', 'D': 'RightHand'}[l], q(np.asarray(frente, float), np.asarray(palma, float)) @ q(ex_(m['frente']), ex_(m['palma'])).T)
SG = (('Left', 'E', 1), ('Right', 'D', -1))
def torn(): return CAB['LeftFoot'][2]
def em_pe():
    p = Pose()
    for S, l, sg in SG: a = CAB[S + 'Arm']; F = p.membro(S + 'Arm', S + 'ForeArm', S + 'Hand', a + (sg * .135, -.045, -.515), (sg * .35, 1, 0)); mao(p, l, (sg * .06, -.16, -1), (-sg, .25, 0)); dedos(p, l, (20, 17, 14, 11), 8)
    return p
def sentado(curva=0, alt=.585, pes=.42):
    """Coxas na horizontal, canelas a prumo; o quadril a alt do chão; curva: graus do tronco para a frente, repartidos na espinha."""
    p = Pose(); p.quadril = np.array((0, 0, alt - CAB['LeftUpLeg'][2])); p.gira('Hips', (X, -4 + curva * .40))
    for o, k in (('Spine02', .22), ('Spine01', .22), ('Spine', .16)):
        p.gira(o, (X, 4 / 3 + curva * k))
    for S, l, sg in SG: q = p.mundo(S + 'UpLeg')[1]; p.membro(S + 'UpLeg', S + 'Leg', S + 'Foot', (q[0] + sg * .085, q[1] - pes, torn()), (sg * .22, -1, .6)); p.poe_mundo(S + 'Foot', rot(Z, sg * 12))
    return p
def coxa(p, S, f): a, b = p.mundo(S + 'UpLeg')[1], p.mundo(S + 'Leg')[1]; return a + (b - a) * f
def beira():
    p = sentado(3); [(lambda t: (p.membro(S + 'Arm', S + 'ForeArm', S + 'Hand', t + (sg * .01, .02, .136), (sg * .75, 1, -.15)), mao(p, l, (-sg * .10, -1, -.22), (0, -.20, -1)), dedos(p, l, (14, 12, 10, 8), 6)))(coxa(p, S, .70)) for S, l, sg in SG]; return p
def braco(p, S, l, sg, cot, pul):
    """Cotovelo no ponto pedido e a mão na direção do outro."""
    o = p.mundo(S + 'Arm')[1]; l1, l2 = np.linalg.norm(CAB[S + 'ForeArm'] - CAB[S + 'Arm']), np.linalg.norm(CAB[S + 'Hand'] - CAB[S + 'ForeArm']); j = o + uni(np.asarray(cot) - o) * l1; h = j + uni(np.asarray(pul) - j) * l2; m = o + (h - o) * .5; p.membro(S + 'Arm', S + 'ForeArm', S + 'Hand', h, j - m); return j, h
COXA = .124        # do eixo da coxa ao meio do cotovelo pousado nela: carne, pano e braço
def curvado(curva=30):
    """O tronco a 30 graus; os antebraços descansam atrás dos joelhos, as mãos caem entre eles."""
    p = sentado(curva); p.gira('neck', (X, 5)).gira('Head', (X, 6))
    for S, l, sg in SG: t = coxa(p, S, .90) + (-sg * .035, 0, COXA + .004); o = p.mundo(S + 'Arm')[1]; braco(p, S, l, sg, (o + t) / 2 + (sg * .13, .10, -.10), t); mao(p, l, (-sg * .42, -.80, -.42), (-sg * .62, .10, -.75)); dedos(p, l, (30, 26, 22, 18), 12)
    return p
def pensa():
    """Um cotovelo apoiado na coxa e o queixo no punho: aquele calcanhar sobe (a ponta do pé fica no chão), o que ergue o joelho, e o tronco desce até o cotovelo pousar."""
    S, l, sg = SG[1]; l1, l2 = np.linalg.norm(CAB[S + 'ForeArm'] - CAB[S + 'Arm']), np.linalg.norm(CAB[S + 'Hand'] - CAB[S + 'ForeArm']); melhor = None; v = CAB[S + 'ToeBase'] - CAB[S + 'Foot']
    def arma(curva, ff, ca, sobe):
        p = sentado(curva); q = p.mundo(S + 'UpLeg')[1]; g = rot(Z, sg * 8); a0 = np.array((q[0] + sg * .050, q[1] - .35, torn())); giro = g @ rot(X, sobe); p.membro(S + 'UpLeg', S + 'Leg', S + 'Foot', a0 + g @ v - giro @ v, (sg * .10, -1, .6)); p.poe_mundo(S + 'Foot', giro); p.gira(S + 'ToeBase', (X, -sobe))
        p.gira('Spine01', (Y, -6)).gira('Spine', (Y, -5), (Z, 5)).gira(S + 'Shoulder', (Y, -12), (Z, 8)); p.gira('neck', (X, -curva * ca * .5), (Y, 4)).gira('Head', (X, -curva * ca * .5), (Y, 5)); e = coxa(p, S, ff) + (sg * .010, 0, COXA); o = p.mundo(S + 'Arm')[1]; H = p.mundo('Head'); q = H[1] + H[0] @ (np.array((-.004, -.112, 1.642)) - CAB['Head']) + (-.016, -.030, -.092); return p, e, o, q
    for sobe in (24, 32, 40):
        for curva in range(34, 60, 3):
            for ff in np.arange(.50, .95, .06):
                for ca in (-.3, -.1, .1, .3): p, e, o, q = arma(curva, ff, ca, sobe); c = max(0, np.linalg.norm(e - o) - l1) * 4 + abs(np.linalg.norm(q - e) - l2) * 3 + curva * .0012 + abs(ca - .2) * .02 + sobe * .0004; melhor = min(melhor or (9,), (c, curva, ff, ca, sobe, max(0, np.linalg.norm(e - o) - l1), np.linalg.norm(q - e) - l2))
    p, e, o, q = arma(*melhor[1:5]); p.curva = [round(float(x), 3) for x in melhor]; j, h = braco(p, S, l, sg, e, q); mao(p, l, (.10, .10, 1), (.45, 1, 0)); dedos(p, l, (72, 72, 72, 68), 14)
    S, l, sg = SG[0]; t = coxa(p, S, .86) + (sg * .010, 0, COXA - .020); o = p.mundo(S + 'Arm')[1]; braco(p, S, l, sg, (o + t) / 2 + (sg * .16, .10, -.10), t); mao(p, l, (-sg * .45, -.75, -.42), (-sg * .25, .10, -.95)); dedos(p, l, (24, 21, 18, 15), 10); return p
def deitado():
    p = Pose(); p.solto = 0.; p.gira('Hips', (X, -90)); p.quadril = np.array((0, .0, .135)) - (CAB['Hips'] - np.array((0, CAB['Hips'][1], 0)))
    for S, l, sg in SG: a = p.mundo(S + 'Arm')[1]; p.gira(S + 'UpLeg', (Y, sg * 3)); p.gira(S + 'Foot', (X, -18)); p.membro(S + 'Arm', S + 'ForeArm', S + 'Hand', a + (sg * .19, -.0, 0) + np.array((0, -.50, -.02)) * 1, (sg * .8, 0, -.6)); mao(p, l, (sg * .05, -1, 0), (0, 0, -1)); dedos(p, l, (14, 12, 10, 8), 6)
    return p
def passo(esq=True):
    p = Pose(); p.quadril = np.array((0, 0, -.062)); p.gira('Spine02', (X, 3)).gira('Spine01', (Z, -7 if esq else 7))
    for S, l, sg in SG:
        fr = (sg > 0) == esq; q = CAB[S + 'UpLeg']; p.membro(S + 'UpLeg', S + 'Leg', S + 'Foot', (q[0] + sg * .03, q[1] + (-.40 if fr else .44), torn() + (.035 if fr else .105)), (sg * .1, -1, .1)); p.poe_mundo(S + 'Foot', rot(X, -16 if fr else 34))
        if not fr: p.gira(S + 'ToeBase', (X, -26))
        a = p.mundo(S + 'Arm')[1]; p.membro(S + 'Arm', S + 'ForeArm', S + 'Hand', a + (sg * .11, .20 if fr else -.27, -.44 if fr else -.38), (sg * .35, 1, -.1)); mao(p, l, p.mundo(S + 'ForeArm')[0] @ dirr(S + 'ForeArm', S + 'Hand'), (-sg, .1, 0)); dedos(p, l, (30, 27, 24, 20), 12)
    return p
def joelho(esq=True):
    """O meio do passo: um joelho dobrado passa pelo outro."""
    p = Pose(); p.quadril = np.array((0, 0, -.012)); p.gira('Spine02', (X, 3))
    for S, l, sg in SG:
        q = CAB[S + 'UpLeg']; anda = (sg > 0) == esq; p.membro(S + 'UpLeg', S + 'Leg', S + 'Foot', (q[0] + sg * .03, q[1] + (.16 if anda else .02), torn() + (.17 if anda else 0)), (sg * .1, -1, .1)); p.poe_mundo(S + 'Foot', rot(X, 30 if anda else 0)); a = p.mundo(S + 'Arm')[1]; p.membro(S + 'Arm', S + 'ForeArm', S + 'Hand', a + (sg * .13, -.02, -.49), (sg * .35, 1, -.1))
    return p
def apoiado():
    """Tronco a 48 graus: aqui, sim, os antebraços pousam nas coxas."""
    p = sentado(48); p.gira('neck', (X, -6)).gira('Head', (X, -4))
    for S, l, sg in SG: a, b = p.mundo(S + 'UpLeg')[1], p.mundo(S + 'Leg')[1]; k = a + (b - a) * .62 + (sg * .012, 0, COXA); m = a + (b - a) * 1.06 + (-sg * .055, 0, COXA + .012); braco(p, S, l, sg, k, m); mao(p, l, (-sg * .50, -.75, -.42), (-sg * .45, .10, -.85)); dedos(p, l, (30, 26, 22, 18), 12)
    return p
def meio_caminho(a, b, u):
    """Entre duas poses: cada junta gira u do caminho."""
    p = Pose(); p.quadril = a.quadril * (1 - u) + b.quadril * u; p.solto = a.solto * (1 - u) + b.solto * u
    for o in set(a.L) | set(b.L): A, B_ = a.L.get(o, np.eye(3)), b.L.get(o, np.eye(3)); e, g = eixo_ang(A.T @ B_); p.L[o] = A @ rot(e, g * u)
    return p
def do_jogo():
    """As poses dele à noite medidas no próprio jogo (captura -zxatores -zxparte noite): sentado ereto e curvo, subindo as pernas na cama e reclinando."""
    O = {}
    for n, d in json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'jorge_jogo.json'))).items(): p = Pose(); p.quadril = np.array(d['quadril']); p.solto = d['solto']; p.L = {o: np.array(m) for o, m in d['L'].items()}; O['jogo_' + n] = p
    return O
POSES = dict(empe=em_pe, beira=beira, curvado=curvado, pensa=pensa, deitado=deitado, andando=passo, apoiado=apoiado, joelho=joelho)
