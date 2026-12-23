"""Como a mão do Kaya fecha: para cada dobra pedida pelo jogo (0 a 95 graus, de 5 em 5), o giro de cada osso dos dedos.

Até 75 graus é a mão que segura um cabo: os quatro dedos dobram na mesma regra do jogo e se juntam ao fechar. Dali a 95 ela
vira punho: as pontas chegam à palma, os dedos encostam um no outro sem entrar e o polegar, dobrado nas duas juntas, cruza por
cima das falanges do meio do indicador e do médio. Os números do punho e do polegar foram achados por busca na pele do jogo
(_punho_procura.py) e conferidos nela (_punho_mede.py); os encaixes das mãos contam com a pegada em 75, então não a mude sem medir.

  python Tools/Kaya/kaya_punho.py [saida.json]    (grava Builds/kaya/mao_giros.json, no quadro da mão de kaya_mao)
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kaya_mao as M  # noqa: E402

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
DOBRAS = [5.0 * i for i in range(20)]
PARTE = (0.85, 1.10, 0.75)                    # quanto cada junta dobra da dobra da mão (a mesma regra do jogo)
SOLTA = {'Index': -5.0, 'Middle': 0.0, 'Ring': 4.0, 'Pinky': 8.0}
JUNTA = {'Index': -9.0, 'Middle': -1.5, 'Ring': 6.0, 'Pinky': 15.0}      # quanto cada dedo gira para os vizinhos ao fechar
PEGADA = 75.0                                 # até aqui a mão segura; daqui a 95 ela cerra
# no punho cerrado: quanto dobra cada junta, quanto o dedo gira em torno do dorso e quanto a primeira falange tomba para o polegar
# (com o nó dobrado é esse tombo, e não o giro, que encosta um dedo no outro)
PUNHO = {'Index': ((83.4, 102.6, 76.4), -3.0, -3.0), 'Middle': ((88.4, 105.6, 74.4), -1.1, 0.9),
         'Ring': ((85.9, 98.3, 70.4), 1.3, 2.6), 'Pinky': ((83.1, 89.3, 67.3), 7.7, 4.4)}


def lado_de(d, i):
    j, n = M.J[d], M.N[d]
    v = M.un(j[i + 1] - j[i])
    eixo = np.cross(v, -n[i])                 # girar em torno dele leva a ponta para a palma
    return M.un(eixo)


def giros_dedo(d, f):
    """Os três giros (matrizes, no quadro da mão em repouso) do dedo d na dobra f."""
    alivio = np.clip(f / 22.0, 0, 1) * np.clip((56.0 - f) / 30.0, 0, 1)
    b = f + SOLTA[d] * alivio
    s = M.sobe(0.0, 80.0, f)
    c = M.sobe(PEGADA, 95.0, f)
    fim, gira, tomba = PUNHO[d]
    abre = M.rot([0.0, 1.0, 0.0], tomba * c) @ M.rot([0.0, 0.0, -1.0], JUNTA[d] * s * (1 - c) + gira * c)
    ex = [M.rot(lado_de(d, i), b * PARTE[i] * (1 - c) + fim[i] * c) for i in range(3)]
    return [abre @ ex[0], ex[1], ex[2]]


def pontos(d, R):
    """Juntas do dedo com os giros locais R (cada um no quadro de repouso) e a orientação acumulada de cada falange."""
    j = M.J[d]; p = [j[0]]; G = np.eye(3); O = []
    for i in range(3):
        G = G @ R[i]; O.append(G)
        p.append(p[-1] + G @ (j[i + 1] - j[i]))
    return np.array(p), O


# ---------------------------------------------------------------- polegar
VP = [M.un(M.J['Thumb'][i + 1] - M.J['Thumb'][i]) for i in range(3)]
LP = [lado_de('Thumb', i) for i in range(3)]
CP = [M.J['Thumb'][i + 1] - M.J['Thumb'][i] for i in range(3)]
# uma linha por dobra: giro da base (vetor, graus), dobra das duas juntas e giro da segunda falange em torno de si
POLEGAR = np.array([
    [0.000, 0.000, 0.000, 0.000, 0.000, 0.000],
    [-0.034, -0.879, 2.468, 1.984, 2.833, 0.000],
    [-0.050, -1.839, 5.245, 4.140, 5.906, 0.000],
    [-0.123, -2.752, 7.741, 6.193, 8.819, 0.000],
    [-0.129, -3.503, 9.318, 7.697, 10.942, 0.000],
    [-0.025, -4.076, 9.971, 8.829, 12.292, 0.000],
    [0.133, -4.624, 9.861, 9.762, 13.412, 0.000],
    [0.441, -5.517, 9.016, 11.017, 14.595, 0.000],
    [1.002, -6.813, 7.417, 12.771, 16.229, 0.000],
    [1.730, -8.508, 5.124, 15.127, 18.314, 0.000],
    [2.489, -10.393, 2.639, 17.686, 20.484, 0.000],
    [3.645, -12.748, -0.264, 20.472, 23.078, 0.329],
    [4.647, -15.081, -3.173, 23.260, 25.909, 0.611],
    [5.232, -18.191, -5.693, 26.226, 29.124, 0.775],
    [5.336, -21.826, -7.860, 29.179, 32.695, 0.570],
    [4.965, -25.292, -9.659, 32.529, 36.506, 0.305],
    [4.166, -29.400, -11.318, 35.264, 41.113, -0.361],
    [3.088, -33.569, -12.698, 38.077, 45.533, -0.912],
    [1.598, -38.014, -13.933, 40.872, 50.041, -1.703],
    [0.099, -42.832, -14.991, 43.532, 54.539, -2.524],
])


def rotv(w):
    """Matrizes de rotação de vetores (graus): w (..., 3)."""
    a = np.radians(np.linalg.norm(w, axis=-1)); e = w / np.maximum(np.linalg.norm(w, axis=-1, keepdims=True), 1e-9)
    K = np.zeros(w.shape[:-1] + (3, 3))
    K[..., 0, 1] = -e[..., 2]; K[..., 0, 2] = e[..., 1]; K[..., 1, 0] = e[..., 2]
    K[..., 1, 2] = -e[..., 0]; K[..., 2, 0] = -e[..., 1]; K[..., 2, 1] = e[..., 0]
    return np.eye(3) + np.sin(a)[..., None, None] * K + (1 - np.cos(a))[..., None, None] * (K @ K)


def giros_polegar(x):
    """Os três giros do polegar para uma linha de POLEGAR."""
    x = np.asarray(x, np.float64)
    return [rotv(x[:3]), rotv(x[3] * LP[1] + x[5] * VP[1]), rotv(x[4] * LP[2])]


def tudo():
    G = {}
    for d in M.DEDOS4:
        for i in range(3):
            G['%s%d' % (d, i + 1)] = [giros_dedo(d, f)[i].tolist() for f in DOBRAS]
    for i in range(3):
        G['Thumb%d' % (i + 1)] = [giros_polegar(x)[i].tolist() for x in POLEGAR]
    return G


def posa(V, G, k):
    """Leva os pontos V (repouso, mm) à dobra k (índice, pode ser fracionário inteiro) com os pesos da mão: confere a pele."""
    W = M.pesos(V)
    sai = np.zeros_like(V)
    sai += W['Hand'][:, None] * V
    for d in M.DEDOS:
        j = M.J[d]; Ac = np.eye(3); p = np.array(j[0])
        for i in range(3):
            R = np.array(G['%s%d' % (d, i + 1)][k])
            if i:
                p = p + Ac @ (j[i] - j[i - 1])
            ang = math.degrees(math.acos(max(-1, min(1, (np.trace(R) - 1) / 2))))
            e = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]])
            meio = Ac @ (M.rot(e, ang / 2) if ang > 1e-3 else np.eye(3))
            sai += W['%s%dHalf' % (d, i + 1)][:, None] * ((V - j[i]) @ meio.T + p)
            Ac = Ac @ R
            sai += W['%s%d' % (d, i + 1)][:, None] * ((V - j[i]) @ Ac.T + p)
    return sai


if __name__ == '__main__':
    saida = sys.argv[1] if len(sys.argv) > 1 else os.path.join(RAIZ, 'Builds', 'kaya', 'mao_giros.json')
    json.dump({'dobras': DOBRAS, 'giros': tudo()}, open(saida, 'w'))
    print('[punho] %s: %d dobras, até %g graus' % (saida, len(DOBRAS), DOBRAS[-1]))
