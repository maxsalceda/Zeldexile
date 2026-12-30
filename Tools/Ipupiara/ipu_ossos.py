"""O esqueleto do Ipupiara: onde fica cada junta, medida nas fotos com régua, e a conta de pose.
Metros na escala do jogo, frente em -y, esquerda dele em +x ("_E"), pés em z = 0. O modelo é torto de nascença (cabeça virada, braço direito adiantado):
as juntas seguem o corpo como ele é, e a pose neutra da animação é que o endireita.

Uma pose é, para cada osso, um giro e um deslocamento nos eixos do MUNDO de repouso (x = arfar, y = rolar, z = guinar), aplicados na junta dele.
Assim nenhuma conta depende do giro próprio do osso no Blender."""
import numpy as np

V = lambda *a: np.array(a, float)

# espinha: da ponta da cauda (0) até o focinho; cada junta é o começo do osso que vem na direção da cabeça ou da cauda
TRONCO = [('raiz', None, V(0, 0, 0), V(0, -.6, 0)), ('corpo', 'raiz', V(0, -.5, 2.12), V(0, -.9, 2.12)),
          ('torax1', 'corpo', V(0, -.5, 2.15), V(0, -1.1, 2.17)), ('torax2', 'torax1', V(0, -1.1, 2.17), V(0, -1.7, 2.18)), ('torax3', 'torax2', V(0, -1.7, 2.18), V(.05, -2.2, 2.2)),
          ('pescoco1', 'torax3', V(.05, -2.2, 2.2), V(.18, -2.62, 2.2)), ('pescoco2', 'pescoco1', V(.18, -2.62, 2.2), V(.31, -3.0, 2.17)), ('cabeca', 'pescoco2', V(.31, -3.0, 2.17), V(.85, -4.45, 2.07)),
          ('lombar', 'corpo', V(0, -.5, 2.15), V(0, .1, 2.16)), ('bacia', 'lombar', V(0, .1, 2.16), V(-.02, .8, 2.08))]
_c = [V(-.02, .8, 2.08), V(-.05, 1.2, 1.99), V(-.04, 1.58, 1.91), V(-.04, 1.94, 1.85), V(-.04, 2.29, 1.81), V(-.03, 2.62, 1.78), V(-.04, 2.93, 1.77), V(-.05, 3.22, 1.77), V(-.07, 3.5, 1.77), V(-.1, 3.95, 1.77)]
CAUDA = [(f'cauda{i + 1}', f'cauda{i}' if i else 'bacia', _c[i], _c[i + 1]) for i in range(9)]


def fio(nome, pai, pts):
    return [(f'{nome}{i + 1}', f'{nome}{i}' if i else pai, pts[i], pts[i + 1]) for i in range(len(pts) - 1)]


NADADEIRAS = fio('leque_alto', 'cauda8', [V(-.06, 3.4, 1.95), V(-.1, 3.72, 2.35), V(-.13, 4.08, 2.8), V(-.16, 4.48, 3.2)]) + fio('leque_baixo', 'cauda8', [V(-.06, 3.36, 1.62), V(-.07, 3.62, 1.22), V(-.07, 3.95, .82), V(-.08, 4.42, .45)]) \
    + fio('dorsal', 'lombar', [V(.0, -.3, 2.95), V(-.05, .1, 3.3), V(-.12, .5, 3.56), V(-.19, .97, 3.82)])

# a mandíbula gira em volta da linha dos dois cantos da boca, um pouco atrás deles
FACE = [('mandibula', 'cabeca', V(.4, -2.98, 1.78), V(.62, -3.85, 1.3)), ('lingua1', 'mandibula', V(.46, -3.12, 1.62), V(.53, -3.38, 1.5)), ('lingua2', 'lingua1', V(.53, -3.38, 1.5), V(.6, -3.68, 1.38)),
        ('labio_E', 'cabeca', V(.98, -3.7, 1.98), V(.93, -3.75, 1.8)), ('labio_D', 'cabeca', V(.24, -3.95, 1.98), V(.3, -3.95, 1.8)), ('cenho_E', 'cabeca', V(.98, -3.35, 2.3), V(1.0, -3.75, 2.2)), ('cenho_D', 'cabeca', V(.02, -3.5, 2.3), V(.2, -3.95, 2.2)),
        ('guelra_E', 'pescoco1', V(.95, -2.35, 1.95), V(.95, -2.75, 1.9)), ('guelra_D', 'pescoco1', V(-.55, -2.3, 1.95), V(-.4, -2.75, 1.9)), ('garganta', 'pescoco2', V(.25, -2.75, 1.75), V(.3, -2.8, 1.35)),
        ('peito', 'torax2', V(0, -1.4, 1.6), V(0, -1.45, 1.1)), ('barriga', 'corpo', V(0, -.4, 1.7), V(0, -.4, 1.3)), ('costela_E', 'torax1', V(.5, -.7, 2.1), V(1.05, -.6, 1.95)), ('costela_D', 'torax1', V(-.5, -.7, 2.1), V(-1.05, -.6, 1.95))]

