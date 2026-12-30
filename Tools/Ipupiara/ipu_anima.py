"""Os movimentos do Ipupiara, escritos em cima dos controles do esqueleto (corpo, espinha, cauda, boca, quatro patas) e gravados quadro a quadro.
Cada clipe é uma função que devolve curvas no tempo; as patas no chão são presas por conta, a cauda e a nadadeira seguem com atraso de mola, e nos mergulhos o
corpo inteiro corre por uma trilha, como golfinho: o focinho passa e o resto vem pelo mesmo lugar.
Uso: blender -b Builds/ipupiara/rig.blend --python Tools/Ipupiara/ipu_anima.py [-- clipe,clipe]   -> Builds/ipupiara/clipes/*.npz e clipes.json
As medidas que o jogo precisa saber (duração, velocidade, instante do golpe) saem em clipes.json; mudou aqui, mude em Domain/Ipupiara.cs (IpupiaraTests cobra)."""
import json, os, sys
if hasattr(sys.stdout, 'reconfigure'): sys.stdout.reconfigure(encoding='utf-8')
import numpy as np
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI)
from ipu_ossos import *
FPS = 30; RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..')); OUT = os.path.join(RAIZ, 'Builds', 'ipupiara', 'clipes')
TAU = 2 * np.pi; sen = lambda a: np.sin(TAU * a); cos = lambda a: np.cos(TAU * a)
liso = lambda x: (lambda t: t * t * (3 - 2 * t))(np.clip(x, 0, 1))
PATA = ('FE', 'FD', 'TE', 'TD')  # frente e trás, esquerda e direita


def k(t, *ch):
    """Curva pelas chaves (tempo, valor): cúbica que nunca passa do valor pedido e chega macia nos extremos."""
    T = np.array([c[0] for c in ch], float); Y = np.array([c[1] for c in ch], float); h = np.diff(T); d = np.diff(Y) / h; m = np.zeros(len(T))
    for i in range(1, len(T) - 1):
        if d[i - 1] * d[i] > 0: a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; m[i] = (a + b) / (a / d[i - 1] + b / d[i])
    x = np.clip(t, T[0], T[-1]); i = np.clip(np.searchsorted(T, x, 'right') - 1, 0, len(h) - 1); u = (x - T[i]) / h[i]
    return Y[i] * (1 + 2 * u) * (1 - u) ** 2 + m[i] * h[i] * u * (1 - u) ** 2 + Y[i + 1] * u * u * (3 - 2 * u) + m[i + 1] * h[i] * u * u * (u - 1)


class Clipe:
    """Curvas de um clipe. Ângulos em graus, distâncias em metros; frente é -y, então 'avante' positivo anda para a frente."""

    def __init__(s, dur, laco=False):
        dur = round(dur * FPS) / FPS; s.dur, s.laco = dur, laco; s.n = int(round(dur * FPS)) + 1; s.t = np.arange(s.n) / FPS; s.f = s.t / dur; z = lambda: np.zeros(s.n); s.info = {}
        for c in ('x avante z arfa rola guina ta tg tr pa pg pr ca cg cr la lg lr boca lingua labio cenho erica guelra respira dorsal leque'.split()): setattr(s, c, z())
        s.cg_ = np.zeros((9, s.n)); s.ca_ = np.zeros((9, s.n)); s.cr_ = np.zeros((9, s.n)); s.p = {q: dict(x=z(), av=z(), z=z(), arfa=z(), guina=z(), rola=z(), livre=z(), curl=z(), abre=z()) for q in PATA}; s.mola = (15., 8., .75)

    def cauda(s, onda=None, amp=None, fase=0., passo=.075, arfa=None, base=1.):
        """Onda que corre da raiz para a ponta: cada junta repete a anterior um pouco depois."""
        for i in range(9):
            if onda is not None: s.cg_[i] += amp * (base + i * .11) * onda(fase - i * passo)
            if arfa is not None: s.ca_[i] += arfa

    def todas(s, **c):
        for q in PATA:
            for a, v in c.items(): s.p[q][a] = s.p[q][a] + v
        return s


def mola(x, w, z, laco):
    """Seguidor de segunda ordem: a parte chega depois do dono e passa um pouco do ponto."""
    n = len(x); y = np.empty(n); sub = 6; h = 1 / FPS / sub
    voltas = 3 if laco else 1; p, v = x[0], 0.
    for r in range(voltas):
        for i in range(n):
            y[i] = p
            if i < n - 1:
                for j in range(sub): a = x[i] + (x[i + 1] - x[i]) * (j + 1) / sub; v += (w * w * (a - p) - 2 * z * w * v) * h; p += v * h
    if laco: y[-1] = y[0]
    return y


NEUTRO = dict(FE=PATAS['E']['punho'], FD=PATAS['D']['punho'], TE=PATAS['E']['jarrete'], TD=PATAS['D']['jarrete'])
PIVO = dict(FE=(V(1.66, -2.78, 0), V(1.44, -2.05, 0)), FD=(V(-1.55, -2.8, 0), V(-1.5, -2.1, 0)), TE=(V(1.57, .76, 0), V(1.55, 1.42, 0)), TD=(V(-1.44, .52, 0), V(-1.42, 1.25, 0)))
FECHA = 26.; EIXO_BOCA = (.96, .27, 0)
_eixo_espinho = {}
for _n, _p, _t, _b in ESPINHOS:
    _l = _n[-2:]; _r = V(0, 0, 1) if _l not in ('_E', '_D') else (V(1, 0, .7) if _l == '_E' else V(-1, 0, .7)); _eixo_espinho[_n] = np.cross(_t - _b, _r)


