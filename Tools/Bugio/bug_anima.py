"""Animações do Bugio Ruivo, escritas à mão como poses e curvas (o mesmo método de Tools/Goblin/gob_anima.py).
Ele é um lutador de bastão: anda e corre em pé, agachado, e luta de guarda baixa, com o bastão sempre na mão direita e a
esquerda correndo por ele. Os golpes são listas de poses-chave no tempo (`Golpe`): cada pose diz onde estão quadril, pés e
bastão, e as mãos vão atrás do bastão. Quadril, tronco e bastão leem a lista com atrasos diferentes: a força nasce no chão.
Eixos do modelo: x = esquerda do bugio, -y = frente, z = cima. Nas poses, f é "para a frente" (f = -y).
Os tempos de contato e o avanço de cada golpe se repetem em Domain/BugioStaff.cs: mudou aqui, muda lá (o teste confere).
Uso: blender -b bugio.blend --python bug_anima.py [-- clipe... --sem-fbx]  -> FBX no jogo e bugio_anim.blend"""
import math, os, sys
import numpy as np
import bpy
from mathutils import Matrix, Vector

AQUI = os.path.dirname(os.path.abspath(__file__)); FPS = 30
OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'bugio'))
JOGO = os.path.abspath(os.path.join(AQUI, '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned'))
N_CAUDA = 6


def V(*a): return np.array(a, float)
def unit(v): return v / max(1e-12, np.linalg.norm(v))
def rot(ax, g):
    a = unit(np.asarray(ax, float)); t = math.radians(g); c, s = math.cos(t), math.sin(t); x, y, z = a
    K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]); return np.eye(3) * c + s * K + (1 - c) * np.outer(a, a)
def E(x=0, y=0, z=0):
    """x>0 inclina para a frente; y>0 tomba para a esquerda do bugio; z>0 vira para a esquerda dele."""
    return rot(V(0, 0, 1), z) @ rot(V(0, 1, 0), y) @ rot(V(1, 0, 0), x)
def base(d, n): d = unit(d); n = unit(n - d * (n @ d)); return np.stack([d, n, np.cross(d, n)], 1)
def curva(t, *ks, laco=0):
    """Valor em t de chaves (tempo, valor) com tangentes suaves (Catmull-Rom monotônica)."""
    ks = sorted(ks, key=lambda k: k[0]); x = np.array([k[0] for k in ks], float); y = np.array([k[1] for k in ks], float)
    if laco: x = np.concatenate([[x[-1] - laco], x, [x[0] + laco]]); y = np.concatenate([[y[-1]], y, [y[0]]])
    if t <= x[0]: return float(y[0])
    if t >= x[-1]: return float(y[-1])
    i = int(np.searchsorted(x, t) - 1); h = np.diff(x); d = np.diff(y) / h; m = np.zeros(len(x))
    for j in range(1, len(x) - 1):
        if d[j - 1] * d[j] > 0: m[j] = 2 * d[j - 1] * d[j] / (d[j - 1] + d[j])
    if laco: m[0] = m[-2] if len(x) > 2 else 0; m[-1] = m[1]
    s = (t - x[i]) / h[i]
    return float((2 * s ** 3 - 3 * s * s + 1) * y[i] + (s ** 3 - 2 * s * s + s) * h[i] * m[i] + (-2 * s ** 3 + 3 * s * s) * y[i + 1] + (s ** 3 - s * s) * h[i] * m[i + 1])
def onda(t, per, f=0.): return math.sin(2 * math.pi * (t / per + f))
def mescla(A, Bm, k):
    if k <= 0: return A
    if k >= 1: return Bm
    return np.array(Matrix(A.tolist()).to_quaternion().slerp(Matrix(Bm.tolist()).to_quaternion(), k).to_matrix())


B = {}   # osso -> (cabeça, ponta, pai), preenchido a partir da armadura
RETO = []   # rotações que endireitam a cauda do modelo, osso a osso
def arco_rot(a, b):
    a, b = unit(a), unit(b); e = np.cross(a, b); n = np.linalg.norm(e)
    return np.eye(3) if n < 1e-9 else rot(e, math.degrees(math.atan2(n, a @ b)))


class Pose:
    """Quadro: rotações locais (eixos do modelo, carregados pelo pai) e posição do quadril; as IK resolvem no fim."""
    def __init__(s):
        s.r = {}; s.hip = V(0, 0, 0); s.raiz = V(0, 0, 0); s.pes = {}; s.maos = {}; s.olhar = None
        s.rabo = (95., 0., [0.] * (N_CAUDA - 1), [0.] * N_CAUDA); s.pende = .75; s.capa = V(0, 0, 0); s.M = None; s.pivo = V(0, 0, 0)
        s.vara = None; s.pega = {}; s.solto = {}; s.pinha = V(0, 0, -3.); s.erro = 0.
    def add(s, osso, R): s.r[osso] = R @ s.r.get(osso, np.eye(3))
    def par(s, osso, x=0, y=0, z=0):
        s.add(osso + '_E', E(x, y, z)); s.add(osso + '_D', E(x, -y, -z))
    def fk(s):
        R = {}; X = {}
        for n, (h, _, p) in B.items():
            L = s.r.get(n, np.eye(3))
            if p is None: R[n] = L; X[n] = h + s.raiz
            else: R[n] = R[p] @ L; X[n] = X[p] + R[p] @ (h - B[p][0]) + (R[p] @ s.hip if n == 'quadril' else 0)
        return R, X
    def ik(s, a, b, c, alvo, polo, rn=None):
        """Dois ossos: a→b→c até o alvo; polo = direção para onde a junta do meio aponta."""
        R, X = s.fk(); p = B[a][2]; l1 = np.linalg.norm(B[b][0] - B[a][0]); l2 = np.linalg.norm(B[c][0] - B[b][0])
        d = alvo - X[a]; D = min(max(np.linalg.norm(d), abs(l1 - l2) * 1.02 + 1e-4), (l1 + l2) * .9985); d = unit(d); pl = unit(polo - d * (polo @ d)); ca = (l1 * l1 + D * D - l2 * l2) / (2 * l1 * D)
        j = X[a] + d * l1 * ca + pl * l1 * math.sqrt(max(0, 1 - ca * ca)); f = X[a] + d * D
        r1 = B[b][0] - B[a][0]; r2 = B[c][0] - B[b][0]; wn = np.cross(j - X[a], f - j)
        if rn is None: rn = np.cross(r1, r2)
        if np.linalg.norm(wn) < 1e-9: wn = np.cross(d, pl)
        Ra = base(j - X[a], wn) @ base(r1, rn).T; Rb = base(f - j, wn) @ base(r2, rn).T
        s.r[a] = R[p].T @ Ra; s.r[b] = Ra.T @ Rb; return Rb
    def resolve(s):
        for L, (pos, pitch, yaw, dedo, polo) in s.pes.items():
            R = s.ik('coxa' + L, 'canela' + L, 'pe' + L, pos, polo)
            s.r['pe' + L] = R.T @ (np.eye(3) if s.M is None else s.M) @ E(x=pitch, z=yaw); s.r['dedosp' + L] = E(x=dedo)
        for L, (pos, polo, Rm) in s.maos.items():
            R = s.ik('braco' + L, 'antebraco' + L, 'mao' + L, pos, polo, V(0, 0, -1 if L == '_E' else 1))
            if Rm is not None: s.r['mao' + L] = R.T @ Rm
        if s.vara is not None: s.empunha()
        R, X = s.fk()
        if s.olhar is not None: s.r['cabeca'] = R['pescoco'].T @ (np.eye(3) if s.M is None else s.M) @ E(*s.olhar)
        # cauda: endireitada (o gancho do modelo sai), o primeiro osso tem direção própria no mundo
        # (0 = pendurada, 90 = para trás, 180 = para cima) e os outros dobram a partir dele, no plano da cauda
        el, lado, enrola, balanco = s.rabo; G = np.eye(3) if s.M is None else s.M; Rz = G @ E(z=lado); Rw = G @ E(x=el, z=lado + balanco[0]) @ RETO[0]; ant = R['quadril']
        for j in range(N_CAUDA):
            if j: Rw = Rz @ E(x=enrola[j - 1]) @ Rz.T @ E(z=balanco[j]) @ Rw @ RETO[j]
            s.r[f'cauda{j + 1}'] = ant.T @ Rw; ant = Rw
        # capa: as abas pendem para o chão mesmo com o tronco deitado
        T = R['torax']
        for n, k, extra in (('capa_E', s.pende, E(x=s.capa[0], y=s.capa[1])), ('capa_D', s.pende, E(x=s.capa[0], y=-s.capa[1])), ('capa_M', s.pende * .25, E(x=s.capa[2]))):
            s.r[n] = mescla(np.eye(3), T.T, k) @ extra
        return s.fk()
    def empunha(s):
        """As mãos vão até o bastão: punho atrás da vara, dedos em volta, polegar para a ponta (ou para o coice)."""
        for volta in range(12):                                  # onde falta braço, é a vara que cede (e a esquerda corre por ela)
            falta = s.pegar()
            if max([np.linalg.norm(d) for d in falta.values()] + [0]) < .004: break
            C, U = s.vara; passo = sum(falta.values()) * (.7 if len(falta) < 2 else .5)
            if '_E' in falta: di = list(s.pega['_E']); di[0] += float(falta['_E'] @ U) * .5; s.pega['_E'] = tuple(di)
            C = C + passo; z = min((C + U * k)[2] for k in (-MEIO_VARA, MEIO_VARA))
            if z < .034: C = C + V(0, 0, .034 - z)
            s.vara = (C, U)
        s.erro = max([np.linalg.norm(d) for d in falta.values()] + [0])
    def pegar(s):
        C, U = s.vara; falta = {}; s.r = {k: v for k, v in s.r.items() if not (k[-2:] in s.pega and k.startswith(('braco', 'antebraco', 'mao_', 'dedos_', 'pontas')))}
        for L, (dist, peso, sinal, livre, polo, neutro) in s.pega.items():
            sg = 1 if L == '_E' else -1; u = U * sinal
            if neutro is not None: u = unit(u * (1 - neutro[1]) + neutro[0] * neutro[1])
            g = C + U * dist; alvo = g; Rm = np.eye(3)
            for _ in range(5):                                   # o antebraço diz de que lado a palma chega
                R = s.ik('braco' + L, 'antebraco' + L, 'mao' + L, alvo, polo, V(0, 0, -1 if L == '_E' else 1))
                X = s.fk()[1]; fd = X['mao' + L] - X['antebraco' + L]; fd = unit(fd - u * (fd @ u))
                Rm = np.stack([fd, u, np.cross(fd, u)], 1) @ np.stack([V(sg, 0, 0), V(0, -1, 0), np.cross(V(sg, 0, 0), V(0, -1, 0))], 1).T
                alvo = g - Rm @ (V(sg * PALMA[0], 0, PALMA[1]))
            if peso < 1:                                         # a caminho da vara, ou solta
                solto, Rs = livre; alvo = alvo * peso + solto * (1 - peso); Rm = mescla(Rs, Rm, peso)
            R = s.ik('braco' + L, 'antebraco' + L, 'mao' + L, alvo, polo, V(0, 0, -1 if L == '_E' else 1)); s.r['mao' + L] = R.T @ Rm
            if peso >= 1: falta[L] = s.fk()[1]['mao' + L] - alvo
            fecha = suave(.55, 1., peso); dedos(s, L, FECHA[0] * fecha + 26 * (1 - fecha)); s.add('pontas' + L, E(y=sg * (FECHA[1] * fecha + 22 * (1 - fecha))))
        return falta