# patas: juntas e pontas das garras (dedo1 = o de dentro)
PATAS = {
    'E': dict(escapula=V(.5, -1.45, 2.65), ombro=V(.95, -1.72, 1.92), cotovelo=V(1.3, -1.52, 1.17), punho=V(1.5, -2.25, .54), palma=V(1.6, -2.58, .24),
              dedos=[(V(1.19, -2.67, .26), V(1.1, -2.98, .05)), (V(1.68, -2.95, .26), V(1.76, -3.28, .05)), (V(1.9, -2.78, .26), V(2.14, -3.0, .06)), (V(1.95, -2.47, .28), V(2.21, -2.56, .07))], esporao=(V(1.44, -2.22, .34), V(1.38, -2.03, .1)),
              quadril=V(.6, .42, 1.9), joelho=V(1.05, .27, 1.2), jarrete=V(1.4, 1.05, .68), sola=V(1.6, .86, .22),
              garras=[(V(1.29, .84, .24), V(1.13, .58, .03)), (V(1.53, .65, .25), V(1.49, .36, .04)), (V(1.8, .71, .25), V(1.98, .48, .04)), (V(1.93, .99, .25), V(2.19, .86, .04))]),
    'D': dict(escapula=V(-.5, -1.5, 2.65), ombro=V(-.95, -1.85, 1.92), cotovelo=V(-1.38, -1.78, 1.15), punho=V(-1.57, -2.32, .54), palma=V(-1.58, -2.62, .24),
              dedos=[(V(-1.17, -2.65, .25), V(-.99, -2.88, .03)), (V(-1.53, -2.96, .24), V(-1.52, -3.3, .02)), (V(-1.81, -2.86, .23), V(-1.94, -3.16, .03)), (V(-1.94, -2.55, .24), V(-2.16, -2.72, .03))], esporao=(V(-1.5, -2.26, .34), V(-1.42, -2.1, .12)),
              quadril=V(-.6, .42, 1.9), joelho=V(-1.02, .27, 1.18), jarrete=V(-1.22, .98, .68), sola=V(-1.48, .68, .2),
              garras=[(V(-1.08, .53, .22), V(-.93, .26, .03)), (V(-1.42, .38, .21), V(-1.5, .09, .03)), (V(-1.68, .54, .2), V(-1.89, .31, .03)), (V(-1.77, .79, .17), V(-2.02, .66, .01))])}


def _pata(l):
    p = PATAS[l]; r = []; m = lambda a, b, t=.5: a + (b - a) * t
    r += [('escapula', 'torax2', p['escapula'], p['ombro']), ('braco', 'escapula', p['ombro'], p['cotovelo']), ('braco_torce', 'braco', p['ombro'], m(p['ombro'], p['cotovelo'])), ('antebraco', 'braco', p['cotovelo'], p['punho']),
          ('antebraco_torce', 'antebraco', m(p['cotovelo'], p['punho']), p['punho']), ('cotovelo', 'braco', p['cotovelo'], p['cotovelo'] + V(0, .25, .05)), ('mao', 'antebraco', p['punho'], p['palma']), ('esporao', 'mao', *p['esporao'])]
    for i, (b, t) in enumerate(p['dedos']): j = m(b, p['palma'], .62) + V(0, 0, .04); r += [(f'dedo{i + 1}', 'mao', j, b), (f'garra{i + 1}', f'dedo{i + 1}', b, t)]
    r += [('coxa', 'bacia', p['quadril'], p['joelho']), ('coxa_torce', 'coxa', p['quadril'], m(p['quadril'], p['joelho'])), ('canela', 'coxa', p['joelho'], p['jarrete']), ('canela_torce', 'canela', m(p['joelho'], p['jarrete']), p['jarrete']),
          ('joelho', 'coxa', p['joelho'], p['joelho'] + V(0, -.25, .05)), ('pe', 'canela', p['jarrete'], p['sola'])]
    for i, (b, t) in enumerate(p['garras']): j = m(b, p['sola'], .62) + V(0, 0, .04); r += [(f'artelho{i + 1}', 'pe', j, b), (f'unha{i + 1}', f'artelho{i + 1}', b, t)]
    com = {n for n, *_ in r}; return [(f'{n}_{l}', f'{q}_{l}' if q in com else q, h, t) for n, q, h, t in r]