def monta(c, i, falta):
    """Um quadro do clipe virado em pose."""
    g = lambda a: float(getattr(c, a)[i]); p = Pose()
    p.poe('corpo', euler(g('arfa'), g('rola'), g('guina')), V(g('x'), -g('avante'), g('z')))
    for n in ('torax1', 'torax2', 'torax3'): p.poe(n, euler(g('ta'), g('tr'), g('tg')))
    for n in ('pescoco1', 'pescoco2'): p.poe(n, euler(g('pa'), g('pr'), g('pg') - 7))
    p.poe('cabeca', euler(g('ca'), g('cr'), g('cg') - 7)); [p.poe(n, euler(g('la'), g('lr'), -g('lg'))) for n in ('lombar', 'bacia')]
    # na cauda e na lombar o osso aponta para trás: guinar para a esquerda leva a ponta para a esquerda
    for j in range(9): p.poe(f'cauda{j + 1}', euler(-c.ca_[j, i], c.cr_[j, i], -c.cg_[j, i]))
    for a in 'alto', 'baixo':
        for j in 1, 2, 3: p.poe(f'leque_{a}{j}', gira((0, 0, 1), -g('leque') * j * .5))
    for j in 1, 2, 3: p.poe(f'dorsal{j}', gira((0, 1, 0), g('dorsal') * j * .5) @ euler(arfa=-g('erica') * 5))
    p.poe('mandibula', gira(EIXO_BOCA, g('boca') - FECHA)); p.poe('lingua1', gira(EIXO_BOCA, -g('lingua') * .5)); p.poe('lingua2', gira(EIXO_BOCA, -g('lingua')))
    for l, s in (('E', 1), ('D', -1)):
        p.poe(f'labio_{l}', T=V(.01 * s, 0, .055) * g('labio')); p.poe(f'cenho_{l}', T=V(0, 0, -.05) * g('cenho')); p.poe(f'guelra_{l}', gira((0, 0, 1), g('guelra') * 9 * s), V(.05 * s, 0, 0) * g('guelra')); p.poe(f'costela_{l}', T=V(.07 * s, 0, .02) * g('respira'))
    p.poe('barriga', T=V(0, 0, -.06) * g('respira')); p.poe('peito', T=V(0, -.02, -.05) * g('respira')); p.poe('garganta', T=V(0, 0, -.05) * (g('respira') * .5 + max(0, g('boca') - 25) / 30))
    for n in _eixo_espinho: p.poe(n, gira(_eixo_espinho[n], g('erica') * (24 if n[:4] not in ('code', 'boch') else 10)))
    p.resolve(); ic = IND['corpo']; Gc = p.G[ic]
    for q in PATA:
        r = c.p[q]; v = {a: float(r[a][i]) for a in r}; l = q[1]; s = 1 if l == 'E' else -1; tras = q[0] == 'T'
        R = euler(v['arfa'], v['rola'] * s, v['guina'] * s); piv = PIVO[q][0 if v['arfa'] < 0 else 1]; desl = V(v['x'] * s, -v['av'], v['z']); chao = piv + R @ (NEUTRO[q] - piv) + desl
        # presa ao corpo (nado, salto): o alvo viaja com a bacia ou com o peito
        dono = IND['bacia'] if tras else IND['torax2']; no_corpo = p.G[dono] @ (NEUTRO[q] + desl - CAB[dono]) + p.O[dono]; u = v['livre']; alvo = chao * (1 - u) + no_corpo * u; Rq = matriz((lambda a, b: a * (1 - u) + b * u * (1 if a @ b > 0 else -1))(quat(R), quat(p.G[dono] @ R))) if u > 0 else R
        if not tras:
            d = alvo - (p.G[dono] @ (NEUTRO[q] - CAB[dono]) + p.O[dono]); d = p.G[dono].T @ d; p.poe(f'escapula_{l}', gira((1, 0, 0), np.clip(-d[1] * -11, -16, 16)) @ gira((0, 1, 0), np.clip(-d[2] * 9, -12, 12) * s), V(0, np.clip(d[1] * .1, -.1, .1), np.clip(d[2] * .1, -.08, .12))); p.resolve(ramo(f'escapula_{l}')); polo = Gc @ V(.35 * s, 1, .15); ossos = (f'braco_{l}', f'antebraco_{l}', f'mao_{l}')
        else: polo = Gc @ V(.35 * s, -1, .1); ossos = (f'coxa_{l}', f'canela_{l}', f'pe_{l}')
        e = dobra(p, *ossos, alvo, Rq, polo)
        if u < .05 and e > falta.get(q, (0, 0))[0]: falta[q] = (e, i)
        a, b, m = ossos; ib = IND[b]; p.poe(f'{"joelho" if tras else "cotovelo"}_{l}', fracao(p.R[ib], .5)); eixo = CAB[IND[m]] - CAB[ib]; tw = np.clip(torcao(p.R[IND[m]], eixo), -70, 70); p.poe(f'{b[:-2]}_torce_{l}', gira(eixo, tw * .5)); eixo = CAB[ib] - CAB[IND[a]]; tw = np.clip(torcao(p.R[IND[a]], eixo), -60, 60); p.poe(f'{a[:-2]}_torce_{l}', gira(eixo, -tw * .5))
        pisa = (1 - liso(v['z'] / .15)) * (1 - u)  # no chão os dedos ficam deitados enquanto o calcanhar sobe
        for j in 1, 2, 3, 4:
            ab = (j - 2.5) * v['abre'] * 7 * s; d1, g1 = (f'artelho{j}_{l}', f'unha{j}_{l}') if tras else (f'dedo{j}_{l}', f'garra{j}_{l}'); p.poe(d1, gira((0, 0, 1), ab) @ gira((1, 0, 0), v['curl'] * (26 - 20 * pisa) + min(v['arfa'], 0) * .95 * pisa)); p.poe(g1, gira((1, 0, 0), v['curl'] * (34 - 22 * pisa)))
        if not tras: p.poe(f'esporao_{l}', gira((1, 0, 0), -v['curl'] * 20))
    return p.resolve()


# ---------------------------------------------------------------------------------------- passo
def pisada(f, apoio):
    """Uma pata no ciclo (0 = toca o chão): onde ela está (+.5 à frente, -.5 atrás), quanto se ergue e quanto o calcanhar levanta."""
    f = f % 1; ch = f < apoio; e = np.where(ch, .5 - f / apoio, 0.); u = np.clip((f - apoio) / (1 - apoio), 0, 1); v = -(1 - apoio) / apoio  # velocidade do chão, medida na escala do voo: a pata pousa já andando com ele
    h = -.5 * (1 + 2 * u) * (1 - u) ** 2 + v * u * (1 - u) ** 2 + .5 * u * u * (3 - 2 * u) + v * u * u * (u - 1); av = np.where(ch, e, h); alt = np.where(ch, 0, np.sin(np.pi * u ** .8) ** 1.5)
    ar = np.where(ch, -np.clip((f / apoio - .72) / .28, 0, 1) ** 1.6 * 34, 0) + np.where(ch, 0, k(u, (0, -34), (.3, -48), (.72, 6), (.9, 14), (1, 0))); return av, alt, ar


def marcha(dur, vel, apoio, fases, gira_s=0., alto=.34, lat=0., vies=(-.2, .12)):
    c = Clipe(dur, True); passada = vel * dur * apoio; giro = gira_s * dur * apoio
    for q, f0 in zip(PATA, fases):
        av, alt, ar = pisada(c.f - f0, apoio); r = c.p[q]; a = np.radians(av * giro); n = NEUTRO[q]; s = 1 if q[1] == 'E' else -1
        # girar no lugar: a pata no chão corre em arco em volta do corpo
        X = n[0] * np.cos(a) - n[1] * np.sin(a) - n[0]; Y = n[0] * np.sin(a) + n[1] * np.cos(a) - n[1]; r['x'] = X * s + lat * alt; r['av'] = av * passada - Y + (vies[1] if q[0] == 'T' else vies[0] - (.12 if q == 'FD' else 0)); r['z'] = alt * alto; r['arfa'] = ar * (1 if vel > 1 else .6); r['guina'] = np.degrees(a) * s; r['curl'] = np.where(alt > 0, alt * .8, 0) + np.clip(-ar / 60, 0, 1) * .3
    return c