PALMA = (.128, -.043)       # do punho ao meio da vara: ao longo da mão e para fora da palma
FECHA = (74., 96.)          # quanto cada junta dos dedos dobra em volta da vara


def tronco(p, re, alto, inc, arco=0.):
    """Quadril a `re` metros atrás da origem e `alto` do chão, inclinado `inc` graus para a frente; arco curva as costas."""
    p.hip = V(0, re, alto) - B['quadril'][0]; p.add('quadril', E(x=inc))
    p.add('coluna1', E(x=arco * .40)); p.add('coluna2', E(x=arco * .35)); p.add('torax', E(x=arco * .25))
def pe(p, L, x, f, z=0., pitch=0., yaw=14., polo=None):
    """Pé no chão: x para fora, f para a frente, z de altura; gira em torno da bola quando o calcanhar sobe."""
    s = 1 if L == '_E' else -1; a = V(s * x, -f, B['pe' + L][0][2] + z)
    if pitch > 0: bola = B['dedosp' + L][0] - B['pe' + L][0]; bola = V(0, bola[1], bola[2]); a = a + bola - E(x=pitch) @ bola
    p.pes[L] = (a, pitch, yaw * s, -pitch * .9 if pitch > 0 else 0, V(s * .30, -1, .25) if polo is None else polo * V(s, 1, 1))
def mao(p, L, x, f, z=.04, abre=18., cai=0., polo=None):
    """Mão espalmada: punho em (x para fora, f para a frente, z); abre = dedos para fora; cai = dedos pendendo."""
    s = 1 if L == '_E' else -1
    p.maos[L] = (V(s * x, -f, z), (V(.45, .8, .45) if polo is None else polo) * V(s, 1, 1), E(z=-s * (90 - abre)) @ E(y=s * cai))
def alcanca(p, L, pos, polo, Rm=None, k=1.):
    """Mão solta no ar indo até uma posição do mundo (mistura k a partir de onde a pose a deixou)."""
    R, X = p.fk(); m0 = X['mao' + L]; p.maos[L] = (m0 + (pos - m0) * k, polo, Rm)
def cauda(p, t, ergue=95., enrola=8., amp=7., per=1.7, lado=0., fase=0., volta=0.):
    """ergue: direção da base (0 pendurada, 90 para trás); enrola: dobra de cada junta para cima; volta: dobra para o lado."""
    w = 2 * math.pi / per; en = enrola if isinstance(enrola, (list, tuple)) else [enrola] * (N_CAUDA - 1); vo = volta if isinstance(volta, (list, tuple)) else [0] + [volta] * (N_CAUDA - 1)
    p.rabo = (ergue, lado, list(en), [vo[j] + amp * (.35 + .22 * j) * math.sin(w * t + fase - .55 * j) for j in range(N_CAUDA)])
def dedos(p, L, g): p.add('dedos' + L, E(y=(1 if L == '_E' else -1) * g))
def capa(p, t, per, amp=1., tras=0.): p.capa = V(3 * amp * onda(t, per, -.2), 4 * amp * (1 + onda(t, per, -.3)), -tras - 3 * amp * (1 + onda(t, per, -.35)))


# ------------------------------------------------------------------ posturas de base
def agachado(p, q=1.):
    """Descanso: sentado sobre os calcanhares, costas redondas."""
    tronco(p, .16, .40, 64, 16); p.add('pescoco', E(x=-30)); p.olhar = (-6, 0, 0)
    pe(p, '_E', .17, -.06, yaw=26, polo=V(.75, -1, .5)); pe(p, '_D', .16, -.10, yaw=30, polo=V(.75, -1, .5))
def sentado(p, re=.10, alto=.27, inc=10., arco=26.):
    tronco(p, re, alto, inc, arco)
    pe(p, '_E', .20, .25, yaw=22, polo=V(.75, -.5, 1)); pe(p, '_D', .21, .21, yaw=28, polo=V(.75, -.5, 1))
def suave(a, b, x):
    t = min(1., max(0., (x - a) / (b - a))) if b != a else float(x >= a); return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ poses-chave da luta
# hip: quadril (x, f, altura) · inc: bacia para a frente · arco: costas redondas · giro/torce: bacia e peito virando para a
# esquerda dele · tomba: para o lado · pE/pD: tornozelo (x, f, altura, rumo, calcanhar) · mao: a pega da direita, a partir do
# peito (x, f, z) · az/el: para onde aponta a ponta do bastão (az para a esquerda, el para cima; passam de 360 num giro) ·
# gD/gE: onde cada mão pega, do meio (0) à ponta (+) · kE: a esquerda na vara (1) ou solta (0), então em `livre` ·
# sol: a vara roda entre os dedos · roda/vira: o corpo inteiro gira de pé / dá o salto mortal · chao: a ponta encosta no chão
# finca: o coice (a outra ponta) se apoia no chão; a mão desliza até onde precisar
# olha: cabeça (para baixo, para o lado) · boca · rabo: rumo da base e as cinco dobras · rl: cauda para o lado · x: giro da vara em si
GUARDA = dict(hip=(0, -.05, .63), inc=30., arco=26., giro=-34., torce=-16., tomba=0., pE=(.12, .21, 0, 12, 0), pD=(.16, -.27, 0, 62, 0), mao=(-.17, .05, -.36), az=10., el=27.,
              gD=-.50, gE=.12, kE=1., livre=(.34, .22, -.20), sol=0., roda=0., vira=0., chao=0., finca=0., olha=(2, 0), boca=3., rabo=(118, 14, 2, -14, -34, -46), rl=0., polo=(-.8, .7, -.5), poloE=(.7, .2, -.9))