# espinhos que se eriçam: ponta e base, achados na malha pelo que sobra do corpo alisado; o pai é o osso que manda na base
ESPINHOS = [('crista1', 'cabeca', (.57, -3.44, 2.67), (.56, -3.6, 2.42)), ('crista2', 'cabeca', (.44, -3.1, 2.83), (.47, -3.25, 2.5)), ('crista3', 'pescoco2', (.21, -2.41, 3.2), (.29, -2.75, 2.72)),
            ('crista4', 'torax3', (.09, -1.95, 3.21), (.16, -2.22, 2.9)), ('crista5', 'torax2', (-.03, -1.23, 3.44), (.05, -1.68, 3.02)), ('crista6', 'torax1', (-.08, -.78, 3.36), (-.02, -1.05, 3.08)),
            ('nuca_E', 'pescoco2', (.76, -2.46, 2.81), (.7, -2.75, 2.55)), ('nuca_D', 'pescoco2', (-.37, -2.57, 2.85), (-.12, -2.86, 2.55)), ('bochecha_E', 'cabeca', (1.13, -2.68, 2.38), (.94, -2.98, 2.3)), ('bochecha_D', 'cabeca', (-.63, -2.84, 2.38), (-.25, -3.1, 2.3)),
            ('gola_E', 'torax3', (.9, -2.0, 2.78), (.75, -2.42, 2.56)), ('gola_D', 'torax3', (-.8, -1.96, 2.79), (-.5, -2.28, 2.62)), ('lombo1_E', 'torax2', (1.02, -1.32, 2.87), (.8, -1.78, 2.68)), ('lombo1_D', 'torax2', (-1.06, -1.45, 2.87), (-.7, -1.7, 2.7)),
            ('lombo2_E', 'torax1', (.71, -.95, 2.95), (.57, -1.28, 2.83)), ('lombo2_D', 'torax1', (-.54, -.94, 3.17), (-.35, -1.22, 2.97)), ('lombo3_E', 'torax1', (1.12, -.13, 2.76), (.86, -.68, 2.66)), ('lombo3_D', 'torax1', (-.81, -.4, 3.18), (-.57, -.7, 2.97)),
            ('lombo4_E', 'lombar', (.59, .2, 2.88), (.46, -.2, 2.79)), ('lombo4_D', 'lombar', (-.54, .06, 3.16), (-.38, -.32, 3.0)), ('lombo5_D', 'lombar', (-1.07, -.14, 2.77), (-.84, -.58, 2.7)),
            ('asa1_E', 'torax1', (1.34, -.92, 2.6), (1.07, -1.15, 2.46)), ('asa1_D', 'torax2', (-1.53, -1.36, 2.17), (-1.17, -1.6, 2.2)), ('asa2_E', 'torax1', (1.74, -.24, 1.96), (1.38, -.68, 2.08)), ('asa2_D', 'torax1', (-1.57, -.43, 2.4), (-1.22, -.9, 2.46)),
            ('asa3_D', 'torax1', (-1.63, -.21, 1.9), (-1.32, -.64, 2.07)), ('asa4_E', 'lombar', (1.15, .23, 2.09), (.88, -.12, 2.25)), ('asa4_D', 'lombar', (-1.21, .02, 1.96), (-1.05, -.32, 2.15)),
            ('anca1_D', 'bacia', (-1.04, .51, 2.23), (-.83, .14, 2.35)), ('anca1_E', 'bacia', (.83, 1.06, 2.16), (.64, .63, 2.27)), ('anca2_D', 'bacia', (-.83, .53, 2.61), (-.64, .17, 2.6)),
            ('rabo1', 'bacia', (-.17, 1.05, 2.91), (-.16, .63, 2.7)), ('rabo2', 'cauda1', (-.11, 1.46, 2.7), (-.09, 1.08, 2.47)), ('rabo3', 'cauda3', (0, 2.34, 2.75), (-.03, 1.9, 2.32)), ('rabo4', 'cauda5', (-.01, 2.58, 2.27), (-.04, 2.3, 2.05)), ('rabo5', 'cauda6', (-.04, 2.87, 2.14), (-.05, 2.72, 1.95)),
            ('flanco1_E', 'cauda1', (.59, 1.37, 2.09), (.42, 1.07, 2.19)), ('flanco1_D', 'cauda1', (-.69, 1.31, 2.18), (-.52, .94, 2.28)), ('flanco2_E', 'cauda3', (.55, 1.86, 1.86), (.38, 1.6, 1.94)), ('flanco2_D', 'cauda2', (-.64, 1.67, 1.9), (-.45, 1.47, 2.0)),
            ('gancho_E', 'cauda3', (.38, 2.1, 1.26), (.3, 1.84, 1.52)), ('gancho_D', 'cauda3', (-.47, 2.09, 1.26), (-.37, 1.81, 1.53)),
            ('codeira1_E', 'braco_E', (1.6, -.83, 1.62), (1.43, -1.36, 1.36)), ('codeira1_D', 'braco_D', (-1.61, -1.97, 1.93), (-1.42, -1.97, 1.5)), ('codeira2_E', 'antebraco_E', (1.57, -1.03, 1.08), (1.46, -1.48, 1.02)), ('codeira2_D', 'antebraco_D', (-1.39, -1.3, .99), (-1.44, -1.68, 1.0))]