def postura(c, forca=1.):
    """Pronto para o bote: corpo baixo, cabeça à frente, boca entreaberta."""
    c.z += -.16 * forca; c.pa += -5 * forca; c.ca += 7 * forca; c.boca += 7 * forca; c.cenho += .6 * forca; c.labio += .35 * forca; c.erica += .12 * forca


def parado():
    c = Clipe(5.0, True); f = c.f; postura(c); r = .5 - .5 * cos(f * 2 - .1); c.respira += r; c.z += .035 * r; c.x += .07 * sen(f); c.rola += -1.1 * sen(f); c.guelra += .5 - .5 * cos(f * 2 - .35); c.boca += 5 * r + 1.5 * sen(f * 3)
    c.guina += 1.6 * sen(f + .2); c.tg += 1.6 * sen(f - .05); c.pg += 3.2 * sen(f - .14); c.cg += 3.4 * sen(f - .24) + .8 * sen(f * 3 + .1); c.pa += 1.3 * sen(f * 2 + .1); c.ca += -1.6 * sen(f * 2 + .02); c.cr += 1.6 * sen(f + .4); c.lingua += 6 * sen(f * 2 + .3)
    c.cauda(lambda a: sen(f + a), 5.2, passo=.085); c.cauda(lambda a: sen(f * 2 + a), 1.5, passo=.11); c.ca_ += 1.4 * sen(f - np.arange(9)[:, None] * .07); c.ca_[:4] += 1.5; c.dorsal += 2 * sen(f + .1); c.leque += 6 * sen(f - .8); c.mola = (0, 0, 0)
    for q, a in zip(PATA, (0, .5, .3, .8)): c.p[q]['curl'] += .06 + .06 * np.clip(sen(f + a), 0, 1) ** 3
    return c


def andar():
    v = 1.9; c = marcha(1.16, v, .62, (.0, .5, .74, .24)); f = c.f; postura(c, .8); c.info['vel'] = v
    # o corpo serpenteia: peito e bacia guinam ao contrário, e a cauda continua a curva
    c.tg += -5.5 * cos(f - .02); c.pg += 3.4 * cos(f - .06); c.cg += 5.4 * cos(f - .07); c.lg += -5.5 * cos(f - .04); c.guina += 1.5 * cos(f + .22); c.x += .1 * sen(f + .04); c.rola += -2.6 * sen(f + .06); c.z += -.02 + .055 * cos(f * 2 - .12); c.arfa += 1.1 * sen(f * 2 + .1); c.cr += 1.8 * sen(f); c.pa += 1.8 * sen(f * 2 - .1); c.ca += -2.2 * sen(f * 2 - .14); c.respira += .5 - .5 * cos(f * 2)
    c.cauda(lambda a: -cos(f + a - .12), 7.5, passo=.07); c.leque += -9 * cos(f - .85); c.dorsal += 3 * sen(f - .1); c.boca += 2 * sen(f * 2); c.erica += .05; c.mola = (0, 0, 0); return c


def correr():
    v = 7.4; c = marcha(.62, v, .32, (.47, .58, .0, .1), alto=.5, vies=(-.12, .2)); f = c.f; c.info['vel'] = v; postura(c, .5)
    # galope: a espinha se dobra quando as patas se juntam e se abre quando elas se esticam
    ab = cos(f - .3); c.la += -8 * ab; c.arfa += 5.5 * cos(f - .62); c.ta += 4.5 * ab; c.pa += -5 * cos(f - .7) + 4; c.ca += 6 * cos(f - .74) + 1; c.z += .16 * cos(f * 2 - .5) - .1 + .08 * cos(f - .85); c.tg += 2.5 * sen(f); c.lg += 3 * sen(f + .1); c.rola += 3 * sen(f + .15); c.x += .05 * sen(f)
    c.cauda(lambda a: sen(f + a), 6, passo=.09); c.ca_ += .8 + 2.9 * cos(f - .1 - np.arange(9)[:, None] * .08); c.boca += 14 + 6 * cos(f - .5); c.lingua += 12 * cos(f - .6); c.labio += .4; c.cenho += .3; c.erica += .3; c.leque += 10 * sen(f - .9); c.dorsal += 4 * sen(f - .2); c.respira += .5 + .5 * sen(f); c.guelra += .5 + .5 * sen(f + .3); c.mola = (0, 0, 0); return c


def virar(s):
    w = 52.; c = marcha(1.1, 0., .6, (.0, .5, .75, .25), gira_s=w * s, alto=.3); f = c.f; postura(c); c.info['giro'] = w
    c.tg += 7 * s + 2 * sen(f * 2); c.pg += 6 * s; c.cg += 6 * s + 2 * sen(f * 2 + .2); c.lg += -7 * s; c.rola += -3 * s + 1.5 * sen(f); c.z += .04 * cos(f * 2); c.x += .06 * sen(f); c.respira += .5 - .5 * cos(f * 2); c.cg_ += -s * np.linspace(3, 8, 9)[:, None]; c.cauda(lambda a: sen(f + a), 3.5); c.mola = (0, 0, 0); return c


def nadar():
    c = Clipe(1.5, True); f = c.f; c.info['vel'] = 6.5; onda = lambda a: sen(f + a)
    # nado de tubarão: a cabeça quase não sai do rumo, a onda cresce até o leque; as patas vão coladas ao corpo
    c.tg += 3.2 * onda(-.02); c.pg += -1.8 * onda(.1); c.cg += -3 * onda(.16); c.lg += -6 * onda(-.18); c.guina += 2.4 * onda(.3); c.x += .07 * onda(.12); c.rola += 4 * onda(.05); c.cauda(lambda a: -onda(a - .3), 9.5, passo=.06, base=.75); c.leque += -16 * onda(-.98); c.dorsal += -5 * onda(-.1); c.z += .05 * sen(f * 2); c.arfa += 1.2 * sen(f * 2 + .2); c.boca += 6; c.labio += .2; c.cenho += .5; c.guelra += .5 + .5 * sen(f * 2)
    for q in PATA:
        r = c.p[q]; t = q[0] == 'T'; s = 1 if q[1] == 'E' else -1; r['livre'] += 1; r['av'] += (-.72 if t else -1.62) + .08 * onda(.1 * s); r['z'] += (.86 if t else .8) + .06 * onda(.25 * s); r['x'] += (-.38 if t else -.22) + .05 * onda(.2); r['arfa'] += (-98 if t else -108) + 8 * onda(.2 * s); r['curl'] += .3
    c.mola = (0, 0, 0); return c