ANGULOS = ('az', 'el', 'roda', 'vira')


def solto_reto(t, x, y):
    """Interpolação reta entre chaves (giros que não param no meio)."""
    return float(np.interp(t, x, y))


class Golpe:
    """Lista de poses-chave: cada uma muda só o que diz em relação à anterior. `avanco`: (de, até, metros) que o corpo anda."""
    def __init__(s, dur, *chaves, avanco=(), base=None, retos=(), atraso=.030, passos=True):
        s.dur = dur; s.avanco = avanco; s.t = [k[0] for k in chaves]; s.k = []; at = dict(base or GUARDA); s.retos = retos; s.atraso = atraso; s.passos = passos
        for _, d in chaves: at = dict(at, **d); s.k.append(at)
    def anda(s, t): return sum(m * suave(a, b, t) for a, b, m in s.avanco)
    def val(s, n, t):
        ys = [k[n] for k in s.k]
        f = solto_reto if n in s.retos else (lambda t, x, y: curva(t, *zip(x, y)))
        if not isinstance(ys[0], (tuple, list)): return f(t, s.t, ys)
        return np.array([curva(t, *zip(s.t, [y[c] for y in ys])) for c in range(len(ys[0]))])
    def pe(s, n, t):
        v = s.val(n, t)
        if s.passos:                                            # o pé que troca de lugar sai do chão
            for a, b, ka, kb in zip(s.t, s.t[1:], s.k, s.k[1:]):
                if a < t < b:
                    d = math.hypot(kb[n][0] - ka[n][0], kb[n][1] - ka[n][1])
                    if d > .03 and max(ka[n][2], kb[n][2]) < .03: v[2] += min(.13, .03 + .16 * d) * math.sin(math.pi * (t - a) / (b - a))
        return v
    def pose(s, t):
        """Quadril lê a lista adiantado; o tronco um pouco menos; o bastão no tempo certo. Nas pontas todos se encontram."""
        k = min(1., t / .12, (s.dur - t) / .12); cedo = s.atraso * max(0., k); tq, tt = t + cedo, t + cedo * .5; p = Pose(); adv = s.anda(t)
        roda, vira = s.val('roda', t), s.val('vira', t); hip = s.val('hip', tq); hip[1] -= adv; Mz = E(z=roda); piv = V(0, 0, hip[2]); p.M = Mz @ E(x=vira); p.pivo = piv
        mundo = lambda q: p.M @ (q - piv) + piv
        p.add('raiz', p.M); p.raiz = piv - p.M @ piv
        giro, torce, inc, arco, tomba = s.val('giro', tq), s.val('torce', tt), s.val('inc', tq), s.val('arco', tt), s.val('tomba', tt)
        p.hip = V(hip[0], -hip[1], hip[2]) - B['quadril'][0]; p.add('quadril', E(x=inc, z=giro, y=tomba * .4))
        for o, q in (('coluna1', .3), ('coluna2', .35), ('torax', .35)): p.add(o, E(x=arco * q, z=torce * q, y=tomba * .2))
        p.add('pescoco', E(x=-(inc + arco) * .30))
        for L, n in (('_E', 'pE'), ('_D', 'pD')):
            x, f, z, yaw, pit = s.pe(n, t); pe(p, L, x, f - adv, z, pitch=max(0, pit), yaw=yaw); a, pi, ya, de, po = p.pes[L]; sg = 1 if L == '_E' else -1
            po = E(z=yaw * sg * .8) @ V(sg * .25, -1, .25) if pit >= -900 else po; p.pes[L] = (mundo(a), pi, ya, de, p.M @ po)
        # bastão, a partir do peito
        R, X = p.fk(); mao = s.val('mao', t); az, el = math.radians(s.val('az', t)), math.radians(s.val('el', t)); gD, gE = s.val('gD', t), s.val('gE', t)
        T0 = piv + p.M.T @ (X['torax'] - piv); U = V(math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el)); P = T0 + V(mao[0], -mao[1], mao[2]); ch = s.val('chao', t)
        if ch > 0:                                              # a ponta desce até encostar (raio do nó: 3,4 cm)
            comp = MEIO_VARA - gD; alvo = max(-.98, min(.98, (.030 - P[2]) / comp)); ho = unit(V(U[0], U[1], 0)); Uc = ho * math.sqrt(1 - alvo * alvo) + V(0, 0, alvo); U = unit(U * (1 - ch) + Uc * ch)
        fi = s.val('finca', t)
        if fi > 0: gD += ((P[2] - .030) / max(.3, U[2]) - MEIO_VARA - gD) * fi
        C = P - U * gD; p.vara = (mundo(C), p.M @ U); Tr = R['torax']
        kE = suave(0, 1, s.val('kE', t)); lv = s.val('livre', t); liv = X['torax'] + p.M @ V(lv[0], -lv[1], lv[2]); so = suave(0, 1, s.val('sol', t)); eixo = p.M @ V(0, 0, 1) if abs(math.cos(el)) < 2 else None
        Re = Tr @ E(z=-50, y=30); pD, pE = s.val('polo', t), s.val('poloE', t)
        p.pega = {'_D': (gD, 1., 1, (liv, Re), p.M @ pD, (eixo, so)), '_E': (gE, kE, 1, (liv, Re), p.M @ pE, (eixo, so))}
        ol = s.val('olha', t); cab = max(-68., min(68., -(giro + torce))) + giro + torce; p.olhar = (ol[0], 0, cab + ol[1])
        p.add('mandibula', E(x=s.val('boca', t)))
        ra = s.val('rabo', t); vel = (s.val('roda', t) - s.val('roda', max(0, t - .10))) / .10; vg = (giro + torce - s.val('giro', max(0, t - .08)) - s.val('torce', max(0, t - .08))) / .08
        arr = max(-60., min(60., -(vel + vg) * .06)); w = 5 * math.sin(2 * math.pi * t / .9); lado = s.val('rl', t)
        p.rabo = (ra[0], lado + arr * .5, list(ra[1:]), [arr * .10 * j + w * (.35 + .2 * j) * math.cos(.6 * j) for j in range(N_CAUDA)])
        dh = (s.val('hip', t) - s.val('hip', max(0, t - .07))) / .07; p.pende = .62; p.capa = V(max(-25, min(45, 9 * dh[1] - 12 * dh[2])) * .4, max(0, min(38, abs(vel + vg) * .035 - 10 * dh[2])), -max(-8, min(42, 11 * dh[1] - 14 * dh[2] + abs(vel) * .03)))
        return p


MEIO_VARA = .775
G = GUARDA
def g(**k): return dict(GUARDA, **k)
def solta_guarda(D): return dict(GUARDA, pE=(.12, .21 + D, 0, 12, 0), pD=(.16, -.27 + D, 0, 62, 0), hip=(0, -.05 + D, .63))


