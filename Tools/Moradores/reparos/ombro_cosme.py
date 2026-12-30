"""A cabeça da manga do Cosme, de dia (reparos/cosme.py) e de pijama (noite/cosme_noite.py).

A manga descia da alça direto para o braço, sem ponta de ombro, e ele parecia de ombros caídos mesmo com a clavícula erguida. Aqui o pano em volta da junta
enche para fora e para cima, como a cabeça franzida de uma manga de criança: a linha do pescoço segue quase reta até a ponta do ombro e só então vira para o
braço. A conta depende só do lugar do ponto em repouso, então vale igual para a malha de perto e para as de longe; não mexe em pesos, pintura, UV nem formas.
Metros, frente = -Y, esquerda da pessoa = +X, alto = +Z."""
import numpy as np

JUNTA = {1: ((.1043, -.0096, .9250), (.1766, .0002, .8019)), -1: ((-.1097, -.0087, .9223), (-.1899, .0003, .8019))}        # ombro e cotovelo
ALTO, ALTO_PIJAMA, MEIO, LONGE, FRENTE = .0105, .0085, .022, .040, .046        # quanto enche, de dia e de pijama; onde, ao longo do braço; até onde, no braço e em volta dele
ALCA = .098        # daqui para dentro nada se move: é a alça da jardineira e o que está por baixo dela

PREGA = (.036, .052, .068, .084, .100), (.0240, .0268, .0284, .0294, .0302)        # pijama: distância do ombro pelo braço e altura do pano liso


def _suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def _uni(v): return v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-12)


def _mais(x, m=.0012): return m * np.logaddexp(0, x / m)        # só o que é positivo, com a quina arredondada


def desloca(P, pijama=False, vezes=1.):
    """Quanto cada ponto anda. O pijama tem uma prega funda logo abaixo da junta: sem enchê-la antes, a cabeça da manga virava um caroço em cima dela; e o
    volume desce mais pelo braço, que ali é mais fino que o da camisa de dia."""
    P = np.asarray(P, float); D = np.zeros_like(P); desce = LONGE * (1.9 if pijama else 1.25)
    for lado, (a, b) in JUNTA.items():
        a, b = np.array(a), np.array(b); eixo = _uni(b - a); fora = _uni(np.array((lado, 0, 0.)) - eixo * eixo[0] * lado); q = P - a; s, u, v = q @ eixo, q @ fora, q[..., 1]
        perto = _suave(ALCA, ALCA + .030, P[..., 0] * lado) * _suave(.990, .965, P[..., 2]); face = _suave(-.004, .034, u)
        forca = (ALTO_PIJAMA if pijama else ALTO) * vezes * np.exp(-((s - MEIO) / np.where(s > MEIO, desce, LONGE)) ** 2 - (v / FRENTE) ** 2) * face * perto * _suave(.140, .100, s)
        D += forca[..., None] * _uni(fora + (0, 0, .45) + np.array((0, 1., 0)) * (v / .060)[..., None])
        if pijama:        # a linha lisa por onde a manga passaria sem a prega, mais baixa para a frente e para trás
            liso = np.interp(s, PREGA[0], PREGA[1]) - 9. * v ** 2; D += (.85 * _mais(liso - u) * _suave(.004, .014, u) * _suave(.036, .050, s) * _suave(.100, .084, s) * _suave(.036, .022, np.abs(v)) * perto)[..., None] * fora
    return D


def ombro(P, N=None, de=None, pijama=False, vezes=1.):
    """Os pontos no lugar novo e, se vierem normais (uma por canto; de = o ponto de cada canto), elas viradas como o pano virou."""
    P = np.asarray(P, float); D = desloca(P, pijama, vezes)
    if N is None: return P + D
    J = np.eye(3) + np.stack([(desloca(P + p, pijama, vezes) - desloca(P - p, pijama, vezes)) / 2e-5 for p in np.eye(3) * 1e-5], -1); G = np.linalg.inv(J).transpose(0, 2, 1); de = np.arange(len(P)) if de is None else de; N = np.array(N, float); m = np.linalg.norm(D, axis=1)[de] > 1e-7; N[m] = _uni(np.einsum('nij,nj->ni', G[de[m]], N[m])); return P + D, N


LONGINHO = 1.5        # a malha mais de longe tem três ou quatro pontos no ombro, nenhum bem na ponta: pede mais força para dar o mesmo desenho


def aplica(o, pijama=False):
    """Em uma malha do Blender já pronta: todas as formas andam junto, e as normais próprias, se houver, viram com o pano."""
    vezes = LONGINHO if o.name.endswith('_lod2') else 1.; me = o.data; le = lambda c, a: (lambda x: (c.foreach_get(a, x), x.reshape(-1, 3))[1])(np.zeros(len(c) * 3, np.float32)); K = me.shape_keys.key_blocks if me.shape_keys else (); P = le(K['base'].data if K else me.vertices, 'co').astype(float); proprias = me.has_custom_normals
    if proprias: me.calc_normals_split(); vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); Q, N = ombro(P, le(me.loops, 'normal'), vi, pijama, vezes)
    else: Q = ombro(P, pijama=pijama, vezes=vezes)
    D = Q - P; q = np.where((D != 0).any(1))[0]        # o resto nem se escreve, para sair idêntico
    for c in [me.vertices] + [k.data for k in K]:
        for i in q.tolist(): c[i].co = np.array(c[i].co) + D[i]
    me.update()
    if proprias: me.normals_split_custom_set(N.tolist())
    print('[ombro]', o.name, int((np.linalg.norm(D, axis=1) > 1e-4).sum()), 'pontos, até', round(float(np.linalg.norm(D, axis=1).max() * 1000), 1), 'mm')