def rugir():
    c = Clipe(3.4); t = c.t; postura(c, 1.)
    puxa = k(t, (0, 0), (.62, 1), (.86, 0)); g = k(t, (.6, 0), (.92, 1), (2.35, 1), (3.1, 0)); tr = np.sin(t * TAU * 11) * g * k(t, (.9, 0), (1.05, 1), (2.2, .8), (2.5, 0))
    c.z += -.22 * puxa + .06 * g; c.avante += -.38 * puxa + .12 * g; c.arfa += -4 * puxa + 9 * g; c.ta += -3 * puxa + 6 * g + .25 * tr; c.pa += -12 * puxa + 13 * g; c.ca += -8 * puxa + 2 * g + .7 * tr; c.cr += 1.2 * tr; c.cg += 9 * g * np.sin((t - .9) * TAU * .62); c.pg += 5 * g * np.sin((t - .8) * TAU * .62)
    c.boca += -7 * puxa + 45 * g + 2.4 * tr; c.lingua += 16 * g + 5 * tr; c.labio += .5 * puxa + .75 * g; c.cenho += .4 * g; c.erica += -.1 * puxa + .95 * g + .06 * tr; c.guelra += 1.3 * g + .2 * tr; c.respira += 1.6 * puxa - .3 * g
    c.ca_[:] += (np.linspace(2.5, 6, 9)[:, None]) * (g - .4 * puxa); c.cg_ += np.linspace(2, 6, 9)[:, None] * np.sin((t - .5) * TAU * .8) * g; c.dorsal += 2 * tr
    for q in PATA: c.p[q]['curl'] += .55 * g; c.p[q]['abre'] += .9 * g
    c.info['berro'] = .92; return c


# ---------------------------------------------------------------------------------------- trilha: mergulhos e saltos
class Trilha:
    """Curva no plano vertical (avante, altura) por onde o corpo corre."""

    def __init__(s, pts):
        P = np.array(pts, float); d = np.r_[0, np.cumsum(np.sqrt(np.linalg.norm(np.diff(P, axis=0), axis=1)))]; n = len(P); M = np.zeros_like(P)
        for i in range(n): a, b = max(i - 1, 0), min(i + 1, n - 1); M[i] = (P[b] - P[a]) / (d[b] - d[a])
        q = np.linspace(0, d[-1], 1600); i = np.clip(np.searchsorted(d, q, 'right') - 1, 0, n - 2); h = d[i + 1] - d[i]; u = (q - d[i]) / h; u_, h_ = u[:, None], h[:, None]
        C = P[i] * (1 + 2 * u_) * (1 - u_) ** 2 + M[i] * h_ * u_ * (1 - u_) ** 2 + P[i + 1] * u_ ** 2 * (3 - 2 * u_) + M[i + 1] * h_ * u_ ** 2 * (u_ - 1); s.a = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; s.C = C; g = np.gradient(C, axis=0); s.g = np.degrees(np.unwrap(np.arctan2(g[:, 1], g[:, 0])))

    def em(s, q): return np.interp(q, s.a, s.C[:, 0]), np.interp(q, s.a, s.C[:, 1])
    def rumo(s, q): return np.interp(q, s.a, s.g)
    def onde(s, avante, a_partir=0):
        i = np.argmax((s.C[:, 0] >= avante) & (s.a >= a_partir)); return s.a[i]
    def alto(s, z, a_partir=0): i = np.argmax((s.C[:, 1] >= z) & (s.a >= a_partir)); return s.a[i]


# distância de cada junta até o meio do corpo, andando pela espinha
FRENTE = [('ta', .3), ('ta', .9), ('ta', 1.45), ('pa', 1.95), ('pa', 2.4), ('ca', 3.1)]
def corre(c, tr, q, peso, molde=1., inclina=1.):
    """Põe o corpo na trilha: o meio em q, o que vem à frente já na curva adiante, a cauda ainda na de trás. peso 0 a 1 mistura com a pose de chão."""
    rumo = lambda d: tr.rumo(d) * inclina; av, z = tr.em(q); r0 = rumo(q); c.avante = c.avante * (1 - peso) + av * peso; c.z = c.z * (1 - peso) + (z - 2.12) * peso; c.arfa = c.arfa * (1 - peso) + r0 * peso
    rf = [rumo(q + d) for _, d in FRENTE]; c.ta += peso * molde * (rf[2] - r0) / 3; c.pa += peso * molde * (rf[4] - rf[2]) / 2; c.ca += peso * molde * (rf[5] - rf[4]); rb = rumo(q - .9); c.la += peso * molde * (rb - r0) / 2; ant = rb
    for i in range(9): d = 1.35 + i * .33; ri = rumo(q - d); c.ca_[i] += -peso * molde * (ri - ant); ant = ri


def mergulhar():
    c = Clipe(1.9); t = c.t; postura(c, 1.); tr = Trilha([(-9, 2.12), (-4, 2.12), (0, 2.12), (1.3, 2.95), (2.5, 2.75), (3.35, 1.1), (3.75, -1.2), (3.9, -4), (3.95, -14)]); s0 = tr.onde(0)
    puxa = k(t, (0, 0), (.5, 1), (.72, 0)); c.avante += -.5 * puxa; c.z += -.28 * puxa; c.arfa += 13 * puxa; c.ta += 5 * puxa; c.pa += 8 * puxa; c.ca += 6 * puxa; c.boca += 28 * puxa; c.erica += .6 * k(t, (0, 0), (.5, 1), (1.2, .2)); c.labio += .5 * puxa; c.ca_ += np.linspace(5.5, 2, 9)[:, None] * puxa
    corre(c, tr, s0 + k(t, (.5, 0), (.78, 1.35), (1.12, 4.6), (1.9, 13.2)), liso((t - .48) / .16), .82); c.boca += -4 * liso((t - .8) / .2)
    sol = liso((t - .6) / .14)
    for q in PATA:
        r = c.p[q]; T = q[0] == 'T'; s = 1 if q[1] == 'E' else -1; so = liso((t - (.64 if T else .54)) / .14); cav = np.sin((t - .62) * TAU * 2.6 + (0 if s > 0 else 1.2)) * liso((t - .8) / .15) * (0 if T else 1)
        r['z'] += (0 if T else .75) * puxa * liso((t - .15) / .25); r['av'] += (0 if T else .45) * puxa; r['arfa'] += (0 if T else 30) * puxa; r['livre'] += so; r['av'] += so * ((-.9 if T else .05) - .45 * cav); r['z'] += so * ((.45 if T else .3) + .2 * cav); r['arfa'] += so * (-55 if T else -30); r['curl'] += .5 * so + .4 * puxa; r['abre'] += .8 * puxa
    c.cauda(lambda a: np.sin((t + a * 1.2) * TAU * 1.5) * sol, 6); c.info.update(entra=.98, some=1.72); return c


