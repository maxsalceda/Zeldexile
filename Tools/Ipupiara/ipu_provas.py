"""Prova dos pesos: dobra cada parte até o limite que a animação usa e fotografa.
Uso: blender -b Builds/ipupiara/rig.blend --python Tools/Ipupiara/ipu_provas.py -- <saida.jpg> [malha]"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ipu_foto import *
arg = sys.argv[sys.argv.index('--') + 1:]; E = Estudio(arg[1] if len(arg) > 1 else 'ipupiara_lod')


def reta(boca=22):
    p = Pose()
    for n, g in (('pescoco1', -7), ('pescoco2', -7), ('cabeca', -7)): p.poe(n, euler(guina=g))
    p.poe('mandibula', gira((.96, .27, 0), -boca) if boca else None); return p


def cauda(p, g, a=0):
    for i in range(1, 10): p.poe(f'cauda{i}', euler(guina=g, arfa=a))
    return p


f = lambda p: p.resolve()
E.foto(f(Pose()), 'repouso', 50, 1.5, 9); E.foto(f(reta(24)), 'reta, boca fechada', 50, 1.5, 9)
E.foto(f(reta(0)), 'boca como veio', 70, .3, 4.2, alvo=(.3, -3.3, 1.9)); E.foto(f(reta(26)), 'boca fechada 26', 70, .3, 4.2, alvo=(.1, -3.4, 1.9)); E.foto(f(reta(26)), 'boca fechada, direita', -60, .3, 4.2, alvo=(.1, -3.4, 1.9)); E.foto(f(reta(-22)), 'boca aberta 22 a mais', 40, .3, 4.4, alvo=(.1, -3.4, 1.8))
E.foto(f(cauda(reta(), 14)), 'cauda 126 graus', 140, 4, 10); E.foto(f(cauda(reta(), 0, -9)), 'cauda erguida', 110, 1, 10)
p = cauda(reta(), 7)
for n in ('torax1', 'torax2', 'torax3', 'pescoco1', 'pescoco2'): p.poe(n, euler(guina=12), soma=True)
for n in ('lombar', 'bacia'): p.poe(n, euler(guina=-10))
E.foto(f(p), 'corpo em C', 20, 8, 8); p = reta(0)
for n in ('torax1', 'torax2', 'torax3', 'pescoco1', 'pescoco2'): p.poe(n, euler(arfa=11), soma=True)
E.foto(f(p), 'ergue o peito', 90, 1, 10, alvo=(0, -.8, 2.2))
# pernas: agachado e esticado, com as patas presas no chão
for dz, dy, t in ((-.45, 0, 'agachado'), (.3, 0, 'nas pontas'), (0, -.55, 'corpo adiante')):
    p = reta(); p.poe('corpo', T=V(0, dy, dz)); p.resolve()
    for l in 'ED':
        p.poe(f'escapula_{l}', np.eye(3)); q = PATAS[l]; dobra(p, f'braco_{l}', f'antebraco_{l}', f'mao_{l}', q['punho'], np.eye(3), V(0, 1, .1)); dobra(p, f'coxa_{l}', f'canela_{l}', f'pe_{l}', q['jarrete'], np.eye(3), V(.3 if l == 'E' else -.3, -1, .1)); p.poe(f'cotovelo_{l}', fracao(p.R[IND[f'antebraco_{l}']], .5)); p.poe(f'joelho_{l}', fracao(p.R[IND[f'canela_{l}']], .5))
    p.resolve(); E.foto(p, t, 65, 1, 9.5)
    if dz < 0: E.foto(p, t + ', patas', 80, .6, 5, alvo=(1, -1, 1))
p = reta(); p.resolve(); q = PATAS['E']; dobra(p, 'braco_E', 'antebraco_E', 'mao_E', q['punho'] + V(.1, -.55, .75), euler(arfa=40), V(.3, 1, .1)); p.poe('cotovelo_E', fracao(p.R[IND['antebraco_E']], .5)); p.resolve(); E.foto(p, 'pata no ar', 60, .6, 6, alvo=(.8, -2, 1.4))
p = reta(0)
for n, pai, t, b in ESPINHOS: e = np.cross(t - b, V(0, 0, 1) if n[-1] not in 'ED' else (V(1, 0, .6) if n[-1] == 'E' else V(-1, 0, .6))); p.poe(n, gira(e, 28))
for i in (1, 2, 3): p.poe(f'dorsal{i}', euler(arfa=-7))
E.foto(f(p), 'espinhos eriçados', 50, 1.5, 9); E.foto(f(p), 'espinhos eriçados, de cima', 130, 5, 7, alvo=(0, -1, 2))
E.folha(os.path.abspath(arg[0]), 3)