# ---- golpes (o contato e o avanço estão em BugioStaff.cs)
D1 = .55
ATAQUE_1 = Golpe(1.40,                                           # pancada de cima: agacha, salta com o bastão atrás da cabeça e desce tudo
    (0, G), (.20, dict(hip=(0, -.14, .50), inc=46, arco=30, giro=-40, torce=-22, el=70, mao=(-.20, .10, -.20), gE=-.10, boca=4)),
    (.44, dict(hip=(0, .22, .92), inc=2, arco=-14, giro=-8, torce=-6, pE=(.13, .34, .24, 8, 20), pD=(.15, -.02, .20, 34, 46), mao=(-.05, .02, .42), el=196, gD=-.60, gE=-.32, olha=(8, 0), boca=9, rabo=(150, 20, 16, 6, -10, -24), polo=(-1, .1, .2), poloE=(1, .1, .2))),
    (.52, dict(hip=(0, .34, .90), inc=8, el=188, mao=(-.05, .06, .42))),
    (.62, dict(hip=(0, .52, .46), inc=56, arco=34, giro=2, torce=0, pE=(.17, .72, 0, 16, 0), pD=(.18, .22, 0, 40, 0), mao=(-.06, .50, -.20), el=-14, chao=1, olha=(-6, 0), boca=26, rabo=(166, 26, 22, 10, -4, -16), polo=(-.9, .2, .5), poloE=(.9, .2, .5))),
    (.70, dict(hip=(0, .54, .43), inc=60)), (.92, dict(hip=(0, .54, .45), inc=57, boca=14)),
    (1.10, dict(hip=(0, .52, .56), inc=40, chao=0, el=6, gE=.02, mao=(-.14, .24, -.34), giro=-20, torce=-10)), (1.40, solta_guarda(D1)), avanco=((.22, .62, D1),))

D2 = .25
ATAQUE_2 = Golpe(1.45,                                           # varrida: enrola para a direita, desenrola rente ao chão e completa a volta no ar
    (0, G), (.22, dict(hip=(-.03, -.12, .52), inc=38, giro=-62, torce=-44, az=-120, el=6, mao=(-.34, .02, -.30), gD=-.52, gE=-.26, boca=4, olha=(4, 0), poloE=(.4, .4, -.9))),
    (.42, dict(hip=(-.04, -.12, .49), az=-142, el=0, torce=-50)),
    (.60, dict(hip=(.02, .10, .47), inc=44, giro=-6, torce=4, az=0, el=-9, mao=(-.06, .42, -.28), pE=(.18, .30, 0, 20, 0), boca=24, poloE=(.8, .2, -.6))),
    (.70, dict(hip=(.02, .16, .62), az=96, roda=30, giro=20, torce=24, mao=(.12, .34, -.28), pE=(.16, .32, .03, 20, 20), pD=(.17, -.04, .06, 40, 30))),
    (.92, dict(hip=(0, .20, .84), az=104, el=4, roda=225, giro=10, torce=10, inc=20, arco=16, pE=(.12, .32, .26, 10, 40), pD=(.13, .10, .30, 20, 50), boca=12)),
    (1.10, dict(hip=(0, .21, .56), az=60, el=14, roda=352, giro=-24, torce=-10, inc=38, arco=26, mao=(-.12, .14, -.34), gD=-.50, gE=.04, pE=(.13, .44, 0, 12, 0), pD=(.17, -.03, 0, 60, 0))),
    (1.45, dict(solta_guarda(D2), roda=360)), avanco=((.40, .95, D2),))

D3 = .95
ESTOCADA = Golpe(1.25,                                           # estocada: recolhe todo o corpo e a vara corre por dentro da mão esquerda
    (0, G), (.20, dict(hip=(0, -.20, .54), giro=-66, torce=-20, inc=22, arco=22, az=0, el=2, mao=(-.10, -.34, -.16), gD=-.52, gE=.24, olha=(2, 0), pD=(.17, -.34, 0, 78, 0))),
    (.40, dict(hip=(0, -.25, .52), mao=(-.10, -.40, -.14), gE=.28, boca=5)),
    (.54, dict(hip=(0, .74, .50), giro=-10, torce=26, inc=40, arco=8, mao=(-.05, .56, -.04), az=0, el=-1, gD=-.56, gE=-.36, pE=(.13, 1.12, 0, 8, 0), pD=(.15, .02, 0, 52, 26), boca=26, rabo=(104, -4, -6, -6, -6, -8), poloE=(.8, .3, -.6))),
    (.62, dict(hip=(0, .80, .48), mao=(-.05, .60, -.04))), (.80, dict(hip=(0, .78, .50), boca=14)),
    (.98, dict(hip=(0, .78, .58), mao=(-.14, .16, -.30), el=14, gE=.0, giro=-26, torce=-8, inc=32, arco=22, pD=(.16, .40, 0, 60, 0), rabo=(118, 14, 2, -14, -34, -46))),
    (1.25, solta_guarda(D3)), avanco=((.34, .56, D3),))

D4 = 1.25
COMBO = Golpe(2.30,                                              # três golpes: ponta de cima à esquerda, coice que volta, e a volta inteira com pancada
    (0, G), (.22, dict(hip=(0, -.14, .56), giro=-52, torce=-34, az=-78, el=58, mao=(-.28, .04, -.04), gD=-.34, gE=.02, inc=22, boca=4, polo=(-1, .3, .1))),
    (.44, dict(az=-96, el=64)),
    (.58, dict(hip=(.02, .22, .56), giro=8, torce=14, az=0, el=6, mao=(-.06, .38, -.14), inc=36, pE=(.14, .52, 0, 12, 0), pD=(.16, -.10, 0, 46, 12), boca=22, polo=(-.8, .6, -.3))),
    (.68, dict(giro=26, torce=30, az=92, el=-22, mao=(.10, .24, -.26))),
    (.80, dict(hip=(.03, .28, .55), giro=30, torce=34, az=104, el=-16, mao=(.10, .20, -.26), boca=8)),
    (.98, dict(hip=(0, .58, .54), giro=-22, torce=-16, az=-4, el=2, mao=(-.10, .36, -.16), pD=(.15, .72, 0, 24, 0), pE=(.14, .52, 0, 24, 14), boca=22)),
    (1.08, dict(giro=-44, torce=-34, az=-96, el=20, mao=(-.26, .16, -.12))),
    (1.24, dict(hip=(0, .76, .70), roda=-130, giro=-30, torce=-14, az=-40, el=70, mao=(-.16, .10, .10), pD=(.14, .80, 0, 24, 10), pE=(.13, .70, .12, 10, 30), inc=22, arco=14, gD=-.52, gE=-.24, boca=6)),
    (1.40, dict(hip=(0, .94, .94), roda=-300, giro=-6, torce=-6, az=0, el=150, mao=(-.05, .04, .40), pD=(.14, .84, .22, 24, 40), pE=(.13, 1.10, .26, 10, 20), inc=4, arco=-10, polo=(-1, .1, .2), poloE=(1, .1, .2))),
    (1.54, dict(hip=(0, 1.18, .46), roda=-360, inc=56, arco=34, giro=2, torce=0, pE=(.17, 1.42, 0, 16, 0), pD=(.18, .92, 0, 40, 0), mao=(-.06, .50, -.20), el=-14, chao=1, olha=(-6, 0), boca=28, rabo=(166, 26, 22, 10, -4, -16), polo=(-.9, .2, .5), poloE=(.9, .2, .5))),
    (1.62, dict(hip=(0, 1.20, .43), inc=60)), (1.86, dict(boca=12)),
    (2.02, dict(hip=(0, 1.22, .56), inc=40, chao=0, el=6, gD=-.50, gE=.02, mao=(-.14, .24, -.34), giro=-20, torce=-10)), (2.30, dict(solta_guarda(D4), roda=-360)),
    avanco=((.34, .58, .35), (.80, .98, .35), (1.14, 1.54, .55)))