def irromper():
    """Sai do chão de boca aberta por baixo do herói, cai para a frente e aterrissa. O buraco fica 'atras' metros atrás de onde ele termina."""
    c = Clipe(2.6); t = c.t; at = 4.6; tr = Trilha([(-at - .1, -14), (-at, -6), (-at, -1), (-at + .1, 2.4), (-at + .75, 4.7), (-at + 2.1, 5.5), (-at + 3.4, 4.5), (0, 2.12), (3, 1.6), (8, 1.6)]); fim = tr.onde(0, tr.alto(5))
    s = k(t, (0, tr.alto(-4.8)), (.16, tr.alto(-2.4)), (.5, tr.alto(3.2)), (.86, tr.onde(-at + 1.2, tr.alto(4))), (1.12, tr.onde(-at + 2.6, tr.alto(4))), (1.42, fim)); tomba = k(t, (.8, 1), (1.42, .45)); corre(c, tr, s, 1 - liso((t - 1.42) / .3), .6, tomba)
    aberta = k(t, (0, 1), (.3, 1.05), (.44, 1), (.52, .05), (.75, .1)); c.boca += 50 * aberta * (t < 2) + 9 * k(t, (1.38, 0), (1.58, 1), (2.2, .8), (2.6, .75)) + 26 * k(t, (1.42, 0), (1.62, 1), (2.0, .9), (2.4, 0)); c.lingua += 10 * aberta; c.labio += .9 * k(t, (0, 1), (2.2, .9), (2.5, .4)); c.cenho += 1; c.erica += k(t, (0, .2), (.3, 1), (1.9, .9), (2.5, .12))
    pouso = k(t, (1.38, 0), (1.52, 1), (1.83, .3), (2.3, 0)); c.z += -.62 * pouso - .16 * k(t, (1.5, 0), (2.5, 1)); c.arfa += -5 * pouso; c.pa += -9 * pouso + 8 * k(t, (1.5, 0), (1.75, 1), (2.1, .8), (2.45, -.6)); c.ca += 10 * pouso - 4 * k(t, (1.5, 0), (1.75, 1), (2.1, .8), (2.45, -1.7)); c.la += -4 * pouso; c.rola += 9 * k(t, (0, 0), (.45, 1), (1.0, -.5), (1.4, 0)); c.guina += 7 * k(t, (0, 0), (.55, 1), (1.2, 0)); c.cg += 14 * np.sin((t - .5) * TAU * 3.2) * k(t, (.5, 0), (.6, 1), (.95, .5), (1.2, 0))
    for q in PATA:
        r = c.p[q]; T = q[0] == 'T'; e = 1 if q[1] == 'E' else -1; so = 1 - liso((t - (1.38 if not T else 1.42)) / .1); ab = k(t, (.2, 0), (.5, 1), (.95, 1), (1.3, .2)); r['livre'] += so
        r['av'] += so * ((-.7 * (1 - ab) + (.15 if T else .55) * ab)); r['x'] += so * (.3 * ab - .1 * (1 - ab)); r['z'] += so * (.45 * (1 - ab) + (.1 if T else .55) * ab); r['arfa'] += so * (-55 * (1 - ab) + (8 if T else 42) * ab) ; r['curl'] += so * .25 + .3 * pouso; r['abre'] += ab * 1.2 + pouso * .8
    c.cauda(lambda a: np.sin((t + a * 1.1) * TAU * 1.35), 5.5 * k(t, (0, 1), (1.2, 1.2), (2.5, .5))); c.ca_ += np.linspace(5, 1, 9)[:, None] * k(t, (1.33, 0), (1.53, 1), (1.98, -.25), (2.5, 0)); c.info.update(atras=at, fura=.2, morde=.5, pousa=1.46); return c


def espetaculo():
    """O salto de exibição: sai inteiro do chão, passa por cima e desaba de barriga. Não mira o herói: assusta e levanta uma onda de areia."""
    c = Clipe(3.5); t = c.t; at = 7.2; g = 16.5; ti, tp = .42, 1.92; vz = g * (tp - ti) / 2; topo = 2.12 + vz * vz / (2 * g)
    m = np.linspace(0, tp - ti, 24); arco_ = [(-at + (at) * (x / (tp - ti)) ** 1.0, 2.12 - .9 + vz * x - g * x * x / 2 + .9 * x / (tp - ti)) for x in m]; tr = Trilha([(-at - 1.6, -14), (-at - 1.3, -6), (-at - .75, -1.6)] + arco_[1:] + [(1.2, 1.5), (4, 1.2), (8, 1.2)])
    s_ent = tr.alto(1.4); s_fim = tr.onde(0, s_ent + 4); q = np.interp(t, [0, .2, ti] + list(ti + m[2:]) + [3.5], [tr.alto(-5.2), tr.alto(-2.6), s_ent] + [np.interp(-at + at * x / (tp - ti), tr.C[:, 0][tr.a > s_ent], tr.a[tr.a > s_ent]) for x in m[2:]] + [s_fim + .01]); corre(c, tr, q, 1 - liso((t - tp) / .3), .5, k(t, (.6, 1), (tp - .1, .3)))
    voo = k(t, (.3, 0), (.7, 1), (1.5, 1), (1.9, 0)); pouso = k(t, (tp - .04, 0), (tp + .1, 1), (tp + .55, .8), (2.95, 0)); c.rola += 38 * k(t, (.2, 0), (1.05, 1), (1.82, 0)); c.guina += -10 * k(t, (.2, 0), (1.1, 1), (1.9, 0)); c.z += -1.0 * pouso; c.arfa += 3 * pouso; c.pa += -8 * pouso; c.ca += 12 * pouso
    rg = k(t, (2.55, 0), (2.82, 1), (3.2, .9), (3.5, .2)); c.pa += 10 * rg; c.boca += 46 * k(t, (0, .7), (.4, 1), (1.4, 1), (1.8, .3), (2.05, .1), (2.5, .15)) + 44 * rg; c.lingua += 12 * voo + 14 * rg; c.labio += .9; c.cenho += 1; c.erica += k(t, (0, .2), (.5, 1), (1.8, .6), (2.0, 1), (3.5, .9)); c.guelra += rg + voo; postura(c, .0); c.z += -.16 * k(t, (2.6, 0), (3.4, 1))
    for q_ in PATA:
        r = c.p[q_]; T = q_[0] == 'T'; so = 1 - liso((t - tp + .06) / .12); r['livre'] += so; r['av'] += so * ((-.75 * (1 - voo)) + (-.35 if T else .35) * voo); r['x'] += so * (.45 * voo - .1) + .22 * pouso; r['z'] += so * (.4 + .35 * voo); r['arfa'] += so * (-50 * (1 - voo) + (-20 if T else 30) * voo); r['curl'] += .3 * so; r['abre'] += voo * 1.3 + pouso
    c.cauda(lambda a: np.sin((t + a * 1.1) * TAU * 1.2), 7 * k(t, (0, 1), (1.9, 1), (2.8, .3), (3.5, .4))); c.ca_ += np.linspace(6, 2, 9)[:, None] * k(t, (tp - .05, 0), (tp + .12, 1), (tp + .5, -.3), (2.9, 0)); c.info.update(atras=round(at + .75, 2), fura=.24, pousa=round(tp, 2), topo=round(topo, 1)); return c


