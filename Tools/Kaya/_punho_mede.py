"""Apoio do punho: mede uma tabela de giros na pele do jogo (Builds/kaya/punho/malha.npz, de _punho_malha.py).

  python Tools/Kaya/_punho_mede.py <giros.json> [E|D] [dobras...]

Para cada dobra: a flexão de cada junta; o que afunda em quê (mm); quanto falta para um dedo encostar no vizinho; da ponta de cada
dedo à palma; da polpa do polegar ao dorso das falanges do meio; e, da pele ao eixo do cabo (Encaixe_Mao), a menor distância.
"""
import sys

import numpy as np

import _punho_lib as L
import kaya_mao as M

CABO = (np.array([-7.3, 80.3, 28.7]), M.un([0.965, 0.25, 0.06]))      # Encaixe_Mao, no quadro da mão (k52_esqueleto.py)


def flexao(R):
    """Flexão de cada junta (graus), com a curva de repouso somada."""
    return {d: [L.eixo_ang(R['%s%d' % (d, i + 1)])[1] + (M.CURVA[i] if d != 'Thumb' else 0) for i in range(3)] for d in M.DEDOS}


def mede(V, T, W, nomes, R):
    k, fal = L.partes(W, nomes); X, _ = L.posa(V, W, nomes, R); tk, tf = k[T], fal[T]
    m = {'flexao': flexao(R)}
    m['afunda'], m['fundo'] = L.enterra(V, X, T, k)

    def ate(p, t):
        return float(L.prox(X[p], X, T[t])[0].min()) if p.any() and t.any() else float('nan')
    # vizinhos: da segunda falange em diante, onde a pele não é partilhada
    m['vizinhos'] = [ate((k == a) & (fal >= 1), (tk == a + 1).all(1) & (tf >= 1).all(1)) for a in (2, 3, 4)]
    m['palma'] = [ate((k == a) & (fal == 2), (tk == 0).all(1)) for a in (2, 3, 4, 5)]
    j = M.J['Thumb']; v = M.un(j[3] - j[2]); n = M.N['Thumb'][2]; q = V - j[2]; c = np.linalg.norm(j[3] - j[2])
    polpa = (k == 1) & (fal == 2) & (q @ v > 0.25 * c) & (q @ n < 1.0)      # do meio para a palma: sem a unha
    m['polpa'] = [ate(polpa, (tk == a).all(1) & (tf == 1).all(1)) for a in (2, 3)]
    r = np.linalg.norm(np.cross(X - CABO[0], CABO[1]), axis=1)
    m['cabo'] = [float(r[(k == a) & (V[:, 1] > 15)].min()) for a in range(6)]
    return m, X


if __name__ == '__main__':
    l = next((a for a in sys.argv[2:] if a in 'ED'), 'E'); fs = [float(a) for a in sys.argv[2:] if a not in 'ED'] or [0, 18, 45, 75, 80, 85, 90, 95]
    dob, G = L.le_giros(sys.argv[1]); V, T, W, nomes = L.malha(l)
    for f in fs:
        m, _ = mede(V, T, W, nomes, L.na_dobra(dob, G, f))
        print('== mão %s, dobra %g: %s' % (l, f, '  '.join('%s %s' % (d, '/'.join('%.0f' % a for a in v)) for d, v in m['flexao'].items())))
        af = sorted(m['afunda'].items(), key=lambda e: -e[1][0])
        print('   afunda: ' + ('; '.join('%s em %s %.1f mm (%d vértices, %s)' % (a, b, mm, n, onde) for (a, b), (mm, n, onde) in af if mm > 0.2) or 'nada acima de 0,2 mm'))
        print('   vizinhos %s | ponta-palma %s | polpa do polegar: indicador %.1f, médio %.1f | cabo %s' % (
            ' '.join('%.1f' % a for a in m['vizinhos']), ' '.join('%.1f' % a for a in m['palma']), m['polpa'][0], m['polpa'][1], ' '.join('%.1f' % a for a in m['cabo'])))