D5 = 2.60
SALTO = Golpe(1.80,                                              # salto com vara: finca, sobe pelo bastão, vira por cima e desce com a ponta
    (0, G), (.18, dict(hip=(0, .06, .60), inc=30, giro=-10, torce=-6, az=0, el=-34, mao=(-.06, .34, .16), gD=-.42, gE=-.12, olha=(-4, 0), polo=(-1, .2, .1), poloE=(1, .2, .1), pD=(.15, .34, 0, 24, 0))),
    (.36, dict(hip=(0, .46, .52), inc=34, mao=(-.05, .40, .30), el=-62, chao=1, pE=(.14, .62, 0, 10, 0), boca=6)),
    (.56, dict(hip=(0, 1.05, 1.02), inc=4, arco=10, mao=(-.05, .26, .26), el=-88, chao=1, pE=(.13, 1.24, .62, 6, 10), pD=(.14, 1.06, .52, 10, 30), rabo=(80, 10, 10, 6, 0, -10))),
    (.74, dict(hip=(0, 1.72, 1.36), inc=-16, arco=20, mao=(-.05, .24, .12), chao=0, el=-128, pE=(.14, 2.02, 1.10, 6, 20), pD=(.15, 1.86, 1.00, 10, 40))),
    (.88, dict(hip=(0, 2.20, 1.30), inc=6, arco=-12, mao=(-.05, .02, .42), el=-170, gD=-.60, gE=-.32, pE=(.14, 2.28, .78, 8, 30), pD=(.15, 2.0, .70, 20, 60), boca=10, rabo=(150, 20, 16, 6, -10, -24))),
    (1.04, dict(hip=(0, 2.56, .46), inc=58, arco=34, giro=0, torce=0, mao=(-.06, .50, -.20), el=-374, chao=1, pE=(.19, 2.78, 0, 18, 0), pD=(.20, 2.30, 0, 40, 0), boca=30, olha=(-6, 0), rabo=(170, 26, 22, 10, -4, -16), polo=(-.9, .2, .5), poloE=(.9, .2, .5))),
    (1.12, dict(hip=(0, 2.58, .42), inc=62)), (1.36, dict(boca=12)),
    (1.54, dict(hip=(0, 2.56, .56), inc=40, chao=0, el=-354, gD=-.50, gE=.02, mao=(-.14, .24, -.34), giro=-20, torce=-10)), (1.80, dict(solta_guarda(D5), el=G['el'] - 360)),
    avanco=((.12, 1.02, D5),), passos=True)

D6 = -1.90
RECUO = Golpe(.85,                                               # mortal para trás: sai do alcance sem dar as costas
    (0, G), (.14, dict(hip=(0, -.10, .46), inc=44, arco=26, giro=-14, torce=-8, az=0, el=8, mao=(-.18, .20, -.26), gD=-.10, kE=0, livre=(.40, .10, -.30), boca=6)),
    (.24, dict(hip=(0, -.45, .92), inc=-6, arco=-16, vira=-30, mao=(-.24, .14, .22), livre=(.40, .16, .30), pE=(.12, .10, .22, 10, 40), pD=(.14, -.10, .20, 20, 40))),
    (.42, dict(hip=(0, -1.05, 1.10), inc=30, arco=34, vira=-190, mao=(-.26, .22, -.16), livre=(.34, .30, -.24), pE=(.13, -.78, .72, 10, 30), pD=(.14, -.80, .70, 20, 30))),
    (.58, dict(hip=(0, -1.70, .74), inc=34, arco=26, vira=-340, el=44, giro=-24, pE=(.13, -1.58, .10, 12, 10), pD=(.16, -2.02, .06, 50, 20))),
    (.66, dict(hip=(0, -1.92, .48), inc=44, arco=30, vira=-360, giro=-32, torce=-14, pE=(.14, D6 + .24, 0, 12, 0), pD=(.18, D6 - .30, 0, 62, 0), el=12, mao=(-.20, .16, -.36), kE=.4, gD=-.34, boca=8)),
    (.85, dict(solta_guarda(D6), vira=-360)), avanco=((.14, .62, D6),), passos=False)

# ---- gestos
def meneio(t0, t1, voltas, az0, az1, passo=.125):
    """O bastão girando na mão direita, num plano que balança de um lado para o outro (oito deitado)."""
    n = int(round((t1 - t0) / passo)); return [(t0 + (t1 - t0) * i / n, dict(el=voltas * 360. * i / n + 27, az=az0 + (az1 - az0) * (.5 - .5 * math.cos(math.pi * 2 * voltas * .5 * i / n)))) for i in range(n + 1)]
AGACHA = g(hip=(0, -.16, .40), inc=40, arco=34, giro=0, torce=0, pE=(.17, .02, 0, 26, 0), pD=(.18, -.02, 0, 32, 0), mao=(-.30, .30, .02), az=0, el=88, gD=.18, finca=1., gE=.5, kE=0., livre=(.30, .34, -.44), olha=(-4, 0), boca=1.5, rabo=(30, 26, 30, 14, -4, -14), rl=16, polo=(-.9, .3, -.5), poloE=(.9, .3, -.3))
NOTAR = Golpe(1.90,                                              # ergue-se girando o bastão, crava o coice no chão e ronca de peito aberto
    (0, AGACHA), (.14, dict(hip=(0, -.14, .56), inc=26, arco=20, mao=(-.26, .38, -.02), gD=0., finca=0, sol=1, el=88)),
    (.30, dict(hip=(0, -.06, .74), inc=4, arco=4, mao=(-.20, .44, .06), el=330, az=18, livre=(.46, .10, -.10))),
    (.46, dict(el=640, az=-14, mao=(-.24, .42, .16))),
    (.56, dict(el=780, az=0, sol=.2, mao=(-.34, .26, .30), gD=.06, hip=(0, -.05, .80))),
    (.66, dict(el=810, sol=0, hip=(0, -.05, .66), inc=10, arco=6, mao=(-.40, .24, .02), gD=.20, finca=1, livre=(.52, .06, -.20))),
    (.84, dict(hip=(0, -.04, .74), inc=0, arco=-22, mao=(-.42, .20, -.02), gD=.14, livre=(.58, .04, -.12), olha=(-46, 0), boca=34, rabo=(140, 16, 14, 10, 0, -10))),
    (1.42, dict(olha=(-44, 4), boca=32, livre=(.58, .05, -.10))),
    (1.60, dict(hip=(0, -.05, .66), inc=22, arco=16, olha=(0, 0), boca=8, mao=(-.30, .24, -.18), gD=-.10, finca=0, el=780, giro=-16, torce=-8, livre=(.30, .40, -.16))),
    (1.90, dict(GUARDA, el=G['el'] + 720)), retos=(), atraso=.02)
PROVOCA = Golpe(2.00,                                            # roda o bastão, pousa-o no ombro e chama com a mão
    (0, G), (.16, dict(gD=0., kE=0., sol=1, mao=(-.24, .40, -.06), el=60, az=20, livre=(.40, .16, -.24), hip=(0, -.05, .68), inc=18)),
    (.42, dict(el=420, az=-16)), (.68, dict(el=760, az=14, mao=(-.24, .36, .0))),
    (.86, dict(el=866, az=-10, sol=0, gD=-.30, mao=(-.17, .26, -.02), hip=(0, -.08, .70), inc=8, arco=10, giro=-24, torce=-6, livre=(.24, .52, .06))),
    (1.06, dict(livre=(.22, .58, .12), olha=(-8, 0), boca=5)), (1.20, dict(livre=(.22, .44, .20))), (1.34, dict(livre=(.22, .58, .12))), (1.48, dict(livre=(.22, .44, .20), boca=9)), (1.62, dict(el=850, gD=-.38, livre=(.30, .36, -.10), hip=(0, -.05, .66), inc=22, arco=20)),
    (2.00, dict(GUARDA, el=G['el'] + 720)), atraso=.02)
TREINO = Golpe(4.20,                                             # sozinho na clareira: levanta, roda o bastão, estoca, varre e volta a se agachar
    (0, AGACHA), (.40, dict(GUARDA, el=88, gD=0, kE=0, sol=1, mao=(-.24, .40, -.04), livre=(.42, .14, -.20), hip=(0, -.05, .68), inc=16, arco=14)),
    (.72, dict(el=420, az=-24)), (1.04, dict(el=780, az=24)), (1.34, dict(el=1100, az=-10, sol=.3)),
    (1.60, dict(GUARDA, el=1082, az=0, mao=(-.10, -.34, -.16), gE=.24, giro=-60, torce=-20, hip=(0, -.20, .54))),
    (1.78, dict(hip=(0, .22, .50), giro=-10, torce=22, mao=(-.05, .54, -.04), el=1079, gD=-.56, gE=-.34, pE=(.13, .52, 0, 8, 0), pD=(.15, -.27, 0, 52, 24), boca=16)), (2.10, dict(boca=6)),
    (2.40, dict(hip=(-.02, -.08, .54), giro=-56, torce=-40, az=-120, el=1086, mao=(-.32, .04, -.28), gD=-.52, gE=-.24, pE=(.14, .24, 0, 14, 0), pD=(.17, -.27, 0, 60, 0))),
    (2.66, dict(hip=(.02, .02, .52), giro=24, torce=30, az=88, el=1080, mao=(.10, .30, -.26), boca=12)), (2.95, dict(boca=3)),
    (3.30, dict(hip=(0, -.06, .66), giro=0, torce=0, inc=20, arco=16, az=0, el=1150, gD=0, gE=.5, kE=0, mao=(-.28, .36, -.02), livre=(.34, .26, -.26))),
    (3.70, dict(AGACHA, el=1168, hip=(0, -.12, .48))), (4.20, dict(AGACHA, el=1168)), atraso=.03)