# ---------------------------------------------------------------------------------------- golpes
def mordida():
    c = Clipe(1.75); t = c.t; postura(c, 1.); a = k(t, (0, 0), (.52, 1), (.6, 1), (.72, 0)); b = k(t, (.56, 0), (.72, 1), (.98, .9), (1.7, 0)); sac = np.sin((t - .76) * TAU * 3.6) * k(t, (.74, 0), (.82, 1), (1.15, .35), (1.32, 0))
    c.avante += -.5 * a + .82 * b; c.z += -.1 * a - .26 * b; c.arfa += 5 * a - 2 * b; c.ta += 5 * a - 1.2 * b; c.pa += 15 * a - 3.5 * b; c.ca += -5 * a + 3 * b; c.tg += -5 * a + 2 * b + 3 * sac; c.pg += -9 * a + 3 * b + 7 * sac; c.cg += -5 * a + 13 * sac; c.cr += 9 * a - 5 * b + 9 * sac
    c.boca += 40 * k(t, (0, 0), (.45, .8), (.62, 1.1), (.70, 1.0), (.745, -.16), (1.2, -.1), (1.55, 0)); c.labio += .65 * k(t, (0, 0), (.4, 1), (1.2, 1), (1.7, 0)); c.cenho += .4 * a + .4 * b; c.erica += .55 * k(t, (0, 0), (.5, 1), (1.1, .7), (1.7, 0)); c.lingua += 14 * a; c.la += -4 * b + 3 * a; c.guelra += a
    c.ca_ += np.linspace(3, 5, 9)[:, None] * (a - .8 * b); c.cg_ += np.linspace(3, 7, 9)[:, None] * (.8 * a - 1.1 * sac)
    for q in PATA: r = c.p[q]; T = q[0] == 'T'; r['curl'] += .4 * b; r['arfa'] += -26 * b * T
    for q, at in (('FE', .1), ('FD', .02)): r = c.p[q]; u = np.clip((t - .54 - at) / .2, 0, 1); v = np.clip((t - 1.2 - at) / .3, 0, 1); r['av'] += .75 * (liso(u) - liso(v)); r['z'] += .3 * np.sin(np.pi * u) + .22 * np.sin(np.pi * v); r['arfa'] += 16 * np.sin(np.pi * u)
    c.info.update(contato=.735); return c


def bote():
    """Salto curto de mordida: encolhe, dispara (o jogo leva o corpo 'salta' metros) e fecha a boca no fim do voo."""
    c = Clipe(1.9); t = c.t; postura(c, 1.); a = k(t, (0, 0), (.6, 1), (.68, 1), (.8, 0)); v = k(t, (.66, 0), (.84, 1), (1.02, .8), (1.16, 0)); p = k(t, (1.06, 0), (1.18, 1), (1.45, .35), (1.85, 0))
    c.avante += -.6 * a; c.z += -.5 * a + .55 * v - .35 * p; c.arfa += -3 * a + 9 * v - 7 * p; c.la += 6 * a - 9 * v; c.ta += 3 * a + 3 * v - 3 * p; mira = k(t, (.8, 0), (1.04, 1), (1.2, .4), (1.6, 0)); c.pa += 9 * a + 2 * v - 4 * p - 17 * mira; c.ca += -2 * a + 4 * v + 6 * p + 1 * mira; c.arfa += -7 * mira; c.boca += 12 * a + 46 * k(t, (.6, 0), (.82, 1), (1.02, 1.05), (1.075, -.1), (1.5, -.1), (1.8, 0)); c.lingua += 14 * v; c.labio += .7 * k(t, (0, 0), (.5, 1), (1.5, 1), (1.9, 0)); c.cenho += .4; c.erica += .7 * k(t, (0, 0), (.6, 1), (1.4, .7), (1.9, 0)); sac = np.sin((t - 1.1) * TAU * 3.4) * k(t, (1.08, 0), (1.16, 1), (1.5, 0)); c.cg += 12 * sac; c.pg += 6 * sac; c.cr += 6 * sac
    for q in PATA:
        r = c.p[q]; T = q[0] == 'T'; so = liso((t - (.7 if not T else .74)) / .08) * (1 - liso((t - (1.07 if not T else 1.1)) / .08)); r['livre'] += so; r['av'] += so * (-.95 if T else .85); r['z'] += so * (.18 if T else .4); r['arfa'] += so * (-48 if T else 28); r['curl'] += .3 * so + .4 * p; r['abre'] += so + p
    c.ca_ += np.linspace(5, 3, 9)[:, None] * (a * .8 - v + p * 1.2); c.cauda(lambda x: np.sin((t + x) * TAU * 1.5), 4); c.info.update(parte=.7, contato=1.06, chega=1.1); return c


def rabada(voltas=1):
    """Gira o corpo inteiro com a cauda esticada atrás, baixa e rápida. Começa e termina no mesmo rumo."""
    ini = .62; vel = .58 if voltas == 1 else 1.02; fim = ini + vel; c = Clipe(fim + .85); t = c.t; postura(c, 1.); a = k(t, (0, 0), (ini - .1, 1), (ini + .05, .8), (ini + .22, 0)); u = np.clip((t - ini + .06) / (vel + .12), 0, 1); w = np.sin(np.pi * u) ** .6 * (u > 0) * (u < 1)
    # encolhe para um lado e solta: a volta acelera, passa do ponto e volta
    c.guina += -34 * a + k(t, (ini - .08, 0), (ini + vel * .18, 38 * voltas ** .5), (ini + vel * .5, 180 * voltas), (ini + vel * .85, 360 * voltas - 26), (fim + .1, 360 * voltas + 13), (fim + .55, 360 * voltas)); solo = k(t, (ini - .02, 0), (ini + .1, 1), (fim - .12, 1), (fim + .04, 0)); pou = k(t, (fim - .06, 0), (fim + .08, 1), (fim + .4, .3), (fim + .8, 0))
    c.z += -.34 * a + .2 * solo - .3 * pou; c.rola += -7 * a + 11 * w; c.arfa += 2 * a + 3 * w; c.tg += 9 * a + 9 * w; c.pg += 11 * a + 9 * w; c.cg += 9 * a + 6 * w - 5 * pou; c.lg += -13 * a + 5 * w; c.pa += -3 * a; c.boca += 10 * a + 30 * w + 8 * pou; c.labio += .6 * k(t, (0, 0), (.4, 1), (fim, 1), (fim + .7, 0)); c.cenho += .4; c.erica += .85 * k(t, (0, 0), (ini, 1), (fim, .9), (fim + .8, 0)); c.lingua += 10 * w
    # a cauda: enrolada no preparo, esticada e atrasada na volta, chicoteia no fim. O leque deita e passa rente ao chão, como foice: quem salta escapa
    deita = k(t, (ini - .42, 0), (ini - .1, 1), (fim + .04, 1), (fim + .5, 0)); rente = k(t, (ini - .4, 0), (ini + .02, 1), (fim, 1), (fim + .45, 0))
    for i in range(9): d = i * .022; A = np.interp(t - d, t, a); B = np.interp(t - d, t, w); D = np.interp(t - d * 1.6, t, pou); c.cg_[i] += -(8.5 + i * .6) * A + (5.5 if i < 4 else 7.5) * B - (6 + i) * D * np.cos(np.clip((t - fim) * 9, 0, 9)); c.ca_[i] += (-13.5 if i < 4 else 8.0) * np.interp(t - d, t, rente) + (1.2 if i < 4 else -.5) * A * (1 - rente); c.cr_[i] += 19.5 * (i > 2) * np.interp(t - d, t, deita)
    c.leque += 14 * w
    for q in PATA: r = c.p[q]; T = q[0] == 'T'; r['livre'] += solo; r['z'] += solo * (.12 if T else .1) + .12 * np.abs(np.sin(u * TAU * 1.5 * voltas + (0 if q in ('FE', 'TD') else np.pi / 2))) * solo; r['x'] += .12 * solo; r['av'] += solo * (-.1 if T else .1); r['arfa'] += -8 * solo; r['curl'] += .3 * solo + .4 * a; r['abre'] += .9 * solo + .6 * pou
    c.mola = (26., 17., .7); c.info.update(de=round(ini, 2), ate=round(fim, 2), voltas=voltas); return c