ESPINHOS = [(n, p, V(*t), V(*b)) for n, p, t, b in ESPINHOS]

OSSOS = TRONCO + CAUDA + NADADEIRAS + FACE + _pata('E') + _pata('D') + [(n, p, b, t) for n, p, t, b in ESPINHOS]
NOMES = [o[0] for o in OSSOS]; IND = {n: i for i, n in enumerate(NOMES)}; PAI = [IND[o[1]] if o[1] else -1 for o in OSSOS]
CAB = np.array([o[2] for o in OSSOS]); PONTA = np.array([o[3] for o in OSSOS])
assert len(set(NOMES)) == len(NOMES)
# ordem em que o pai sempre vem antes
_ord = []; _fila = [i for i, p in enumerate(PAI) if p < 0]
while _fila: k = _fila.pop(0); _ord.append(k); _fila += [i for i, p in enumerate(PAI) if p == k]
ORDEM = _ord


# --- contas de giro -----------------------------------------------------------------------------------------------
def gira(eixo, graus):
    a = np.asarray(eixo, float); a = a / np.linalg.norm(a); t = np.radians(graus); c, s = np.cos(t), np.sin(t); x, y, z = a
    return np.array([[c + x * x * (1 - c), x * y * (1 - c) - z * s, x * z * (1 - c) + y * s], [y * x * (1 - c) + z * s, c + y * y * (1 - c), y * z * (1 - c) - x * s], [z * x * (1 - c) - y * s, z * y * (1 - c) + x * s, c + z * z * (1 - c)]])


def euler(arfa=0, rola=0, guina=0):
    """arfa > 0 ergue o que está à frente da junta (o focinho sobe); rola > 0 baixa a esquerda dele; guina > 0 vira a frente para a esquerda dele."""
    return gira((0, 0, 1), guina) @ gira((1, 0, 0), -arfa) @ gira((0, 1, 0), rola)


def arco(a, b):
    """O giro mais curto que leva a direção a até b."""
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); v = np.cross(a, b); c = float(a @ b); s = np.linalg.norm(v)
    if s < 1e-9: return np.eye(3) if c > 0 else gira(np.cross(a, V(1, 0, 0) if abs(a[0]) < .9 else V(0, 1, 0)), 180)
    return gira(v, np.degrees(np.arctan2(s, c)))


def quat(R):
    t = np.trace(R)
    if t > 0: s = np.sqrt(t + 1) * 2; q = [s / 4, (R[2, 1] - R[1, 2]) / s, (R[0, 2] - R[2, 0]) / s, (R[1, 0] - R[0, 1]) / s]
    else:
        i = int(np.argmax(np.diag(R))); j, k = (i + 1) % 3, (i + 2) % 3; s = np.sqrt(max(R[i, i] - R[j, j] - R[k, k] + 1, 1e-12)) * 2; q = [0] * 4; q[0] = (R[k, j] - R[j, k]) / s; q[i + 1] = s / 4; q[j + 1] = (R[j, i] + R[i, j]) / s; q[k + 1] = (R[k, i] + R[i, k]) / s
    q = np.array(q); return q / np.linalg.norm(q)