FERIDO = Golpe(.50, (0, G), (.08, dict(hip=(0, -.20, .66), inc=-4, arco=4, giro=-46, torce=-34, tomba=-8, mao=(-.26, .00, -.18), el=52, kE=.0, livre=(.44, .22, .02), olha=(-18, 16), boca=24)),
    (.22, dict(hip=(0, -.18, .58), inc=20, olha=(6, 4), boca=12)), (.50, G), atraso=0.)


def do(golpe): return lambda t: golpe.pose(t)


# ---- a pinha rebatida: a esquerda a solta no ar e o bastão a manda (contato em 0,80 s)
REBATE = Golpe(1.45,
    (0, G), (.20, dict(hip=(0, -.08, .58), giro=-30, torce=-20, kE=0., livre=(.02, .24, -.10), el=40, az=-20, mao=(-.26, .10, -.20), gD=-.52, gE=-.26, olha=(14, 0))),
    (.32, dict(livre=(.10, .46, -.16))),
    (.44, dict(hip=(0, -.12, .62), livre=(.14, .56, .10), giro=-40, torce=-26, az=-90, el=54, mao=(-.32, -.02, -.02), olha=(-20, 0), boca=5, polo=(-1, .3, .1))),
    (.62, dict(hip=(0, -.14, .58), kE=1., gE=-.28, giro=-54, torce=-40, az=-128, el=44, mao=(-.32, -.06, .0), olha=(-10, 0), poloE=(.5, .1, -.8))),
    (.80, dict(hip=(.02, .10, .55), giro=2, torce=12, az=2, el=2, mao=(-.06, .40, -.12), pE=(.13, .34, 0, 10, 0), boca=22, olha=(0, 0), poloE=(.8, .2, -.6))),
    (.92, dict(giro=26, torce=32, az=104, el=26, mao=(.10, .22, -.02), pD=(.16, -.27, 0, 44, 22))), (1.08, dict(giro=28, torce=32, az=116, el=34, boca=8)), (1.45, G))
ONDE = [None]
def rebate(t):
    p = REBATE.pose(t)
    if t < .22: p.pinha = V(0, 0, -3.); return p
    def palma(tt):
        q = REBATE.pose(tt); R, X = q.resolve(); return X['dedos_E'] + R['mao_E'] @ V(0, 0, -.05)
    if ONDE[0] is None: C, U = REBATE.pose(.80).vara; ONDE[0] = (C + U * .55, palma(.44))
    alvo, mao0 = ONDE[0]
    if t < .44: p.pinha = palma(t)
    else:                                                       # sobe, para e cai até a altura do bastão
        u = min(1., (t - .44) / .36); p.pinha = mao0 + (alvo - mao0) * u + V(0, 0, 4 * .30 * u * (1 - u))
        if t > .80: p.pinha = p.pinha + V(0, -4. * (t - .80), 0)
    return p


# ---- marchas e esperas
def monta(d, T=9.):
    """Uma pose só, montada como nos golpes."""
    return Golpe(T, (0, d), (T, d), atraso=0.).pose(T / 2)
def guarda(t):
    """Guarda viva: o peso vai e vem, a ponta desenha um oito pequeno à altura do rosto do outro."""
    T = 1.8; a, b = onda(t, T), onda(t, T / 2)
    p = monta(g(hip=(.018 * a, -.05 + .022 * onda(t, T, .1), .63 + .014 * b), torce=-16 + 3 * a, arco=26 + 1.6 * b, az=10 + 5 * a, el=27 + 3.4 * onda(t, T / 2, .15), mao=(-.17, .05 + .012 * a, -.36 + .008 * b), boca=3 + 1.5 * b))
    p.rabo = (118 + 4 * a, 6 * a, [14, 2, -14, -34 + 4 * b, -46 + 6 * b], [7 * (.35 + .22 * j) * math.sin(2 * math.pi * t / T - .6 * j) for j in range(N_CAUDA)]); capa(p, t, T / 2, .5); return p
VEL_PASSO, T_PASSO = 1.5, .62
def passo(dx, df):
    """Passo de guarda (chassé): um pé abre, o outro junta, sem cruzar as pernas nem perder a ponta do inimigo."""
    def f(t):
        T = T_PASSO; u0 = t / T; ap = .56; L0 = VEL_PASSO * T * ap; frente = dx > 0 or df > 0; pes = {}
        for n, o, (x, y, yaw) in (('pE', 0. if frente else .42, (.12, .21, 12)), ('pD', .42 if frente else 0., (-.16, -.27, 62))):
            u = (u0 - o) % 1.
            if u < ap: s = u / ap; k = L0 * (.5 - s); z = 0; pi = curva(s, (0, 0), (.7, 0), (1, 20))
            else: s = (u - ap) / (1 - ap); k = L0 * (-.5 + s * s * (3 - 2 * s)); z = .06 * math.sin(math.pi * s); pi = curva(s, (0, 20), (.6, 4), (1, 0))
            # os dois pés não se cruzam: o vão entre eles respira com o passo
            px, py = x + dx * k * .92, y + df * k * .92; pes[n] = ((px if n == 'pE' else -px), py, z, yaw, pi)
        b = math.cos(4 * math.pi * (u0 - .12)); p = monta(g(pE=pes['pE'], pD=pes['pD'], hip=(.02 * dx, -.05 + .03 * df, .62 - .018 * b), tomba=5 * dx, inc=30 + 5 * df, az=10 + 3 * onda(t, T), el=27 + 2.5 * b))
        p.rabo = (118, -12 * dx + 6 * onda(t, T), [14, 2, -14, -34, -46], [6 * (.35 + .22 * j) * math.sin(2 * math.pi * t / T - .6 * j) for j in range(N_CAUDA)]); capa(p, t, T / 2, .7); return p
    return f
def parado(t):
    """De vigia: agachado ao lado do bastão em pé, a mão esquerda pendurada no joelho; olha para um lado e para o outro."""
    T = 4.; r, r2 = onda(t, T), onda(t, T / 2); lado = curva(t, (0, 0), (.9, 0), (1.25, 34), (2.05, 31), (2.4, -26), (3.2, -24), (3.6, 0), laco=T)
    p = monta(dict(AGACHA, hip=(.008 * r, -.16, .40 + .006 * r2), arco=34 + 1.8 * r2, torce=lado * .18, mao=(-.30 + .004 * r, .30, .02 - .006 * r2), olha=(-4 + 1.5 * r2, lado * .8), boca=1.5 + r2))
    p.rabo = (28, 14 + 6 * r, [26, 30, 12, 0, -6], [0, 4, 10, 22 + 4 * r2, 30 + 6 * r2, 34 + 8 * r2]); capa(p, t, T / 2, .4); return p
def cocar(t):
    """Tédio de macaco: coça o flanco com a mão esquerda, sem largar o bastão, e boceja."""
    T = 4.4; k = curva(t, (0, 0), (.45, 1), (2.4, 1), (2.85, 0), (T, 0)); bo = curva(t, (2.7, 0), (3.2, 1), (3.75, 1), (4.2, 0)); r2 = onda(t, 2.2); coc = math.sin(t * 21) * curva(t, (.5, 0), (.7, 1), (2.2, 1), (2.4, 0))
    p = monta(dict(AGACHA, hip=(-.02 * k, -.16, .40 + .006 * r2), arco=34 - 8 * bo + 1.8 * r2, inc=40 - 8 * bo, tomba=-9 * k, torce=8 * k, livre=(.30 - .04 * k, .34 - .32 * k + .02 * coc, -.44 + .20 * k + .035 * coc), poloE=(.9, .3 + .5 * k, -.3 + .2 * k), olha=(-4 - 26 * bo + 8 * k, 24 * k * onda(t, 2.4, .1)), boca=1.5 + 32 * bo))
    p.rabo = (28, 14, [26, 30, 12, 0, -6], [0, 4, 10, 22 + 6 * r2, 30 + 8 * r2, 34 + 10 * r2]); capa(p, t, 2.2, .4); return p