def ferido():
    c = Clipe(.8); t = c.t; postura(c, 1.); a = k(t, (0, 0), (.1, 1), (.3, .6), (.8, 0)); s = np.sin(t * TAU * 3.5) * a; c.avante += -.28 * a; c.z += -.12 * a; c.arfa += 3 * a; c.pa += 10 * a; c.ca += 9 * a + 2 * s; c.cg += -15 * a + 5 * s; c.pg += -9 * a; c.tg += -4 * a; c.cr += 10 * a; c.boca += 30 * k(t, (0, 0), (.12, 1), (.35, .7), (.75, 0)); c.cenho += .4 * a; c.erica += .5 * a; c.rola += 4 * a; c.cg_ += np.linspace(3, 7, 9)[:, None] * a; c.labio += .5 * a; return c


def deitado(c, d, jeito=1.):
    """Barriga no chão: patas da frente abertas, as de trás escorregadas para os lados e para trás, como fera que caiu. d de 0 (em pé) a 1."""
    c.z += -.97 * d; c.ca += 9 * d; c.pa += -2 * d
    for q, x, a, g in (('FE', .46, .10, 30), ('FD', .40, -.22, 24), ('TE', .36, -.62, 44), ('TD', .30, -.46, 38)): r = c.p[q]; r['x'] += x * d * jeito; r['av'] += a * d; r['guina'] += g * d * jeito; r['abre'] += .7 * d


def tonto():
    c = Clipe(3.0, True); f = c.f; postura(c, 0.); deitado(c, 1.); c.boca += 20 + 4 * sen(f * 2); c.lingua += -10 + 5 * sen(f * 2 + .2); c.cg += 9 * sen(f); c.pg += 6 * sen(f + .1); c.cr += 9 * sen(f + .28); c.ca += 3 * sen(f * 2 + .1); c.pa += 2 * sen(f * 2); c.x += .05 * sen(f + .05)
    c.rola += 2.4 * sen(f + .2); c.respira += .8 - .8 * cos(f * 2); c.z += .03 * (1 - cos(f * 2)); c.guelra += 1 - cos(f * 2 - .2); c.cauda(lambda a: sen(f + a), 5., passo=.09); c.ca_[:5] += -5.; c.leque += -8; c.erica += -.1; c.mola = (0, 0, 0); return c


def morrer():
    """Urra, perde as patas de um lado e tomba sobre ele: o peso cai de uma vez, quica, a cabeça bate por último e a cauda escorrega."""
    c = Clipe(4.2); t = c.t; c.info['tomba'] = 2.3; postura(c, k(t, (0, 1), (.6, 0))); g = k(t, (0, 0), (.4, 1), (1.15, 1), (1.7, 0)); fraco = k(t, (1.15, 0), (1.75, .5), (2.05, .62), (2.3, 1), (2.45, .94), (2.65, 1)); lado = k(t, (1.45, 0), (1.95, .3), (2.3, 1.06), (2.5, .93), (2.75, 1)); fim = k(t, (2.2, 0), (2.7, 1)); trem = np.exp(-np.maximum(t - 2.3, 0) * 2.2) * (t > 2.3) * np.sin((t - 2.3) * 21)
    c.z += .1 * g - .92 * fraco - .02 * lado; c.x += .34 * lado; c.rola += 57 * lado; c.arfa += 7 * g + 1.5 * fraco * (1 - lado); c.guina += 7 * lado; c.ta += 7 * g; c.pa += 14 * g + 6 * fraco * (1 - lado) - 3 * lado; c.ca += 4 * g + 3 * fraco * (1 - lado); c.cg += 16 * np.sin(t * TAU * .75) * g - 9 * lado; c.pg += 9 * np.sin(t * TAU * .75 - .5) * g - 7 * lado
    c.cr += 10 * np.sin(t * TAU * .75 + .8) * g + 13 * lado + 2 * trem; c.pr += 7 * lado; c.tr += 4 * lado; c.lr += -5 * lado; c.boca += 46 * g + 9 * fraco + 9 * fim + 3 * trem; c.lingua += 14 * g - 5 * fim; c.cenho += k(t, (0, 1), (2.0, .4), (2.8, -.5)); c.erica += .8 * g - .35 * fim; c.guelra += g + k(t, (2.4, 0), (2.8, .8), (3.5, .1)); c.respira += g + k(t, (2.5, 0), (2.9, .7), (3.6, -.25))
    c.cauda(lambda a: np.sin((t * .8 + a) * TAU) * (g + .15 * fraco), 13., passo=.08); c.cg_ += -5.5 * lado; c.ca_[:4] += 5 * g - 4 * fraco * (1 - lado); c.leque += -14 * fim; c.dorsal += -10 * fim
    # do lado que cai, as patas somem debaixo do corpo; do outro ficam moles, penduradas nele
    for q, x, a, gu in (('FE', .55, .35, 18), ('TE', .70, -.55, 30)): r = c.p[q]; r['x'] += x * fraco; r['av'] += a * fraco; r['guina'] += gu * fraco; r['abre'] += .4 * fraco; r['z'] += .05 * lado; r['rola'] += -12 * lado
    for q, x, a, z in (('FD', -.34, .30, -.34), ('TD', -.62, -.35, -.34)): r = c.p[q]; r['livre'] += liso((t - 1.75) / .5); r['x'] += x * lado + .25 * fraco * (1 - lado); r['av'] += a * lado; r['z'] += z * lado; r['arfa'] += -34 * lado - 3 * trem; r['curl'] += .75 * lado; r['rola'] += 10 * lado
    return c


