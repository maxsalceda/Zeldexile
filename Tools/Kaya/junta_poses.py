"""Reúne em Tools/Kaya/poses_camisa.npz as poses em que a camisa é resolvida (kaya_camisa.py). Só é preciso depois de mudar o esqueleto ou os clipes.

  1. o teste KayaPoseExport (PlayMode, pelo nome) grava Builds/kaya/poses/*.txt: golpes, corridas e poses extremas, como o jogo as faz;
  2. blender -b --factory-startup -P Tools/Kaya/junta_poses.py -- puras/0/6     (até 5/6, juntos: um braço em cada pose do k52d e a meio caminho)
  3. python Tools/Kaya/junta_poses.py
"""
import glob
import os
import sys

import numpy as np

AQUI = os.path.dirname(os.path.abspath(__file__)); POSES = os.path.join(AQUI, '..', '..', 'Builds', 'kaya', 'poses')
ESPELHO = np.diag([-1.0, 1, 1, 1])           # o jogo conta X para o outro lado


def grava(nome, G, formas):
    with open(os.path.join(POSES, nome + '.txt'), 'w', encoding='utf-8') as f:
        for o, M in G.items(): f.write('osso %s %s\n' % (o, ' '.join('%.9g' % v for v in (ESPELHO @ M @ ESPELHO).ravel())))
        for k, v in formas.items(): f.write('forma %s %.6f\n' % (k, v * 100))


def le(caminho):
    G, formas = {}, {}
    for linha in open(caminho, encoding='utf-8'):
        k = linha.split()
        if k[0] == 'osso': G.setdefault(k[1], ESPELHO @ np.array(k[2:], float).reshape(4, 4) @ ESPELHO)
        elif k[0] == 'forma': formas[k[1].split('.')[-1]] = float(k[2]) / 100
    return G, formas


if '--' in sys.argv:
    sys.path.insert(0, AQUI)
    from kaya_couro import KC, Base, formas_acesas
    _, q, de = sys.argv[-1].split('/'); b = Base(corpo=False); meio = [('BracoLado', 'BracoFrente', .5), ('BracoLado', 'BracoAlto', .5), ('BracoFrente', 'BracoFrenteAlto', .5), ('baixo', 'BracoFrente', .4), ('baixo', 'BracoFrente', .7),
        ('baixo', 'BracoLado', .4), ('baixo', 'BracoLado', .7), ('baixo', 'BracoCruza', .6), ('BracoTras', 'BracoLado', .5), ('BracoFrenteAlto', 'BracoLadoAlto', .5), ('BracoCruza', 'BracoFrenteAlto', .5), ('BracoFrente', 'BracoLadoAlto', .5)]
    lista = [n for p, n in KC.FORMAS if p == 'Camisa'] + ['baixo', 'BracoTras'] + meio; os.makedirs(POSES, exist_ok=True)
    for k in range(int(q), len(lista), int(de)):
        KC.poe(b.arm, lista[k], 'Left'); G = dict(zip(b.ossos, b.matrizes())); grava('pura_%02d' % k, G, formas_acesas(b, 'Camisa')); print('[poses] pura_%02d %s' % (k, lista[k]))
else:
    sys.stdout.reconfigure(encoding='utf-8'); arquivos = sorted(glob.glob(os.path.join(POSES, '*.txt'))); nomes = [os.path.basename(f)[:-4] for f in arquivos]; tudo = [le(f) for f in arquivos]
    assert sum(n.startswith('pura') for n in nomes) == 20 and sum(n.startswith('c_') for n in nomes) > 30, 'faltam poses em Builds/kaya/poses'
    ossos = sorted(set.intersection(*(set(G) for G, _ in tudo))); formas = sorted(set.intersection(*(set(f) for _, f in tudo)))
    np.savez_compressed(os.path.join(AQUI, 'poses_camisa.npz'), nomes=nomes, ossos=ossos, formas=formas, G=np.array([[G[o][:3] for o in ossos] for G, _ in tudo], np.float32), pesos=np.array([[f[k] for k in formas] for _, f in tudo], np.float32))
    print('[poses] %d poses, %d ossos' % (len(nomes), len(ossos)))