def perna(u, ap, passada, alto, x, yaw, sobe=(0, 22)):
    if u < ap: s = u / ap; return (x, passada * (.5 - s), 0, yaw, curva(s, (0, 0), (.62, 0), (1, sobe[1])))
    s = (u - ap) / (1 - ap); return (x, passada * (-.5 + s * s * (3 - 2 * s)), alto * math.sin(math.pi * s) ** .9, yaw, curva(s, (0, sobe[1]), (.35, sobe[1] * 1.15), (.85, 0), (1, 0)))
VEL_ANDAR, T_ANDAR = 1.25, .86
def andar(t):
    """Andar gingado de quem é dono da mata: joelhos dobrados, o bastão no ombro, o outro braço balançando."""
    T = T_ANDAR; f = t / T; ap = .60; L0 = VEL_ANDAR * T * ap; c, s = math.cos(2 * math.pi * f), math.sin(2 * math.pi * f); q = math.cos(4 * math.pi * (f - .08))
    p = monta(g(hip=(-.030 * s, .0, .665 - .020 * q), inc=20, arco=24, giro=9 * c, torce=-17 * c, tomba=4 * s, pE=perna(f % 1., ap, L0, .10, .10, 12), pD=perna((f + .5) % 1., ap, L0, .10, .11, 14),
                mao=(-.15, .27, -.04 + .008 * q), az=-14 + 3 * c, el=152 + 2 * q, gD=-.36, kE=0, livre=(.33, .10 - .24 * c, -.46 + .05 * abs(c)), poloE=(.7, 1, -.1), polo=(-.8, .1, -.8), olha=(0, 0), boca=2))
    p.rabo = (112, 9 * s, [16, 6, -14, -32, -42], [8 * (.35 + .22 * j) * math.sin(2 * math.pi * f - .55 * j) for j in range(N_CAUDA)]); capa(p, t, T / 2, .8); return p
VEL_CORRER, T_CORRER = 3.6, .50
def correr(t):
    """Corrida baixa de ataque: tronco deitado, bastão rente ao quadril apontado para a frente, a cauda de leme."""
    T = T_CORRER; f = t / T; ap = .33; L0 = VEL_CORRER * T * ap; c, s = math.cos(2 * math.pi * (f - .16)), math.sin(2 * math.pi * (f - .16)); q = math.cos(4 * math.pi * (f - .17))
    p = monta(g(hip=(-.02 * s, 0, .63 - .038 * q), inc=50, arco=14, giro=13 * c, torce=-24 * c, tomba=3 * s, pE=perna(f % 1., ap, L0, .26, .09, 6, (0, 50)), pD=perna((f + .5) % 1., ap, L0, .26, .09, 6, (0, 50)),
                mao=(-.31, -.06 + .06 * c, -.30 - .01 * q), az=4 + 3 * c, el=-4 + 3 * q, gD=-.02, kE=0, livre=(.30, .12 - .36 * c, -.32 + .10 * abs(c)), poloE=(.7, 1, .1), polo=(-.7, 1, .1), olha=(4, 0), boca=11))
    p.rabo = (106, 12 * s, [4, -4, -10, -14, -18], [6 * (.35 + .22 * j) * math.sin(2 * math.pi * f - .6 * j) for j in range(N_CAUDA)]); capa(p, t, T / 2, 1.3, 20); p.pende = .45; return p


def deita(p, C, U, pega=False):
    """O bastão num lugar do mundo, sem mão nenhuma."""
    p.vara = (np.asarray(C, float), unit(np.asarray(U, float)))
    if not pega: p.pega = {}
def atordoado(t):
    """Sentado no chão, mãos na cabeça, o bastão caído ao lado."""
    T = 1.5; p = Pose(); c, s = onda(t, T, .25), onda(t, T); sentado(p); p.hip += V(.025 * s, .015 * c, 0)
    p.add('quadril', E(y=4 * s, x=3 * c)); p.add('coluna2', E(x=3 * c, y=5 * s)); p.add('torax', E(y=5 * s)); p.add('pescoco', E(x=6, y=8 * s)); p.olhar = (16 + 8 * c, 14 * s, 8 * c)
    R, X = p.fk(); C = X['cabeca']; Rc = R['pescoco'] @ E(16 + 8 * c, 14 * s, 8 * c)
    for L, sg in (('_E', 1), ('_D', -1)):
        p.maos[L] = (C + Rc @ V(sg * .15, -.03, .16) + V(0, 0, .008 * onda(t, T / 2, .2 * sg)), V(sg * 1, -.3, .1), Rc @ E(z=sg * 96) @ E(y=sg * 56, x=20)); dedos(p, L, 30)
    deita(p, (-.52, -.12, .036), (.10, -1, 0))
    p.add('mandibula', E(x=14)); p.pende = .4; cauda(p, t, 30, [34, 22, 4, 0, 0], 4, T, lado=40 + 8 * s, volta=[0, 6, 14, 24, 30, 30]); capa(p, t, T, .8); return p
def dormir(t):
    """Dorme sentado, abraçado ao bastão em pé, a cabeça encostada nele; a cauda em volta dos pés."""
    T = 3.8; p = Pose(); r = onda(t, T); sentado(p, re=.08, alto=.265 + .004 * r, inc=20, arco=36 + 3 * r); p.add('torax', E(y=-5))
    p.add('pescoco', E(x=12, y=-4)); p.olhar = (44 - 2 * r, -20, 8); R, X = p.fk(); T0 = X['torax']; U = unit(V(-.015, .10, 1)); base_ = V(-.215, -.42, .03); C = base_ + U * MEIO_VARA; p.vara = (C, U)
    p.pega = {'_D': (-.16, 1., 1, None, V(-.6, -.2, -.9), None), '_E': (-.33, 1., 1, None, V(.9, .1, -.6), None)}
    p.add('mandibula', E(x=5 + 4 * max(r, 0))); p.pende = .3; cauda(p, t, 34, [36, 18, 2, 0, 0], 1, T, lado=50, volta=[0, 20, 34, 44, 48, 44]); capa(p, t, T, .25); return p