def matriz(q):
    w, x, y, z = q / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def fracao(R, t):
    """Uma parte do giro R (0 = nada, 1 = todo), pelo caminho curto."""
    q = quat(R); q = q if q[0] >= 0 else -q; a = 2 * np.arccos(np.clip(q[0], -1, 1)); s = np.linalg.norm(q[1:])
    return np.eye(3) if s < 1e-9 else gira(q[1:], np.degrees(a * t))


def torcao(R, eixo):
    """Quanto R torce em volta do eixo, em graus (o resto do giro é balanço)."""
    q = quat(R); a = eixo / np.linalg.norm(eixo); d = float(q[1:] @ a); return np.degrees(2 * np.arctan2(d, q[0]) + np.pi) % 360 - 180


class Pose:
    """Giros locais por osso e a conta que os leva ao mundo. R[i], T[i] = giro e deslocamento do osso i na junta dele, em eixos de repouso."""

    def __init__(s):
        n = len(OSSOS); s.R = np.repeat(np.eye(3)[None], n, 0); s.T = np.zeros((n, 3)); s.G = np.zeros((n, 3, 3)); s.O = np.zeros((n, 3))

    def poe(s, nome, R=None, T=None, soma=False):
        i = IND[nome]
        if R is not None: s.R[i] = s.R[i] @ R if soma else R
        if T is not None: s.T[i] = s.T[i] + T if soma else np.asarray(T, float)
        return s

    def resolve(s, so=None):
        """Mundo de todos os ossos (ou só do ramo pedido): ponto p do osso i vai para G[i] @ (p - CAB[i]) + O[i]."""
        for i in ORDEM if so is None else so:
            p = PAI[i]
            if p < 0: s.G[i] = s.R[i]; s.O[i] = CAB[i] + s.T[i]
            else: s.O[i] = s.G[p] @ (CAB[i] + s.T[i] - CAB[p]) + s.O[p]; s.G[i] = s.G[p] @ s.R[i]
        return s

    def ponto(s, nome, p): i = IND[nome]; return s.G[i] @ (np.asarray(p, float) - CAB[i]) + s.O[i]

    def mundo(s, nome, G):
        """Dá ao osso um giro de mundo; o pai precisa estar resolvido."""
        i = IND[nome]; p = PAI[i]; s.R[i] = s.G[p].T @ G; s.O[i] = s.G[p] @ (CAB[i] + s.T[i] - CAB[p]) + s.O[p]; s.G[i] = G


RAMO = {}


def ramo(nome):
    """O osso e tudo o que pende dele, na ordem certa."""
    if nome not in RAMO:
        com = {IND[nome]}; r = []
        for i in ORDEM:
            if i in com or PAI[i] in com: com.add(i); r.append(i)
        RAMO[nome] = r
    return RAMO[nome]


def dobra(pose, coxa, canela, pe, alvo, giro_pe, polo, folga=.985):
    """Dois ossos até o alvo (posição da junta do pé no mundo), o joelho para o lado do polo (direção no mundo). Devolve o quanto faltou."""
    a, b, c = IND[coxa], IND[canela], IND[pe]; pose.resolve([a]); O = pose.O[a]; l1 = np.linalg.norm(CAB[b] - CAB[a]); l2 = np.linalg.norm(CAB[c] - CAB[b]); d = alvo - O; D = np.linalg.norm(d); falta = max(0., D - (l1 + l2) * folga)
    D = np.clip(D, abs(l1 - l2) * 1.05 + 1e-3, (l1 + l2) * folga); u = d / np.linalg.norm(d); w = polo - u * float(polo @ u); w /= np.linalg.norm(w); ca = (l1 * l1 + D * D - l2 * l2) / (2 * l1 * D); K = O + u * (l1 * ca) + w * (l1 * np.sqrt(max(0, 1 - ca * ca))); F = O + u * D
    # o plano da perna em repouso vira o plano da perna agora: assim o osso não torce à toa
    def base(x, n): x = x / np.linalg.norm(x); n = n - x * float(n @ x); n /= np.linalg.norm(n); return np.array([x, n, np.cross(x, n)]).T
    r1, r2 = CAB[b] - CAB[a], CAB[c] - CAB[b]; nr = np.cross(r1, r2); n = np.cross(K - O, F - K)
    if np.linalg.norm(n) < 1e-6: n = np.cross(w, u)
    pose.mundo(coxa, base(K - O, n) @ base(r1, nr).T); pose.mundo(canela, base(F - K, n) @ base(r2, nr).T); pose.mundo(pe, giro_pe); return falta