CLIPES = dict(parado=parado, andar=andar, correr=correr, virar_E=lambda: virar(1), virar_D=lambda: virar(-1), nadar=nadar, rugir=rugir, mergulhar=mergulhar, irromper=irromper, espetaculo=espetaculo, mordida=mordida, bote=bote, rabada=rabada, rabada_dupla=lambda: rabada(2), ferido=ferido, tonto=tonto, morrer=morrer)


def fora_do_chao(c, folga_cauda=.06, folga_boca=.04, voltas=4):
    """Ergue a cauda e o pescoço só o que falta para nada entrar na areia, espalhado no tempo para não dar tranco."""
    base = np.linspace(1.4, .4, 5); base /= base.sum(); jan = np.hanning(9)[1:-1]; jan /= jan.sum()
    for _ in range(voltas):
        dc, db = np.zeros(c.n), np.zeros(c.n)
        for i in range(c.n):
            p = monta(c, i, {}); b = min(p.ponto('cabeca', (.85, -4.5, 2.07))[2], p.ponto('mandibula', (.61, -3.64, .92))[2], p.ponto('mandibula', (.62, -3.88, 1.2))[2]); t = min(p.ponto('leque_baixo3', (-.08, 4.42, .45))[2], p.ponto('leque_baixo2', (-.07, 3.95, .8))[2], p.ponto('cauda9', (-.1, 3.95, 1.6))[2], p.ponto('leque_alto3', (-.16, 4.48, 3.2))[2]); dc[i] = max(0, folga_cauda - t) / 3.4; db[i] = max(0, folga_boca - b) / 2.3
        if max(dc.max(), db.max()) < .004: break
        for d, usa in ((dc, 'cauda'), (db, 'boca')):
            m = np.array([d[(np.arange(i - 2, i + 3) % (c.n - 1)) if c.laco else np.clip(np.arange(i - 2, i + 3), 0, c.n - 1)].max() for i in range(c.n)]); m = np.degrees(np.array([(m[(np.arange(i - 3, i + 4) % (c.n - 1)) if c.laco else np.clip(np.arange(i - 3, i + 4), 0, c.n - 1)] * jan).sum() for i in range(c.n)]))
            if usa == 'cauda': c.ca_[:5] += base[:, None] * m
            else: c.pa += m * .34; c.ca += m * .32


def faz(nome):
    """As poses do clipe, com a cauda e o pescoço já seguindo de mola."""
    c = CLIPES[nome](); w0, w1, z = c.mola
    if w0:
        for i in range(9): w = w0 + (w1 - w0) * i / 8; c.cg_[i] = mola(c.cg_[i], w, z, c.laco); c.ca_[i] = mola(c.ca_[i], w, z, c.laco); c.cr_[i] = mola(c.cr_[i], w, z, c.laco)
        c.erica = mola(c.erica, 22, .5, c.laco); c.leque = mola(c.leque, 12, .5, c.laco)
    if nome not in ('mergulhar', 'irromper', 'espetaculo', 'nadar'): fora_do_chao(c)
    falta = {}; P = [monta(c, i, falta) for i in range(c.n)]
    if c.laco: P[-1] = P[0]
    return c, P, falta


def solo(P, q):
    """Onde as pontas das garras e a sola da pata estão: para ver se afunda ou escorrega."""
    l = q[1]; d = PATAS[l]; nomes = [(f'garra{j + 1}_{l}', d['dedos'][j][1]) for j in range(4)] if q[0] == 'F' else [(f'unha{j + 1}_{l}', d['garras'][j][1]) for j in range(4)]; return np.array([[p.ponto(n, x) for n, x in nomes] + [p.ponto(f'{"mao" if q[0] == "F" else "pe"}_{l}', V(*(PIVO[q][0][:2]), .02)), p.ponto(f'{"mao" if q[0] == "F" else "pe"}_{l}', V(*(PIVO[q][1][:2]), .02))] for p in P])


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True); pedidos = sys.argv[sys.argv.index('--') + 1].split(',') if '--' in sys.argv else list(CLIPES); arq = os.path.join(OUT, 'clipes.json'); tudo = json.load(open(arq)) if os.path.exists(arq) else {}
    for nome in pedidos:
        c, P, falta = faz(nome); np.savez(os.path.join(OUT, nome + '.npz'), R=np.array([p.R for p in P]), T=np.array([p.T for p in P])); inf = dict(dur=round(c.dur, 4), laco=c.laco, **c.info); tudo[nome] = inf; aviso = []
        foc = [min(p.ponto('cabeca', (.85, -4.5, 2.07))[2], p.ponto('mandibula', (.61, -3.64, .92))[2], p.ponto('mandibula', (.62, -3.88, 1.2))[2]) for p in P]; cau = [min(p.ponto('leque_baixo3', (-.08, 4.42, .45))[2], p.ponto('cauda9', (-.1, 3.95, 1.77))[2]) for p in P]
        if nome not in ('mergulhar', 'irromper', 'espetaculo') and min(foc) < -.05: aviso.append(f'focinho a {min(foc):.2f} em {np.argmin(foc) / FPS:.2f} s')
        if nome not in ('mergulhar', 'irromper', 'espetaculo') and min(cau) < -.1: aviso.append(f'cauda a {min(cau):.2f} em {np.argmin(cau) / FPS:.2f} s')
        if 'contato' in c.info: b = P[int(round(c.info['contato'] * FPS))].ponto('cabeca', (.62, -3.85, 1.7)); inf['boca'] = [round(-b[1], 2), round(b[2], 2)]; aviso.append(f'boca no golpe: {-b[1]:.2f} à frente, {b[2]:.2f} de altura')
        for q in PATA:
            S = solo(P, q); baixo = S[:, :, 2].min(); no = c.p[q]['livre'] < .02
            if no.any() and S[no][:, :, 2].min() < -.09: aviso.append(f'{q} afunda {S[no][:, :, 2].min():.2f}')
            if q in falta and falta[q][0] > .03: aviso.append(f'{q} não alcança por {falta[q][0]:.2f} m em {falta[q][1] / FPS:.2f} s')
            if c.laco and 'vel' in c.info and nome != 'nadar':
                m = S[:, 4]; ap = np.array([(c.f[i] - {'andar': (.0, .5, .74, .24), 'correr': (.47, .58, .0, .1)}[nome][PATA.index(q)]) % 1 < {'andar': .62, 'correr': .32}[nome] for i in range(c.n)]); v = np.diff(m[:, 1]) * FPS; u = ap[1:] & ap[:-1]
                if u.any(): aviso.append(f'{q} escorrega até {np.abs(v[u] - c.info["vel"]).max():.2f} m/s')
        print(f'{nome:13}', inf, '; '.join(aviso), flush=True)
    json.dump(tudo, open(arq, 'w'), indent=1)