def morrer(t):
    """O golpe o levanta do chão; cai de costas, braços e pernas se abrem, o bastão voa, quica e rola até parar."""
    k = curva(t, (0, 0), (.08, 1), (.30, .7), (.5, 0)); q = curva(t, (.10, 0), (.36, .40), (.58, .92), (.66, 1), (2, 1)); qu = curva(t, (.58, 0), (.66, 0), (.76, 1), (.90, 0), (.98, .3), (1.08, 0)); m = curva(t, (.10, 0), (.55, 1), (2, 1))
    p = Pose(); tronco(p, .10 - .04 * m, .60 - .12 * m, 40 - 38 * m - 10 * k, 20 - 26 * m + 6 * qu)
    p.add('raiz', E(x=-90 * q)); p.raiz = V(0, .16 * m, .15 * q + .03 * qu + .10 * math.sin(math.pi * min(q, 1)))
    p.add('pescoco', E(x=-20 + 24 * m)); p.olhar = None; p.add('cabeca', E(x=-18 * k + 6 * m + 8 * qu, z=26 * m * q))
    # os braços: soltam a vara, sobem com o tranco e caem abertos, um ao lado do corpo e o outro acima da cabeça
    dedos(p, '_E', 34); dedos(p, '_D', 30); p.par('pontas', y=30); R, X = p.fk(); T0, Tr = X['torax'], R['torax']
    for L, sg, ks in (('_E', 1, ((0, .30, -.36, -.20), (.10, .40, -.46, .04), (.40, .50, -.40, .16), (.66, .56, .01, -.20), (.76, .55, -.05, -.19), (.90, .56, .02, -.22))),
                      ('_D', -1, ((0, .20, -.30, -.30), (.10, .36, -.44, .06), (.40, .44, -.34, .30), (.68, .42, .01, .40), (.78, .42, -.07, .39), (.94, .43, .02, .41)))):
        q3 = V(*(curva(t, *[(k_[0], k_[c]) for k_ in ks], (2, ks[-1][c])) for c in (1, 2, 3))); p.maos[L] = (T0 + Tr @ (q3 * V(sg, 1, 1)), Tr @ V(sg * .8, .05, -.5), None)
    fol = curva(t, (.10, 0), (.45, 1), (.62, .9), (.95, .2), (1.1, .28), (1.3, .16))
    for L, s, g_ in (('_E', 1, 1.), ('_D', -1, .7)):
        p.add('coxa' + L, E(x=-(40 + 50 * fol * g_), y=-s * (10 + 16 * m))); p.add('canela' + L, E(x=40 + 60 * fol * g_)); p.add('pe' + L, E(x=14))
    fundo = min(p.fk()[1][n + L][2] for n in ('pe', 'dedosp') for L in ('_E', '_D')); p.raiz = p.raiz + V(0, 0, max(0., .045 - fundo))
    # a vara: sobe girando, bate de ponta, tomba e rola um pouco
    x = curva(t, (0, -.24), (.5, -.62), (1.1, -.74), (1.6, -.78)); f = curva(t, (0, .30), (.5, .22), (1.6, .10)); z = curva(t, (0, .62), (.22, 1.05), (.56, .52), (.70, .60), (.92, .10), (1.0, .17), (1.10, .034), (1.6, .034))
    el = curva(t, (0, 27), (.30, 150), (.56, 235), (.72, 262), (.94, 352), (1.02, 366), (1.12, 360), (1.6, 360)); az = curva(t, (0, 10), (.6, 40), (1.1, 62), (1.6, 70)); a, e = math.radians(az), math.radians(el)
    U = V(math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)); z = max(z, .034 + abs(U[2]) * MEIO_VARA); deita(p, (x, -f, z), U)
    p.add('mandibula', E(x=4 + 24 * k + 12 * m)); p.pende = .75 * (1 - m); cai = curva(t, (.5, 0), (1.0, .35), (1.45, 1), (2, 1))
    cauda(p, t, (60 + 60 * k + 40 * m) * (1 - q) + (-128 * (1 - cai) - 97 * cai) * q, [20 * (1 - m), 10 * (1 - m) - 20 * k, 0, 0, 0], 10 * (1 - cai), .4, lado=10 + 14 * m, volta=[0] + [x_ * (1 - m) + 6 * cai for x_ in (4, 10, 22, 30, 34)]); capa(p, t, .4, 1 - m); return p


GOLPES = dict(ataque_1=ATAQUE_1, ataque_2=ATAQUE_2, estocada=ESTOCADA, combo=COMBO, salto=SALTO, recuo=RECUO, notar=NOTAR, provocar=PROVOCA, treino=TREINO, ferido=FERIDO)
CLIPES = dict(parado=(parado, 4.), cocar=(cocar, 4.4), andar=(andar, T_ANDAR), correr=(correr, T_CORRER), guarda=(guarda, 1.8), arremesso=(rebate, 1.45),
              passo_esq=(passo(1, 0), T_PASSO), passo_dir=(passo(-1, 0), T_PASSO), passo_frente=(passo(0, 1), T_PASSO), passo_tras=(passo(0, -1), T_PASSO),
              atordoado=(atordoado, 1.5), dormir=(dormir, 3.8), morrer=(morrer, 1.6), **{n: (do(x), x.dur) for n, x in GOLPES.items()})
ANT = {}


def torcida(Ra, U):
    """A orientação anterior, levada pelo caminho mais curto até o novo eixo."""
    return arco_rot(Ra[:, 2], U) @ Ra


def aplica(ro, rest, p, fr=None):
    R0, X0 = p.resolve(); fora = {}
    if p.vara is None: p.vara = (V(-.6, -.5, .8), V(0, 0, 1))
    C, U = p.vara; Rb = arco_rot(V(0, 0, 1), U)
    if 'vara' in ANT: Rb = torcida(ANT['vara'], U)               # sem rolar sobre si de um quadro para o outro
    ANT['vara'] = Rb; Rm, m = R0['mao_D'], B['mao_D'][0]; p.r['bastao'] = Rm.T @ Rb; fora['bastao'] = Rm.T @ (C - X0['mao_D']) - (B['bastao'][0] - m)
    p.r['pinha'] = np.eye(3); fora['pinha'] = p.pinha - B['pinha'][0]
    for n, b in ro.pose.bones.items():
        L = Matrix(p.r.get(n, np.eye(3)).tolist()); R = rest[n]; q = (R.inverted() @ L @ R).to_quaternion(); b.rotation_mode = 'QUATERNION'
        if fr is not None and n in ANT and q.dot(ANT[n]) < 0: q.negate()
        ANT[n] = q; b.rotation_quaternion = q; d = p.raiz if n == 'raiz' else p.hip if n == 'quadril' else fora.get(n)
        if d is not None: b.location = R.inverted() @ Vector(d)
        if fr is not None:
            b.keyframe_insert('rotation_quaternion', frame=fr)
            if d is not None: b.keyframe_insert('location', frame=fr)


if __name__ == '__main__':
    ro = bpy.data.objects['bugio_rig']; rest = {b.name: b.matrix_local.to_3x3() for b in ro.data.bones}
    for b in ro.data.bones: B[b.name] = (np.array(b.head_local), np.array(b.tail_local), b.parent.name if b.parent else None)
    B = dict(sorted(B.items(), key=lambda kv: len(ro.data.bones[kv[0]].parent_recursive)))
    dirs = [unit(B[f'cauda{j + 1}'][1] - B[f'cauda{j + 1}'][0]) for j in range(N_CAUDA)]
    RETO[:] = [arco_rot(dirs[0], V(0, 0, -1))] + [arco_rot(dirs[j], dirs[j - 1]) for j in range(1, N_CAUDA)]
    sc = bpy.context.scene; sc.render.fps = FPS; ro.animation_data_create(); acoes = {}
    quais = [a for a in sys.argv[sys.argv.index('--') + 1:] if a in CLIPES] if '--' in sys.argv else []
    for nome, (f, T) in CLIPES.items():
        if quais and nome not in quais: continue
        ac = bpy.data.actions.new('bugio_' + nome); ac.use_fake_user = True; ro.animation_data.action = ac; ANT.clear(); n = int(round(T * FPS * 2)); acoes[nome] = (ac, n); pior = (0., 0.)
        for i in range(n + 1):
            p = f(min(i / (2 * FPS), T)); aplica(ro, rest, p, i / 2 + 0); pior = max(pior, (p.erro, i / (2 * FPS)))
        print(f'[bug] {nome}: {n + 1} quadros; mão fora da vara: {pior[0] * 100:.1f} cm em {pior[1]:.2f} s')
        for c in ac.fcurves:
            for k in c.keyframe_points: k.interpolation = 'LINEAR'
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'bugio_anim.blend' if not quais else 'prova_' + quais[0] + '.blend'))
    if '--sem-fbx' not in sys.argv:
        o, l, v = bpy.data.objects['bugio'], bpy.data.objects['bugio_lod'], bpy.data.objects['bastao']; l.hide_set(False); l.hide_viewport = False; l.hide_render = False
        comum = dict(use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='NONE')
        def sel(*x):
            bpy.ops.object.select_all(action='DESELECT')
            for y in x: y.select_set(True)
            bpy.context.view_layer.objects.active = x[0]
        ro.animation_data.action = None
        for b in ro.pose.bones: b.rotation_mode = 'QUATERNION'; b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
        os.makedirs(os.path.join(JOGO, 'Animacoes'), exist_ok=True)
        sel(ro, o, l, v); bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'bugio.fbx'), bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', **comum)
        sel(ro)
        for nome, (ac, n) in acoes.items():
            ro.animation_data.action = ac; sc.frame_start = 0; sc.frame_end = n // 2; sc.render.fps = FPS
            bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'Animacoes', f'bugio_{nome}.fbx'), bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0., bake_anim_step=.5, object_types={'ARMATURE'}, **comum)
        import shutil; shutil.copy(os.path.join(OUT, 'bugio_cor.png'), os.path.join(JOGO, 'bugio_cor.png')); shutil.copy(os.path.join(OUT, 'bastao_cor.png'), os.path.join(JOGO, 'bugio_bastao.png'))
    print('[bug] clipes', len(acoes))
